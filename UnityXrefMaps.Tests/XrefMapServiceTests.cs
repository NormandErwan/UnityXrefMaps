using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;

namespace UnityXrefMaps.Tests;

public class XrefMapServiceTests
{
    /// <summary>
    /// A raw DocFX xref map entry for a method taking a multidimensional array: DocFX writes the array's
    /// bounds as <c>[0:,0:]</c> in the uid and comment id (UnityCsReference 6000.0, <c>TerrainData.SetHoles</c>).
    /// </summary>
    private const string MultidimensionalArrayXrefMap = """
### YamlMime:XRefMap
sorted: true
references:
- uid: UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])
  name: SetHoles(int, int, bool[,])
  href: UnityCsReference/_api/UnityEngine.TerrainData.html#UnityEngine_TerrainData_SetHoles_System_Int32_System_Int32_System_Boolean_0__0___
  commentId: M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])
  name.vb: SetHoles(Integer, Integer, Boolean(,))
  fullName: UnityEngine.TerrainData.SetHoles(int, int, bool[,])
  fullName.vb: UnityEngine.TerrainData.SetHoles(Integer, Integer, Boolean(,))
  nameWithType: TerrainData.SetHoles(int, int, bool[,])
  nameWithType.vb: TerrainData.SetHoles(Integer, Integer, Boolean(,))
""";

    [Fact]
    public async Task Load_MultidimensionalArrayUid_KeepsItsBounds()
    {
        XrefMap xrefMap = await LoadAsync(MultidimensionalArrayXrefMap);

        Assert.NotNull(xrefMap.References);
        XrefMapReference reference = Assert.Single(xrefMap.References);
        Assert.Equal("UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])", reference.Uid);
        Assert.Equal("M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])", reference.CommentId);
    }

    [Fact]
    public async Task Save_MultidimensionalArrayUid_LoadsBackUnchanged()
    {
        XrefMapService xrefMapService = new(NullLogger<XrefMapService>.Instance);
        XrefMap xrefMap = await LoadAsync(MultidimensionalArrayXrefMap);
        string filePath = Path.GetTempFileName();

        try
        {
            await xrefMapService.Save(filePath, xrefMap, TestContext.Current.CancellationToken);
            XrefMap savedXrefMap = await xrefMapService.Load(filePath, TestContext.Current.CancellationToken);

            Assert.NotNull(savedXrefMap.References);
            XrefMapReference reference = Assert.Single(savedXrefMap.References);
            Assert.Equal("UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])", reference.Uid);
            Assert.Equal("M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])", reference.CommentId);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public async Task Save_PathInMissingFolders_CreatesThem()
    {
        string tempDirectoryPath = TestRepository.NewTempPath();
        string filePath = Path.Combine(tempDirectoryPath, "6000.0", "xrefmap.yml");

        try
        {
            await new XrefMapService(NullLogger<XrefMapService>.Instance).Save(filePath, new XrefMap(), TestContext.Current.CancellationToken);

            Assert.True(File.Exists(filePath));
        }
        finally
        {
            TestRepository.Delete(tempDirectoryPath);
        }
    }

    [Theory]
    [InlineData("http://127.0.0.1:5000/")]
    [InlineData("Clock.12:30")]
    public async Task Load_DigitFollowedByColon_IsKeptAsIs(string href)
    {
        string xrefMapText = $"""
### YamlMime:XRefMap
sorted: true
references:
- uid: Sample.Clock
  name: Clock
  href: {href}
  commentId: T:Sample.Clock
""";

        XrefMap xrefMap = await LoadAsync(xrefMapText);

        Assert.NotNull(xrefMap.References);
        Assert.Equal(href, Assert.Single(xrefMap.References).Href);
    }

    [Theory]
    [InlineData("")]
    [InlineData("### YamlMime:XRefMap\n")]
    [InlineData("### YamlMime:XRefMap\nsorted: true\n")]
    [InlineData("### YamlMime:XRefMap\nsorted: true\nreferences: []\n")]
    public async Task Load_NoReferences_ThrowsNamingTheFile(string xrefMapText)
    {
        string filePath = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(filePath, xrefMapText, TestContext.Current.CancellationToken);

            InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(
                () => new XrefMapService(NullLogger<XrefMapService>.Instance).Load(filePath, TestContext.Current.CancellationToken));

            Assert.Contains(filePath, exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Sample.NoColon")]
    public void Process_ReferenceWithoutValidCommentId_IsSkippedWithWarning(string? commentId)
    {
        FakeLogger<XrefMapService> logger = new();
        XrefMapReference[] references =
        [
            new() { Uid = "Sample.Invalid", Href = "a.html", CommentId = commentId },
            new() { Uid = "Sample.Clock", Href = "b.html", CommentId = "T:Sample.Clock" },
        ];

        XrefMapReference[] processed = new XrefMapService(logger).Process("https://docs.unity3d.com/ScriptReference/", references, [], isPackage: false, shortVersion: null);

        Assert.Equal("Sample.Clock", Assert.Single(processed).Uid);
        Assert.Contains(logger.Collector.GetSnapshot(), r => r.Level == LogLevel.Warning && r.Message.Contains("Sample.Invalid", StringComparison.Ordinal));
    }

    [Fact]
    public void Process_OverloadReference_IsSkippedWithoutWarning()
    {
        FakeLogger<XrefMapService> logger = new();
        XrefMapReference[] references = [new() { Uid = "Sample.Clock.Tick*", CommentId = "Overload:Sample.Clock.Tick" }];

        XrefMapReference[] processed = new XrefMapService(logger).Process("https://docs.unity3d.com/ScriptReference/", references, [], isPackage: false, shortVersion: null);

        Assert.Empty(processed);
        Assert.Empty(logger.Collector.GetSnapshot());
    }

    [Fact]
    public void Process_DocsUnityCom_ReadsNamespacesFromTheReferences()
    {
        // TypeCache.MethodCollection.Enumerator is nested twice: docs.unity.com joins the nested type names after the first.
        XrefMapReference[] references =
        [
            new() { Uid = "UnityEditor", CommentId = "N:UnityEditor" },
            new() { Uid = "UnityEditor.TypeCache.MethodCollection.Enumerator.Dispose", CommentId = "M:UnityEditor.TypeCache.MethodCollection.Enumerator.Dispose" },
        ];

        XrefMapReference[] processed = new XrefMapService(NullLogger<XrefMapService>.Instance).Process("https://docs.unity.com/en-us/engine/6000.3/script-reference/", references, [], isPackage: false, shortVersion: null);

        Assert.Equal("https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/typecache/methodcollectionenumerator/dispose", processed[1].Href);
    }

    [Theory]
    [InlineData("2020.3", "Vector2Int-operator_")]
    [InlineData("2022.2", "Vector2Int-operator_Vector3Int")]
    public void Process_DocsUnity3d_NamesExplicitConversionPagesByVersion(string shortVersion, string expectedPage)
    {
        string apiUrl = $"https://docs.unity3d.com/{shortVersion}/Documentation/ScriptReference/";
        XrefMapReference[] references =
        [
            new() { Uid = "UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", CommentId = "M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int" },
        ];

        XrefMapReference[] processed = new XrefMapService(NullLogger<XrefMapService>.Instance).Process(apiUrl, references, ["UnityEngine"], isPackage: false, shortVersion);

        Assert.Equal($"{apiUrl}{expectedPage}.html", processed[0].Href);
    }

    private static async Task<XrefMap> LoadAsync(string xrefMapText)
    {
        string filePath = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(filePath, xrefMapText, TestContext.Current.CancellationToken);

            return await new XrefMapService(NullLogger<XrefMapService>.Instance).Load(filePath, TestContext.Current.CancellationToken);
        }
        finally
        {
            File.Delete(filePath);
        }
    }
}

/// <summary>
/// Changes the current directory, so it must not run alongside the tests that resolve relative paths.
/// </summary>
[CollectionDefinition(DisableParallelization = true)]
public sealed class CurrentDirectoryChanging;

[Collection(typeof(CurrentDirectoryChanging))]
public class XrefMapServiceCurrentDirectoryTests
{
    [Fact]
    public async Task Save_PathWithoutDirectory_WritesIntoCurrentDirectory()
    {
        // `--xrefMapsPath xrefmap.yml` gives a destination without a directory: Path.GetDirectoryName returns "".
        string currentDirectoryPath = Environment.CurrentDirectory;
        string tempDirectoryPath = TestRepository.NewTempPath();
        string destPath = Guid.NewGuid() + ".yml";

        try
        {
            // A temp current directory, so the save leaves no file in the working directory of the test run.
            Directory.CreateDirectory(tempDirectoryPath);
            Environment.CurrentDirectory = tempDirectoryPath;

            await new XrefMapService(NullLogger<XrefMapService>.Instance).Save(destPath, new XrefMap(), TestContext.Current.CancellationToken);

            Assert.True(File.Exists(Path.Combine(tempDirectoryPath, destPath)));
        }
        finally
        {
            Environment.CurrentDirectory = currentDirectoryPath;
            TestRepository.Delete(tempDirectoryPath);
        }
    }
}
