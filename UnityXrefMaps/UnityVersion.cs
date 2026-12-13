namespace UnityXrefMaps;

/// <summary>
/// A <c>major.minor</c> version and the tag of its newest release, as printed by the <c>versions</c> command
/// (<c>{"ShortVersion":"6000.0","Raw":"6000.0.1f1"}</c>).
/// </summary>
/// <param name="ShortVersion">The <c>major.minor</c> version, e.g. <c>6000.0</c>.</param>
/// <param name="Raw">The tag, e.g. <c>6000.0.1f1</c>.</param>
internal sealed record UnityVersion(string ShortVersion, string Raw);
