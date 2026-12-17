using System.CommandLine;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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

    [Fact]
    public void RequiredLinks_ShippedFile_ListsUniqueUidsEachWithItsRule()
    {
        Assert.True(RequiredLinks.TryLoad(null, NullLogger.Instance, out RequiredLinks? requiredLinks));

        Assert.NotEmpty(requiredLinks.Links);
        Assert.Equal(requiredLinks.Links.Count, requiredLinks.Links.Select(link => link.Uid).Distinct().Count());
        Assert.All(requiredLinks.Links, link => Assert.False(string.IsNullOrWhiteSpace(link.Rule)));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""[{"rule": "type"}]""")]
    [InlineData("[")]
    public async Task Test_InvalidRequiredLinksFile_FailsWithError(string content)
    {
        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");
        string requiredLinksPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");

        try
        {
            await File.WriteAllTextAsync(xrefPath, "### YamlMime:XRefMap\nreferences:\n- uid: A\n  href: https://example.com/\n", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(requiredLinksPath, content, TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            int exitCode = await new RootCommand { new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
                .Parse(["test", "--xrefPath", xrefPath, "--requiredLinksFilePath", requiredLinksPath])
                .InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false }, TestContext.Current.CancellationToken);

            Assert.Equal(1, exitCode);
            Assert.Contains(fakeLogCollector.GetSnapshot(), r => r.Level == LogLevel.Error && r.Message.Contains(requiredLinksPath, StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(xrefPath);
            File.Delete(requiredLinksPath);
        }
    }

    [Fact]
    public async Task Test_RequiredLinks_ChecksOnlyRequiredOnceEachAndReportsRedirectAsWarning()
    {
        // Answers 200 to any path; the redirecting server redirects to it; the missing server answers 404.
        await using var server = new LocalHttpServer();
        await using var redirectingServer = new LocalHttpServer((response, _) =>
        {
            response.StatusCode = (int)HttpStatusCode.MovedPermanently;
            response.RedirectLocation = server.Url;
        });
        await using var missingServer = new LocalHttpServer((response, _) => response.StatusCode = (int)HttpStatusCode.NotFound);

        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");
        string requiredLinksPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");

        try
        {
            // B is not required: its 404 is not checked. The two required overloads share a page; C is absent from the map.
            await File.WriteAllTextAsync(
                xrefPath,
                $"""
                ### YamlMime:XRefMap
                references:
                - uid: A
                  commentId: T:A
                  href: {redirectingServer.Url}
                - uid: B
                  commentId: T:B
                  href: {missingServer.Url}
                - uid: A.op_Addition(A,A)
                  commentId: M:A.op_Addition(A,A)
                  href: {server.Url}add
                - uid: A.op_Addition(A,System.Int32)
                  commentId: M:A.op_Addition(A,System.Int32)
                  href: {server.Url}add
                """,
                TestContext.Current.CancellationToken);

            await File.WriteAllTextAsync(
                requiredLinksPath,
                """
                [
                  { "uid": "A", "rule": "type" },
                  { "uid": "A.op_Addition(A,A)", "rule": "operator" },
                  { "uid": "A.op_Addition(A,System.Int32)", "rule": "operator overload" },
                  { "uid": "C", "rule": "newer type" }
                ]
                """,
                TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            int exitCode = await new RootCommand { new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
                .Parse(["test", "--xrefPath", xrefPath, "--requiredLinksFilePath", requiredLinksPath])
                .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(0, exitCode);
            Assert.Equal(1, redirectingServer.RequestCount);
            Assert.Equal(1, server.RequestCount);
            Assert.Equal(0, missingServer.RequestCount);

            FakeLogRecord warning = Assert.Single(fakeLogCollector.GetSnapshot(), r => r.Level >= LogLevel.Warning);
            Assert.Equal(LogLevel.Warning, warning.Level);
            Assert.Contains(server.Url, warning.Message, StringComparison.Ordinal);
            Assert.Contains(fakeLogCollector.GetSnapshot(), r => r.Level == LogLevel.Information && r.Message.Contains("skipped: C", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(xrefPath);
            File.Delete(requiredLinksPath);
        }
    }

    [Fact]
    public async Task Test_RequiredLinksNoneInMap_FailsWithError()
    {
        await using var server = new LocalHttpServer();

        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");

        try
        {
            await File.WriteAllTextAsync(xrefPath, $"### YamlMime:XRefMap\nreferences:\n- uid: NotRequired\n  href: {server.Url}\n", TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            int exitCode = await new RootCommand { new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
                .Parse(["test", "--xrefPath", xrefPath, "--requiredLinks"])
                .InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false }, TestContext.Current.CancellationToken);

            Assert.Equal(1, exitCode);
            Assert.Equal(0, server.RequestCount);
            Assert.Contains(fakeLogCollector.GetSnapshot(), r => r.Level == LogLevel.Error && r.Message.Contains("none of the required links", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(xrefPath);
        }
    }
}
