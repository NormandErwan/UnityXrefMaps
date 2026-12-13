using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// The end of support date of each <c>major.minor</c> version, of the Unity editor and of Unity packages.
/// </summary>
/// <remarks>
/// A version is skipped from its date on. A version, or a package, absent from the file is kept: a new release is
/// generated before anyone writes its date.
/// </remarks>
internal sealed partial class EndOfSupport
{
    /// <summary>
    /// The name of the file shipped in the tool as an embedded resource.
    /// </summary>
    public const string DefaultFileName = "endOfSupport.json";

    /// <summary>
    /// The Unity editor dates, by <c>major.minor</c> version (<c>6000.0</c>).
    /// </summary>
    [JsonPropertyName("editor")]
    public Dictionary<string, DateOnly> Editor { get; init; } = [];

    /// <summary>
    /// The dates of each package, by package name (<c>com.unity.inputsystem</c>), then by <c>major.minor</c> version.
    /// </summary>
    [JsonPropertyName("packages")]
    public Dictionary<string, Dictionary<string, DateOnly>> Packages { get; init; } = [];

    /// <summary>
    /// Loads the file shipped in the tool.
    /// </summary>
    public static EndOfSupport LoadDefault()
    {
        using Stream stream = typeof(EndOfSupport).Assembly.GetManifestResourceStream(DefaultFileName)
            ?? throw new InvalidOperationException($"The tool has no embedded '{DefaultFileName}'");

        return Load(stream);
    }

    /// <summary>
    /// Loads a file in the format of <see cref="DefaultFileName"/>.
    /// </summary>
    /// <exception cref="InvalidDataException">The file holds no JSON object.</exception>
    /// <exception cref="JsonException">The file is not valid JSON, or a date is not <c>yyyy-MM-dd</c>.</exception>
    public static EndOfSupport Load(Stream stream)
    {
        EndOfSupport endOfSupport = JsonSerializer.Deserialize(stream, EndOfSupportJsonSerializerContext.Default.EndOfSupport)
            ?? throw new InvalidDataException("The end of support file holds no JSON object");

        // A section set to null in the file is read as an empty one, so that both are never null.
        return new EndOfSupport
        {
            Editor = endOfSupport.Editor ?? [],
            Packages = endOfSupport.Packages ?? []
        };
    }

    /// <summary>
    /// Tells whether <paramref name="version"/> is supported on <paramref name="today"/>: it is not past its end of
    /// support date, or it has none.
    /// </summary>
    /// <param name="version">The version, as given by <see cref="RepositoryExtensions.GetLatestVersions"/>.</param>
    /// <param name="apiUrl">The documentation URL of the build. For a package, the path segment before <c>@</c> names it
    /// (<c>…/com.unity.inputsystem@{0}/…</c>).</param>
    /// <param name="isPackage">Whether <paramref name="apiUrl"/> documents a package, as the build's
    /// <c>--packageRegex</c> tells: a package uses its own dates, never the Unity editor ones.</param>
    /// <param name="today">The date to compare the end of support date with.</param>
    public bool IsSupported(UnityVersion version, string apiUrl, bool isPackage, DateOnly today)
    {
        Dictionary<string, DateOnly>? dates = GetDates(apiUrl, isPackage);

        return dates is null || !dates.TryGetValue(version.ShortVersion, out DateOnly endOfSupport) || today < endOfSupport;
    }

    /// <summary>
    /// Returns the Unity editor dates, or the dates of the package <paramref name="apiUrl"/> documents. <c>null</c> for
    /// a package absent from the file, or whose name <paramref name="apiUrl"/> does not give.
    /// </summary>
    private Dictionary<string, DateOnly>? GetDates(string apiUrl, bool isPackage)
    {
        if (!isPackage)
        {
            return Editor;
        }

        Match packageMatch = PackageNameRegex().Match(apiUrl);

        return packageMatch.Success ? Packages.GetValueOrDefault(packageMatch.Groups["name"].Value) : null;
    }

    // The path segment before '@' names the package: https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/
    [GeneratedRegex(@"/(?<name>[^/@]+)@")]
    private static partial Regex PackageNameRegex();
}

[JsonSerializable(typeof(EndOfSupport))]
internal sealed partial class EndOfSupportJsonSerializerContext : JsonSerializerContext
{
}
