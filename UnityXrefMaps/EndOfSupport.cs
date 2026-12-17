using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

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
    /// <exception cref="InvalidOperationException">The tool has no embedded <see cref="DefaultFileName"/>.</exception>
    public static EndOfSupport LoadDefault()
    {
        using Stream stream = ShippedFile.Open(DefaultFileName);

        return Load(stream);
    }

    /// <summary>
    /// Loads <paramref name="filePath"/>, or the shipped file when it is <c>null</c>: see <see cref="ShippedFile.TryLoad"/>.
    /// </summary>
    public static bool TryLoad(string? filePath, ILogger logger, [NotNullWhen(true)] out EndOfSupport? endOfSupport) =>
        ShippedFile.TryLoad(filePath, DefaultFileName, "end of support", Load, logger, out endOfSupport);

    /// <summary>
    /// Loads a file in the format of <see cref="DefaultFileName"/>: an <c>editor</c> object and a <c>packages</c>
    /// object of dates, e.g. <c>{"editor": {"6000.0": "2026-10-16"}}</c> (a date is <c>yyyy-MM-dd</c>).
    /// </summary>
    /// <returns>The dates; a missing or <c>null</c> section is empty.</returns>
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
    /// <returns>
    /// <c>true</c> when the version has no date, or its date is after <paramref name="today"/>. A package absent from
    /// the file, or whose name <paramref name="apiUrl"/> does not give (the path segment before <c>@</c>), is always
    /// supported.
    /// </returns>
    public bool IsSupported(UnityVersion version, string apiUrl, bool isPackage, DateOnly today)
    {
        Dictionary<string, DateOnly>? dates = GetDates(apiUrl, isPackage);

        return dates is null || !dates.TryGetValue(version.ShortVersion, out DateOnly endOfSupport) || today < endOfSupport;
    }

    /// <summary>
    /// Splits <paramref name="versions"/> by <see cref="IsSupported"/> on today's date, in UTC, keeping their order.
    /// </summary>
    public (List<UnityVersion> Supported, List<UnityVersion> Skipped) SplitBySupport(IEnumerable<UnityVersion> versions, string apiUrl, bool isPackage)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        List<UnityVersion> supported = [];
        List<UnityVersion> skipped = [];

        foreach (UnityVersion version in versions)
        {
            if (IsSupported(version, apiUrl, isPackage, today))
            {
                supported.Add(version);
            }
            else
            {
                skipped.Add(version);
            }
        }

        return (supported, skipped);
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

    /// <summary>
    /// Matches the package name of an API URL: the path segment before <c>@</c>, as in
    /// <c>https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/</c> (<c>com.unity.inputsystem</c>).
    /// </summary>
    [GeneratedRegex(@"/(?<name>[^/@]+)@")]
    private static partial Regex PackageNameRegex();
}

/// <summary>
/// The source-generated JSON metadata that reads an <see cref="EndOfSupport"/> without reflection, as required by
/// Native AOT.
/// </summary>
[JsonSerializable(typeof(EndOfSupport))]
internal sealed partial class EndOfSupportJsonSerializerContext : JsonSerializerContext
{
}
