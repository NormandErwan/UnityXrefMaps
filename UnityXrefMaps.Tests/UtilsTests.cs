using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnityXrefMaps.Tests;

public class UtilsTests
{
    private const int RateLimitedRequestCount = 2;

    [Theory]
    [InlineData(RateLimitedRequestCount + 1, true)]
    [InlineData(RateLimitedRequestCount, false)]
    public async Task TestUriExists_RateLimited_RetriesUpToMaxAttempts(int maxAttempts, bool expected)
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

        bool exists = await Utils.TestUriExists(
            server.Url,
            maxAttempts,
            NullLogger.Instance,
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, exists);
        Assert.Equal(maxAttempts, server.RequestCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("UnityEngine.Object.html")]
    [InlineData("/UnityEngine.Object.html")]
    [InlineData("http://[bad")]
    public async Task TestUriExists_InvalidUri_ReturnsFalse(string? uri)
    {
        bool exists = await Utils.TestUriExists(
            uri,
            1,
            NullLogger.Instance,
            TestContext.Current.CancellationToken);

        Assert.False(exists);
    }

    [Fact]
    public async Task TestUriExists_Timeout_ReturnsFalse()
    {
        using var httpClient = new HttpClient(new HangingHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };

        bool exists = await Utils.TestUriExists(
            "http://127.0.0.1/",
            1,
            NullLogger.Instance,
            httpClient,
            TestContext.Current.CancellationToken);

        Assert.False(exists);
    }

    [Fact]
    public async Task TestUriExists_CallerCancellation_Throws()
    {
        using var httpClient = new HttpClient(new HangingHandler());
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Utils.TestUriExists(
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
