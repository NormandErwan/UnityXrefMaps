using Microsoft.Extensions.Logging;

namespace UnityXrefMaps;

/// <summary>
/// The result of <see cref="LinkChecker.CheckUri(string?, int, ILogger, CancellationToken)"/>.
/// </summary>
internal enum UriStatus
{
    /// <summary>The server answered a status in the range 200-299.</summary>
    Valid,

    /// <summary>The server answered a status in the range 300-399: the link works only through a redirection.</summary>
    Redirected,

    /// <summary>The URI is invalid, the request failed, or the server answered another status, e.g. 404.</summary>
    Invalid,
}
