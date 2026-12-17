using System.CommandLine;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The options <see cref="BuildCommand"/> and <see cref="VersionsCommand"/> share, so that both read a repository and
/// pick its versions the same way.
/// </summary>
internal static class CommonOptions
{
    /// <summary>
    /// Creates the <c>--repositoryPath</c> option, <see cref="Constants.DefaultUnityRepositoryPath"/> by default.
    /// </summary>
    public static Option<string> RepositoryPath(string description) => new("--repositoryPath")
    {
        Description = description,
        DefaultValueFactory = _ => Constants.DefaultUnityRepositoryPath
    };

    /// <summary>
    /// Creates the <c>--packageRegex</c> option, <see cref="Constants.DefaultPackageRegex"/> by default.
    /// </summary>
    public static Option<string> PackageRegex(string description) => new("--packageRegex")
    {
        Description = description,
        DefaultValueFactory = _ => Constants.DefaultPackageRegex
    };

    /// <summary>
    /// Creates the <c>--endOfSupportFilePath</c> option, whose value is <c>null</c> when it is not given.
    /// </summary>
    /// <param name="usage">A sentence appended to the description, or <c>null</c>.</param>
    public static Option<string?> EndOfSupportFilePath(string? usage = null)
    {
        string description = "The JSON file of the end of support date of each major.minor version, of the Unity editor " +
            "and of Unity packages: a version is skipped from its date on, a version absent from the file is kept. " +
            $"If not set, the {EndOfSupport.DefaultFileName} shipped with the tool is used.";

        return new Option<string?>("--endOfSupportFilePath")
        {
            Description = usage is null ? description : $"{description} {usage}"
        };
    }
}
