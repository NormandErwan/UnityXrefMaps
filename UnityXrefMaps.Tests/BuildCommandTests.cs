using System.CommandLine;
using System.Globalization;
using LibGit2Sharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using UnityXrefMaps.Commands;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Tests;

public sealed class BuildCommandTests : IDisposable
{
    private readonly string _rootPath = Path.Combine(Path.GetTempPath(), "UnityXrefMaps.Tests", Guid.NewGuid().ToString());

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
        {
            foreach (string filePath in Directory.EnumerateFiles(_rootPath, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
            }

            Directory.Delete(_rootPath, recursive: true);
        }
    }

    [Fact]
    public void TrimNamespaces_NotSet_IsEmpty()
    {
        // --trimNamespaces is optional (packages do not use it): System.CommandLine returns an empty array, not null.
        BuildCommand buildCommand = new(new LoggerFactory());

        string[]? trimNamespaces = buildCommand.Parse([]).GetValue<string[]>("--trimNamespaces");

        Assert.NotNull(trimNamespaces);
        Assert.Empty(trimNamespaces);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "build": {} }""")]
    public async Task DocFxConfiguration_WithoutBuildDestination_FailsWithError(string docFxConfiguration)
    {
        Directory.CreateDirectory(_rootPath);
        string docFxFilePath = Path.Combine(_rootPath, "docfx.json");
        await File.WriteAllTextAsync(docFxFilePath, docFxConfiguration, TestContext.Current.CancellationToken);

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddLogging(builder => builder.AddFakeLogging());
        await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();
        FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

        BuildCommand buildCommand = new(serviceProvider.GetRequiredService<ILoggerFactory>());

        int exitCode = await buildCommand
            .Parse([
                "--repositoryPath", Path.Combine(_rootPath, "clone"),
                "--docFxConfigurationFilePath", docFxFilePath,
            ])
            .InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false }, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);

        FakeLogRecord[] logRecords = [.. fakeLogCollector.GetSnapshot()];

        Assert.Contains(logRecords, l => l.Level == LogLevel.Error && l.Message.Contains(docFxFilePath, StringComparison.Ordinal) && l.Message.Contains("build.dest", StringComparison.Ordinal));
        Assert.DoesNotContain(logRecords, l => l.Message.Contains("Sync the Unity repository", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RepositoryTag_NotMatchingVersion_IsSkippedWithError()
    {
        const string branch = "main";
        const string invalidTag = "latest";

        string sourceRepositoryPath = Path.Combine(_rootPath, "source");
        Repository.Init(sourceRepositoryPath);

        using (Repository sourceRepository = new(sourceRepositoryPath))
        {
            Signature signature = new("test", "test@example.com", DateTimeOffset.Now);
            Commit commit = sourceRepository.Commit("init", signature, signature, new CommitOptions { AllowEmptyCommit = true });
            sourceRepository.Refs.UpdateTarget("HEAD", $"refs/heads/{branch}");
            sourceRepository.Branches.Add(branch, commit, allowOverwrite: true);
            sourceRepository.ApplyTag(invalidTag);
        }

        string docFxFilePath = Path.Combine(_rootPath, "docfx.json");
        await File.WriteAllTextAsync(docFxFilePath, """{ "build": { "dest": "_site" } }""", TestContext.Current.CancellationToken);

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddLogging(builder => builder.AddFakeLogging());
        await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();
        FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

        BuildCommand buildCommand = new(serviceProvider.GetRequiredService<ILoggerFactory>());

        int exitCode = await buildCommand
            .Parse([
                "--repositoryUrl", sourceRepositoryPath,
                "--repositoryBranch", branch,
                "--repositoryPath", Path.Combine(_rootPath, "clone"),
                "--repositoryTags", invalidTag,
                "--docFxConfigurationFilePath", docFxFilePath,
                "--xrefMapsPath", Path.Combine(_rootPath, "maps", "{0}", "xrefmap.yml"),
            ])
            .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);

        FakeLogRecord[] logRecords = [.. fakeLogCollector.GetSnapshot()];

        Assert.Contains(logRecords, l => l.Level == LogLevel.Error && l.Message.Contains(invalidTag, StringComparison.Ordinal));
        Assert.DoesNotContain(logRecords, l => l.Message.Contains("Running DocFX", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RepositoryTag_AfterSkippedTag_StillGeneratesXrefMap()
    {
        const string invalidTag = "latest";
        const string validTag = "1.0.0";

        string sourceRepositoryPath = await CreateSampleRepositoryAsync(invalidTag, validTag);
        string docFxFilePath = await WriteSampleDocFxConfigurationAsync();
        string xrefMapsPath = Path.Combine(_rootPath, "maps", "{0}", "xrefmap.yml");

        int exitCode = await InvokeBuildAsync(sourceRepositoryPath, docFxFilePath, xrefMapsPath, invalidTag, validTag);

        Assert.Equal(1, exitCode);

        string validXrefMap = await File.ReadAllTextAsync(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, validTag), TestContext.Current.CancellationToken);

        Assert.Contains(SampleGreeterHref, validXrefMap);
        Assert.False(File.Exists(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, invalidTag)));
    }

    [Fact]
    public async Task RepositoryTags_NotSet_IgnoresTagsWithoutMajorMinorPatch()
    {
        const string validTag = "1.0.0";

        string sourceRepositoryPath = await CreateSampleRepositoryAsync("latest", "1.2", validTag);
        string docFxFilePath = await WriteSampleDocFxConfigurationAsync();
        string xrefMapsPath = Path.Combine(_rootPath, "maps", "{0}", "xrefmap.yml");

        int exitCode = await InvokeBuildAsync(sourceRepositoryPath, docFxFilePath, xrefMapsPath);

        Assert.Equal(0, exitCode);

        string validXrefMap = await File.ReadAllTextAsync(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, validTag), TestContext.Current.CancellationToken);

        Assert.Contains(SampleGreeterHref, validXrefMap);
    }

    [Fact]
    public async Task RepositoryTags_NotSet_SkipsVersionsPastTheirEndOfSupportDate()
    {
        const string unsupportedTag = "1.0.0";
        const string supportedTag = "1.1.0";

        string sourceRepositoryPath = await CreateSampleRepositoryAsync(unsupportedTag, supportedTag);
        string docFxFilePath = await WriteSampleDocFxConfigurationAsync();
        string xrefMapsPath = Path.Combine(_rootPath, "maps", "{0}", "xrefmap.yml");
        string endOfSupportFilePath = Path.Combine(_rootPath, "endOfSupport.json");

        await File.WriteAllTextAsync(
            endOfSupportFilePath,
            """{ "packages": { "com.example": { "1.0": "2000-01-01" } } }""",
            TestContext.Current.CancellationToken);

        int exitCode = await InvokeBuildWithArgumentsAsync(sourceRepositoryPath, docFxFilePath, xrefMapsPath, ["--endOfSupportFilePath", endOfSupportFilePath]);

        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, supportedTag)));
        Assert.False(File.Exists(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, unsupportedTag)));
    }

    [Fact]
    public async Task DocFxConfiguration_SourcesDeclaredOnlyForDebug_GeneratesXrefMap()
    {
        // UnityCsReference 2019.1 and 2019.2 declare every <Compile> item for Debug|AnyCPU only (#97).
        const string tag = "2019.1.15f1";

        string sourceRepositoryPath = Path.Combine(_rootPath, "source");
        Repository.Init(sourceRepositoryPath);
        string projectDirectoryPath = Path.Combine(sourceRepositoryPath, "Projects", "CSharp");
        Directory.CreateDirectory(projectDirectoryPath);
        await File.WriteAllTextAsync(
            Path.Combine(sourceRepositoryPath, "Greeter.cs"),
            "namespace Sample { public class Greeter { public string Hello() => \"hello\"; } }",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(projectDirectoryPath, "Sample.csproj"),
            """
            <?xml version="1.0" encoding="utf-8"?>
            <Project ToolsVersion="14.0" DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <Import Project="$(MSBuildExtensionsPath)\$(MSBuildToolsVersion)\Microsoft.Common.props" Condition="Exists('$(MSBuildExtensionsPath)\$(MSBuildToolsVersion)\Microsoft.Common.props')" />
              <PropertyGroup>
                <Configuration Condition=" '$(Configuration)' == '' ">Debug</Configuration>
                <Platform Condition=" '$(Platform)' == '' ">AnyCPU</Platform>
                <OutputType>Library</OutputType>
                <AssemblyName>Sample</AssemblyName>
                <TargetFrameworkVersion>v3.5</TargetFrameworkVersion>
              </PropertyGroup>
              <ItemGroup Condition=" '$(Configuration)|$(Platform)' == 'Debug|AnyCPU' ">
                <Compile Include="..\..\Greeter.cs" />
              </ItemGroup>
              <Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets" />
            </Project>
            """,
            TestContext.Current.CancellationToken);

        using (Repository sourceRepository = new(sourceRepositoryPath))
        {
            LibGit2Sharp.Commands.Stage(sourceRepository, "*");
            Signature signature = new("test", "test@example.com", DateTimeOffset.Now);
            Commit commit = sourceRepository.Commit("init", signature, signature);
            sourceRepository.Refs.UpdateTarget("HEAD", $"refs/heads/{SampleBranch}");
            sourceRepository.Branches.Add(SampleBranch, commit, allowOverwrite: true);
            sourceRepository.ApplyTag(tag);
        }

        // The tool's own docfx.json, which reads UnityCsReference/Projects/CSharp/*.csproj next to it.
        string docFxFilePath = Path.Combine(_rootPath, "docfx.json");
        File.Copy("docfx.json", docFxFilePath);
        await File.WriteAllTextAsync(
            Path.Combine(_rootPath, "filterConfig.yml"),
            "### YamlMime:ManagedReference\n---\napiRules: []\n",
            TestContext.Current.CancellationToken);

        string xrefMapsPath = Path.Combine(_rootPath, "maps", "{0}", "xrefmap.yml");

        BuildCommand buildCommand = new(new LoggerFactory());

        int exitCode = await buildCommand
            .Parse([
                "--repositoryUrl", sourceRepositoryPath,
                "--repositoryBranch", SampleBranch,
                "--repositoryPath", Path.Combine(_rootPath, "UnityCsReference"),
                "--repositoryTags", tag,
                "--docFxConfigurationFilePath", docFxFilePath,
                "--xrefMapsPath", xrefMapsPath,
            ])
            .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);

        string xrefMap = await File.ReadAllTextAsync(string.Format(CultureInfo.InvariantCulture, xrefMapsPath, tag), TestContext.Current.CancellationToken);

        Assert.Contains("uid: Sample.Greeter", xrefMap);
    }

    private const string SampleBranch = "main";

    private const string SampleGreeterHref = "href: https://docs.unity3d.com/Packages/com.example@1.0/api/Sample.Greeter.html";

    /// <summary>
    /// Creates a one-file C# project, which DocFX builds in seconds, with every tag on its single commit.
    /// </summary>
    private async Task<string> CreateSampleRepositoryAsync(params string[] tags)
    {
        string sourceRepositoryPath = Path.Combine(_rootPath, "source");
        Repository.Init(sourceRepositoryPath);
        await File.WriteAllTextAsync(
            Path.Combine(sourceRepositoryPath, "Greeter.cs"),
            "namespace Sample { public class Greeter { public string Hello() => \"hello\"; } }",
            TestContext.Current.CancellationToken);

        using Repository sourceRepository = new(sourceRepositoryPath);
        LibGit2Sharp.Commands.Stage(sourceRepository, "Greeter.cs");
        Signature signature = new("test", "test@example.com", DateTimeOffset.Now);
        Commit commit = sourceRepository.Commit("init", signature, signature);
        sourceRepository.Refs.UpdateTarget("HEAD", $"refs/heads/{SampleBranch}");
        sourceRepository.Branches.Add(SampleBranch, commit, allowOverwrite: true);

        foreach (string tag in tags)
        {
            sourceRepository.ApplyTag(tag);
        }

        return sourceRepositoryPath;
    }

    private async Task<string> WriteSampleDocFxConfigurationAsync()
    {
        string docFxFilePath = Path.Combine(_rootPath, "docfx.json");
        await File.WriteAllTextAsync(
            docFxFilePath,
            """
            {
              "metadata": [ { "src": [ { "files": [ "clone/*.cs" ] } ], "dest": "clone/_api", "disableGitFeatures": true } ],
              "build": { "content": [ { "src": "clone/_api", "files": [ "*.yml" ], "dest": "api" } ], "dest": "_site" }
            }
            """,
            TestContext.Current.CancellationToken);

        return docFxFilePath;
    }

    /// <summary>
    /// Runs the build command on the sample repository; no <paramref name="repositoryTags"/> lets it pick the tags.
    /// </summary>
    private Task<int> InvokeBuildAsync(string sourceRepositoryPath, string docFxFilePath, string xrefMapsPath, params string[] repositoryTags)
    {
        return InvokeBuildWithArgumentsAsync(sourceRepositoryPath, docFxFilePath, xrefMapsPath, [], repositoryTags);
    }

    private async Task<int> InvokeBuildWithArgumentsAsync(
        string sourceRepositoryPath, string docFxFilePath, string xrefMapsPath, string[] extraArguments, params string[] repositoryTags)
    {
        BuildCommand buildCommand = new(new LoggerFactory());

        string[] arguments =
        [
            "--repositoryUrl", sourceRepositoryPath,
            "--repositoryBranch", SampleBranch,
            "--repositoryPath", Path.Combine(_rootPath, "clone"),
            .. repositoryTags.SelectMany(tag => new[] { "--repositoryTags", tag }),
            "--apiUrl", "https://docs.unity3d.com/Packages/com.example@{0}/api/",
            "--docFxConfigurationFilePath", docFxFilePath,
            "--xrefMapsPath", xrefMapsPath,
            .. extraArguments,
        ];

        return await buildCommand.Parse(arguments).InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);
    }
}
