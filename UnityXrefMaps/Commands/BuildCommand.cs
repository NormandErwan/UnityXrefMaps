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
/// file, then writes the generated <c>xrefmap.yml</c> to the <c>--xrefMapsPath</c> of the tag, its hrefs fixed with
/// <see cref="HrefLayout"/>. A tag that fails is logged and skipped; the others are still built. The exit code is 0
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
        Option<string> repositoryPathOption = CommonOptions.RepositoryPath("The Git repository path to git clone. " +
            "If the clone has already been made, it will reset so that the clone can be reused.");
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
        Option<string> packageRegexOption = CommonOptions.PackageRegex("The regular expression to check if it is a package.");
        Option<string?> endOfSupportFilePathOption = CommonOptions.EndOfSupportFilePath("Used only when --repositoryTags is not set.");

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
            string? apiUrlOverride = parseResult.GetValue(apiUrlOption);

            BuildSettings settings = new(
                RepositoryUrl: parseResult.GetRequiredValue(repositoryUrlOption),
                RepositoryBranch: parseResult.GetRequiredValue(repositoryBranchOption),
                RepositoryPath: parseResult.GetRequiredValue(repositoryPathOption),
                RepositoryTags: parseResult.GetValue(repositoryTagsOption),
                ApiUrlOverride: apiUrlOverride,
                DocFxFilePath: parseResult.GetRequiredValue(docFxConfigurationFilePathOption),
                DocFxAdditionalArguments: parseResult.GetValue(docFxAdditionalArgumentsOption),
                XrefMapsPath: parseResult.GetRequiredValue(xrefMapsPathOption),
                // An empty array when the option is absent: GetResult tells it apart from an explicit value.
                TrimNamespacesOverride: parseResult.GetResult(trimNamespacesOption) is null ? null : parseResult.GetValue(trimNamespacesOption),
                EndOfSupportFilePath: parseResult.GetValue(endOfSupportFilePathOption),
                // Without --apiUrl, the build documents the Unity editor.
                IsPackage: apiUrlOverride is not null && Regex.IsMatch(apiUrlOverride, parseResult.GetRequiredValue(packageRegexOption)));

            Builder builder = new(settings, new XrefMapService(loggerFactory.CreateLogger<XrefMapService>()), loggerFactory.CreateLogger<BuildCommand>());

            return await builder.Run(cancellationToken);
        });
    }

    /// <summary>
    /// The options of a build, read once from the command line.
    /// </summary>
    /// <param name="RepositoryUrl"><c>--repositoryUrl</c>.</param>
    /// <param name="RepositoryBranch"><c>--repositoryBranch</c>.</param>
    /// <param name="RepositoryPath"><c>--repositoryPath</c>.</param>
    /// <param name="RepositoryTags"><c>--repositoryTags</c>; <c>null</c> or empty to build every supported version.</param>
    /// <param name="ApiUrlOverride"><c>--apiUrl</c>; <c>null</c> to use the default of each Unity editor version.</param>
    /// <param name="DocFxFilePath"><c>--docFxConfigurationFilePath</c>.</param>
    /// <param name="DocFxAdditionalArguments"><c>--docFxAdditionalArguments</c>.</param>
    /// <param name="XrefMapsPath"><c>--xrefMapsPath</c>, where <c>{0}</c> is the tag.</param>
    /// <param name="TrimNamespacesOverride"><c>--trimNamespaces</c>; <c>null</c> when the option is absent.</param>
    /// <param name="EndOfSupportFilePath"><c>--endOfSupportFilePath</c>.</param>
    /// <param name="IsPackage">Whether <c>--apiUrl</c> documents a package, per <c>--packageRegex</c>.</param>
    private sealed record BuildSettings(
        string RepositoryUrl,
        string RepositoryBranch,
        string RepositoryPath,
        string[]? RepositoryTags,
        string? ApiUrlOverride,
        string DocFxFilePath,
        string? DocFxAdditionalArguments,
        string XrefMapsPath,
        string[]? TrimNamespacesOverride,
        string? EndOfSupportFilePath,
        bool IsPackage)
    {
        /// <summary>
        /// The command line arguments of <c>docfx</c>: the configuration file, then <c>--docFxAdditionalArguments</c>.
        /// </summary>
        public string DocFxArguments => string.IsNullOrEmpty(DocFxAdditionalArguments)
            ? DocFxFilePath
            : DocFxFilePath + ' ' + DocFxAdditionalArguments;

        /// <summary>
        /// Returns the API URL of <paramref name="shortVersion"/>, formatted with it, and the namespaces to trim from
        /// its hrefs: <c>--apiUrl</c> and <c>--trimNamespaces</c> when given, otherwise the defaults of
        /// <see cref="UnityApiUrl.GetDefault"/>.
        /// </summary>
        public (string ApiUrl, string[] TrimNamespaces) ResolveApiUrl(string shortVersion)
        {
            (string defaultApiUrl, string[] defaultTrimNamespaces) = UnityApiUrl.GetDefault(shortVersion);

            string apiUrl = string.Format(CultureInfo.InvariantCulture, ApiUrlOverride ?? defaultApiUrl, shortVersion);
            string[] trimNamespaces = TrimNamespacesOverride ?? (ApiUrlOverride is null ? defaultTrimNamespaces : []);

            return (apiUrl, trimNamespaces);
        }
    }

    /// <summary>
    /// Runs one build: syncs the repository, then builds the xref map of each tag.
    /// </summary>
    private sealed class Builder(BuildSettings settings, XrefMapService xrefMapService, ILogger logger)
    {
        /// <summary>
        /// Syncs the repository and builds the xref map of each tag.
        /// </summary>
        /// <returns>0 when every tag succeeded, 1 otherwise.</returns>
        public async Task<int> Run(CancellationToken cancellationToken)
        {
            string? generatedXrefMapPath = await GetGeneratedXrefMapPath(settings.DocFxFilePath, cancellationToken);

            if (generatedXrefMapPath is null)
            {
                return 1;
            }

            // Read before the sync, so that an invalid file fails the build before a long clone.
            EndOfSupport? endOfSupport = null;

            if ((settings.RepositoryTags == null || settings.RepositoryTags.Length == 0)
                && !EndOfSupport.TryLoad(settings.EndOfSupportFilePath, logger, out endOfSupport))
            {
                return 1;
            }

            logger.LogInformation("Sync the Unity repository in '{RepositoryPath}'", Path.GetFullPath(settings.RepositoryPath));

            using Repository repository = Git.GetSyncRepository(settings.RepositoryUrl, settings.RepositoryPath, settings.RepositoryBranch, logger);

            // endOfSupport is loaded only when no tag is given.
            string[] tagsToBuild = endOfSupport is null
                ? settings.RepositoryTags ?? []
                : GetSupportedTags(repository, endOfSupport);

            bool result = true;

            foreach (string repositoryTag in tagsToBuild)
            {
                if (!await BuildTag(repository, repositoryTag, generatedXrefMapPath, cancellationToken))
                {
                    result = false;
                }
            }

            return result ? 0 : 1;
        }

        /// <summary>
        /// Reads where DocFX writes the xref map, from the <c>build.dest</c> of its configuration file.
        /// </summary>
        /// <returns>The path of the generated xref map, or <c>null</c>, logged, when the file has no <c>build.dest</c>.</returns>
        private async Task<string?> GetGeneratedXrefMapPath(string docFxFilePath, CancellationToken cancellationToken)
        {
            DocFxConfiguration? docFxConfiguration;

            using (Stream docFxStream = File.OpenRead(docFxFilePath))
            {
                docFxConfiguration = await JsonSerializer.DeserializeAsync(docFxStream, DocFxJsonSerializerContext.Default.DocFxConfiguration, cancellationToken: cancellationToken);
            }

            if (docFxConfiguration?.Build?.Destination is not string docFxDestination)
            {
                logger.LogError("Error: '{DocFxFilePath}' has no build.dest, the folder where DocFX writes the xref map", docFxFilePath);

                return null;
            }

            // Null only for a root path, which File.OpenRead above rejects.
            string docFxFileDirectoryPath = Path.GetDirectoryName(docFxFilePath) ?? string.Empty;

            return Path.Combine(docFxFileDirectoryPath, docFxDestination, Constants.DefaultXrefMapFileName);
        }

        /// <summary>
        /// Resets the repository to a tag and runs DocFX on it, then exports its xref map.
        /// </summary>
        /// <returns>Whether the xref map of the tag was exported; a failure is logged.</returns>
        private async Task<bool> BuildTag(Repository repository, string repositoryTag, string generatedXrefMapPath, CancellationToken cancellationToken)
        {
            if (!RepositoryExtensions.TryGetShortVersion(repositoryTag, out string shortVersion))
            {
                logger.LogError("Skipping '{RepositoryTag}': it does not contain a major.minor.patch version", repositoryTag);

                return false;
            }

            logger.LogInformation("Generating Unity '{ShortVersion}' xref map", shortVersion);

            repository.HardReset(repositoryTag, logger);

            logger.LogInformation("Running DocFX on '{RepositoryTag}'", repositoryTag);

            int exitCode = await RunDocFx(cancellationToken);

            if (exitCode != 0)
            {
                logger.LogError("DocFX exited with code {ExitCode} for Unity '{RepositoryTag}'", exitCode, repositoryTag);

                return false;
            }

            return await ExportXrefMap(repositoryTag, shortVersion, generatedXrefMapPath, cancellationToken);
        }

        /// <summary>
        /// Runs <c>docfx</c>, its output logged as information and its errors as errors.
        /// </summary>
        /// <returns>The exit code of <c>docfx</c>.</returns>
        private Task<int> RunDocFx(CancellationToken cancellationToken) =>
            ProcessRunner.Run("docfx", settings.DocFxArguments, LogLines(LogLevel.Information), LogLines(LogLevel.Error), logger, cancellationToken);

        /// <summary>
        /// Returns a callback that logs each non-empty line of a process output at <paramref name="level"/>.
        /// </summary>
        private Action<string?> LogLines(LogLevel level) => line =>
        {
            if (!string.IsNullOrEmpty(line))
            {
                logger.Log(level, "{Message}", line);
            }
        };

        /// <summary>
        /// Writes the xref map DocFX generated for a tag to its <c>--xrefMapsPath</c>, with its hrefs fixed.
        /// </summary>
        /// <returns>Whether the xref map was exported; a failure is logged.</returns>
        private async Task<bool> ExportXrefMap(string repositoryTag, string shortVersion, string generatedXrefMapPath, CancellationToken cancellationToken)
        {
            if (!File.Exists(generatedXrefMapPath))
            {
                logger.LogError("Error: '{XrefMapFilePath}' for Unity '{RepositoryTag}' not generated", generatedXrefMapPath, repositoryTag);

                return false;
            }

            string xrefMapPath = string.Format(CultureInfo.InvariantCulture, settings.XrefMapsPath, repositoryTag); // ./<version>/xrefmap.yml

            logger.LogInformation("Fixing hrefs in '{XrefMapFilePath}'", Path.GetFullPath(xrefMapPath));

            XrefMap xrefMap;

            // A map without references must not reach the published folder.
            try
            {
                xrefMap = await xrefMapService.Load(generatedXrefMapPath, cancellationToken);
            }
            catch (InvalidDataException e)
            {
                logger.LogError("Error: {Reason} (Unity '{RepositoryTag}')", e.Message, repositoryTag);

                return false;
            }

            (string apiUrl, string[] trimNamespaces) = settings.ResolveApiUrl(shortVersion);

            xrefMap.References = xrefMapService.Process(apiUrl, xrefMap.References, trimNamespaces, settings.IsPackage, shortVersion);

            await xrefMapService.Save(xrefMapPath, xrefMap, cancellationToken);

            return true;
        }

        /// <summary>
        /// Returns the newest tag of each <c>major.minor</c> version of <paramref name="repository"/> that is still
        /// supported, newest version first, and logs the skipped versions.
        /// </summary>
        private string[] GetSupportedTags(Repository repository, EndOfSupport endOfSupport)
        {
            (List<UnityVersion> supported, List<UnityVersion> skipped) = endOfSupport.SplitBySupport(
                repository.GetLatestVersions(), settings.ApiUrlOverride ?? Constants.DefaultUnityApiUrl, settings.IsPackage);

            foreach (UnityVersion version in skipped)
            {
                logger.LogInformation("Skipping '{ShortVersion}': past its end of support date", version.ShortVersion);
            }

            return [.. supported.Select(version => version.Raw)];
        }
    }
}
