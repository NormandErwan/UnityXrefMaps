using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;

namespace UnityXrefMaps;

internal sealed class XrefMapService(ILogger<XrefMapService> logger)
{
    private readonly Deserializer _deserializer = new();
    private readonly Serializer _serializer = new();

    /// <summary>
    /// Loads a <see cref="XrefMap"/> from a file.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    /// <returns>The loaded <see cref="XrefMap"/> from <paramref name="filePath"/>.</returns>
    /// <exception cref="InvalidDataException">The file holds no reference: empty, header only, or no <c>references</c>.</exception>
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
    /// Fix the <see cref="XrefMapReference.Href"/> of <see cref="References"/> of this <see cref="XrefMap"/>.
    /// </summary>
    /// <param name="apiUrl">The URL of the online API documentation of Unity.</param>
    public IEnumerable<XrefMapReference> Process(string apiUrl, IEnumerable<XrefMapReference> references, IEnumerable<string> hrefNamespacesToTrim, bool isPackage)
    {
        List<XrefMapReference> fixedReferences = [];

        foreach (XrefMapReference reference in references)
        {
            if (reference.CommentId is null)
            {
                // DocFX writes a comment id for every API member; a missing one makes the href unfixable.
                logger.LogWarning("Reference without commentId skipped: {Uid}", reference.Uid);

                continue;
            }

            if (!reference.IsValid)
            {
                continue;
            }

            try
            {
                reference.Href = XRefHrefFixer.Fix(apiUrl, reference, hrefNamespacesToTrim, isPackage);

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
    /// Saves this <see cref="XrefMap"/> to a file.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    public async Task Save(string filePath, XrefMap xrefMap, CancellationToken cancellationToken = default)
    {
        string xrefMapText = "### YamlMime:XRefMap\n" + _serializer.Serialize(xrefMap);

        await File.WriteAllTextAsync(filePath, xrefMapText, cancellationToken);
    }
}
