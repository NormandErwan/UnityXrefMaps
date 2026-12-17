using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// Reads a data file shipped in the tool as an embedded resource, which an option may replace by a file on disk:
/// <c>endOfSupport.json</c> and <c>requiredLinks.json</c>.
/// </summary>
internal static class ShippedFile
{
    /// <summary>
    /// Opens the embedded resource named <paramref name="fileName"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tool has no such embedded resource.</exception>
    public static Stream Open(string fileName) =>
        typeof(ShippedFile).Assembly.GetManifestResourceStream(fileName)
            ?? throw new InvalidOperationException($"The tool has no embedded '{fileName}'");

    /// <summary>
    /// Loads <paramref name="filePath"/>, or the shipped <paramref name="fileName"/> when it is <c>null</c>, with
    /// <paramref name="load"/>. A failure is logged as an error naming the file by its <paramref name="description"/>
    /// (<c>end of support</c>).
    /// </summary>
    /// <returns>
    /// <c>true</c> when the file was loaded. <c>false</c> when it cannot be read (missing, access denied), is not
    /// valid JSON or is rejected by <paramref name="load"/>; any other exception is not caught.
    /// </returns>
    public static bool TryLoad<T>(string? filePath, string fileName, string description, Func<Stream, T> load, ILogger logger,
        [NotNullWhen(true)] out T? value)
        where T : class
    {
        try
        {
            using Stream stream = filePath is null ? Open(fileName) : File.OpenRead(filePath);

            value = load(stream);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            logger.LogError("Error: cannot read the {Description} file '{FilePath}': {Reason}", description, filePath ?? fileName, exception.Message);

            value = null;

            return false;
        }
    }
}
