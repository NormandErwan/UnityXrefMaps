using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using LibGit2Sharp;
using UnityXrefMaps.Commands;

namespace UnityXrefMaps.Tests;

/// <summary>
/// Runs the tool as its own process, as the xref maps workflow does: the console logger and the process exit are
/// only exercised there.
/// </summary>
public sealed class ProgramTests : IDisposable
{
    private readonly string _path = TestRepository.NewTempPath();

    public void Dispose() => TestRepository.Delete(_path);

    [Fact]
    public async Task Versions_NotARepository_PrintsErrorAnnotationBeforeExit()
    {
        Directory.CreateDirectory(_path);

        // An unflushed logger lost the error in most runs, not all: several runs make a regression show reliably.
        for (int run = 0; run < 5; run++)
        {
            (int exitCode, string output) = await RunTool("versions", "--repositoryPath", _path);

            Assert.Equal(1, exitCode);
            Assert.Contains($"::error::Error: '{_path}' is not a Git repository", output, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Versions_Repository_PrintsOnlyTheJsonOnStandardOutput()
    {
        Repository.Init(_path);

        using (var repository = new Repository(_path))
        {
            // A version absent from the shipped end of support file, so that it is never skipped.
            repository.ApplyTag("9999.0.1f1", TestRepository.Commit(repository, "1", DateTimeOffset.UnixEpoch).Sha);
        }

        (int exitCode, string output) = await RunTool("versions", "--repositoryPath", _path);

        // The workflow parses the whole standard output as JSON: a log line there would break it.
        Assert.Equal(0, exitCode);
        Assert.Equal("""[{"ShortVersion":"9999.0","Raw":"9999.0.1f1"}]""", output.Trim());
        Assert.Equal(JsonValueKind.Array, JsonDocument.Parse(output).RootElement.ValueKind);
    }

    [Fact]
    public async Task Help_PrintsThePackageDescription()
    {
        string? description = typeof(BuildCommand).Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;

        (int exitCode, string output) = await RunTool("--help");

        Assert.Equal(0, exitCode);
        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.Contains(description, output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Runs the tool's assembly with <c>dotnet</c>, on GitHub Actions settings, and returns its standard output.
    /// </summary>
    private static async Task<(int exitCode, string output)> RunTool(params string[] args)
    {
        ProcessStartInfo startInfo = new("dotnet")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        startInfo.ArgumentList.Add(typeof(VersionsCommand).Assembly.Location);

        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        startInfo.Environment[ConsoleLogging.GitHubActionsVariable] = "true";

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("dotnet did not start.");

        string output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        return (process.ExitCode, output);
    }
}
