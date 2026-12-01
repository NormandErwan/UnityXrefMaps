using System;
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
                catch (InvalidOperationException)
                {
                    // Listener stopped before the loop asked for the next request.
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

        private static int GetFreePort()
        {
            using var tcpListener = new TcpListener(IPAddress.Loopback, 0);
            tcpListener.Start();

            return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
        }
    }
}
