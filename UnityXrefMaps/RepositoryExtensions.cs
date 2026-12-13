using System.Globalization;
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
    /// Returns the latest tag of each <c>major.minor</c> version of <paramref name="unityRepository"/>: the highest
    /// patch, and among tags of that patch (<c>6000.7.0b11</c>, <c>6000.7.0f1</c>) the one on the newest commit.
    /// </summary>
    /// <remarks>
    /// Works for Unity editor tags (<c>6000.0.1f1</c> gives <c>6000.0</c>) and package tags (<c>1.11.2</c> gives
    /// <c>1.11</c>). Tags without a <c>major.minor.patch</c> version (<c>latest</c>, <c>1.2</c>) are ignored.
    /// </remarks>
    /// <param name="unityRepository">The <see cref="Repository"/> whose tags are read.</param>
    /// <returns>
    /// The <c>major.minor</c> version and its latest tag, versions ordered by their newest commit, newest first.
    /// </returns>
    public static IEnumerable<(string name, string release)> GetLatestVersions(this Repository unityRepository)
    {
        return [.. unityRepository
            .GetTags()
            .Select(release => (isVersion: TryGetVersion(release, out string name, out int patch), name, patch, release))
            .Where(version => version.isVersion)
            .GroupBy(version => version.name)
            // OrderByDescending is stable: tags of the same patch keep GetTags' order, newest commit first.
            .Select(version => (version.Key, version.OrderByDescending(tag => tag.patch).First().release))];
    }

    /// <summary>
    /// Reads the <c>major.minor</c> version from a repository tag.
    /// </summary>
    /// <param name="repositoryTag">The tag, e.g. <c>6000.0.1f1</c> for the Unity editor or <c>1.11.2</c> for a package.</param>
    /// <param name="shortVersion">The <c>major.minor</c> version, e.g. <c>6000.0</c>, or empty when the tag has none.</param>
    /// <returns><c>true</c> when the tag contains a <c>major.minor.patch</c> version.</returns>
    public static bool TryGetShortVersion(string repositoryTag, out string shortVersion)
    {
        return TryGetVersion(repositoryTag, out shortVersion, out _);
    }

    /// <summary>
    /// Reads the <c>major.minor</c> version and the patch number from a repository tag.
    /// </summary>
    /// <param name="repositoryTag">The tag, e.g. <c>6000.0.1f1</c>.</param>
    /// <param name="shortVersion">The <c>major.minor</c> version, e.g. <c>6000.0</c>, or empty when the tag has none.</param>
    /// <param name="patch">The patch number, e.g. <c>1</c>, or <c>0</c> when the tag has none.</param>
    /// <returns><c>true</c> when the tag contains a <c>major.minor.patch</c> version.</returns>
    private static bool TryGetVersion(string repositoryTag, out string shortVersion, out int patch)
    {
        Match versionMatch = VersionRegex().Match(repositoryTag);

        shortVersion = versionMatch.Success
            ? $"{versionMatch.Groups["majorVersion"].Value}.{versionMatch.Groups["minorVersion"].Value}"
            : string.Empty;

        patch = versionMatch.Success && int.TryParse(versionMatch.Groups["patchVersion"].ValueSpan, CultureInfo.InvariantCulture, out int value)
            ? value
            : 0;

        return versionMatch.Success;
    }

    [GeneratedRegex(@"(?<majorVersion>\d+)\.(?<minorVersion>\d+)\.(?<patchVersion>\d+)")]
    private static partial Regex VersionRegex();
}
