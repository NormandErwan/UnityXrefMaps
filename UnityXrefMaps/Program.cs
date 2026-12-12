using System.CommandLine;
using Microsoft.Extensions.Logging;
using UnityXrefMaps;
using UnityXrefMaps.Commands;

ILoggerFactory factory = LoggerFactory.Create(builder =>
{
    Logging.AddConsole(builder, Environment.GetEnvironmentVariable(Logging.GitHubActionsVariable));
});

RootCommand rootCommand = new BuildCommand(factory);
rootCommand.Subcommands.Add(new TestCommand(factory));

return await rootCommand.Parse(args).InvokeAsync();
