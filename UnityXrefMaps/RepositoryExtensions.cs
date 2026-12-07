using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps;

/// <summary>
/// Extension methods for <see cref="Repository"/>.
/// </summary>
internal static partial class RepositoryExtensions
{
    /// <summary>
    /// Returns a collection of the latest tags of a specified <see cref="Repository"/>.
    /// </summary>
    /// <param name="repository">The <see cref="Repository"/> to use.</param>
    /// <returns>The collection of tags.</returns>
    public static IEnumerable<string> GetTags(this Repository repository)
    {
        // Tag.Target peels an annotated tag one level, to the commit. PeeledTarget peels a tag of a tag too.
        return repository.Tags
            .OrderByDescending(tag => (tag.PeeledTarget as Commit)?.Author.When ?? DateTimeOffset.MinValue)
            .Select(tag => tag.FriendlyName);
    }

    /// <summary>
    /// Hard resets the specified <see cref="Repository"/> to the specified commit.
    /// </summary>
    /// <param name="repository">The <see cref="Repository"/> to hard reset to <paramref name="commit"/>.</param>
    /// <param name="commit">The name of the commit where to reset <paramref name="repository"/>.</param>
    public static void HardReset(this Repository repository, string commit, ILogger logger)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Hard reset to {Commit}", commit);
        }

        repository.Reset(ResetMode.Hard, commit);

        TryRemoveUntrackedFiles(repository, logger);
    }

    /// <summary>
    /// Removes the untracked files of <paramref name="repository"/>. A failure is logged as a warning, not thrown:
    /// leftover untracked files do not stop the build.
    /// </summary>
    private static void TryRemoveUntrackedFiles(Repository repository, ILogger logger)
    {
        try
        {
            logger.LogInformation($"Removing untracked files");

            repository.RemoveUntrackedFiles();
        }
        catch (Exception exception)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(exception, "Failed to remove untracked files");
            }
        }
    }

    /// <summary>
    /// Returns the newest tag of each <c>major.minor</c> version of <paramref name="unityRepository"/>, newest first.
    /// </summary>
    /// <remarks>
    /// Works for Unity editor tags (<c>6000.0.1f1</c> gives <c>6000.0</c>) and package tags (<c>1.11.2</c> gives
    /// <c>1.11</c>). Tags without a <c>major.minor.patch</c> version (<c>latest</c>, <c>1.2</c>) are ignored.
    /// </remarks>
    /// <param name="unityRepository">The <see cref="Repository"/> whose tags are read.</param>
    /// <returns>The <c>major.minor</c> version and the tag of its newest release, by <see cref="GetTags"/> order.</returns>
    public static IEnumerable<(string name, string release)> GetLatestVersions(this Repository unityRepository)
    {
        return unityRepository
            .GetTags()
            .Select(release => (isVersion: TryGetShortVersion(release, out string name), name, release))
            .Where(version => version.isVersion)
            .GroupBy(version => version.name)
            .Select(version => (version.Key, version.First().release))
            .ToArray();
    }

    /// <summary>
    /// Reads the <c>major.minor</c> version from a repository tag.
    /// </summary>
    /// <param name="repositoryTag">The tag, e.g. <c>6000.0.1f1</c> for the Unity editor or <c>1.11.2</c> for a package.</param>
    /// <param name="shortVersion">The <c>major.minor</c> version, e.g. <c>6000.0</c>, or empty when the tag has none.</param>
    /// <returns><c>true</c> when the tag contains a <c>major.minor.patch</c> version.</returns>
    public static bool TryGetShortVersion(string repositoryTag, out string shortVersion)
    {
        Match versionMatch = VersionRegex().Match(repositoryTag);

        shortVersion = versionMatch.Success
            ? $"{versionMatch.Groups["majorVersion"].Value}.{versionMatch.Groups["minorVersion"].Value}"
            : string.Empty;

        return versionMatch.Success;
    }

    [GeneratedRegex(@"(?<majorVersion>\d+)\.(?<minorVersion>\d+)\.(?<patchVersion>\d+)")]
    private static partial Regex VersionRegex();
}
