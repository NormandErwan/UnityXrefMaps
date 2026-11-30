using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnityXrefMaps.Tests
{
    public class UtilsTests
    {
        private const int RateLimitedRequestCount = 2;

        [Theory]
        [InlineData(RateLimitedRequestCount + 1, true)]
        [InlineData(RateLimitedRequestCount, false)]
        public async Task TestUriExists_RateLimited_RetriesUpToMaxAttempts(int maxAttempts, bool expected)
        {
            int port = GetFreePort();

            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();

            int requestCount = 0;

            // Answers 429 (Retry-After: 0) RateLimitedRequestCount times, then 200.
            Task server = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        HttpListenerContext context = await listener.GetContextAsync();

                        if (Interlocked.Increment(ref requestCount) <= RateLimitedRequestCount)
                        {
                            context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                            context.Response.Headers.Add("Retry-After", "0");
                        }

                        context.Response.Close();
                    }
                }
                catch (HttpListenerException)
                {
                    // Listener stopped.
                }
                catch (ObjectDisposedException)
                {
                    // Listener disposed.
                }
            }, TestContext.Current.CancellationToken);

            bool exists = await Utils.TestUriExists(
                $"http://127.0.0.1:{port}/",
                maxAttempts,
                NullLogger.Instance,
                TestContext.Current.CancellationToken);

            listener.Stop();
            await server;

            Assert.Equal(expected, exists);
            Assert.Equal(maxAttempts, requestCount);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("UnityEngine.Object.html")]
        [InlineData("/UnityEngine.Object.html")]
        [InlineData("http://[bad")]
        public async Task TestUriExists_InvalidUri_ReturnsFalse(string? uri)
        {
            bool exists = await Utils.TestUriExists(
                uri,
                1,
                NullLogger.Instance,
                TestContext.Current.CancellationToken);

            Assert.False(exists);
        }

        [Fact]
        public async Task TestUriExists_Timeout_ReturnsFalse()
        {
            using var httpClient = new HttpClient(new HangingHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };

            bool exists = await Utils.TestUriExists(
                "http://127.0.0.1/",
                1,
                NullLogger.Instance,
                TestContext.Current.CancellationToken,
                httpClient);

            Assert.False(exists);
        }

        [Fact]
        public async Task TestUriExists_CallerCancellation_Throws()
        {
            using var httpClient = new HttpClient(new HangingHandler());
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cts.CancelAfter(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Utils.TestUriExists(
                "http://127.0.0.1/",
                1,
                NullLogger.Instance,
                cts.Token,
                httpClient));
        }

        /// <summary>
        /// Never answers until the request is cancelled.
        /// </summary>
        private sealed class HangingHandler : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);

                throw new InvalidOperationException();
            }
        }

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

        private static int GetFreePort()
        {
            using var tcpListener = new TcpListener(IPAddress.Loopback, 0);
            tcpListener.Start();

            return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
        }
    }
}
