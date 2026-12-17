using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// The uids whose link must answer, one per rule that builds an href: the documented members that
/// <c>test --requiredLinks</c> checks, where a 404 means a broken rule rather than a member Unity does not document.
/// </summary>
internal sealed class RequiredLinks
{
    /// <summary>
    /// The name of the file shipped in the tool as an embedded resource.
    /// </summary>
    public const string DefaultFileName = "requiredLinks.json";

    /// <summary>
    /// The required links, in the file's order.
    /// </summary>
    public required IReadOnlyList<RequiredLink> Links { get; init; }

    /// <summary>
    /// Loads the file shipped in the tool.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tool has no embedded <see cref="DefaultFileName"/>.</exception>
    public static RequiredLinks LoadDefault()
    {
        using Stream stream = ShippedFile.Open(DefaultFileName);

        return Load(stream);
    }

    /// <summary>
    /// Loads <paramref name="filePath"/>, or the shipped file when it is <c>null</c>: see <see cref="ShippedFile.TryLoad"/>.
    /// </summary>
    public static bool TryLoad(string? filePath, ILogger logger, [NotNullWhen(true)] out RequiredLinks? requiredLinks) =>
        ShippedFile.TryLoad(filePath, DefaultFileName, "required links", Load, logger, out requiredLinks);

    /// <summary>
    /// Loads a file in the format of <see cref="DefaultFileName"/>: an array of objects, each with a <c>uid</c> and the
    /// <c>rule</c> it covers, e.g. <c>[{"uid": "UnityEngine.Vector3", "rule": "type"}]</c>.
    /// </summary>
    /// <exception cref="InvalidDataException">The file holds no array, or an entry has no <c>uid</c>.</exception>
    /// <exception cref="JsonException">The file is not valid JSON.</exception>
    public static RequiredLinks Load(Stream stream)
    {
        List<RequiredLink?> links = JsonSerializer.Deserialize(stream, RequiredLinksJsonSerializerContext.Default.ListRequiredLink)
            ?? throw new InvalidDataException("The required links file holds no JSON array");

        if (links.Any(link => string.IsNullOrEmpty(link?.Uid)))
        {
            throw new InvalidDataException("An entry of the required links file has no uid");
        }

        return new RequiredLinks { Links = [.. links.OfType<RequiredLink>()] };
    }
}

/// <summary>
/// A required link: the uid of a documented member, and the href rule it covers.
/// </summary>
internal sealed record RequiredLink(
    [property: JsonPropertyName("uid")] string Uid,
    [property: JsonPropertyName("rule")] string? Rule);

[JsonSerializable(typeof(List<RequiredLink?>))]
internal sealed partial class RequiredLinksJsonSerializerContext : JsonSerializerContext
{
}
