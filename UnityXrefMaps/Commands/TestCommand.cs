using System.CommandLine;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The <c>test</c> command: checks that the href of every reference of an xref map, or of a sample of them, answers a
/// success status.
/// </summary>
/// <remarks>
/// Each href is requested once with <see cref="Utils.CheckUri(string?, int, ILogger, CancellationToken)"/>; an
/// invalid one is logged as a warning and does not stop the others, a redirected one is logged as a warning only. The
/// exit code is 0 when no href is invalid, 1 when one is or when the map holds no reference.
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

        Option<int?> sampleOption = new("--sample")
        {
            Description = "Check only up to this number of references of each comment id type (N, T, M, P, F, E), spread over the map, plus every operator. Without it, every reference is checked."
        };

        sampleOption.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int?>() < 1)
            {
                result.AddError("--sample must be at least 1.");
            }
        });

        Options.Add(xrefPathOption);
        Options.Add(maxAttemptsOption);
        Options.Add(sampleOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

            ILogger logger = loggerFactory.CreateLogger<TestCommand>();

            string xrefPath = parseResult.GetRequiredValue(xrefPathOption);
            int maxAttempts = parseResult.GetValue(maxAttemptsOption);
            int? sample = parseResult.GetValue(sampleOption);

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

            IReadOnlyList<XrefMapReference> references = sample is int size ? Sample(xrefMap.References, size) : xrefMap.References;

            // Overloads and operators often share a page: each href is requested once.
            Dictionary<string, UriStatus> statuses = [];

            foreach (XrefMapReference reference in references)
            {
                string href = reference.Href ?? "";

                if (!statuses.TryGetValue(href, out UriStatus status))
                {
                    status = await Utils.CheckUri(reference.Href, maxAttempts, logger, cancellationToken);
                    statuses[href] = status;
                }

                if (status == UriStatus.Invalid)
                {
                    logger.LogWarning("Invalid URL {Href} for {Uid} uid", reference.Href, reference.Uid);
                }
            }

            int invalidCount = statuses.Values.Count(status => status == UriStatus.Invalid);

            logger.LogInformation(
                "{ReferenceCount} of {TotalCount} references checked, {LinkCount} links: {InvalidCount} invalid, {RedirectedCount} redirected",
                references.Count,
                xrefMap.References.Length,
                statuses.Count,
                invalidCount,
                statuses.Values.Count(status => status == UriStatus.Redirected));

            return invalidCount == 0 ? 0 : 1;
        });
    }

    /// <summary>
    /// Selects up to <paramref name="size"/> references of each comment id type, evenly spaced in the map, plus every
    /// operator.
    /// </summary>
    /// <remarks>
    /// Evenly spaced rather than random: a map is sorted by uid, so the sample spans its namespaces, and a failing run
    /// checks the same links again. Operators are all kept: their pages follow the most specific naming rules.
    /// </remarks>
    internal static List<XrefMapReference> Sample(IReadOnlyList<XrefMapReference> references, int size)
    {
        static bool IsOperator(XrefMapReference reference) =>
            reference.CommentId?.StartsWith("M:", StringComparison.Ordinal) == true
            && reference.CommentId.Contains(".op_", StringComparison.Ordinal);

        List<XrefMapReference> sample = [.. references.Where(IsOperator)];

        foreach (IGrouping<string, XrefMapReference> group in references
            .Where(reference => !IsOperator(reference))
            .GroupBy(reference => reference.CommentId?.Split(':')[0] ?? ""))
        {
            XrefMapReference[] typeReferences = [.. group];
            int count = Math.Min(size, typeReferences.Length);

            for (int i = 0; i < count; i++)
            {
                sample.Add(typeReferences[(int)((long)i * typeReferences.Length / count)]);
            }
        }

        return sample;
    }
}
