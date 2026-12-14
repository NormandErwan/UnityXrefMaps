namespace UnityXrefMaps;

/// <summary>
/// The URL layout of an online API documentation, which <see cref="XRefHrefFixer"/> follows to build hrefs.
/// </summary>
internal enum HrefLayout
{
    /// <summary>The Unity Scripting API on docs.unity3d.com: one <c>.html</c> page per entry, some namespaces omitted.</summary>
    DocsUnity3d,

    /// <summary>The Unity Scripting API on docs.unity.com: one lowercase path per entry, namespaces included.</summary>
    DocsUnityCom,

    /// <summary>The DocFX API site of a Unity package: a member is an anchor on its type's page.</summary>
    Package,
}
