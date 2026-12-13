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

    /// <summary>
    /// Creates the formatter, selectable by <see cref="FormatterName"/>.
    /// </summary>
    public GitHubActionsConsoleFormatter() : base(FormatterName)
    {
    }

    /// <summary>
    /// Writes a log entry. A warning becomes <c>::warning::&lt;message&gt;</c>, an error or critical
    /// <c>::error::&lt;message&gt;</c> (newlines and <c>%</c> escaped, so the annotation stays on one line); any other
    /// level is written in the layout of the default console formatter. An exception is appended to the message. An
    /// entry with neither a message nor an exception writes nothing.
    /// </summary>
    /// <param name="logEntry">The entry to write.</param>
    /// <param name="scopeProvider">The log scopes, not written by this formatter.</param>
    /// <param name="textWriter">The writer of the console logger.</param>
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

    /// <summary>
    /// Returns the four-letter prefix the default console formatter gives a log level, e.g. <c>warn</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The level is <see cref="LogLevel.None"/> or not a defined one.</exception>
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
