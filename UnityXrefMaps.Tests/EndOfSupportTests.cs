using System.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnityXrefMaps.Tests;

public sealed class EndOfSupportTests
{
    private const string InputSystemApiUrl = "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/";

    private static readonly DateOnly Today = new(2026, 12, 13);

    private static readonly EndOfSupport EndOfSupport = Load(
        """
        {
          "editor": { "6000.0": "2026-10-16", "6000.3": "2027-12-04", "6000.6": "2026-12-13" },
          "packages": { "com.unity.inputsystem": { "1.7": "2025-01-01" } }
        }
        """);

    [Theory]
    [InlineData("6000.3", true)] // Date after today.
    [InlineData("6000.6", false)] // Date is today: skipped from its date on.
    [InlineData("6000.0", false)] // Date before today.
    [InlineData("7000.0", true)] // No date.
    public void IsSupported_EditorApiUrl_ComparesTheEditorDateWithToday(string shortVersion, bool expected)
    {
        Assert.Equal(expected, EndOfSupport.IsSupported(new UnityVersion(shortVersion, $"{shortVersion}.0f1"), Constants.DefaultUnityApiUrl, isPackage: false, Today));
    }

    [Theory]
    [InlineData("1.7", false)]
    [InlineData("1.11", true)]
    [InlineData("6000.0", true)] // An editor date does not apply to a package.
    public void IsSupported_PackageApiUrl_UsesThePackageDates(string shortVersion, bool expected)
    {
        Assert.Equal(expected, EndOfSupport.IsSupported(new UnityVersion(shortVersion, $"{shortVersion}.0"), InputSystemApiUrl, isPackage: true, Today));
    }

    [Fact]
    public void IsSupported_PackageAbsentFromTheFile_IsTrue()
    {
        Assert.True(EndOfSupport.IsSupported(new UnityVersion("6000.0", "6000.0.1"), "https://docs.unity3d.com/Packages/com.unity.textmeshpro@{0}/api/", isPackage: true, Today));
    }

    [Fact]
    public void IsSupported_PackageApiUrlWithoutName_IgnoresTheEditorDates()
    {
        // 6000.0 has an editor date, but a package version 6000.0 is not the editor's.
        Assert.True(EndOfSupport.IsSupported(new UnityVersion("6000.0", "6000.0.1"), "https://example.com/inputsystem/{0}/api/", isPackage: true, Today));
    }

    [Fact]
    public void Load_FileWithoutPackages_KeepsEveryPackageVersion()
    {
        EndOfSupport endOfSupport = Load("""{ "editor": { "1.7": "2025-01-01" } }""");

        Assert.True(endOfSupport.IsSupported(new UnityVersion("1.7", "1.7.0"), InputSystemApiUrl, isPackage: true, Today));
    }

    [Fact]
    public void Load_NullSections_KeepsEveryVersion()
    {
        EndOfSupport endOfSupport = Load("""{ "editor": null, "packages": null }""");

        Assert.True(endOfSupport.IsSupported(new UnityVersion("6000.0", "6000.0.1f1"), Constants.DefaultUnityApiUrl, isPackage: false, Today));
        Assert.True(endOfSupport.IsSupported(new UnityVersion("1.7", "1.7.0"), InputSystemApiUrl, isPackage: true, Today));
    }

    [Fact]
    public void Load_NotAnObject_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => Load("null"));
    }

    [Fact]
    public void TryLoad_ShippedFile_HasEditorDates()
    {
        Assert.True(EndOfSupport.TryLoad(null, NullLogger.Instance, out EndOfSupport? endOfSupport));
        Assert.False(endOfSupport.IsSupported(new UnityVersion("2017.1", "2017.1.0f3"), Constants.DefaultUnityApiUrl, isPackage: false, Today));
    }

    private static EndOfSupport Load(string json)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));

        return EndOfSupport.Load(stream);
    }
}
