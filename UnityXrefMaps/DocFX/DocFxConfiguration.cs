using System.Text.Json.Serialization;

namespace UnityXrefMaps.DocFX;

/// <summary>
/// The part of a DocFX configuration file (<c>docfx.json</c>) the tool reads. Any other key is ignored.
/// </summary>
/// <seealso href="https://github.com/dotnet/docfx/blob/main/src/Docfx.App/Config/DocfxConfig.cs"/>
public class DocFxConfiguration
{
    /// <summary>
    /// Gets or sets the <c>build</c> section, <c>null</c> when the file has none.
    /// </summary>
    [JsonPropertyName("build")]
    public DocFxConfigurationBuild? Build { get; set; }
}
