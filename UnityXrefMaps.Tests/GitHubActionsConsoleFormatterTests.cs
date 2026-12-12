using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace UnityXrefMaps.Tests;

public class GitHubActionsConsoleFormatterTests
{
    [Theory]
    [InlineData(LogLevel.Warning, "::warning::Invalid URL\n")]
    [InlineData(LogLevel.Error, "::error::Invalid URL\n")]
    [InlineData(LogLevel.Critical, "::error::Invalid URL\n")]
    public void Write_WarningOrError_WritesAnnotation(LogLevel logLevel, string expected)
    {
        Assert.Equal(expected, Format(logLevel, "Invalid URL"));
    }

    [Fact]
    public void Write_MultiLineMessage_WritesSingleEscapedAnnotation()
    {
        Assert.Equal("::error::first%0D%0Asecond%0A100%25\n", Format(LogLevel.Error, "first\r\nsecond\n100%"));
    }

    [Fact]
    public void Write_Exception_AppendsItToTheAnnotation()
    {
        string output = Format(LogLevel.Error, "Failed", new InvalidOperationException("boom"));

        Assert.StartsWith("::error::Failed%0ASystem.InvalidOperationException: boom", output, StringComparison.Ordinal);
        Assert.Single(output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Write_Information_WritesPlainLine()
    {
        Assert.Equal("info: Category[0]\n      Building\n", Format(LogLevel.Information, "Building"));
    }

    [Theory]
    [InlineData("true", GitHubActionsConsoleFormatter.FormatterName)]
    [InlineData(null, null)]
    [InlineData("false", null)]
    public void AddConsole_GitHubActionsVariable_SelectsFormatter(string? gitHubActions, string? expectedFormatterName)
    {
        using ServiceProvider serviceProvider = new ServiceCollection()
            .AddLogging(builder => ConsoleLogging.AddConsole(builder, gitHubActions))
            .BuildServiceProvider();

        ConsoleLoggerOptions options = serviceProvider.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;

        Assert.Equal(expectedFormatterName, options.FormatterName);
        Assert.Equal(
            expectedFormatterName is not null,
            serviceProvider.GetServices<ConsoleFormatter>().Any(formatter => formatter.Name == GitHubActionsConsoleFormatter.FormatterName));
    }

    private static string Format(LogLevel logLevel, string message, Exception? exception = null)
    {
        var formatter = new GitHubActionsConsoleFormatter();
        var entry = new LogEntry<string>(logLevel, "Category", new EventId(0), message, exception, (state, _) => state);
        using var writer = new StringWriter { NewLine = "\n" };

        formatter.Write(entry, null, writer);

        return writer.ToString();
    }
}
