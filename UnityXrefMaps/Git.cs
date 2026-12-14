using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps;

/// <summary>
/// Gets a local clone of a Git repository (the Unity repository or a package one), kept in sync with its remote.
/// </summary>
internal static class Git
{
    /// <summary>
    /// Fetches changes and hard resets the specified repository to the latest commit of a specified branch. If no
    /// repository is found, it will be cloned before.
    /// </summary>
    /// <param name="sourceUrl">The url of the repository.</param>
    /// <param name="path">The directory path where to find/clone the repository.</param>
    /// <param name="branch">The branch use on the repository.</param>
    /// <param name="logger">The logger of the clone, fetch and checkout steps and of the files deleted by the reset.</param>
    /// <returns>
    /// The synced repository on the latest commit of the specified branch, detached from <c>origin/{branch}</c>. The
    /// caller owns it and disposes it.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="path"/> is a non-empty folder that is not a clone of <paramref name="sourceUrl"/>: see
    /// <see cref="PrepareCloneDirectory"/> and <see cref="EnsureOriginIs"/>. An existing repository is never reset in
    /// this case.
    /// </exception>
    /// <remarks>
    /// An existing clone is hard reset (its local changes are lost), fetched, then checked out on the remote branch:
    /// no local branch is created or updated.
    /// </remarks>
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
            try
            {
                EnsureOriginIs(repository, sourceUrl, path);
            }
            catch
            {
                repository.Dispose();
                throw;
            }

            // An untracked file that cannot be deleted is logged as a warning, as for each tag's reset.
            repository.HardReset("HEAD", logger);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Fetching changes from 'origin' in '{Path}'", path);
            }

            Remote remote = repository.Network.Remotes["origin"];
            // No refspec: the remote's default ones; no options and no reflog message.
            LibGit2Sharp.Commands.Fetch(repository, remote.Name, [], null, null);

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
    /// Checks that an existing repository is a clone of <paramref name="sourceUrl"/> before it is reset, so that a
    /// mistyped path never erases the work in progress of another repository.
    /// </summary>
    /// <param name="repository">The repository found at <paramref name="path"/>.</param>
    /// <param name="sourceUrl">The url of the repository to sync.</param>
    /// <param name="path">The directory path of <paramref name="repository"/>, for the error message.</param>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="repository"/> has no <c>origin</c> remote, or its url is not <paramref name="sourceUrl"/>.
    /// </exception>
    private static void EnsureOriginIs(Repository repository, string sourceUrl, string path)
    {
        string? originUrl = repository.Network.Remotes["origin"]?.Url;

        if (originUrl is null)
        {
            throw new InvalidOperationException(
                $"'{path}' is a Git repository without an 'origin' remote, not a clone of '{sourceUrl}'. Choose another repository path.");
        }

        if (!string.Equals(NormalizeUrl(originUrl), NormalizeUrl(sourceUrl), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"'{path}' is a clone of '{originUrl}', not of '{sourceUrl}'. Choose another repository path.");
        }
    }

    /// <summary>
    /// Removes what two urls of the same repository may differ by: trailing slashes and a <c>.git</c> suffix.
    /// </summary>
    private static string NormalizeUrl(string url)
    {
        string normalized = url.TrimEnd('/', '\\');

        return normalized.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? normalized[..^4] : normalized;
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

    /// <summary>
    /// Deletes a folder and its content, including the read-only files.
    /// </summary>
    /// <param name="path">The directory path to delete.</param>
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
