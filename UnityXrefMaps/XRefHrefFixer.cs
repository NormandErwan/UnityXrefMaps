using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// Replaces the DocFX href of each xref map reference by the URL of its page in the online documentation, whose
/// <see cref="HrefLayout"/> depends on the site. The href is built from the comment id only
/// (<c>&lt;type&gt;:&lt;uid&gt;</c>), never from the DocFX href or the name. <c>XRefHrefFixerTests</c> lists the
/// expected href of each case.
/// </summary>
internal static partial class XRefHrefFixer
{
    /// <summary>
    /// Returns the URL of the page of a reference, or <c>null</c> when its comment id is not <c>&lt;type&gt;:&lt;uid&gt;</c>.
    /// </summary>
    /// <param name="apiUrl">The root URL of the documentation, formatted with the version and ending with a slash.</param>
    /// <param name="xrefMapReference">The reference; only its comment id is read.</param>
    /// <param name="hrefNamespacesToTrim">The namespaces docs.unity3d.com omits from its page names; ignored otherwise.</param>
    /// <param name="layout">The URL layout of <paramref name="apiUrl"/>, from <see cref="GetLayout"/>.</param>
    /// <param name="namespaces">The namespaces of the map, which tell a docs.unity.com href where a uid's namespace ends.</param>
    public static string? Fix(string apiUrl, XrefMapReference xrefMapReference, IEnumerable<string> hrefNamespacesToTrim, HrefLayout layout,
        IReadOnlySet<string>? namespaces = null)
    {
        // A comment id is `<type>:<uid>`; the uid can hold colons, e.g. multidimensional array bounds `[0:,0:]`.
        string[]? parts = xrefMapReference.CommentId?.Split(':', 2);

        if (parts is not [string type, string uid])
        {
            return null;
        }

        return layout switch
        {
            HrefLayout.Package => FixPackage(apiUrl, type, uid),
            HrefLayout.DocsUnityCom => FixUnityDocs(apiUrl, type, uid, namespaces ?? new HashSet<string>()),
            HrefLayout.DocsUnity3d => FixUnity(apiUrl, type, uid, hrefNamespacesToTrim),
            _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, null),
        };
    }

    /// <summary>
    /// Returns <see cref="HrefLayout.Package"/> for a package, otherwise the layout of <paramref name="apiUrl"/>'s host.
    /// </summary>
    public static HrefLayout GetLayout(string apiUrl, bool isPackage)
    {
        if (isPackage)
        {
            return HrefLayout.Package;
        }

        return Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Host, DocsUnityComHost, StringComparison.OrdinalIgnoreCase)
            ? HrefLayout.DocsUnityCom
            : HrefLayout.DocsUnity3d;
    }

    private const string DocsUnityComHost = "docs.unity.com";

    /// <summary>
    /// docs.unity.com: the uid without its signature, lowercase, one path segment per namespace or type
    /// (<c>unityengine/vector3/op-inequality</c>). The types nested in the outermost one are joined into one segment,
    /// which needs the uid's namespace from <paramref name="namespaces"/>.
    /// </summary>
    private static string FixUnityDocs(string apiUrl, string type, string uid, IReadOnlySet<string> namespaces)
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

        return apiUrl + path.ToLowerInvariant();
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

    /// <summary>
    /// Package API site, DocFX's layout: a namespace or a type has its own page, a member is an anchor on its declaring
    /// type's page, made of its uid with every non-word character as <c>_</c>.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/docfx/blob/main/src/Docfx.Dotnet/SymbolUrlResolver.cs#L37"/>
    private static string FixPackage(string apiUrl, string type, string uid)
    {
        if (type is "N" or "T")
        {
            return $"{apiUrl}{uid}.html";
        }

        string anchor = NonWordCharRegex().Replace(uid, "_");

        return $"{apiUrl}{GetDeclaringTypeFullName(uid)}.html#{anchor}";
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

    /// <summary>
    /// docs.unity3d.com: no namespace page (<c>index</c>) and no anchor, one <c>.html</c> page per member, overloads
    /// sharing one. A member whose name starts with a lowercase letter is joined to its type with a dash
    /// (<c>Type-member</c>), as Unity names those pages.
    /// </summary>
    private static string FixUnity(string apiUrl, string type, string uid, IEnumerable<string> hrefNamespacesToTrim)
    {
        string href;

        // Namespaces point to documentation index
        if (type == "N")
        {
            href = "index";
        }
        else
        {
            href = type switch
            {
                "M" => ReplaceOperatorName(uid),
                // An indexer's metadata name is Item; Unity names its page Index_operator.
                "P" => IndexerUidRegex().Replace(uid, ".Index_operator("),
                _ => uid,
            };

            foreach (string hrefNamespaceToTrim in hrefNamespacesToTrim)
            {
                href = href.Replace(hrefNamespaceToTrim + ".", string.Empty);
            }

            // Fix href of constructors
            href = href.Replace(".#ctor", "-ctor");

            // Fix href of generics
            href = GenericHrefRegex().Replace(href, string.Empty);
            href = href.Replace("`", "_");

            // Fix href of methods
            href = MethodHrefPointerRegex().Replace(href, string.Empty);
            href = MethodHrefRegex().Replace(href, string.Empty);

            // Fix href of members: fields, methods, properties and events
            if (type is "E" or "F" or "M" or "P")
            {
                href = PropertyHrefRegex().Replace(href, "-$1");
            }
        }

        return apiUrl + href + ".html";
    }

    /// <summary>
    /// The page names the Unity Scripting API gives to operators whose name differs from their metadata name.
    /// </summary>
    /// <remarks>
    /// Unity documents the unary minus on the page of the binary one. Any other operator keeps its metadata name,
    /// as the newer Unity types do (<c>PhysicsMask-operator_BitwiseAnd</c>); Unity's URLs ignore case.
    /// </remarks>
    private static readonly Dictionary<string, string> s_unityOperatorNames = new()
    {
        ["Addition"] = "add",
        ["Subtraction"] = "subtract",
        ["UnaryNegation"] = "subtract",
        ["Multiply"] = "multiply",
        ["Division"] = "divide",
        ["Equality"] = "eq",
        ["Inequality"] = "ne",
        ["LessThan"] = "lt",
        ["GreaterThan"] = "gt",
        ["LessThanOrEqual"] = "lte",
        ["GreaterThanOrEqual"] = "gte",
    };

    /// <summary>
    /// The C# keywords Unity uses to name a conversion operator to a built-in type.
    /// </summary>
    private static readonly Dictionary<string, string> s_builtInTypeKeywords = new()
    {
        ["System.Boolean"] = "bool",
        ["System.Byte"] = "byte",
        ["System.SByte"] = "sbyte",
        ["System.Char"] = "char",
        ["System.Int16"] = "short",
        ["System.UInt16"] = "ushort",
        ["System.Int32"] = "int",
        ["System.UInt32"] = "uint",
        ["System.Int64"] = "long",
        ["System.UInt64"] = "ulong",
        ["System.Single"] = "float",
        ["System.Double"] = "double",
        ["System.Decimal"] = "decimal",
        ["System.String"] = "string",
        ["System.Object"] = "object",
    };

    /// <summary>
    /// Replaces an operator's member name, parameters and return type in its uid by the name of its Unity
    /// Scripting API page: <c>Namespace.Type.op_Inequality(Namespace.Type,Namespace.Type)</c> becomes
    /// <c>Namespace.Type.operator_ne</c>.
    /// </summary>
    private static string ReplaceOperatorName(string uid)
    {
        Match match = OperatorUidRegex().Match(uid);

        if (!match.Success)
        {
            return uid;
        }

        string name = match.Groups["name"].Value;
        Group target = match.Groups["target"];

        string pageName = target.Success
            ? GetConversionPageName(name == "Implicit" ? match.Groups["parameter"].Value : target.Value)
            : s_unityOperatorNames.GetValueOrDefault(name, name);

        return $"{match.Groups["type"].Value}.operator_{pageName}";
    }

    /// <summary>
    /// Returns the name Unity gives to the page of a conversion operator: the name of the type an <c>implicit</c>
    /// operator converts from, or an <c>explicit</c> one converts to (<c>Vector2-operator_Vector2</c> converts a
    /// <c>Vector2</c> to a <c>Vector3</c>, <c>Vector2Int-operator_Vector3Int</c> a <c>Vector2Int</c> to a
    /// <c>Vector3Int</c>).
    /// </summary>
    /// <param name="conversionType">The type named by the page; a trailing <c>@</c> (a by-reference parameter) is ignored.</param>
    /// <returns>
    /// The C# keyword of a built-in type (<c>int</c>), <c>T</c> for a type parameter, otherwise the type's name
    /// without its namespace, with <c>T</c> appended when it is generic (<c>SerializableEnumT</c>).
    /// </returns>
    private static string GetConversionPageName(string conversionType)
    {
        string target = conversionType.TrimEnd('@');

        if (s_builtInTypeKeywords.TryGetValue(target, out string? keyword))
        {
            return keyword;
        }

        if (TypeParameterRegex().IsMatch(target))
        {
            return "T";
        }

        bool isGeneric = target.EndsWith('}');
        string typeName = target;

        // Removes the innermost generic arguments first: `A{B{`0}}` needs two passes.
        while (typeName.Contains('{'))
        {
            typeName = GenericArgumentsRegex().Replace(typeName, string.Empty);
        }

        typeName = typeName[(typeName.LastIndexOf('.') + 1)..];

        return isGeneric ? typeName + "T" : typeName;
    }

    /// <summary>
    /// Matches the uid of an operator: <c>type</c> is its declaring type, <c>name</c> its metadata name without
    /// <c>op_</c>, <c>parameter</c> its parameter list without parentheses (the source type of a conversion
    /// operator), and <c>target</c> the return type of a conversion operator (after <c>~</c>), absent otherwise.
    /// </summary>
    [GeneratedRegex(@"^(?<type>.+)\.op_(?<name>\w+)(\((?<parameter>.*)\))?(~(?<target>.+))?$")]
    private static partial Regex OperatorUidRegex();

    // The member name of an indexer, up to its parameter list: `.Item(`.
    [GeneratedRegex(@"\.Item\(")]
    private static partial Regex IndexerUidRegex();

    // A type parameter of a generic type or method: `0 or ``0.
    [GeneratedRegex(@"^`+\d+$")]
    private static partial Regex TypeParameterRegex();

    /// <summary>
    /// Matches an innermost generic argument list: <c>{System.Int32}</c> but not the outer braces of
    /// <c>{A{B}}</c>.
    /// </summary>
    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex GenericArgumentsRegex();

    // The generic parameter of a method: ``0.
    [GeneratedRegex(@"`{2}\d")]
    private static partial Regex GenericHrefRegex();

    // Matches the trailing `*` of a pointer.
    [GeneratedRegex(@"\*$")]
    private static partial Regex MethodHrefPointerRegex();

    // Matches the parameter list of a method, from the first `(` to the last `)`.
    [GeneratedRegex(@"\(.*\)")]
    private static partial Regex MethodHrefRegex();

    // From the first member whose name starts with a lowercase letter, captured without its dot.
    [GeneratedRegex(@"\.([a-z].*)$")]
    private static partial Regex PropertyHrefRegex();

    // Matches a character that is not a letter, a digit or an underscore; it becomes `_` in a package anchor.
    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordCharRegex();

    // A parameter list, then a conversion's return type, or a return type alone: `(A,B)~C`, `(A)`, `~C`.
    [GeneratedRegex(@"(\(.*\))?(~.*)?$")]
    private static partial Regex UnityDocsSignatureRegex();

    // The type parameters of a generic method: ``2 (a generic type has a single backtick).
    [GeneratedRegex(@"``\d+")]
    private static partial Regex MethodTypeParametersRegex();
}
