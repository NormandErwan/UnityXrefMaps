namespace UnityXrefMaps;

/// <summary>
/// The URL layout of an online API documentation: replaces the DocFX href of each xref map reference by the URL of its
/// page on that site. The href is built from the comment id only (<c>&lt;type&gt;:&lt;uid&gt;</c>), never from the
/// DocFX href or the name. The tests of each layout list the expected href of each case.
/// </summary>
/// <param name="apiUrl">The root URL of the documentation, formatted with the version and ending with a slash.</param>
internal abstract class HrefLayout(string apiUrl)
{
    protected string ApiUrl { get; } = apiUrl;

    /// <summary>
    /// Returns the layout of a package's API site for a package, otherwise the layout of <paramref name="apiUrl"/>'s host.
    /// </summary>
    /// <param name="apiUrl">The root URL of the documentation, formatted with the version and ending with a slash.</param>
    /// <param name="isPackage">Whether the map documents a Unity package rather than the Unity API.</param>
    /// <param name="hrefNamespacesToTrim">The namespaces docs.unity3d.com omits from its page names; ignored otherwise.</param>
    /// <param name="namespaces">The namespaces of the map, which tell a docs.unity.com href where a uid's namespace ends.</param>
    /// <param name="shortVersion">
    /// The <c>major.minor</c> Unity version of the documentation, which some docs.unity3d.com page names depend on;
    /// <c>null</c> when unknown.
    /// </param>
    public static HrefLayout Create(string apiUrl, bool isPackage, IEnumerable<string> hrefNamespacesToTrim, IReadOnlySet<string> namespaces,
        string? shortVersion = null)
    {
        if (isPackage)
        {
            return new PackageHrefLayout(apiUrl);
        }

        return Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Host, DocsUnityComHrefLayout.Host, StringComparison.OrdinalIgnoreCase)
            ? new DocsUnityComHrefLayout(apiUrl, namespaces)
            : new DocsUnity3dHrefLayout(apiUrl, hrefNamespacesToTrim, shortVersion);
    }

    /// <summary>
    /// Returns the URL of the page of a reference, or <c>null</c> when its comment id is not <c>&lt;type&gt;:&lt;uid&gt;</c>.
    /// </summary>
    /// <param name="xrefMapReference">The reference; only its comment id is read.</param>
    public string? Fix(XrefMapReference xrefMapReference)
    {
        // A comment id is `<type>:<uid>`; the uid can hold colons, e.g. multidimensional array bounds `[0:,0:]`.
        string[]? parts = xrefMapReference.CommentId?.Split(':', 2);

        return parts is [string type, string uid] ? GetHref(type, uid) : null;
    }

    /// <summary>
    /// Returns the URL of the page of the entry of type <paramref name="type"/> (<c>N</c>, <c>T</c>, <c>M</c>,
    /// <c>P</c>, <c>F</c> or <c>E</c>) and uid <paramref name="uid"/>.
    /// </summary>
    protected abstract string GetHref(string type, string uid);
}
