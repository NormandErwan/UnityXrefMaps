using System.Text.Json.Serialization;

namespace UnityXrefMaps.DocFX;

/// <summary>
/// The <c>build</c> section of a DocFX configuration file: only the output folder is read.
/// </summary>
/// <seealso href="https://github.com/dotnet/docfx/blob/main/src/Docfx.App/Config/BuildJsonConfig.cs"/>
public class DocFxConfigurationBuild
{
    /// <summary>
    /// Gets or sets the <c>dest</c> key: the folder, relative to the configuration file, where DocFX writes the site
    /// and its <c>xrefmap.yml</c>. <c>null</c> when absent, which the <c>build</c> command rejects.
    /// </summary>
    [JsonPropertyName("dest")]
    public string? Destination { get; set; }
}
