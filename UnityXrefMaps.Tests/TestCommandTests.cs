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
    public void Sample_KeepsUpToSizePerCommentIdTypeEvenlySpacedAndEveryOperator()
    {
        XrefMapReference[] references =
        [
            .. Enumerable.Range(0, 6).Select(i => new XrefMapReference { Uid = $"T{i}", CommentId = $"T:T{i}" }),
            new() { Uid = "N0", CommentId = "N:N0" },
            new() { Uid = "Add", CommentId = "M:T0.op_Addition(T0,T0)" },
            .. Enumerable.Range(0, 4).Select(i => new XrefMapReference { Uid = $"M{i}", CommentId = $"M:T0.M{i}" }),
            new() { Uid = "Equal", CommentId = "M:T1.op_Equality(T1,T1)" },
        ];

        List<XrefMapReference> sample = TestCommand.Sample(references, 3);

        Assert.Equal(
            ["Add", "Equal", "T0", "T2", "T4", "N0", "M0", "M1", "M2"],
            sample.Select(reference => reference.Uid));
    }

    [Fact]
    public async Task Test_Sample_ChecksSampleOnceEachAndReportsRedirectAsWarning()
    {
        // Answers 200 to any path; the other server redirects to it.
        await using var server = new LocalHttpServer();
        await using var redirectingServer = new LocalHttpServer((response, _) =>
        {
            response.StatusCode = (int)HttpStatusCode.MovedPermanently;
            response.RedirectLocation = server.Url;
        });

        string xrefPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".yml");

        try
        {
            // Two types, a sample of one: only T:A is checked, and the two overloads of an operator share a page.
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
                  href: {server.Url}B
                - uid: A.op_Addition(A,A)
                  commentId: M:A.op_Addition(A,A)
                  href: {server.Url}add
                - uid: A.op_Addition(A,System.Int32)
                  commentId: M:A.op_Addition(A,System.Int32)
                  href: {server.Url}add
                """,
                TestContext.Current.CancellationToken);

            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging(builder => builder.AddFakeLogging());

            await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

            FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

            int exitCode = await new RootCommand { new TestCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
                .Parse(["test", "--xrefPath", xrefPath, "--sample", "1"])
                .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(0, exitCode);
            Assert.Equal(1, redirectingServer.RequestCount);
            Assert.Equal(1, server.RequestCount);

            FakeLogRecord warning = Assert.Single(fakeLogCollector.GetSnapshot(), r => r.Level >= LogLevel.Warning);
            Assert.Equal(LogLevel.Warning, warning.Level);
            Assert.Contains(server.Url, warning.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(xrefPath);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Test_SampleBelowOne_IsAParseError(string sample)
    {
        ParseResult parseResult = new RootCommand { new TestCommand(NullLoggerFactory.Instance) }
            .Parse(["test", "--xrefPath", "xrefmap.yml", "--sample", sample]);

        Assert.NotEmpty(parseResult.Errors);
    }
}
