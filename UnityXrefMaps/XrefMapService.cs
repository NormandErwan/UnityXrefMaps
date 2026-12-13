using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;

namespace UnityXrefMaps;

/// <summary>
/// Reads, fixes and writes the xref map files DocFX generates.
/// </summary>
/// <param name="logger">The logger of the references that are skipped.</param>
internal sealed class XrefMapService(ILogger<XrefMapService> logger)
{
    /// <summary>
    /// The YAML reader of the xref maps.
    /// </summary>
    private readonly Deserializer _deserializer = new();

    /// <summary>
    /// The YAML writer of the xref maps.
    /// </summary>
    private readonly Serializer _serializer = new();

    /// <summary>
    /// Loads a <see cref="XrefMap"/> from a file.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    /// <param name="cancellationToken">The token to cancel the read.</param>
    /// <returns>The loaded <see cref="XrefMap"/> from <paramref name="filePath"/>.</returns>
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
    /// Fixes the <see cref="XrefMapReference.Href"/> of the references with <see cref="XRefHrefFixer.Fix"/>, which
    /// documents the URL layouts. The references are modified in place.
    /// </summary>
    /// <param name="apiUrl">
    /// The URL of the online API documentation of Unity, already formatted with the version: see
    /// <see cref="XRefHrefFixer.Fix"/>.
    /// </param>
    /// <param name="references">The references to fix, e.g. <see cref="XrefMap.References"/>.</param>
    /// <param name="hrefNamespacesToTrim">The namespaces left out of the Unity page names, see <see cref="XRefHrefFixer.Fix"/>.</param>
    /// <param name="isPackage"><c>true</c> when <paramref name="apiUrl"/> documents a package.</param>
    /// <returns>
    /// The references whose href was fixed. A reference without a comment id (logged as a warning), with an
    /// <c>Overload:</c> comment id (see <see cref="XrefMapReference.IsValid"/>), or whose href cannot be built (logged
    /// as a warning) is left out.
    /// </returns>
    public IEnumerable<XrefMapReference> Process(string apiUrl, IEnumerable<XrefMapReference> references, IEnumerable<string> hrefNamespacesToTrim, bool isPackage)
    {
        List<XrefMapReference> fixedReferences = [];

        XrefMapReference[] allReferences = [.. references];

        // A docs.unity.com href needs to know where the namespace of a uid ends.
        HashSet<string> namespaces = [.. allReferences
            .Where(reference => reference.CommentId?.StartsWith("N:", StringComparison.Ordinal) == true)
            .Select(reference => reference.CommentId![2..])];

        foreach (XrefMapReference reference in allReferences)
        {
            if (reference.CommentId is null)
            {
                // The href is built from the comment id: without one, it cannot be fixed.
                logger.LogWarning("Reference without commentId skipped: {Uid}", reference.Uid);

                continue;
            }

            if (!reference.IsValid)
            {
                continue;
            }

            try
            {
                reference.Href = XRefHrefFixer.Fix(apiUrl, reference, hrefNamespacesToTrim, isPackage, namespaces);

                fixedReferences.Add(reference);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Error fixing href: {Uid}", reference.Uid);
            }
        }

        return fixedReferences;
    }

    /// <summary>
    /// Saves a <see cref="XrefMap"/> to a YAML file, starting with the <c>### YamlMime:XRefMap</c> header DocFX
    /// expects. An existing file is overwritten; its folder must exist.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    /// <param name="xrefMap">The map to save.</param>
    /// <param name="cancellationToken">The token to cancel the write.</param>
    public async Task Save(string filePath, XrefMap xrefMap, CancellationToken cancellationToken = default)
    {
        string xrefMapText = "### YamlMime:XRefMap\n" + _serializer.Serialize(xrefMap);

        await File.WriteAllTextAsync(filePath, xrefMapText, cancellationToken);
    }
}
