using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace UnityXrefMaps.Commands;

/// <summary>
/// The <c>test</c> command: checks that the href of every reference of an xref map, or of its required links only,
/// answers a success status.
/// </summary>
/// <remarks>
/// Each href is requested once with <see cref="Utils.CheckUri(string?, int, ILogger, CancellationToken)"/>; an
/// invalid one is logged as a warning and does not stop the others, a redirected one is logged as a warning only. The
/// exit code is 0 when no href is invalid, 1 when one is, when the map holds no reference, or when it holds none of
/// the required links.
/// </remarks>
internal sealed class TestCommand : Command
{
    /// <summary>
    /// Creates the command, its options and its action.
    /// </summary>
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

        Option<bool> requiredLinksOption = new("--requiredLinks")
        {
            Description = $"Check only the required links: one documented member per rule that builds an href, listed in the {RequiredLinks.DefaultFileName} shipped with the tool. A required link absent from the map is skipped. Without it, every reference is checked."
        };

        Option<string?> requiredLinksFilePathOption = new("--requiredLinksFilePath")
        {
            Description = $"The JSON file of the required links, replacing the {RequiredLinks.DefaultFileName} shipped with the tool; implies --requiredLinks."
        };

        Options.Add(xrefPathOption);
        Options.Add(maxAttemptsOption);
        Options.Add(requiredLinksOption);
        Options.Add(requiredLinksFilePathOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

            ILogger logger = loggerFactory.CreateLogger<TestCommand>();

            string xrefPath = parseResult.GetRequiredValue(xrefPathOption);
            int maxAttempts = parseResult.GetValue(maxAttemptsOption);
            string? requiredLinksFilePath = parseResult.GetValue(requiredLinksFilePathOption);
            bool checkRequiredLinks = parseResult.GetValue(requiredLinksOption) || requiredLinksFilePath is not null;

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

            IReadOnlyList<XrefMapReference> references = xrefMap.References;

            if (checkRequiredLinks)
            {
                if (!TryLoadRequiredLinks(requiredLinksFilePath, logger, out RequiredLinks? requiredLinks))
                {
                    return 1;
                }

                references = SelectRequired(xrefMap.References, requiredLinks, logger);

                if (references.Count == 0)
                {
                    logger.LogError("Error: the map '{XrefPath}' holds none of the required links", xrefPath);

                    return 1;
                }
            }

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
    /// Loads <paramref name="filePath"/>, or the shipped file when it is <c>null</c>. A failure is logged as an error.
    /// </summary>
    /// <returns><c>true</c> when the file was loaded.</returns>
    private static bool TryLoadRequiredLinks(string? filePath, ILogger logger, [NotNullWhen(true)] out RequiredLinks? requiredLinks)
    {
        try
        {
            if (filePath is null)
            {
                requiredLinks = RequiredLinks.LoadDefault();
            }
            else
            {
                using Stream stream = File.OpenRead(filePath);

                requiredLinks = RequiredLinks.Load(stream);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            logger.LogError("Error: cannot read the required links file '{FilePath}': {Reason}", filePath ?? RequiredLinks.DefaultFileName, exception.Message);

            requiredLinks = null;

            return false;
        }
    }

    /// <summary>
    /// Returns the references of the required links, in the map's order. The required links absent from the map, e.g.
    /// a type newer than its version, are logged and skipped.
    /// </summary>
    internal static List<XrefMapReference> SelectRequired(IReadOnlyList<XrefMapReference> references, RequiredLinks requiredLinks, ILogger logger)
    {
        HashSet<string> uids = [.. requiredLinks.Links.Select(link => link.Uid)];

        List<XrefMapReference> selected = [.. references.Where(reference => reference.Uid is not null && uids.Contains(reference.Uid))];

        string[] absentUids = [.. uids.Except(selected.Select(reference => reference.Uid!))];

        if (absentUids.Length > 0)
        {
            logger.LogInformation("{AbsentCount} required links absent from the map, skipped: {AbsentUids}", absentUids.Length, string.Join(", ", absentUids));
        }

        return selected;
    }
}
