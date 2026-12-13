using System.CommandLine;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using LibGit2Sharp;
using Microsoft.Extensions.Logging;
using UnityXrefMaps.DocFX;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The root command of the tool: generates one DocFX xref map per version of a Unity repository, with the hrefs
/// pointing to the online documentation.
/// </summary>
/// <remarks>
/// Syncs the repository, then for each tag: hard resets the repository to it, runs <c>docfx</c> with the configuration
/// file, copies the generated <c>xrefmap.yml</c> to the <c>--xrefMapsPath</c> of the tag and fixes its hrefs with
/// <see cref="XRefHrefFixer"/>. A tag that fails is logged and skipped; the others are still built. The exit code is 0
/// when every tag succeeded, 1 otherwise, or when the configuration or the end of support file cannot be read.
/// </remarks>
internal sealed class BuildCommand : RootCommand
{
    /// <summary>
    /// Creates the command, its options and its action.
    /// </summary>
    /// <param name="loggerFactory">The factory of the loggers of the command and of the services it uses.</param>
    // The help shows the package description, set once in UnityXrefMaps.csproj.
    public BuildCommand(ILoggerFactory loggerFactory)
        : base(typeof(BuildCommand).Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? string.Empty)
    {
        Option<string> repositoryUrlOption = new("--repositoryUrl")
        {
            Description = "The Git repository url.",
            DefaultValueFactory = _ => Constants.DefaultUnityRepositoryUrl
        };
        Option<string> repositoryBranchOption = new("--repositoryBranch")
        {
            Description = "The Git repository branch.",
            DefaultValueFactory = _ => Constants.DefaultUnityRepositoryBranch
        };
        Option<string> repositoryPathOption = new("--repositoryPath")
        {
            Description = "The Git repository path to git clone. " +
                "If the clone has already been made, it will reset so that the clone can be reused.",
            DefaultValueFactory = _ => Constants.DefaultUnityRepositoryPath
        };
        Option<string[]> repositoryTagsOption = new("--repositoryTags")
        {
            Description = "The repository tags to use to generate the xrefmap file. " +
                "That is, the versions of the Unity editor (6000.0.1f1, 6000.1.1f1) or the versions of the Unity package (1.0.0, 1.1.0). " +
                "If not set, it will resolve all tags in the repository and generate a xrefmap file for each x.y (examples: 6000.0, 6000.1) based on the most recent patch, " +
                "except the versions past their end of support date (see --endOfSupportFilePath)."
        };
        Option<string?> apiUrlOption = new("--apiUrl")
        {
            Description = "The root path of the Unity editor API documentation or the Unity package. " +
                "{0} is replaced with the Unity editor short version (example: https://docs.unity.com/en-us/engine/6000.3/script-reference/) or " +
                "the Unity package short version (example: https://docs.unity3d.com/Packages/com.unity.inputsystem@1.0/api/) in the case of a package. " +
                "Its host picks the href format. Required for a package. " +
                $"If not set, each Unity editor version gets its documentation site: {UnityApiUrl.DocsUnity3d} with UnityEditor and UnityEngine trimmed " +
                $"for the versions before 6000.0 and for 6000.1, 6000.2 and 6000.4, {Constants.DefaultUnityApiUrl} for the others."
        };
        Option<string> docFxConfigurationFilePathOption = new("--docFxConfigurationFilePath")
        {
            Description = "The path to the DocFX configuration file.",
            DefaultValueFactory = _ => Constants.DefaultDocFxConfigurationFilePath
        };
        Option<string> docFxAdditionalArgumentsOption = new("--docFxAdditionalArguments")
        {
            Description = "Additional arguments for DocFX."
        };
        Option<string> xrefMapsPathOption = new("--xrefMapsPath")
        {
            Description = $"The path where the final {Constants.DefaultXrefMapFileName} files will be generated. " +
                $"{{0}} is replaced with the Unity editor version (example: {string.Format(CultureInfo.InvariantCulture, Constants.DefaultXrefMapsPath, "6000.0.1f1")}) or " +
                $"the Unity package version (example: {string.Format(CultureInfo.InvariantCulture, Constants.DefaultXrefMapsPath, "1.0.0")}) in the case of a package.",
            DefaultValueFactory = _ => Constants.DefaultXrefMapsPath
        };
        Option<string[]> trimNamespacesOption = new("--trimNamespaces")
        {
            Description = "Namespaces removed from the hrefs of a docs.unity3d.com Unity editor --apiUrl (UnityEditor, UnityEngine). " +
                "Ignored for docs.unity.com, whose hrefs keep every namespace. " +
                "If not set while --apiUrl is not set either, the namespaces docs.unity3d.com omits are trimmed."
        };
        Option<string> packageRegexOption = new("--packageRegex")
        {
            Description = "The regular expression to check if it is a package.",
            DefaultValueFactory = _ => Constants.DefaultPackageRegex
        };

        Option<string?> endOfSupportFilePathOption = EndOfSupportOption.Create("Used only when --repositoryTags is not set.");

        Options.Add(repositoryUrlOption);
        Options.Add(repositoryBranchOption);
        Options.Add(repositoryPathOption);
        Options.Add(repositoryTagsOption);
        Options.Add(apiUrlOption);
        Options.Add(docFxConfigurationFilePathOption);
        Options.Add(docFxAdditionalArgumentsOption);
        Options.Add(xrefMapsPathOption);
        Options.Add(trimNamespacesOption);
        Options.Add(packageRegexOption);
        Options.Add(endOfSupportFilePathOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            bool result = true;

            XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

            string repositoryUrl = parseResult.GetRequiredValue(repositoryUrlOption);
            string repositoryBranch = parseResult.GetRequiredValue(repositoryBranchOption);
            string repositoryPath = parseResult.GetRequiredValue(repositoryPathOption);
            string[]? repositoryTags = parseResult.GetValue(repositoryTagsOption);
            string? apiUrlOverride = parseResult.GetValue(apiUrlOption);
            string docFxFilePath = parseResult.GetRequiredValue(docFxConfigurationFilePathOption);
            string? docFxAdditionalArguments = parseResult.GetValue(docFxAdditionalArgumentsOption);
            string xrefMapsPath = parseResult.GetRequiredValue(xrefMapsPathOption);
            // An empty array when the option is absent: GetResult tells it apart from an explicit value.
            string[]? trimNamespacesOverride = parseResult.GetResult(trimNamespacesOption) is null ? null : parseResult.GetValue(trimNamespacesOption);
            string packageRegex = parseResult.GetRequiredValue(packageRegexOption);
            string? endOfSupportFilePath = parseResult.GetValue(endOfSupportFilePathOption);

            // Without --apiUrl, the build documents the Unity editor.
            bool isPackage = apiUrlOverride is not null && Regex.IsMatch(apiUrlOverride, packageRegex);

            using Stream docFxStream = File.OpenRead(docFxFilePath);

            DocFxConfiguration? docFxConfiguration = await JsonSerializer.DeserializeAsync(docFxStream, DocFxJsonSerializerContext.Default.DocFxConfiguration, cancellationToken: cancellationToken);

            ILogger logger = loggerFactory.CreateLogger<BuildCommand>();

            if (docFxConfiguration?.Build?.Destination is not string docFxDestination)
            {
                logger.LogError("Error: '{DocFxFilePath}' has no build.dest, the folder where DocFX writes the xref map", docFxFilePath);

                return 1;
            }

            // Null only for a root path, which File.OpenRead above rejects.
            string docFxFileDirectoryPath = Path.GetDirectoryName(docFxFilePath) ?? string.Empty;

            string generatedDocsPath = Path.Combine(docFxFileDirectoryPath, docFxDestination);
            string generatedXrefMapPath = Path.Combine(generatedDocsPath, Constants.DefaultXrefMapFileName);

            // Read before the sync, so that an invalid file fails the build before a long clone.
            EndOfSupport? endOfSupport = null;

            if ((repositoryTags == null || repositoryTags.Length == 0)
                && !EndOfSupportOption.TryLoad(endOfSupportFilePath, logger, out endOfSupport))
            {
                return 1;
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Sync the Unity repository in '{RepositoryPath}'", Path.GetFullPath(repositoryPath));
            }

            using Repository repository = Git.GetSyncRepository(repositoryUrl, repositoryPath, repositoryBranch, logger);

            string docFxArguments = docFxFilePath;

            if (!string.IsNullOrEmpty(docFxAdditionalArguments))
            {
                docFxArguments += ' ' + docFxAdditionalArguments;
            }

            // endOfSupport is loaded only when no tag is given.
            string[] tagsToBuild = endOfSupport is null
                ? repositoryTags ?? []
                : GetSupportedTags(repository, endOfSupport, apiUrlOverride ?? Constants.DefaultUnityApiUrl, isPackage, logger);

            foreach (string repositoryTag in tagsToBuild)
            {
                if (!RepositoryExtensions.TryGetShortVersion(repositoryTag, out string shortVersion))
                {
                    result = false;

                    if (logger.IsEnabled(LogLevel.Error))
                    {
                        logger.LogError("Skipping '{RepositoryTag}': it does not contain a major.minor.patch version", repositoryTag);
                    }

                    continue;
                }

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Generating Unity '{ShortVersion}' xref map", shortVersion);
                }

                repository.HardReset(repositoryTag, logger);

                string xrefMapPath = string.Format(CultureInfo.InvariantCulture, xrefMapsPath, repositoryTag); // ./<version>/xrefmap.yml

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Running DocFX on '{RepositoryTag}'", repositoryTag);
                }

                int exitCode = await Utils.RunCommand(
                    "docfx", docFxArguments,
                    value =>
                    {
                        if (!string.IsNullOrEmpty(value))
                        {
                            if (logger.IsEnabled(LogLevel.Information))
                            {
                                logger.LogInformation("{Message}", value);
                            }
                        }
                    },
                    value =>
                    {
                        if (!string.IsNullOrEmpty(value))
                        {
                            if (logger.IsEnabled(LogLevel.Error))
                            {
                                logger.LogError("{Message}", value);
                            }
                        }
                    },
                    logger,
                    cancellationToken);

                if (exitCode != 0)
                {
                    result = false;

                    if (logger.IsEnabled(LogLevel.Error))
                    {
                        logger.LogError("DocFX exited with code {ExitCode} for Unity '{RepositoryTag}'", exitCode, repositoryTag);
                    }

                    continue;
                }

                if (!File.Exists(generatedXrefMapPath))
                {
                    result = false;

                    if (logger.IsEnabled(LogLevel.Error))
                    {
                        logger.LogError("Error: '{XrefMapFilePath}' for Unity '{RepositoryTag}' not generated", generatedXrefMapPath, repositoryTag);
                    }

                    continue;
                }

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Fixing hrefs in '{XrefMapFilePath}'", Path.GetFullPath(xrefMapPath));
                }

                XrefMap xrefMap;

                // Loaded before the copy: a map without references must not reach the published folder.
                try
                {
                    xrefMap = await xrefMapService.Load(generatedXrefMapPath, cancellationToken);
                }
                catch (InvalidDataException e)
                {
                    result = false;

                    if (logger.IsEnabled(LogLevel.Error))
                    {
                        logger.LogError("Error: {Reason} (Unity '{RepositoryTag}')", e.Message, repositoryTag);
                    }

                    continue;
                }

                await Utils.CopyFile(generatedXrefMapPath, xrefMapPath, cancellationToken);

                (string defaultApiUrl, string[] defaultTrimNamespaces) = UnityApiUrl.GetDefault(shortVersion);
                string apiUrl = apiUrlOverride ?? defaultApiUrl;
                string[] trimNamespaces = trimNamespacesOverride ?? (apiUrlOverride is null ? defaultTrimNamespaces : []);

                xrefMap.References = [.. xrefMapService.Process(string.Format(CultureInfo.InvariantCulture, apiUrl, shortVersion), xrefMap.References, trimNamespaces, isPackage)];

                await xrefMapService.Save(xrefMapPath, xrefMap, cancellationToken);
            }

            return result ? 0 : 1;
        });
    }

    /// <summary>
    /// Returns the newest tag of each <c>major.minor</c> version of <paramref name="repository"/> that is still
    /// supported, and logs the skipped versions.
    /// </summary>
    /// <param name="repository">The repository whose tags are read.</param>
    /// <param name="endOfSupport">The end of support dates.</param>
    /// <param name="apiUrl">The <c>--apiUrl</c>, which names the package for <see cref="EndOfSupport.IsSupported"/>.</param>
    /// <param name="isPackage">Whether <paramref name="apiUrl"/> documents a package.</param>
    /// <param name="logger">The logger of the skipped versions.</param>
    /// <returns>The tags, e.g. <c>6000.0.1f1</c>, newest version first; compared with today's date, in UTC.</returns>
    private static string[] GetSupportedTags(Repository repository, EndOfSupport endOfSupport, string apiUrl, bool isPackage, ILogger logger)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        List<string> supportedTags = [];

        foreach (UnityVersion version in repository.GetLatestVersions())
        {
            if (endOfSupport.IsSupported(version, apiUrl, isPackage, today))
            {
                supportedTags.Add(version.Raw);
            }
            else if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Skipping '{ShortVersion}': past its end of support date", version.ShortVersion);
            }
        }

        return [.. supportedTags];
    }
}
