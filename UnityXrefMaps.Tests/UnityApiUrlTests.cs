namespace UnityXrefMaps.Tests;

public sealed class UnityApiUrlTests
{
    [Theory]
    [InlineData("5.6")]
    [InlineData("2017.4")]
    [InlineData("2022.3")]
    [InlineData("2023.2")]
    [InlineData("6000.1")]
    [InlineData("6000.2")]
    [InlineData("6000.4")]
    public void GetDefault_VersionOnDocsUnity3d_ReturnsTheLegacyUrlAndTrimsNamespaces(string shortVersion)
    {
        (string apiUrl, string[] trimNamespaces) = UnityApiUrl.GetDefault(shortVersion);

        Assert.Equal("https://docs.unity3d.com/{0}/Documentation/ScriptReference/", apiUrl);
        Assert.Equal(["UnityEditor", "UnityEngine"], trimNamespaces);
    }

    [Theory]
    [InlineData("6000.0")]
    [InlineData("6000.3")]
    [InlineData("6000.5")]
    [InlineData("6000.7")]
    [InlineData("6001.0")]
    public void GetDefault_VersionOnDocsUnityCom_ReturnsTheDocsUnityComUrl(string shortVersion)
    {
        (string apiUrl, string[] trimNamespaces) = UnityApiUrl.GetDefault(shortVersion);

        Assert.Equal("https://docs.unity.com/en-us/engine/{0}/script-reference/", apiUrl);
        Assert.Empty(trimNamespaces);
    }
}
