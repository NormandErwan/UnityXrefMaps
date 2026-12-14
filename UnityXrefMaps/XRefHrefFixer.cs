using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// Builds the <see cref="XrefMapReference.Href"/> of the references of a DocFX xref map, the core of the tool. DocFX
/// generates an href that points to its own site layout; this class replaces it by the URL of the matching page of the
/// online documentation, whose <see cref="HrefLayout"/> depends on the kind of documentation: the Unity Scripting API
/// (the Unity repository), on docs.unity.com or on docs.unity3d.com, or the API site of a Unity package.
/// </summary>
/// <remarks>
/// The href is deduced from the <see cref="XrefMapReference.CommentId"/> only, never from the DocFX href, the name or
/// the uid of the reference. A comment id is <c>&lt;type&gt;:&lt;uid&gt;</c>, where the type is one of <c>N</c>
/// (namespace), <c>T</c> (type), <c>M</c> (method, constructor, operator), <c>P</c> (property, indexer), <c>F</c>
/// (field), <c>E</c> (event) or <c>Overload</c>.
/// </remarks>
internal static partial class XRefHrefFixer
{
    /// <summary>
    /// Returns the URL of the online documentation page of a reference.
    /// </summary>
    /// <param name="apiUrl">
    /// The root URL of the online API documentation, ending with a slash, e.g.
    /// <c>https://docs.unity.com/en-us/engine/6000.3/script-reference/</c> or
    /// <c>https://docs.unity3d.com/6000.0/Documentation/ScriptReference/</c> for Unity, whose host picks the URL layout, or
    /// <c>https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/</c> for a package.
    /// </param>
    /// <param name="xrefMapReference">The reference to build the href of; only its comment id is read.</param>
    /// <param name="hrefNamespacesToTrim">
    /// The namespaces the Unity Scripting API on docs.unity3d.com leaves out of its page names (e.g. <c>UnityEngine</c>).
    /// Ignored for docs.unity.com and for a package.
    /// </param>
    /// <param name="layout">The URL layout of <paramref name="apiUrl"/>, from <see cref="GetLayout"/>.</param>
    /// <param name="namespaces">
    /// The namespaces of the map, which tell a docs.unity.com href where the namespace of a uid ends. Ignored for the
    /// other URLs.
    /// </param>
    /// <returns>
    /// The absolute URL of the page, with an anchor for a package member. For Unity, a namespace, a type and a member
    /// each have their own page. For a package, a member has the page of its declaring type. <c>null</c> when the
    /// reference has no comment id of the form <c>&lt;type&gt;:&lt;uid&gt;</c>.
    /// </returns>
    /// <example>
    /// Unity on docs.unity.com, with an <paramref name="apiUrl"/> of
    /// <c>https://docs.unity.com/en-us/engine/6000.3/script-reference/</c>:
    /// <list type="table">
    /// <listheader><term>Comment id</term><description>Href</description></listheader>
    /// <item><term><c>N:UnityEngine.UIElements</c></term><description><c>.../script-reference/unityengine/uielements</c></description></item>
    /// <item>
    /// <term><c>M:UnityEngine.Vector3.op_Inequality(UnityEngine.Vector3,UnityEngine.Vector3)</c></term>
    /// <description><c>.../script-reference/unityengine/vector3/op-inequality</c></description>
    /// </item>
    /// </list>
    /// Unity on docs.unity3d.com, with <paramref name="hrefNamespacesToTrim"/> <c>["UnityEngine"]</c> and an <paramref name="apiUrl"/>
    /// of <c>https://docs.unity3d.com/6000.0/Documentation/ScriptReference/</c>:
    /// <list type="table">
    /// <listheader><term>Comment id</term><description>Href</description></listheader>
    /// <item><term><c>N:UnityEngine</c></term><description><c>.../ScriptReference/index.html</c></description></item>
    /// <item><term><c>T:UnityEngine.GameObject</c></term><description><c>.../ScriptReference/GameObject.html</c></description></item>
    /// <item>
    /// <term><c>M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])</c></term>
    /// <description><c>.../ScriptReference/TerrainData.SetHoles.html</c></description>
    /// </item>
    /// </list>
    /// Package, with an <paramref name="apiUrl"/> of
    /// <c>https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/</c>:
    /// <list type="table">
    /// <listheader><term>Comment id</term><description>Href</description></listheader>
    /// <item><term><c>N:UnityEngine.InputSystem</c></term><description><c>.../api/UnityEngine.InputSystem.html</c></description></item>
    /// <item>
    /// <term><c>M:UnityEngine.InputSystem.InputActionMap.#ctor(System.String)</c></term>
    /// <description><c>.../api/UnityEngine.InputSystem.InputActionMap.html#UnityEngine_InputSystem_InputActionMap__ctor_System_String_</c></description>
    /// </item>
    /// </list>
    /// </example>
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
    /// Returns the URL layout of <paramref name="apiUrl"/>: <see cref="HrefLayout.Package"/> when
    /// <paramref name="isPackage"/>, otherwise picked by its host.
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

    /// <summary>
    /// The host where Unity moved the Scripting API of its recent versions; the other versions stay on docs.unity3d.com,
    /// with another URL layout.
    /// </summary>
    private const string DocsUnityComHost = "docs.unity.com";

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

    /// <summary>
    /// Returns the href of a Unity Scripting API entry, following the page names of
    /// <c>docs.unity3d.com/&lt;version&gt;/Documentation/ScriptReference/</c>.
    /// </summary>
    /// <remarks>
    /// Unity has no page per namespace and no anchor: each member has its own page, named after the uid rewritten as
    /// follows, in this order:
    /// <list type="number">
    /// <item><description>A namespace (<c>N</c>) points to <c>index</c>, whatever its uid.</description></item>
    /// <item><description>A method that is an operator is renamed by <see cref="ReplaceOperatorName"/>.</description></item>
    /// <item>
    /// <description>
    /// Every namespace of <paramref name="hrefNamespacesToTrim"/>, followed by a dot, is removed wherever it appears in
    /// the uid, in the order given: <c>UnityEngine.Rendering.ShaderTagId</c> becomes <c>Rendering.ShaderTagId</c> with
    /// <c>["UnityEngine"]</c>. A namespace not listed stays in the page name, as <c>Unity.IntegerTime.DiscreteTime</c>.
    /// </description>
    /// </item>
    /// <item><description>A constructor <c>.#ctor</c> becomes <c>-ctor</c>.</description></item>
    /// <item>
    /// <description>
    /// The generic parameters of a method (<c>``0</c>) are removed and the backtick of a generic type
    /// (<c>List`1</c>) becomes an underscore (<c>List_1</c>).
    /// </description>
    /// </item>
    /// <item>
    /// <description>
    /// A trailing <c>*</c> (pointer parameter) and the parameter list <c>(...)</c> are removed, so that the overloads
    /// of a method share one page.
    /// </description>
    /// </item>
    /// <item>
    /// <description>
    /// For a field, method or property, the first member whose name starts with a lowercase letter is joined to its
    /// type with a dash instead of a dot, as Unity names the pages of its lowercase members, static or not
    /// (<c>Type-member</c>).
    /// </description>
    /// </item>
    /// </list>
    /// The result is appended to <paramref name="apiUrl"/>, followed by <c>.html</c>.
    /// </remarks>
    /// <param name="apiUrl">The root URL of the Unity Scripting API, ending with a slash.</param>
    /// <param name="type">The kind of entry: the comment id prefix.</param>
    /// <param name="uid">The uid of the entry, without the comment id prefix.</param>
    /// <param name="hrefNamespacesToTrim">The namespaces to remove from the page name.</param>
    /// <returns>The URL of the page, without an anchor.</returns>
    /// <example>
    /// <c>T:UnityEngine.GameObject</c> with <c>["UnityEngine"]</c> gives <c>{apiUrl}GameObject.html</c>;
    /// <c>M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])</c> gives
    /// <c>{apiUrl}TerrainData.SetHoles.html</c>.
    /// </example>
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

    /// <summary>
    /// Matches the uid of an operator: <c>type</c> is its declaring type, <c>name</c> its metadata name without
    /// <c>op_</c>, and <c>target</c> the return type of a conversion operator (after <c>~</c>), absent otherwise.
    /// </summary>
    [GeneratedRegex(@"^(?<type>.+)\.op_(?<name>\w+)(\(.*\))?(~(?<target>.+))?$")]
    private static partial Regex OperatorUidRegex();

    /// <summary>
    /// Matches a type parameter of a generic type or method, e.g. <c>`0</c> or <c>``0</c>.
    /// </summary>
    [GeneratedRegex(@"^`+\d+$")]
    private static partial Regex TypeParameterRegex();

    /// <summary>
    /// Matches an innermost generic argument list: <c>{System.Int32}</c> but not the outer braces of
    /// <c>{A{B}}</c>.
    /// </summary>
    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex GenericArgumentsRegex();

    /// <summary>
    /// Matches the generic parameter of a method, e.g. <c>``0</c>.
    /// </summary>
    [GeneratedRegex(@"`{2}\d")]
    private static partial Regex GenericHrefRegex();

    /// <summary>
    /// Matches the trailing <c>*</c> of a pointer.
    /// </summary>
    [GeneratedRegex(@"\*$")]
    private static partial Regex MethodHrefPointerRegex();

    /// <summary>
    /// Matches the parameter list of a method, from the first <c>(</c> to the last <c>)</c>.
    /// </summary>
    [GeneratedRegex(@"\(.*\)")]
    private static partial Regex MethodHrefRegex();

    /// <summary>
    /// Matches the first dot followed by a lowercase letter, up to the end: a member whose name starts with a
    /// lowercase letter, captured without its dot.
    /// </summary>
    [GeneratedRegex(@"\.([a-z].*)$")]
    private static partial Regex PropertyHrefRegex();

    /// <summary>
    /// Matches a character that is not a letter, a digit or an underscore; it becomes <c>_</c> in a package anchor.
    /// </summary>
    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordCharRegex();

    // A parameter list, then a conversion's return type, or a return type alone: `(A,B)~C`, `(A)`, `~C`.
    [GeneratedRegex(@"(\(.*\))?(~.*)?$")]
    private static partial Regex UnityDocsSignatureRegex();

    // The type parameters of a generic method: ``2 (a generic type has a single backtick).
    [GeneratedRegex(@"``\d+")]
    private static partial Regex MethodTypeParametersRegex();
}
