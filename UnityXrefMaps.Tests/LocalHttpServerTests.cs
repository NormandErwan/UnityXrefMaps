using System.Net;
using System.Net.Sockets;

namespace UnityXrefMaps.Tests;

public class LocalHttpServerTests
{
    [Fact]
    public async Task DisposeAsync_PortTakenOnceFreed_DoesNotBindItAgain()
    {
        // #85: once the teardown frees the port, a listener of a parallel test can take it.
        using var requestReceived = new SemaphoreSlim(0);
        TcpListener? portHolder = null;
        LocalHttpServer? server = null;

        server = new LocalHttpServer((_, _) =>
        {
            requestReceived.Release();
            portHolder = TakePortOnceFree(new Uri(server!.Url).Port);
        });

        try
        {
            using var httpClient = new HttpClient();
            Task<HttpResponseMessage> request = httpClient.GetAsync(server.Url, TestContext.Current.CancellationToken);

            Assert.True(await requestReceived.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

            // The handler holds the port from the moment the teardown frees it until the teardown returns.
            await server.DisposeAsync();

            Assert.NotNull(portHolder);
            await Record.ExceptionAsync(() => request);
        }
        finally
        {
            portHolder?.Dispose();
        }
    }

    private static TcpListener TakePortOnceFree(int port)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);

        while (true)
        {
            var tcpListener = new TcpListener(IPAddress.Loopback, port);

            try
            {
                tcpListener.Start();

                return tcpListener;
            }
            catch (SocketException) when (DateTime.UtcNow < deadline)
            {
                tcpListener.Dispose();
                Thread.Sleep(10);
            }
        }
    }
}
