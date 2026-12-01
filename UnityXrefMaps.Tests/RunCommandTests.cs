using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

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
