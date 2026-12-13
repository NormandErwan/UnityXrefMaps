using System.CommandLine;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The <c>test</c> command: checks that the href of every reference of an xref map answers a success status.
/// </summary>
/// <remarks>
/// Each href is requested with <see cref="Utils.TestUriExists(string?, int, ILogger, CancellationToken)"/>; an
/// invalid one is logged as a warning and does not stop the others. The exit code is 0 when all hrefs are valid, 1
/// when one is not or when the map holds no reference.
/// </remarks>
internal sealed class TestCommand : Command
{
    /// <summary>
    /// Creates the command, its options and its action.
    /// </summary>
    /// <param name="loggerFactory">The factory of the loggers of the command and of the services it uses.</param>
    public TestCommand(ILoggerFactory loggerFactory) : base("test", $"Check that the links in the {Constants.DefaultXrefMapFileName} file are valid.")
    {
        Option<string> xrefPathOption = new("--xrefPath")
        {
            Description = $"The path to the {Constants.DefaultXrefMapFileName} file.",
            Required = true
        };

        Option<int> maxAttemptsOption = new("--maxAttempts")
        {
            Description = "The maximum number of requests sent for a link when the server answers 429 or 503.",
            DefaultValueFactory = _ => Constants.DefaultMaxAttempts
        };

        maxAttemptsOption.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() < 1)
            {
                result.AddError("--maxAttempts must be at least 1.");
            }
        });

        Options.Add(xrefPathOption);
        Options.Add(maxAttemptsOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            bool result = true;

            XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

            ILogger logger = loggerFactory.CreateLogger<TestCommand>();

            string xrefPath = parseResult.GetRequiredValue(xrefPathOption);
            int maxAttempts = parseResult.GetValue(maxAttemptsOption);

            XrefMap xrefMap;

            try
            {
                xrefMap = await xrefMapService.Load(xrefPath, cancellationToken);
            }
            catch (InvalidDataException e)
            {
                logger.LogError("Error: {Reason}", e.Message);

                return 1;
            }

            foreach (XrefMapReference reference in xrefMap.References)
            {
                if (!await Utils.TestUriExists(reference.Href, maxAttempts, logger, cancellationToken))
                {
                    result = false;

                    if (logger.IsEnabled(LogLevel.Warning))
                    {
                        logger.LogWarning("Invalid URL {Href} for {Uid} uid", reference.Href, reference.Uid);
                    }
                }
            }

            return result ? 0 : 1;
        });
    }
}
