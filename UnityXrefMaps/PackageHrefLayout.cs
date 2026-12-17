using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// Package API site, DocFX's layout: a namespace or a type has its own page, a member is an anchor on its declaring
/// type's page, made of its uid with every non-word character as <c>_</c>.
/// </summary>
/// <seealso href="https://github.com/dotnet/docfx/blob/main/src/Docfx.Dotnet/SymbolUrlResolver.cs#L37"/>
internal sealed partial class PackageHrefLayout(string apiUrl) : HrefLayout(apiUrl)
{
    protected override string GetHref(string type, string uid)
    {
        if (type is "N" or "T")
        {
            return $"{ApiUrl}{uid}.html";
        }

        string anchor = NonWordCharRegex().Replace(uid, "_");

        return $"{ApiUrl}{GetDeclaringTypeFullName(uid)}.html#{anchor}";
    }

    /// <summary>
    /// Returns everything before the member name of a uid. The parameter list goes first, as it can hold dots. The
    /// display name is not used: it differs from the uid for constructors, operators, indexers and finalizers.
    /// </summary>
    private static string GetDeclaringTypeFullName(string memberUid)
    {
        int parameterListStart = memberUid.IndexOf('(');
        string memberFullName = parameterListStart < 0 ? memberUid : memberUid[..parameterListStart];

        int memberNameStart = memberFullName.LastIndexOf('.');

        return memberNameStart < 0 ? string.Empty : memberFullName[..memberNameStart];
    }

    // Matches a character that is not a letter, a digit or an underscore; it becomes `_` in an anchor.
    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordCharRegex();
}
