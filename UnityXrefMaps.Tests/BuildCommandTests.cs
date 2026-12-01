using System;
using System.CommandLine;
using System.IO;
using System.Threading.Tasks;
using LibGit2Sharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using UnityXrefMaps.Commands;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Tests
{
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
    }
}
