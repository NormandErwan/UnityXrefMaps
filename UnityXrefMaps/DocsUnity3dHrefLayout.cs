using System.Text.RegularExpressions;

namespace UnityXrefMaps;

/// <summary>
/// docs.unity3d.com: no namespace page (<c>index</c>) and no anchor, one <c>.html</c> page per member, overloads
/// sharing one. A member whose name starts with a lowercase letter is joined to its type with a dash
/// (<c>Type-member</c>), as Unity names those pages.
/// </summary>
/// <param name="apiUrl">The root URL of the documentation, formatted with the version and ending with a slash.</param>
/// <param name="hrefNamespacesToTrim">The namespaces docs.unity3d.com omits from its page names.</param>
/// <param name="shortVersion">The <c>major.minor</c> Unity version of the documentation; <c>null</c> when unknown.</param>
internal sealed partial class DocsUnity3dHrefLayout(string apiUrl, IEnumerable<string> hrefNamespacesToTrim, string? shortVersion = null)
    : HrefLayout(apiUrl)
{
    private readonly bool _unnamedExplicitConversionPages = HasUnnamedExplicitConversionPages(shortVersion);

    protected override string GetHref(string type, string uid)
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
                "M" => ReplaceOperatorName(uid, _unnamedExplicitConversionPages),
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

        return ApiUrl + href + ".html";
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
    /// <c>Namespace.Type.operator_ne</c>. When <c>unnamedExplicitConversionPages</c>, an explicit conversion page is
    /// <c>operator_</c> alone.
    /// </summary>
    private static string ReplaceOperatorName(string uid, bool unnamedExplicitConversionPages)
    {
        Match match = OperatorUidRegex().Match(uid);

        if (!match.Success)
        {
            return uid;
        }

        string name = match.Groups["name"].Value;
        Group target = match.Groups["target"];

        string pageName = (target.Success, name) switch
        {
            (true, "Explicit") when unnamedExplicitConversionPages => string.Empty,
            (true, "Implicit") => GetConversionPageName(match.Groups["parameter"].Value),
            (true, _) => GetConversionPageName(target.Value),
            _ => s_unityOperatorNames.GetValueOrDefault(name, name),
        };

        return $"{match.Groups["type"].Value}.operator_{pageName}";
    }

    /// <summary>
    /// Returns whether Unity names the page of an explicit conversion <c>operator_</c> alone
    /// (<c>Vector2Int-operator_</c>), as it does up to 2022.1, 2021.3 excepted: checked online on 2026-12-17 for the
    /// conversions of <c>Vector2Int</c> and <c>Vector3Int</c> in 2018.3, 2020.3, 2021.2, 2021.3, 2022.1 and 2022.2.
    /// </summary>
    private static bool HasUnnamedExplicitConversionPages(string? shortVersion) =>
        Version.TryParse(shortVersion, out Version? version)
        && version < new Version(2022, 2)
        && version != new Version(2021, 3);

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
}
