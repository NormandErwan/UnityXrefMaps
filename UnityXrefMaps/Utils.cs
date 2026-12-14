using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// File, process and HTTP helpers of the commands.
/// </summary>
internal static class Utils
{
    /// <summary>
    /// Client for send HTTP requests and receiving HTTP responses. It does not follow redirections, so
    /// <see cref="CheckUri(string?, int, ILogger, CancellationToken)"/> sees them.
    /// </summary>
    private static readonly HttpClient s_httpClient = new(new SocketsHttpHandler { AllowAutoRedirect = false });

    /// <summary>
    /// Delay waited before the first retry when the server sends no Retry-After header.
    /// </summary>
    private static readonly TimeSpan s_initialRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Upper bound of the delay waited between two requests, whatever the server asks in Retry-After.
    /// </summary>
    private static readonly TimeSpan s_maxRetryDelay = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Factor applied to the delay after each retry when the server sends no Retry-After header.
    /// </summary>
    private const double RetryBackoffFactor = 2;

    /// <summary>
    /// Time waited for a killed process tree to exit before it is reported as still running.
    /// </summary>
    private static readonly TimeSpan s_killExitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Copy a source file to a destination file. Intermediate folders will be automatically created.
    /// </summary>
    /// <param name="sourcePath">The path of the source file to copy.</param>
    /// <param name="destPath">The destination path of the copied file; an existing file is overwritten.</param>
    /// <param name="cancellationToken">The token to cancel the copy.</param>
    /// <exception cref="FileNotFoundException"><paramref name="sourcePath"/> does not exist.</exception>
    public static async Task CopyFile(string sourcePath, string destPath, CancellationToken cancellationToken = default)
    {
        // Null for a root path, empty for a file name alone: the file goes in the current directory.
        string? destDirectoryPath = Path.GetDirectoryName(destPath);

        if (!string.IsNullOrEmpty(destDirectoryPath))
        {
            Directory.CreateDirectory(destDirectoryPath);
        }

        using Stream source = File.OpenRead(sourcePath);
        using Stream destination = File.Create(destPath);

        await source.CopyToAsync(destination, cancellationToken);
    }

    /// <summary>
    /// Runs a command in a hidden window, streaming its output lines to callbacks, and waits for it to exit.
    /// </summary>
    /// <param name="command">The command to run.</param>
    /// <param name="arguments">The arguments of the command.</param>
    /// <param name="output">The function to call with the output data of the command.</param>
    /// <param name="error">The function to call with the error data of the command.</param>
    /// <param name="logger">The logger warned when the command's process tree cannot be killed on cancellation.</param>
    /// <param name="cancellationToken">
    /// The token to cancel the command: its process and the processes it started are killed, then the
    /// <see cref="OperationCanceledException"/> is rethrown.
    /// </param>
    /// <returns>The exit code of the command; the caller decides if a non-zero one is an error.</returns>
    /// <remarks>
    /// <paramref name="output"/> and <paramref name="error"/> are called once per line, from another thread, and with
    /// <c>null</c> when the stream ends.
    /// </remarks>
    public static async Task<int> RunCommand(string command, string arguments, Action<string?> output, Action<string?> error, ILogger logger, CancellationToken cancellationToken = default)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(command, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        process.OutputDataReceived += (sender, args) => output(args.Data);
        process.ErrorDataReceived += (sender, args) => error(args.Data);

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            KillProcessTree(process, logger, p => p.Kill(entireProcessTree: true), s_killExitTimeout);

            throw;
        }

        return process.ExitCode;
    }

    /// <summary>
    /// Kills the process and its children if it is still running.
    /// </summary>
    /// <remarks>
    /// <see cref="Process.Kill(bool)"/> returns before the process is gone, so this waits for it, bounded in case it
    /// cannot be stopped, and logs a warning when it is still running. A <see cref="Win32Exception"/> or an
    /// <see cref="AggregateException"/> means some processes of the tree could not be killed: they are logged as a
    /// warning, not thrown, so the caller's cancellation still propagates.
    /// </remarks>
    /// <param name="process">The process to kill, started by <see cref="RunCommand"/>.</param>
    /// <param name="logger">The logger warned when part of the tree could not be killed.</param>
    /// <param name="kill">Kills the process tree; tests pass a failing one.</param>
    /// <param name="exitTimeout">How long to wait for the process to exit after <paramref name="kill"/>.</param>
    internal static void KillProcessTree(Process process, ILogger logger, Action<Process> kill, TimeSpan exitTimeout)
    {
        if (process.HasExited)
        {
            return;
        }

        try
        {
            kill(process);

            if (!process.WaitForExit(exitTimeout))
            {
                logger.LogWarning("'{Command}' (process {ProcessId}) is still running {ExitTimeout} after it was killed", process.StartInfo.FileName, process.Id, exitTimeout);
            }
        }
        catch (Exception e) when (e is Win32Exception or AggregateException)
        {
            logger.LogWarning(e, "Could not kill every process of the tree of '{Command}' (process {ProcessId})", process.StartInfo.FileName, process.Id);
        }
    }

    /// <summary>
    /// Requests the specified URI with <see cref="s_httpClient"/> and classifies its response status code.
    /// Rate-limited (429) or unavailable (503) responses are retried, honoring Retry-After or backing off
    /// exponentially.
    /// </summary>
    /// <param name="uri">The URI to request.</param>
    /// <param name="maxAttempts">The maximum number of requests sent when the server answers 429 or 503.</param>
    /// <param name="logger">
    /// The logger of the errors (an invalid URI, a failing request, a status other than 404) and of the redirections.
    /// </param>
    /// <param name="cancellationToken">The token to cancel the requests, and the waits between them.</param>
    /// <returns>
    /// <see cref="UriStatus.Valid"/> for a status in the range 200-299; <see cref="UriStatus.Redirected"/> for one in
    /// the range 300-399, logged as a warning with its target; <see cref="UriStatus.Invalid"/> otherwise, including for
    /// an invalid URI, a network error, a timeout and a transient status still answered after
    /// <paramref name="maxAttempts"/> requests. A 404 is the expected "does not exist" and is not logged.
    /// </returns>
    /// <remarks>
    /// The request is a <c>HEAD</c>. Redirections are not followed, so a link alive only through one is reported. The
    /// delay before a retry is the Retry-After header (a number of seconds or a date) or, without it, 1 s then doubled
    /// at each retry; capped at 60 s either way.
    /// </remarks>
    public static Task<UriStatus> CheckUri(string? uri, int maxAttempts, ILogger logger, CancellationToken cancellationToken = default)
        => CheckUri(uri, maxAttempts, logger, s_httpClient, cancellationToken);

    /// <summary>
    /// Requests the specified URI with <paramref name="httpClient"/>: see
    /// <see cref="CheckUri(string?, int, ILogger, CancellationToken)"/> for the retries and the result.
    /// </summary>
    /// <param name="uri">The URI to request.</param>
    /// <param name="maxAttempts">The maximum number of requests sent when the server answers 429 or 503.</param>
    /// <param name="logger">The logger of the errors and of the redirections.</param>
    /// <param name="cancellationToken">The token to cancel the requests, and the waits between them.</param>
    /// <param name="httpClient">The client sending the requests; tests pass one that fakes the server.</param>
    internal static async Task<UriStatus> CheckUri(string? uri, int maxAttempts, ILogger logger, HttpClient httpClient, CancellationToken cancellationToken = default)
    {
        if (!IsHttpUri(uri))
        {
            logger.LogError("Invalid URI '{Uri}'", uri);

            return UriStatus.Invalid;
        }

        try
        {
            HttpResponseMessage response = await httpClient.SendAsync(new(HttpMethod.Head, uri), cancellationToken);

            try
            {
                for (int attempt = 1; attempt < maxAttempts && IsTransient(response.StatusCode); attempt++)
                {
                    await Task.Delay(GetRetryDelay(response, attempt), cancellationToken);

                    response.Dispose();
                    response = await httpClient.SendAsync(new(HttpMethod.Head, uri), cancellationToken);
                }

                if (response.IsSuccessStatusCode)
                {
                    return UriStatus.Valid;
                }

                if ((int)response.StatusCode is >= 300 and < 400)
                {
                    // The Location header may be relative to the requested URI.
                    Uri? location = response.Headers.Location is { } header ? new Uri(new Uri(uri!), header) : null;

                    logger.LogWarning("HTTP response code on {Uri} is {StatusCode}, redirecting to {Location}", uri, response.StatusCode, location);

                    return UriStatus.Redirected;
                }

                if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
                {
                    logger.LogError("HTTP response code on {Uri} is {StatusCode}", uri, response.StatusCode);
                }

                return UriStatus.Invalid;
            }
            finally
            {
                response.Dispose();
            }
        }
        catch (HttpRequestException e)
        {
            logger.LogError(e, "Exception on {Uri}", uri);

            return UriStatus.Invalid;
        }
        catch (TaskCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout elapsed: the caller did not cancel.
            logger.LogError(e, "Timeout on {Uri}", uri);

            return UriStatus.Invalid;
        }
    }

    /// <summary>
    /// Returns if the URI is an absolute <c>http</c> or <c>https</c> URI. <see cref="HttpClient"/> throws exceptions
    /// other than <see cref="HttpRequestException"/> on any other value (null, empty, relative or malformed), which
    /// would stop the whole run.
    /// </summary>
    private static bool IsHttpUri(string? uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out Uri? absoluteUri)
        && (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Returns if a response asks to retry later: 429 (too many requests) or 503 (service unavailable).
    /// </summary>
    private static bool IsTransient(System.Net.HttpStatusCode statusCode) =>
        statusCode is System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.ServiceUnavailable;

    /// <summary>
    /// Returns the delay asked by the Retry-After header, or an exponential backoff from
    /// <see cref="s_initialRetryDelay"/> when absent, capped at <see cref="s_maxRetryDelay"/>.
    /// </summary>
    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        // Math.Min in seconds: Math.Pow may reach infinity on high attempts, TimeSpan would overflow.
        TimeSpan delay = response.Headers.RetryAfter?.Delta
            ?? (response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow)
            ?? TimeSpan.FromSeconds(Math.Min(
                s_initialRetryDelay.TotalSeconds * Math.Pow(RetryBackoffFactor, attempt - 1),
                s_maxRetryDelay.TotalSeconds));

        return delay < TimeSpan.Zero ? TimeSpan.Zero : delay > s_maxRetryDelay ? s_maxRetryDelay : delay;
    }
}
