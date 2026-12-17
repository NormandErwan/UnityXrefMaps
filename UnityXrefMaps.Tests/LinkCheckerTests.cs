using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;

namespace UnityXrefMaps.Tests;

public class UtilsTests
{
    private const int RateLimitedRequestCount = 2;

    // A string: UriStatus is internal, a public test method cannot take it.
    [Theory]
    [InlineData(RateLimitedRequestCount + 1, "Valid")]
    [InlineData(RateLimitedRequestCount, "Invalid")]
    public async Task CheckUri_RateLimited_RetriesUpToMaxAttempts(int maxAttempts, string expected)
    {
        // Answers 429 (Retry-After: 0) RateLimitedRequestCount times, then 200.
        await using var server = new LocalHttpServer((response, requestNumber) =>
        {
            if (requestNumber <= RateLimitedRequestCount)
            {
                response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                response.Headers.Add("Retry-After", "0");
            }
        });

        UriStatus status = await Utils.CheckUri(
            server.Url,
            maxAttempts,
            NullLogger.Instance,
            TestContext.Current.CancellationToken);

        Assert.Equal(Enum.Parse<UriStatus>(expected), status);
        Assert.Equal(maxAttempts, server.RequestCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "Valid")]
    [InlineData(HttpStatusCode.MovedPermanently, "Redirected")]
    [InlineData(HttpStatusCode.Found, "Redirected")]
    [InlineData(HttpStatusCode.NotFound, "Invalid")]
    [InlineData(HttpStatusCode.InternalServerError, "Invalid")]
    public async Task CheckUri_StatusCode_IsClassified(HttpStatusCode statusCode, string expected)
    {
        // The redirection targets the server itself, which answers 200 to it: following it would give Valid.
        await using var server = new LocalHttpServer((response, requestNumber) =>
        {
            if (requestNumber == 1)
            {
                response.StatusCode = (int)statusCode;
                response.RedirectLocation = "/target";
            }
        });

        var logger = new FakeLogger();

        UriStatus status = await Utils.CheckUri(server.Url, 1, logger, TestContext.Current.CancellationToken);

        Assert.Equal(Enum.Parse<UriStatus>(expected), status);
        Assert.Equal(1, server.RequestCount);

        if (status == UriStatus.Redirected)
        {
            FakeLogRecord warning = Assert.Single(logger.Collector.GetSnapshot());
            Assert.Equal(LogLevel.Warning, warning.Level);
            Assert.Contains(server.Url + "target", warning.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("UnityEngine.Object.html")]
    [InlineData("/UnityEngine.Object.html")]
    [InlineData("http://[bad")]
    public async Task CheckUri_InvalidUri_ReturnsInvalid(string? uri)
    {
        UriStatus status = await Utils.CheckUri(
            uri,
            1,
            NullLogger.Instance,
            TestContext.Current.CancellationToken);

        Assert.Equal(UriStatus.Invalid, status);
    }

    [Fact]
    public async Task CheckUri_Timeout_ReturnsInvalid()
    {
        using var httpClient = new HttpClient(new HangingHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };

        UriStatus status = await Utils.CheckUri(
            "http://127.0.0.1/",
            1,
            NullLogger.Instance,
            httpClient,
            TestContext.Current.CancellationToken);

        Assert.Equal(UriStatus.Invalid, status);
    }

    [Fact]
    public async Task CheckUri_CallerCancellation_Throws()
    {
        using var httpClient = new HttpClient(new HangingHandler());
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Utils.CheckUri(
            "http://127.0.0.1/",
            1,
            NullLogger.Instance,
            httpClient,
            cts.Token));
    }

    /// <summary>
    /// Never answers until the request is cancelled.
    /// </summary>
    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);

            throw new InvalidOperationException();
        }
    }
}

/// <summary>
/// Changes the current directory, so it must not run alongside the tests that resolve relative paths.
/// </summary>
[CollectionDefinition(DisableParallelization = true)]
public sealed class CurrentDirectoryChanging;

[Collection(typeof(CurrentDirectoryChanging))]
public class UtilsCurrentDirectoryTests
{
    [Fact]
    public async Task CopyFile_DestinationWithoutDirectory_CopiesIntoCurrentDirectory()
    {
        // `--xrefMapsPath xrefmap.yml` gives a destination without a directory: Path.GetDirectoryName returns "".
        string currentDirectoryPath = Environment.CurrentDirectory;
        string tempDirectoryPath = TestRepository.NewTempPath();
        string sourcePath = Path.GetTempFileName();
        string destPath = Guid.NewGuid() + ".yml";

        try
        {
            // A temp current directory, so the copy leaves no file in the working directory of the test run.
            Directory.CreateDirectory(tempDirectoryPath);
            Environment.CurrentDirectory = tempDirectoryPath;

            await File.WriteAllTextAsync(sourcePath, "content", TestContext.Current.CancellationToken);

            await Utils.CopyFile(sourcePath, destPath, TestContext.Current.CancellationToken);

            Assert.Equal("content", await File.ReadAllTextAsync(Path.Combine(tempDirectoryPath, destPath), TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.CurrentDirectory = currentDirectoryPath;
            File.Delete(sourcePath);
            TestRepository.Delete(tempDirectoryPath);
        }
    }
}
