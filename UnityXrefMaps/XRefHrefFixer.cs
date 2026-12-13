using System.Text.RegularExpressions;

namespace UnityXrefMaps;

internal static partial class XRefHrefFixer
{
    /// <param name="namespaces">The namespaces of the map, which tell a docs.unity.com href where the namespace of a uid
    /// ends. Ignored for the other URLs.</param>
    public static string Fix(string apiUrl, XrefMapReference xrefMapReference, IEnumerable<string> hrefNamespacesToTrim, bool isPackage,
        IReadOnlySet<string>? namespaces = null)
    {
        // A comment id is `<type>:<uid>`; the uid can hold colons, e.g. multidimensional array bounds `[0:,0:]`.
        string commentId = xrefMapReference.CommentId
            ?? throw new ArgumentException("The reference has no comment id.", nameof(xrefMapReference));
        string[] parts = commentId.Split(':', 2);
        string type = parts[0];
        string uid = parts[1];

        if (isPackage)
        {
            return FixPackage(apiUrl, type, uid);
        }
        else if (IsDocsUnityCom(apiUrl))
        {
            return FixUnityDocs(apiUrl, type, uid, namespaces ?? new HashSet<string>());
        }
        else
        {
            return FixUnity(apiUrl, type, uid, hrefNamespacesToTrim);
        }
    }

    /// <summary>
    /// The host where Unity moved the Scripting API of its recent versions; the other versions stay on docs.unity3d.com,
    /// with another URL layout.
    /// </summary>
    private const string DocsUnityComHost = "docs.unity.com";

    private static bool IsDocsUnityCom(string apiUrl)
    {
        return Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Host, DocsUnityComHost, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the href of a Unity Scripting API entry on docs.unity.com, where every entry has its own page, namespaces
    /// included.
    /// </summary>
    /// <param name="apiUrl">The root URL of the Scripting API, e.g. <c>https://docs.unity.com/en-us/engine/6000.3/script-reference/</c>.</param>
    /// <param name="type">The kind of entry: the comment id prefix (<c>N</c>, <c>T</c>, <c>M</c>, <c>P</c>, <c>F</c>, <c>E</c>).</param>
    /// <param name="uid">The uid of the entry, without the comment id prefix.</param>
    /// <param name="namespaces">The namespaces of the map. The longest one that starts the uid is its namespace.</param>
    /// <returns>
    /// <c>{apiUrl}{path}</c>, where the path is the uid without its parameter list, conversion return type and method type
    /// parameters, each dot a slash, lowercase: <c>Unity.Collections.NativeArray`1.ReadOnly.CopyTo(...)</c> gives
    /// <c>unity/collections/nativearray1/readonly/copyto</c>. A constructor is <c>ctor</c>, an operator <c>op-</c> followed
    /// by its metadata name (<c>op-inequality</c>), and an underscore a hyphen. A type nested twice or more joins the names
    /// of its nested types after the outermost one: <c>UnityEditor.TypeCache.MethodCollection.Enumerator.Dispose</c> gives
    /// <c>unityeditor/typecache/methodcollectionenumerator/dispose</c>; this needs the uid's namespace in
    /// <paramref name="namespaces"/>.
    /// </returns>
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
    /// Returns the number of leading <paramref name="segments"/> that form the longest namespace of
    /// <paramref name="namespaces"/>, or 0 when none starts them.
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
    /// Returns the href of a package API entry, following the URL layout DocFX uses for the package API sites.
    /// </summary>
    /// <param name="apiUrl">The root URL of the package API, e.g. <c>https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/</c>.</param>
    /// <param name="type">The kind of entry: the comment id prefix (<c>N</c>, <c>T</c>, <c>M</c>, <c>P</c>, <c>F</c>, <c>E</c>, <c>Overload</c>).</param>
    /// <param name="uid">The uid of the entry, without the comment id prefix.</param>
    /// <returns>
    /// A namespace or a type: its own page (<c>{apiUrl}{uid}.html</c>). Any member: the page of its declaring type,
    /// with an anchor made of its uid where every non-word character becomes <c>_</c>.
    /// </returns>
    /// <seealso href="https://docs.unity3d.com/Packages/com.unity.package-manager-doctools@3.14/manual/index.html"/>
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
    /// Returns the full name of the type that declares a member, read from the member's uid.
    /// </summary>
    /// <remarks>
    /// A member uid is <c>Namespace.Type.Member</c>, followed for a method by its parameter list and, for a
    /// conversion operator, by its return type: <c>Namespace.Type.op_Implicit(Namespace.Source)~Namespace.Target</c>.
    /// The parameter list can hold dots, so it is removed first; the declaring type is then everything before the
    /// last dot. The member's display name is not used: it differs from its uid for constructors (<c>#ctor</c>),
    /// operators (<c>op_Equality</c>), indexers (<c>Item</c>) and finalizers (<c>Finalize</c>).
    /// </remarks>
    /// <example>
    /// <c>UnityEngine.InputSystem.InputActionMap.#ctor(System.String)</c> gives <c>UnityEngine.InputSystem.InputActionMap</c>.
    /// </example>
    private static string GetDeclaringTypeFullName(string memberUid)
    {
        int parameterListStart = memberUid.IndexOf('(');
        string memberFullName = parameterListStart < 0 ? memberUid : memberUid[..parameterListStart];

        int memberNameStart = memberFullName.LastIndexOf('.');

        return memberNameStart < 0 ? string.Empty : memberFullName[..memberNameStart];
    }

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
            href = type == "M" ? ReplaceOperatorName(uid) : uid;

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

            // Fix href of properties
            if (type is "F" or "M" or "P")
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
    /// <returns>The uid with its operator renamed, or the uid unchanged when it is not an operator.</returns>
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
            ? GetConversionPageName(target.Value)
            : s_unityOperatorNames.GetValueOrDefault(name, name);

        return $"{match.Groups["type"].Value}.operator_{pageName}";
    }

    /// <summary>
    /// Returns the name Unity gives to the page of a conversion operator (<c>implicit</c> or <c>explicit</c>):
    /// the name of the type it converts to.
    /// </summary>
    /// <param name="target">The uid of the target type, e.g. <c>System.Int32</c> or <c>Namespace.Type{`0}</c>.</param>
    /// <returns>
    /// The C# keyword of a built-in type (<c>int</c>), <c>T</c> for a type parameter, otherwise the type's name
    /// without its namespace, with <c>T</c> appended when it is generic (<c>SerializableEnumT</c>).
    /// </returns>
    private static string GetConversionPageName(string target)
    {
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

    [GeneratedRegex(@"^(?<type>.+)\.op_(?<name>\w+)(\(.*\))?(~(?<target>.+))?$")]
    private static partial Regex OperatorUidRegex();

    [GeneratedRegex(@"^`+\d+$")]
    private static partial Regex TypeParameterRegex();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex GenericArgumentsRegex();

    [GeneratedRegex(@"`{2}\d")]
    private static partial Regex GenericHrefRegex();

    [GeneratedRegex(@"\*$")]
    private static partial Regex MethodHrefPointerRegex();

    [GeneratedRegex(@"\(.*\)")]
    private static partial Regex MethodHrefRegex();

    [GeneratedRegex(@"\.([a-z].*)$")]
    private static partial Regex PropertyHrefRegex();

    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordCharRegex();

    // A parameter list, then a conversion's return type, or a return type alone: `(A,B)~C`, `(A)`, `~C`.
    [GeneratedRegex(@"(\(.*\))?(~.*)?$")]
    private static partial Regex UnityDocsSignatureRegex();

    // The type parameters of a generic method: ``2 (a generic type has a single backtick).
    [GeneratedRegex(@"``\d+")]
    private static partial Regex MethodTypeParametersRegex();
}
