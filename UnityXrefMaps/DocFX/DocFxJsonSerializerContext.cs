using System.Text.Json.Serialization;

namespace UnityXrefMaps.DocFX;

/// <summary>
/// The source-generated JSON metadata that reads a <see cref="DocFxConfiguration"/> without reflection, as required
/// by Native AOT.
/// </summary>
[JsonSerializable(typeof(DocFxConfiguration))]
internal partial class DocFxJsonSerializerContext : JsonSerializerContext
{
}
