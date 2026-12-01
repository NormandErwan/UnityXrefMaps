using System;
using System.IO;
using System.Linq;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps;

internal static class Git
{
    /// <summary>
    /// Fetches changes and hard resets the specified repository to the latest commit of a specified branch. If no
    /// repository is found, it will be cloned before.
    /// </summary>
    /// <param name="sourceUrl">The url of the repository.</param>
    /// <param name="path">The directory path where to find/clone the repository.</param>
    /// <param name="branch">The branch use on the repository.</param>
    /// <returns>The synced repository on the latest commit of the specified branch.</returns>
    public static Repository GetSyncRepository(string sourceUrl, string path, string branch, ILogger logger)
    {
        // Clone this repository to the specified branch if it doesn't exist or is not a valid repository
        bool clone = !Repository.IsValid(path);

        if (clone)
        {
            PrepareCloneDirectory(path, logger);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Cloning {SourceUrl} to {Path}", sourceUrl, path);
            }

            var options = new CloneOptions() { BranchName = branch };
            Repository.Clone(sourceUrl, path, options);
        }

        var repository = new Repository(path);

        // Otherwise fetch changes and checkout to the specified branch
        if (!clone)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Hard reset '{Path}' to HEAD", path);
            }

            repository.Reset(ResetMode.Hard);
            repository.RemoveUntrackedFiles();

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Fetching changes from 'origin' in '{Path}'", path);
            }

            Remote remote = repository.Network.Remotes["origin"];
            LibGit2Sharp.Commands.Fetch(repository, remote.Name, [], null, null); // WTF is this API libgit2sharp?

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Checking out '{Path}' to '{Branch}' branch", path, branch);
            }

            string remoteBranch = $"origin/{branch}";
            LibGit2Sharp.Commands.Checkout(repository, remoteBranch);
        }

        return repository;
    }

    /// <summary>
    /// Makes <paramref name="path"/> ready to be cloned into. A missing or empty folder is left as is. A folder that
    /// holds a <c>.git</c> entry is a broken clone (e.g. an interrupted one): it is deleted, with a warning. Any other
    /// non-empty folder throws, so that a mistyped path never erases unrelated files.
    /// </summary>
    /// <param name="path">The directory path where a repository is about to be cloned.</param>
    /// <param name="logger">The logger used to warn that a broken clone is deleted.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="path"/> is not empty and holds no <c>.git</c> entry.
    /// </exception>
    private static void PrepareCloneDirectory(string path, ILogger logger)
    {
        if (!Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any())
        {
            return;
        }

        // Only a broken clone is deleted: a mistyped path must not erase unrelated files.
        if (!Path.Exists(Path.Combine(path, ".git")))
        {
            throw new InvalidOperationException(
                $"'{path}' is not empty and is not a Git repository. Delete it or choose another repository path.");
        }

        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("'{Path}' holds a broken Git repository, deleting it", path);
        }

        DeleteDirectory(path);
    }

    private static void DeleteDirectory(string path)
    {
        // Git object files are read-only on some platforms, which blocks the deletion.
        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(path, recursive: true);
    }
}
