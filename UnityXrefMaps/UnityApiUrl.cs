using System.Globalization;

namespace UnityXrefMaps;

/// <summary>
/// Picks the online documentation of a Unity editor version when the build is given no <c>--apiUrl</c>.
/// </summary>
/// <remarks>
/// Unity moved the Scripting API of its recent versions to docs.unity.com. The older versions, and 6000.1, 6000.2 and
/// 6000.4, stay on docs.unity3d.com only (checked on 2026-12-13). A version not known yet is assumed to be on
/// docs.unity.com.
/// </remarks>
internal static class UnityApiUrl
{
    /// <summary>
    /// The URL template of the docs.unity3d.com Scripting API, to be formatted with a version folder, e.g.
    /// <c>2022.3</c> gives <c>https://docs.unity3d.com/2022.3/Documentation/ScriptReference/</c>.
    /// </summary>
    public const string DocsUnity3d = "https://docs.unity3d.com/{0}/Documentation/ScriptReference/";

    /// <summary>
    /// The namespaces docs.unity3d.com omits from its links.
    /// </summary>
    private static readonly string[] s_docsUnity3dTrimNamespaces = ["UnityEditor", "UnityEngine"];

    /// <summary>
    /// The minor versions of 6000 documented on docs.unity3d.com only.
    /// </summary>
    private static readonly int[] s_docsUnity3d6000Minors = [1, 2, 4];

    /// <summary>
    /// Returns the URL template of the documentation of <paramref name="shortVersion"/>, and the namespaces to trim
    /// from its hrefs.
    /// </summary>
    /// <param name="shortVersion">The <c>major.minor</c> editor version, e.g. <c>6000.3</c>.</param>
    /// <returns>
    /// <see cref="DocsUnity3d"/> with <c>UnityEditor</c> and <c>UnityEngine</c> for a version documented on
    /// docs.unity3d.com only, otherwise <see cref="Constants.DefaultUnityApiUrl"/> with no namespace.
    /// </returns>
    public static (string ApiUrl, string[] TrimNamespaces) GetDefault(string shortVersion) =>
        IsOnDocsUnity3dOnly(shortVersion)
            ? (DocsUnity3d, [.. s_docsUnity3dTrimNamespaces])
            : (Constants.DefaultUnityApiUrl, []);

    private static bool IsOnDocsUnity3dOnly(string shortVersion)
    {
        string[] parts = shortVersion.Split('.');

        if (parts.Length < 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor))
        {
            return false;
        }

        return major < 6000 || (major == 6000 && s_docsUnity3d6000Minors.Contains(minor));
    }
}
