using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace UnityXrefMaps;

/// <summary>
/// Configures the console logger the commands write to.
/// </summary>
internal static class ConsoleLogging
{
    /// <summary>
    /// Environment variable that GitHub Actions sets to <c>true</c> on its runners.
    /// </summary>
    public const string GitHubActionsVariable = "GITHUB_ACTIONS";

    /// <summary>
    /// Adds the console logger, writing warnings and errors as annotations when running on GitHub Actions.
    /// </summary>
    /// <param name="builder">The logging builder to add the console logger to.</param>
    /// <param name="gitHubActions">
    /// The value of <see cref="GitHubActionsVariable"/>, <c>null</c> when it is not set. Only <c>true</c> (in lower
    /// case) selects <see cref="GitHubActionsConsoleFormatter"/>; any other value keeps the default console format.
    /// </param>
    public static void AddConsole(ILoggingBuilder builder, string? gitHubActions)
    {
        if (gitHubActions != "true")
        {
            builder.AddConsole();
            return;
        }

        builder.AddConsole(options => options.FormatterName = GitHubActionsConsoleFormatter.FormatterName);

        // Registered directly: AddConsoleFormatter binds its options to configuration, which is not AOT-compatible.
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ConsoleFormatter, GitHubActionsConsoleFormatter>());
    }
}
