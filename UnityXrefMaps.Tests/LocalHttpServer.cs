using System.Net;
using System.Net.Sockets;

namespace UnityXrefMaps.Tests;

/// <summary>
/// Local HTTP server on a free loopback port that answers every request until disposed.
/// </summary>
internal sealed class LocalHttpServer : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _disposed = new();
    private readonly Action<HttpListenerResponse, int>? _handleRequest;
    private readonly Task _serverLoop;
    private int _requestCount;
    private int _isDisposed;

    /// <param name="handleRequest">
    /// Sets the response of each request, given its 1-based number, before the server closes it; a 200 when null.
    /// </param>
    public LocalHttpServer(Action<HttpListenerResponse, int>? handleRequest = null)
    {
        _handleRequest = handleRequest;

        Url = $"http://127.0.0.1:{GetFreePort()}/";
        _listener.Prefixes.Add(Url);
        _listener.Start();

        _serverLoop = Task.Run(RunAsync, TestContext.Current.CancellationToken);
    }

    public string Url { get; }

    public int RequestCount => Volatile.Read(ref _requestCount);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
        {
            return;
        }

        // A single Close(): Dispose() after Stop() binds the port freed by Stop() again, to unregister the prefixes
        // a second time, and throws when a parallel test holds that port (#85).
        _listener.Close();

        // Close() fails the request waits pending when it runs, and marks the listener closed only once it returns: a
        // wait the loop starts in between is never completed, so the loop stops waiting for it on its own.
        await _disposed.CancelAsync();

        try
        {
            await _serverLoop;
        }
        finally
        {
            _disposed.Dispose();
        }
    }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                HttpListenerContext context = await _listener.GetContextAsync().WaitAsync(_disposed.Token);

                int requestNumber = Interlocked.Increment(ref _requestCount);
                _handleRequest?.Invoke(context.Response, requestNumber);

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
        catch (OperationCanceledException)
        {
            // Server disposed while the loop waited for a request the closed listener never completes.
        }
    }

    private static int GetFreePort()
    {
        using var tcpListener = new TcpListener(IPAddress.Loopback, 0);
        tcpListener.Start();

        return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
    }
}
