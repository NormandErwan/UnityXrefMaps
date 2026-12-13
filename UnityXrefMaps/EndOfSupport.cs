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
        return JsonSerializer.Deserialize(stream, EndOfSupportJsonSerializerContext.Default.EndOfSupport)
            ?? throw new InvalidDataException("The end of support file holds no JSON object");
    }

    /// <summary>
    /// Splits <paramref name="versions"/> into the supported ones and the ones past their end of support date.
    /// </summary>
    /// <param name="versions">The <c>major.minor</c> versions and their tag, as given by
    /// <see cref="RepositoryExtensions.GetLatestVersions"/>.</param>
    /// <param name="apiUrl">The documentation URL of the build: a package URL (<c>…/com.unity.inputsystem@{0}/…</c>)
    /// selects the dates of that package, any other URL the Unity editor dates.</param>
    /// <param name="today">The date to compare the end of support dates with.</param>
    /// <returns>Both lists, each in the order of <paramref name="versions"/>.</returns>
    public (IReadOnlyList<(string name, string release)> supported, IReadOnlyList<(string name, string release)> skipped) Filter(
        IEnumerable<(string name, string release)> versions,
        string apiUrl,
        DateOnly today)
    {
        Match packageMatch = PackageNameRegex().Match(apiUrl);

        Dictionary<string, DateOnly>? dates = packageMatch.Success
            ? Packages?.GetValueOrDefault(packageMatch.Groups["name"].Value)
            : Editor;

        ILookup<bool, (string name, string release)> isSupported = versions.ToLookup(
            version => dates is null || !dates.TryGetValue(version.name, out DateOnly endOfSupport) || today < endOfSupport);

        return ([.. isSupported[true]], [.. isSupported[false]]);
    }

    // The path segment before '@' names the package: https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/
    [GeneratedRegex(@"/(?<name>[^/@]+)@")]
    private static partial Regex PackageNameRegex();
}

[JsonSerializable(typeof(EndOfSupport))]
internal sealed partial class EndOfSupportJsonSerializerContext : JsonSerializerContext
{
}
