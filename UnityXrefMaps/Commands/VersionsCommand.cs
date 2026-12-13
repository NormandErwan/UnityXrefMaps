using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Commands;

/// <summary>
/// Prints the tags <see cref="BuildCommand"/> generates xref maps for, so that a workflow picks the same ones.
/// </summary>
internal sealed class VersionsCommand : Command
{
    public VersionsCommand(ILoggerFactory loggerFactory) : base(
        "versions",
        "Print as JSON the newest tag of each major.minor version of a cloned repository: the tags the build command uses when --repositoryTags is not set.")
    {
        Option<string> repositoryPathOption = new("--repositoryPath")
        {
            Description = "The path of the cloned Git repository. It is only read: neither fetched nor reset.",
            DefaultValueFactory = _ => Constants.DefaultUnityRepositoryPath
        };

        Options.Add(repositoryPathOption);

        SetAction(parseResult =>
        {
            string repositoryPath = parseResult.GetRequiredValue(repositoryPathOption);

            if (!Repository.IsValid(repositoryPath))
            {
                ILogger logger = loggerFactory.CreateLogger<VersionsCommand>();

                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError("Error: '{RepositoryPath}' is not a Git repository", repositoryPath);
                }

                return 1;
            }

            using Repository repository = new(repositoryPath);

            UnityVersion[] versions = [.. repository.GetLatestVersions().Select(v => new UnityVersion(v.name, v.release))];

            parseResult.InvocationConfiguration.Output.WriteLine(JsonSerializer.Serialize(versions, VersionsJsonSerializerContext.Default.UnityVersionArray));

            return 0;
        });
    }
}

/// <summary>
/// A <c>major.minor</c> version and the tag of its newest release.
/// </summary>
/// <param name="ShortVersion">The <c>major.minor</c> version, e.g. <c>6000.0</c>.</param>
/// <param name="Raw">The tag, e.g. <c>6000.0.1f1</c>.</param>
internal sealed record UnityVersion(string ShortVersion, string Raw);

[JsonSerializable(typeof(UnityVersion[]))]
internal sealed partial class VersionsJsonSerializerContext : JsonSerializerContext
{
}
