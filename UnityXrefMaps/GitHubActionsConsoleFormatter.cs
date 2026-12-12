using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace UnityXrefMaps;

/// <summary>
/// Writes warnings and errors as GitHub Actions workflow commands, so they show as annotations on the run summary.
/// </summary>
/// <remarks>
/// GitHub Actions shows at most 10 warning and 10 error annotations per step; every line still stays in the log.
/// See https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-commands.
/// </remarks>
internal sealed class GitHubActionsConsoleFormatter : ConsoleFormatter
{
    /// <summary>
    /// Name under which the formatter is registered and selected.
    /// </summary>
    public const string FormatterName = "githubActions";

    /// <summary>
    /// Indentation of a message under its header line, as the default console formatter does.
    /// </summary>
    private const string MessagePadding = "      ";

    public GitHubActionsConsoleFormatter() : base(FormatterName)
    {
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        string? message = logEntry.Formatter?.Invoke(logEntry.State, logEntry.Exception);

        if (message is null && logEntry.Exception is null)
        {
            return;
        }

        if (logEntry.Exception is not null)
        {
            message = string.IsNullOrEmpty(message)
                ? logEntry.Exception.ToString()
                : message + "\n" + logEntry.Exception;
        }

        string? command = GetCommand(logEntry.LogLevel);

        if (command is null)
        {
            WritePlain(logEntry.LogLevel, logEntry.Category, logEntry.EventId, message!, textWriter);
        }
        else
        {
            textWriter.WriteLine($"::{command}::{EscapeData(message!)}");
        }
    }

    /// <summary>
    /// Returns the workflow command of a log level, or <see langword="null"/> when the level gets no annotation.
    /// </summary>
    private static string? GetCommand(LogLevel logLevel) => logLevel switch
    {
        LogLevel.Warning => "warning",
        LogLevel.Error or LogLevel.Critical => "error",
        _ => null,
    };

    /// <summary>
    /// Escapes a workflow command message, as the actions/toolkit's <c>escapeData</c> does, so that it stays on one line.
    /// </summary>
    private static string EscapeData(string message) => message
        .Replace("%", "%25", StringComparison.Ordinal)
        .Replace("\r", "%0D", StringComparison.Ordinal)
        .Replace("\n", "%0A", StringComparison.Ordinal);

    /// <summary>
    /// Writes a log in the layout of the default console formatter: a header line, then the indented message.
    /// </summary>
    private static void WritePlain(LogLevel logLevel, string category, EventId eventId, string message, TextWriter textWriter)
    {
        textWriter.WriteLine($"{GetLevelPrefix(logLevel)}: {category}[{eventId.Id}]");

        foreach (string line in message.ReplaceLineEndings("\n").Split('\n'))
        {
            textWriter.WriteLine(MessagePadding + line);
        }
    }

    private static string GetLevelPrefix(LogLevel logLevel) => logLevel switch
    {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical => "crit",
        _ => throw new ArgumentOutOfRangeException(nameof(logLevel), logLevel, null),
    };
}
