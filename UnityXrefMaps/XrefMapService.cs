using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;

namespace UnityXrefMaps;

/// <summary>
/// Reads, fixes and writes the xref map files DocFX generates.
/// </summary>
internal sealed class XrefMapService(ILogger<XrefMapService> logger)
{
    private readonly Deserializer _deserializer = new();

    private readonly Serializer _serializer = new();

    /// <summary>
    /// Loads a <see cref="XrefMap"/> from a file.
    /// </summary>
    /// <exception cref="InvalidDataException">The file holds no reference: empty, header only, or no or empty <c>references</c>.</exception>
    public async Task<XrefMap> Load(string filePath, CancellationToken cancellationToken = default)
    {
        string xrefMapText = await File.ReadAllTextAsync(filePath, cancellationToken);

        // An empty or header-only file deserializes to null.
        XrefMap? xrefMap = _deserializer.Deserialize<XrefMap?>(xrefMapText);

        if (xrefMap?.References is not { Length: > 0 })
        {
            throw new InvalidDataException($"'{filePath}' has no references.");
        }

        return xrefMap;
    }

    /// <summary>
    /// Fixes the <see cref="XrefMapReference.Href"/> of the references with the <see cref="HrefLayout"/> of
    /// <paramref name="apiUrl"/> and of the Unity <paramref name="shortVersion"/>, <c>null</c> when unknown. The
    /// references are modified in place.
    /// </summary>
    /// <returns>
    /// The references whose href was fixed, in their order. A reference with an <c>Overload:</c> comment id (see
    /// <see cref="XrefMapReference.IsOverload"/>) is left out, and so is one without a <c>&lt;type&gt;:&lt;uid&gt;</c>
    /// comment id, logged as a warning.
    /// </returns>
    public XrefMapReference[] Process(string apiUrl, IEnumerable<XrefMapReference> references, IEnumerable<string> hrefNamespacesToTrim, bool isPackage,
        string? shortVersion = null)
    {
        List<XrefMapReference> fixedReferences = [];

        XrefMapReference[] allReferences = [.. references];

        // A docs.unity.com href needs to know where the namespace of a uid ends.
        HashSet<string> namespaces = [.. allReferences
            .Where(reference => reference.CommentId?.StartsWith("N:", StringComparison.Ordinal) == true)
            .Select(reference => reference.CommentId![2..])];

        HrefLayout layout = HrefLayout.Create(apiUrl, isPackage, hrefNamespacesToTrim, namespaces, shortVersion);

        foreach (XrefMapReference reference in allReferences)
        {
            if (reference.IsOverload)
            {
                continue;
            }

            string? href = layout.Fix(reference);

            if (href is null)
            {
                // The href is built from the comment id: without a valid one, it cannot be fixed.
                logger.LogWarning("Reference without a <type>:<uid> commentId skipped: {Uid}", reference.Uid);

                continue;
            }

            reference.Href = href;
            fixedReferences.Add(reference);
        }

        return [.. fixedReferences];
    }

    /// <summary>
    /// Saves a <see cref="XrefMap"/> to a YAML file, starting with the <c>### YamlMime:XRefMap</c> header DocFX
    /// expects. An existing file is overwritten; missing folders are created.
    /// </summary>
    public async Task Save(string filePath, XrefMap xrefMap, CancellationToken cancellationToken = default)
    {
        // Empty for a file name alone: the file goes in the current directory.
        string? directoryPath = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }

        string xrefMapText = "### YamlMime:XRefMap\n" + _serializer.Serialize(xrefMap);

        await File.WriteAllTextAsync(filePath, xrefMapText, cancellationToken);
    }
}
