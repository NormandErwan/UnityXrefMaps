using System;
using System.IO;
using System.Runtime.Versioning;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Tests
{
    public sealed class RepositorySyncTests : IDisposable
    {
        private readonly string _sourcePath = TestRepository.NewTempPath();
        private readonly string _clonePath = TestRepository.NewTempPath();
        private readonly string _otherOriginPath = TestRepository.NewTempPath();

        public void Dispose()
        {
            TestRepository.Delete(_sourcePath);
            TestRepository.Delete(_clonePath);
        }

        private string InitSource()
        {
            Repository.Init(_sourcePath);
            using var source = new Repository(_sourcePath);
            TestRepository.Commit(source, "initial", DateTimeOffset.UtcNow);

            return source.Head.FriendlyName;
        }

        [Fact]
        public void GetSyncRepository_EmptyFolder_Clones()
        {
            string branch = InitSource();
            Directory.CreateDirectory(_clonePath);

            using Repository repository = Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger());

            Assert.True(Repository.IsValid(_clonePath));
        }

        [Fact]
        public void GetSyncRepository_FolderWithoutGit_ThrowsAndKeepsFiles()
        {
            string branch = InitSource();

            // A mistyped path pointing at unrelated files.
            Directory.CreateDirectory(_clonePath);
            string unrelated = Path.Combine(_clonePath, "unrelated.txt");
            File.WriteAllText(unrelated, "keep me");

            Assert.Throws<InvalidOperationException>(() => Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()));
            Assert.True(File.Exists(unrelated));
        }

        [Fact]
        public void GetSyncRepository_BrokenRepositoryFolder_DeletesAndReClones()
        {
            string branch = InitSource();

            // A broken clone, e.g. left by an interrupted clone: a `.git` folder that is not a valid repository.
            Directory.CreateDirectory(Path.Combine(_clonePath, ".git"));
            string stale = Path.Combine(_clonePath, "stale.txt");
            File.WriteAllText(stale, "stale");

            FakeLogger logger = new();

            using Repository repository = Git.GetSyncRepository(_sourcePath, _clonePath, branch, logger);

            Assert.True(Repository.IsValid(_clonePath));
            Assert.False(File.Exists(stale));
            Assert.Equal(branch, repository.Head.FriendlyName);
        }

        [Fact]
        public void GetSyncRepository_ExistingClone_FetchesAndChecksOutBranch()
        {
            string branch = InitSource();
            using (Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()))
            {
            }

            using (var source = new Repository(_sourcePath))
            {
                TestRepository.Commit(source, "second", DateTimeOffset.UtcNow);
            }

            using Repository repository = Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger());

            Assert.Equal("second", repository.Head.Tip.MessageShort);
        }

        [Fact]
        public void GetSyncRepository_OriginWithTrailingSlashAndGitSuffix_ReusesClone()
        {
            string branch = InitSource();
            using (Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()))
            {
            }

            using Repository repository = Git.GetSyncRepository(_sourcePath + ".git/", _clonePath, branch, new FakeLogger());
            using var source = new Repository(_sourcePath);

            Assert.Equal(source.Head.Tip.Sha, repository.Head.Tip.Sha);
        }

        [Fact]
        public void GetSyncRepository_OriginDiffers_ThrowsAndKeepsChanges()
        {
            string branch = InitSource();

            // A mistyped path pointing at another repository, with work in progress.
            Repository.Init(_clonePath);
            using (var other = new Repository(_clonePath))
            {
                TestRepository.Commit(other, "other", DateTimeOffset.UtcNow);
                other.Network.Remotes.Add("origin", _otherOriginPath);
            }

            string uncommitted = Path.Combine(_clonePath, "uncommitted.txt");
            File.WriteAllText(uncommitted, "keep me");

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()));

            Assert.Contains(_sourcePath, exception.Message);
            Assert.Contains(_otherOriginPath, exception.Message);
            Assert.True(File.Exists(uncommitted));
        }

        [Fact]
        public void GetSyncRepository_NoOrigin_ThrowsAndKeepsChanges()
        {
            string branch = InitSource();

            Repository.Init(_clonePath);
            using (var other = new Repository(_clonePath))
            {
                TestRepository.Commit(other, "other", DateTimeOffset.UtcNow);
            }

            string uncommitted = Path.Combine(_clonePath, "uncommitted.txt");
            File.WriteAllText(uncommitted, "keep me");

            Assert.Throws<InvalidOperationException>(() => Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()));
            Assert.True(File.Exists(uncommitted));
        }

        [Fact]
        [UnsupportedOSPlatform("windows")]
        public void GetSyncRepository_ExistingCloneRemoveUntrackedFilesFails_LogsWarningAndSyncs()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Relies on POSIX folder permissions.");
            Assert.SkipWhen(Environment.UserName == "root", "Root ignores folder permissions.");

            string branch = InitSource();
            using (Git.GetSyncRepository(_sourcePath, _clonePath, branch, new FakeLogger()))
            {
            }

            // An untracked file in a read-only folder of the existing clone cannot be deleted.
            string folder = Path.Combine(_clonePath, "locked");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "untracked.txt"), "untracked");
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            FakeLogger logger = new();

            using Repository repository = Git.GetSyncRepository(_sourcePath, _clonePath, branch, logger);
            using var source = new Repository(_sourcePath);

            Assert.Equal(source.Head.Tip.Sha, repository.Head.Tip.Sha);
            FakeLogRecord warning = Assert.Single(logger.Collector.GetSnapshot(), record => record.Level == LogLevel.Warning);
            Assert.NotNull(warning.Exception);
        }

        [Fact]
        [UnsupportedOSPlatform("windows")]
        public void HardReset_RemoveUntrackedFilesFails_LogsWarningWithException()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Relies on POSIX folder permissions.");
            Assert.SkipWhen(Environment.UserName == "root", "Root ignores folder permissions.");

            Repository.Init(_clonePath);
            using var repository = new Repository(_clonePath);
            TestRepository.Commit(repository, "initial", DateTimeOffset.UtcNow);

            // An untracked file in a read-only folder cannot be deleted.
            string folder = Path.Combine(_clonePath, "locked");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "untracked.txt"), "untracked");
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            FakeLogger logger = new();

            repository.HardReset("HEAD", logger);

            FakeLogRecord warning = Assert.Single(logger.Collector.GetSnapshot(), record => record.Level == LogLevel.Warning);
            Assert.NotNull(warning.Exception);
        }
    }
}
