using YamlDotNet.Serialization;

namespace UnityXrefMaps;

/// <summary>
/// Represents a DocFX xref map file (<c>### YamlMime:XRefMap</c>), as read from and written to YAML: the list of
/// references a DocFX site exposes to the sites that link to it.
/// </summary>
public sealed class XrefMap
{
    /// <summary>
    /// Gets or sets the DocFX <c>sorted</c> flag, which tells if <see cref="References"/> is sorted by uid.
    /// <c>false</c> when the key is absent. Read and written back as is, the tool does not use it.
    /// </summary>
    [YamlMember(Alias = "sorted")]
    public bool Sorted { get; set; }

    /// <summary>
    /// Gets or sets the references of the map. Empty when the key is absent; the map reader rejects a file without any.
    /// </summary>
    [YamlMember(Alias = "references")]
    public XrefMapReference[] References { get; set; } = [];
}
