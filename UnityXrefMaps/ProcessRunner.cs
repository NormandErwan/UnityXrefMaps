using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// Runs an external command, such as <c>docfx</c>.
/// </summary>
internal static class ProcessRunner
{
    /// <summary>
    /// Time waited for a killed process tree to exit before it is reported as still running.
    /// </summary>
    private static readonly TimeSpan s_killExitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Runs a command in a hidden window, streaming its output lines to callbacks, and waits for it to exit.
    /// </summary>
    /// <returns>The exit code of the command; the caller decides if a non-zero one is an error.</returns>
    /// <remarks>
    /// <paramref name="output"/> and <paramref name="error"/> are called once per line, from another thread, and with
    /// <c>null</c> when the stream ends. On cancellation, the process and its children are killed, then the
    /// <see cref="OperationCanceledException"/> is rethrown.
    /// </remarks>
    public static async Task<int> Run(string command, string arguments, Action<string?> output, Action<string?> error, ILogger logger, CancellationToken cancellationToken = default)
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
}
