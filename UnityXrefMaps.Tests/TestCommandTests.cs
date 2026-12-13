using System.CommandLine;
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
        await using var server = new LocalHttpServer();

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
                  href: {server.Url}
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

            Assert.Equal(1, exitCode);
            Assert.Equal(1, server.RequestCount);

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
}
