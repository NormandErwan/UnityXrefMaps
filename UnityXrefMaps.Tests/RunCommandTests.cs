using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;

namespace UnityXrefMaps.Tests
{
    public class RunCommandTests
    {
        [Fact]
        public async Task RunCommand_Cancelled_KillsChildProcessTree()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Relies on /bin/sh and sleep.");

            // The shell forks `sleep` as a child, then waits for it: killing only the shell would orphan the sleep.
            string pidFilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pid");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

            try
            {
                Task<int> run = Utils.RunCommand(
                    "/bin/sh",
                    $"-c \"sleep 30 & echo $! > {pidFilePath}; wait\"",
                    _ => { },
                    _ => { },
                    NullLogger.Instance,
                    cts.Token);

                int childPid = await ReadPid(pidFilePath);

                using Process child = Process.GetProcessById(childPid);
                Assert.False(child.HasExited);

                await cts.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

                Assert.True(child.WaitForExit(5000), "The child process is still running after cancellation.");
            }
            finally
            {
                // Do not leave the sleep running when the test fails.
                if (File.Exists(pidFilePath) && int.TryParse(File.ReadAllText(pidFilePath).Trim(), out int pid))
                {
                    try
                    {
                        using Process leftover = Process.GetProcessById(pid);
                        leftover.Kill();
                    }
                    catch (ArgumentException)
                    {
                        // Already exited.
                    }
                }

                File.Delete(pidFilePath);
            }
        }

        [Fact]
        public void KillProcessTree_KillFails_LogsWarningWithProcessAndException()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Relies on sleep.");

            using Process process = Process.Start(new ProcessStartInfo("sleep", "30") { UseShellExecute = false })
                ?? throw new InvalidOperationException("sleep did not start");
            var logger = new FakeLogger();
            var killException = new Win32Exception(1, "Operation not permitted");

            try
            {
                Utils.KillProcessTree(process, logger, _ => throw killException, TimeSpan.FromSeconds(10));

                FakeLogRecord record = Assert.Single(logger.Collector.GetSnapshot());
                Assert.Equal(LogLevel.Warning, record.Level);
                Assert.Same(killException, record.Exception);
                Assert.Contains("sleep", record.Message, StringComparison.Ordinal);
                Assert.Contains(process.Id.ToString(CultureInfo.InvariantCulture), record.Message, StringComparison.Ordinal);
            }
            finally
            {
                process.Kill();
            }
        }

        [Fact]
        public void KillProcessTree_ProcessStillRunningAfterTimeout_LogsWarningWithProcess()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Relies on sleep.");

            using Process process = Process.Start(new ProcessStartInfo("sleep", "30") { UseShellExecute = false })
                ?? throw new InvalidOperationException("sleep did not start");
            var logger = new FakeLogger();

            try
            {
                // A kill that does nothing: the process outlives the wait.
                Utils.KillProcessTree(process, logger, _ => { }, TimeSpan.FromMilliseconds(100));

                FakeLogRecord record = Assert.Single(logger.Collector.GetSnapshot());
                Assert.Equal(LogLevel.Warning, record.Level);
                Assert.Contains("sleep", record.Message, StringComparison.Ordinal);
                Assert.Contains(process.Id.ToString(CultureInfo.InvariantCulture), record.Message, StringComparison.Ordinal);
            }
            finally
            {
                process.Kill();
            }
        }

        private static async Task<int> ReadPid(string pidFilePath)
        {
            for (int i = 0; i < 100; i++)
            {
                if (File.Exists(pidFilePath) && int.TryParse((await File.ReadAllTextAsync(pidFilePath, TestContext.Current.CancellationToken)).Trim(), out int pid))
                {
                    return pid;
                }

                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            throw new TimeoutException("The child process did not write its pid.");
        }
    }
}
