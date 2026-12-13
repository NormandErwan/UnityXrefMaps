using System.CommandLine;
using Microsoft.Extensions.Logging;
using UnityXrefMaps;
using UnityXrefMaps.Commands;

ILoggerFactory factory = LoggerFactory.Create(builder =>
{
    ConsoleLogging.AddConsole(builder, Environment.GetEnvironmentVariable(ConsoleLogging.GitHubActionsVariable));
});

RootCommand rootCommand = new BuildCommand(factory);
rootCommand.Subcommands.Add(new TestCommand(factory));
rootCommand.Subcommands.Add(new VersionsCommand(factory));

return await rootCommand.Parse(args).InvokeAsync();
