using System.Text;

namespace UnityXrefMaps.Tests;

public sealed class EndOfSupportTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);

    private static readonly EndOfSupport EndOfSupport = Load(
        """
        {
          "editor": { "6000.0": "2026-10-16", "6000.3": "2027-12-04", "6000.6": "2026-12-13" },
          "packages": { "com.unity.inputsystem": { "1.7": "2025-01-01" } }
        }
        """);

    [Fact]
    public void Filter_EditorApiUrl_SkipsVersionsFromTheirEndOfSupportDateAndKeepsUnlistedOnes()
    {
        (string name, string release)[] versions =
            [("7000.0", "7000.0.0a1"), ("6000.6", "6000.6.12f1"), ("6000.3", "6000.3.30f1"), ("6000.0", "6000.0.85f2")];

        (IReadOnlyList<(string name, string release)> supported, IReadOnlyList<(string name, string release)> skipped) =
            EndOfSupport.Filter(versions, Constants.DefaultUnityApiUrl, Today);

        Assert.Equal([("7000.0", "7000.0.0a1"), ("6000.3", "6000.3.30f1")], supported);
        Assert.Equal([("6000.6", "6000.6.12f1"), ("6000.0", "6000.0.85f2")], skipped);
    }

    [Fact]
    public void Filter_PackageApiUrl_UsesThePackageDates()
    {
        (string name, string release)[] versions = [("1.11", "1.11.2"), ("1.7", "1.7.0"), ("6000.0", "6000.0.1")];

        (IReadOnlyList<(string name, string release)> supported, _) =
            EndOfSupport.Filter(versions, "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/", Today);

        Assert.Equal([("1.11", "1.11.2"), ("6000.0", "6000.0.1")], supported);
    }

    [Fact]
    public void Filter_PackageAbsentFromTheFile_KeepsEveryVersion()
    {
        (string name, string release)[] versions = [("1.7", "1.7.0"), ("6000.0", "6000.0.1")];

        (IReadOnlyList<(string name, string release)> supported, _) =
            EndOfSupport.Filter(versions, "https://docs.unity3d.com/Packages/com.unity.textmeshpro@{0}/api/", Today);

        Assert.Equal(versions, supported);
    }

    [Fact]
    public void Load_FileWithoutPackages_KeepsEveryPackageVersion()
    {
        EndOfSupport endOfSupport = Load("""{ "editor": { "1.7": "2025-01-01" } }""");

        (IReadOnlyList<(string name, string release)> supported, _) =
            endOfSupport.Filter([("1.7", "1.7.0")], "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/", Today);

        Assert.Equal([("1.7", "1.7.0")], supported);
    }

    [Fact]
    public void Load_NotAnObject_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => Load("null"));
    }

    [Fact]
    public void LoadDefault_ShippedFile_HasEditorDates()
    {
        (IReadOnlyList<(string name, string release)> supported, _) =
            EndOfSupport.LoadDefault().Filter([("2017.1", "2017.1.0f3")], Constants.DefaultUnityApiUrl, Today);

        Assert.Empty(supported);
    }

    private static EndOfSupport Load(string json)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));

        return EndOfSupport.Load(stream);
    }
}
