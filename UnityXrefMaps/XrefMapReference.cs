using YamlDotNet.Serialization;

namespace UnityXrefMaps;

/// <summary>
/// Represents a reference item on a <see cref="XrefMap"/>: one documented API entry (namespace, type or member) and
/// where its documentation page is. Each property maps to the YAML key of the same name in the xref map, and is
/// <c>null</c> when the key is absent. Only <see cref="Href"/> is changed by the tool, see <see cref="XRefHrefFixer"/>.
/// </summary>
public sealed class XrefMapReference
{
    /// <summary>
    /// Gets or sets the unique identifier of the entry, e.g. <c>UnityEngine.GameObject</c>.
    /// </summary>
    [YamlMember(Alias = "uid")]
    public string? Uid { get; set; }

    /// <summary>
    /// Gets or sets the short display name in C#, e.g. <c>SetHoles(int, int, bool[,])</c>.
    /// </summary>
    [YamlMember(Alias = "name")]
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the short display name in Visual Basic.
    /// </summary>
    [YamlMember(Alias = "name.vb")]
    public string? NameVb { get; set; }

    /// <summary>
    /// Gets or sets the URL of the documentation page of the entry. It is replaced by the href built from
    /// <see cref="CommentId"/> by <see cref="XRefHrefFixer.Fix"/>.
    /// </summary>
    [YamlMember(Alias = "href")]
    public string? Href { get; set; }

    /// <summary>
    /// Gets or sets the XML documentation comment id, <c>&lt;type&gt;:&lt;uid&gt;</c> with a type of <c>N</c>, <c>T</c>,
    /// <c>M</c>, <c>P</c>, <c>F</c>, <c>E</c> or <c>Overload</c>, e.g. <c>T:UnityEngine.GameObject</c>. The href is
    /// built from it.
    /// </summary>
    [YamlMember(Alias = "commentId")]
    public string? CommentId { get; set; }

    /// <summary>
    /// Gets or sets the <c>isSpec</c> value DocFX writes for a specialization of a generic type or method (its
    /// <c>true</c> flag, kept as text). Read and written back as is, the tool does not use it.
    /// </summary>
    [YamlMember(Alias = "isSpec")]
    public string? IsSpec { get; set; }

    /// <summary>
    /// Gets or sets the full name of the entry in C#, with its namespace.
    /// </summary>
    [YamlMember(Alias = "fullName")]
    public string? FullName { get; set; }

    /// <summary>
    /// Gets or sets the full name of the entry in Visual Basic.
    /// </summary>
    [YamlMember(Alias = "fullName.vb")]
    public string? FullNameVb { get; set; }

    /// <summary>
    /// Gets or sets the name of the entry prefixed by its declaring type in C#, e.g. <c>TerrainData.SetHoles(int, int, bool[,])</c>.
    /// </summary>
    [YamlMember(Alias = "nameWithType")]
    public string? NameWithType { get; set; }

    /// <summary>
    /// Gets or sets the name of the entry prefixed by its declaring type in Visual Basic.
    /// </summary>
    [YamlMember(Alias = "nameWithType.vb")]
    public string? NameWithTypeVb { get; set; }

    /// <summary>
    /// Gets if an href can be built for this <see cref="XrefMapReference"/>: <c>true</c> when it has a
    /// <see cref="CommentId"/> that is not an <c>Overload:</c> one. An overload group has no page of its own, its
    /// members each have one.
    /// </summary>
    [YamlIgnore]
    public bool IsValid => CommentId is not null && !CommentId.Contains("Overload:");
}
