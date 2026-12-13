using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The <c>--endOfSupportFilePath</c> option, shared by <see cref="BuildCommand"/> and <see cref="VersionsCommand"/> so
/// that both skip the same versions.
/// </summary>
internal static class EndOfSupportOption
{
    /// <param name="usage">A sentence appended to the description, telling when the command reads the file.</param>
    public static Option<string?> Create(string? usage = null)
    {
        string description = "The JSON file of the end of support date of each major.minor version, of the Unity editor " +
            "and of Unity packages: a version is skipped from its date on, a version absent from the file is kept. " +
            $"If not set, the {EndOfSupport.DefaultFileName} shipped with the tool is used.";

        return new Option<string?>("--endOfSupportFilePath")
        {
            Description = usage is null ? description : $"{description} {usage}"
        };
    }

    /// <summary>
    /// Loads <paramref name="filePath"/>, or the shipped file when it is <c>null</c>. A failure is logged as an error.
    /// </summary>
    /// <returns><c>true</c> when the file was loaded.</returns>
    public static bool TryLoad(string? filePath, ILogger logger, [NotNullWhen(true)] out EndOfSupport? endOfSupport)
    {
        try
        {
            if (filePath is null)
            {
                endOfSupport = EndOfSupport.LoadDefault();
            }
            else
            {
                using Stream stream = File.OpenRead(filePath);

                endOfSupport = EndOfSupport.Load(stream);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError("Error: cannot read the end of support file '{FilePath}': {Reason}", filePath ?? EndOfSupport.DefaultFileName, exception.Message);
            }

            endOfSupport = null;

            return false;
        }
    }
}
