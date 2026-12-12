using System.CommandLine;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using UnityXrefMaps.Commands;

namespace UnityXrefMaps.Tests;

public class TestCommandTests
{
    [Fact]
    public async Task Test_EmptyHref_ReportsInvalidAndContinuesUnderOwnCategory()
    {
        int port = GetFreePort();

        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();

        int requestCount = 0;

        Task server = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    HttpListenerContext context = await listener.GetContextAsync();
                    Interlocked.Increment(ref requestCount);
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

        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");

        try
        {
            await File.WriteAllTextAsync(
                xrefPath,
                $"""
                ### YamlMime:XRefMap
                references:
                - uid: Empty
                  href: ''
                - uid: Valid
                  href: http://localhost:{port}/
                """,
                TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            var command = new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>());

            int exitCode = await new RootCommand { command }
                .Parse(["test", "--xrefPath", xrefPath])
                .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

            listener.Stop();
            await server;

            Assert.Equal(1, exitCode);
            Assert.Equal(1, requestCount);

            FakeLogRecord warning = Assert.Single(fakeLogCollector.GetSnapshot(), r => r.Level == LogLevel.Warning && r.Message.Contains("Invalid URL", StringComparison.Ordinal));
            Assert.Equal(typeof(TestCommand).FullName, warning.Category);
        }
        finally
        {
            File.Delete(xrefPath);
        }
    }

    [Fact]
    public async Task Test_XrefMapWithoutReferences_FailsWithError()
    {
        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");

        try
        {
            await File.WriteAllTextAsync(xrefPath, "### YamlMime:XRefMap\nsorted: true\n", TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            int exitCode = await new RootCommand { new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
                .Parse(["test", "--xrefPath", xrefPath])
                .InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false }, TestContext.Current.CancellationToken);

            Assert.Equal(1, exitCode);
            Assert.Contains(fakeLogCollector.GetSnapshot(), r => r.Level == LogLevel.Error && r.Message.Contains(xrefPath, StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(xrefPath);
        }
    }

    private static int GetFreePort()
    {
        using var tcpListener = new TcpListener(IPAddress.Loopback, 0);
        tcpListener.Start();

        return ((IPEndPoint)tcpListener.LocalEndpoint).Port;
    }
}
