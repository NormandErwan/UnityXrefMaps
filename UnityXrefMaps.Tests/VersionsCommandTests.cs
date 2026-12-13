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

    public void Dispose()
    {
        TestRepository.Delete(_path);
        File.Delete(_path + ".endOfSupport.json");
    }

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

        // No dates: the shipped file would skip these versions once their support ends.
        string endOfSupportPath = WriteEndOfSupport("{}");

        (int exitCode, string output, _) = await Invoke(["versions", "--repositoryPath", _path, "--endOfSupportFilePath", endOfSupportPath]);

        Assert.Equal(0, exitCode);
        Assert.Equal(
            """[{"ShortVersion":"6000.0","Raw":"6000.0.1f1"},{"ShortVersion":"2022.3","Raw":"2022.3.76f1"}]""",
            output.Trim());
    }

    [Fact]
    public async Task Versions_EndOfSupportFile_SkipsVersionsPastTheirDate()
    {
        InitRepository("2022.3.76f1", "6000.0.1f1", "6000.3.1f1");

        string endOfSupportPath = WriteEndOfSupport("""{ "editor": { "2022.3": "2000-01-01", "6000.0": "2999-12-31" } }""");

        (int exitCode, string output, _) = await Invoke(["versions", "--repositoryPath", _path, "--endOfSupportFilePath", endOfSupportPath]);

        Assert.Equal(0, exitCode);
        Assert.Equal(
            """[{"ShortVersion":"6000.3","Raw":"6000.3.1f1"},{"ShortVersion":"6000.0","Raw":"6000.0.1f1"}]""",
            output.Trim());
    }

    [Fact]
    public async Task Versions_PackageApiUrl_UsesThePackageDates()
    {
        InitRepository("1.7.0", "1.11.2");

        string endOfSupportPath = WriteEndOfSupport(
            """{ "editor": { "1.11": "2000-01-01" }, "packages": { "com.unity.inputsystem": { "1.7": "2000-01-01" } } }""");

        (int exitCode, string output, _) = await Invoke([
            "versions",
            "--repositoryPath", _path,
            "--apiUrl", "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/",
            "--endOfSupportFilePath", endOfSupportPath]);

        Assert.Equal(0, exitCode);
        Assert.Equal("""[{"ShortVersion":"1.11","Raw":"1.11.2"}]""", output.Trim());
    }

    [Fact]
    public async Task Versions_PackageRegexMatchesApiUrlWithoutPackageName_IgnoresTheEditorDates()
    {
        InitRepository("1.7.0");

        string endOfSupportPath = WriteEndOfSupport("""{ "editor": { "1.7": "2000-01-01" } }""");

        (int exitCode, string output, _) = await Invoke([
            "versions",
            "--repositoryPath", _path,
            "--apiUrl", "https://example.com/inputsystem/{0}/api/",
            "--packageRegex", "https://example.com/",
            "--endOfSupportFilePath", endOfSupportPath]);

        Assert.Equal(0, exitCode);
        Assert.Equal("""[{"ShortVersion":"1.7","Raw":"1.7.0"}]""", output.Trim());
    }

    [Fact]
    public async Task Versions_InvalidEndOfSupportFile_FailsWithErrorAndPrintsNothing()
    {
        InitRepository("6000.0.1f1");

        string endOfSupportPath = WriteEndOfSupport("""{ "editor": { "6000.0": "not a date" } }""");

        (int exitCode, string output, IReadOnlyList<FakeLogRecord> logs) =
            await Invoke(["versions", "--repositoryPath", _path, "--endOfSupportFilePath", endOfSupportPath]);

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains(logs, r => r.Level == LogLevel.Error && r.Message.Contains(endOfSupportPath, StringComparison.Ordinal));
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

    private void InitRepository(params string[] tags)
    {
        Repository.Init(_path);

        using var repository = new Repository(_path);

        DateTimeOffset when = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

        foreach (string tag in tags)
        {
            when = when.AddDays(1);
            repository.ApplyTag(tag, TestRepository.Commit(repository, tag, when).Sha);
        }
    }

    // Outside the repository, so that it does not show up as an untracked file.
    private string WriteEndOfSupport(string json)
    {
        string path = _path + ".endOfSupport.json";

        File.WriteAllText(path, json);

        return path;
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
