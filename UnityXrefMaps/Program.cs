using System.CommandLine;
using Microsoft.Extensions.Logging;
using UnityXrefMaps;
using UnityXrefMaps.Commands;

// Entry point of the tool: the root command is `build` (no subcommand name), with `test` and `versions` as subcommands.
// The exit code is the one of the invoked command: 0 on success, 1 when it reports a failure.

// Disposed before the process exits: the console logger writes from a background queue, which disposal flushes.
using ILoggerFactory factory = LoggerFactory.Create(builder =>
{
    ConsoleLogging.AddConsole(builder, Environment.GetEnvironmentVariable(ConsoleLogging.GitHubActionsVariable));
});

RootCommand rootCommand = new BuildCommand(factory);
rootCommand.Subcommands.Add(new TestCommand(factory));
rootCommand.Subcommands.Add(new VersionsCommand(factory));

return await rootCommand.Parse(args).InvokeAsync();
