using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// Checks that a link answers: the requests of the <c>test</c> command.
/// </summary>
internal static class LinkChecker
{
    // No redirection followed: CheckUri reports a link alive only through one.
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
    /// Requests the specified URI with <see cref="s_httpClient"/> and classifies its response status code.
    /// Rate-limited (429) or unavailable (503) responses are retried, honoring Retry-After or backing off
    /// exponentially.
    /// </summary>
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
