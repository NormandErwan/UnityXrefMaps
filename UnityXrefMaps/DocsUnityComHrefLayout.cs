using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// docs.unity.com: the uid without its signature, lowercase, one path segment per namespace or type
/// (<c>unityengine/vector3/op-inequality</c>). The types nested in the outermost one are joined into one segment,
/// which needs the uid's namespace from the namespaces of the map.
/// </summary>
/// <param name="apiUrl">The root URL of the documentation, formatted with the version and ending with a slash.</param>
/// <param name="namespaces">The namespaces of the map, which tell where a uid's namespace ends.</param>
internal sealed partial class DocsUnityComHrefLayout(string apiUrl, IReadOnlySet<string> namespaces) : HrefLayout(apiUrl)
{
    /// <summary>
    /// The host of the docs.unity.com site, which <see cref="HrefLayout.Create"/> recognizes in an API URL.
    /// </summary>
    public const string Host = "docs.unity.com";

    protected override string GetHref(string type, string uid)
    {
        // The parameter list can hold dots, and a conversion's return type follows it: both go before the uid is split on its dots.
        string[] segments = UnityDocsSignatureRegex().Replace(uid, string.Empty).Split('.');

        int namespaceLength = GetNamespaceLength(segments, namespaces);

        if (type is not "N" && namespaceLength > 0)
        {
            // The type names, then the member name unless the entry is a type.
            int typeNamesEnd = type == "T" ? segments.Length : segments.Length - 1;
            int nestedStart = namespaceLength + 1;

            if (typeNamesEnd - nestedStart > 1)
            {
                string nestedTypeNames = string.Concat(segments[nestedStart..typeNamesEnd]);

                segments = [.. segments[..nestedStart], nestedTypeNames, .. segments[typeNamesEnd..]];
            }
        }

        string path = string.Join('/', segments);

        path = path.Replace("#ctor", "ctor");
        path = MethodTypeParametersRegex().Replace(path, string.Empty);
        path = path.Replace("`", string.Empty);
        path = path.Replace('_', '-');

        return ApiUrl + path.ToLowerInvariant();
    }

    /// <summary>
    /// Returns how many leading <paramref name="segments"/> form the longest known namespace, 0 when none does.
    /// </summary>
    private static int GetNamespaceLength(string[] segments, IReadOnlySet<string> namespaces)
    {
        for (int length = segments.Length; length > 0; length--)
        {
            if (namespaces.Contains(string.Join('.', segments[..length])))
            {
                return length;
            }
        }

        return 0;
    }

    // A parameter list, then a conversion's return type, or a return type alone: `(A,B)~C`, `(A)`, `~C`.
    [GeneratedRegex(@"(\(.*\))?(~.*)?$")]
    private static partial Regex UnityDocsSignatureRegex();

    // The type parameters of a generic method: ``2 (a generic type has a single backtick).
    [GeneratedRegex(@"``\d+")]
    private static partial Regex MethodTypeParametersRegex();
}
