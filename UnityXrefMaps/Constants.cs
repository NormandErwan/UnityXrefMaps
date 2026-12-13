namespace UnityXrefMaps;

/// <summary>
/// The default values of the options of the commands.
/// </summary>
internal static class Constants
{
    /// <summary>
    /// The default maximum number of requests sent for a single URI when the server answers 429 or 503.
    /// </summary>
    public const int DefaultMaxAttempts = 5;

    /// <summary>
    /// The default URL template of the online API documentation of Unity, to be formatted with a version folder, e.g.
    /// <c>6000.0</c> gives <c>https://docs.unity3d.com/6000.0/Documentation/ScriptReference/</c>.
    /// </summary>
    public const string DefaultUnityApiUrl = "https://docs.unity3d.com/{0}/Documentation/ScriptReference/";

    /// <summary>
    /// The default path of the Unity repository.
    /// </summary>
    public const string DefaultUnityRepositoryPath = "UnityCsReference";

    /// <summary>
    /// The default URL of the Unity repository.
    /// </summary>
    public const string DefaultUnityRepositoryUrl = "https://github.com/Unity-Technologies/UnityCsReference.git";

    /// <summary>
    /// The default branch of the Unity repository.
    /// </summary>
    public const string DefaultUnityRepositoryBranch = "master";

    // https://github.com/dotnet/docfx/blob/1c4e9ff4a2d236206eee04066847a98343c6a3f7/src/Docfx.Build/XRefMaps/XRefArchive.cs#L14
    /// <summary>
    /// The default xref map filename, the one DocFX looks for in a site folder.
    /// </summary>
    public const string DefaultXrefMapFileName = "xrefmap.yml";

    /// <summary>
    /// The default path template where to copy the xref maps, to be formatted with a version, e.g. <c>6000.0</c> gives
    /// <c>_site/6000.0/xrefmap.yml</c>.
    /// </summary>
    public const string DefaultXrefMapsPath = $"_site/{{0}}/{DefaultXrefMapFileName}";

    /// <summary>
    /// The default DocFX config file path.
    /// </summary>
    public const string DefaultDocFxConfigurationFilePath = "docfx.json";

    /// <summary>
    /// The default regular expression an API URL is matched against to tell a Unity package from the Unity Scripting
    /// API: <c>https://docs.unity3d.com/Packages/</c>, so a URL under it is a package one (see
    /// <see cref="XRefHrefFixer"/>).
    /// </summary>
    public const string DefaultPackageRegex = @"https://docs.unity3d.com/Packages/";
}
