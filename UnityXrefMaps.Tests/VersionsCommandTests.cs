using System.CommandLine;
using LibGit2Sharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using UnityXrefMaps.Commands;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Tests;

public sealed class VersionsCommandTests : IDisposable
{
    private readonly string _path = TestRepository.NewTempPath();

    public void Dispose() => TestRepository.Delete(_path);

    [Fact]
    public async Task Versions_EditorTagsWithVersionlessTag_PrintsNewestTagOfEachMajorMinorAsJson()
    {
        Repository.Init(_path);

        using (var repository = new Repository(_path))
        {
            DateTimeOffset when = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

            foreach (string tag in new[] { "2022.3.75f1", "Unity-2019.1", "2022.3.76f1", "6000.0.1f1" })
            {
                when = when.AddDays(1);
                repository.ApplyTag(tag, TestRepository.Commit(repository, tag, when).Sha);
            }
        }

        (int exitCode, string output, _) = await Invoke(["versions", "--repositoryPath", _path]);

        Assert.Equal(0, exitCode);
        Assert.Equal(
            """[{"ShortVersion":"6000.0","Raw":"6000.0.1f1"},{"ShortVersion":"2022.3","Raw":"2022.3.76f1"}]""",
            output.Trim());
    }

    [Fact]
    public async Task Versions_PathIsNotARepository_FailsWithErrorAndPrintsNothing()
    {
        Directory.CreateDirectory(_path);

        (int exitCode, string output, IReadOnlyList<FakeLogRecord> logs) = await Invoke(["versions", "--repositoryPath", _path]);

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains(logs, r => r.Level == LogLevel.Error && r.Message.Contains(_path, StringComparison.Ordinal));
    }

    private static async Task<(int exitCode, string output, IReadOnlyList<FakeLogRecord> logs)> Invoke(string[] args)
    {
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddLogging(builder => builder.AddFakeLogging());

        await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

        using StringWriter output = new();

        int exitCode = await new RootCommand { new VersionsCommand(serviceProvider.GetRequiredService<ILoggerFactory>()) }
            .Parse(args)
            .InvokeAsync(new InvocationConfiguration { Output = output, EnableDefaultExceptionHandler = false }, TestContext.Current.CancellationToken);

        return (exitCode, output.ToString(), serviceProvider.GetFakeLogCollector().GetSnapshot());
    }
}
