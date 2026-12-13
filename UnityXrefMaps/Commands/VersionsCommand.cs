using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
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
        "Print as JSON the newest tag of each supported major.minor version of a cloned repository: the tags the build command uses when --repositoryTags is not set.")
    {
        Option<string> repositoryPathOption = new("--repositoryPath")
        {
            Description = "The path of the cloned Git repository. It is only read: neither fetched nor reset.",
            DefaultValueFactory = _ => Constants.DefaultUnityRepositoryPath
        };

        Option<string> apiUrlOption = new("--apiUrl")
        {
            Description = "The --apiUrl given to the build command. A Unity package URL " +
                "(example: https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/) selects that package's end of support dates, " +
                "any other URL the Unity editor's.",
            DefaultValueFactory = _ => Constants.DefaultUnityApiUrl
        };
        Option<string> packageRegexOption = new("--packageRegex")
        {
            Description = "The --packageRegex given to the build command: an --apiUrl it matches documents a package.",
            DefaultValueFactory = _ => Constants.DefaultPackageRegex
        };
        Option<string?> endOfSupportFilePathOption = EndOfSupportOption.Create();

        Options.Add(repositoryPathOption);
        Options.Add(apiUrlOption);
        Options.Add(packageRegexOption);
        Options.Add(endOfSupportFilePathOption);

        SetAction(parseResult =>
        {
            string repositoryPath = parseResult.GetRequiredValue(repositoryPathOption);
            string apiUrl = parseResult.GetRequiredValue(apiUrlOption);
            bool isPackage = Regex.IsMatch(apiUrl, parseResult.GetRequiredValue(packageRegexOption));
            string? endOfSupportFilePath = parseResult.GetValue(endOfSupportFilePathOption);

            ILogger logger = loggerFactory.CreateLogger<VersionsCommand>();

            if (!Repository.IsValid(repositoryPath))
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError("Error: '{RepositoryPath}' is not a Git repository", repositoryPath);
                }

                return 1;
            }

            if (!EndOfSupportOption.TryLoad(endOfSupportFilePath, logger, out EndOfSupport? endOfSupport))
            {
                return 1;
            }

            using Repository repository = new(repositoryPath);

            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

            // The skipped versions are not logged: the console logger writes to the standard output, which holds the JSON.
            UnityVersion[] versions = [.. repository.GetLatestVersions().Where(version => endOfSupport.IsSupported(version, apiUrl, isPackage, today))];

            parseResult.InvocationConfiguration.Output.WriteLine(JsonSerializer.Serialize(versions, VersionsJsonSerializerContext.Default.UnityVersionArray));

            return 0;
        });
    }
}

[JsonSerializable(typeof(UnityVersion[]))]
internal sealed partial class VersionsJsonSerializerContext : JsonSerializerContext
{
}
