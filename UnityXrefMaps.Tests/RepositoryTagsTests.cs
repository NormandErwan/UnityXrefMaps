using LibGit2Sharp;

namespace UnityXrefMaps.Tests;

/// <summary>
/// UnityCsReference uses lightweight tags, needle-mirror package repositories annotated tags (#42).
/// </summary>
public sealed class RepositoryTagsTests : IDisposable
{
    private readonly string _path = TestRepository.NewTempPath();

    public void Dispose() => TestRepository.Delete(_path);

    [Fact]
    public void GetTags_LightweightAnnotatedAndNestedTags_ReturnsNewestFirst()
    {
        Repository.Init(_path);
        using var repository = new Repository(_path);
        Signature tagger = new("Tagger", "tagger@example.com", DateTimeOffset.UtcNow);

        Commit oldest = TestRepository.Commit(repository, "1", new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero));
        repository.ApplyTag("lightweight", oldest.Sha);

        Commit middle = TestRepository.Commit(repository, "2", new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Tag annotated = repository.ApplyTag("annotated", middle.Sha, tagger, "annotated");

        // A tag of a tag: Tag.Target is the inner TagAnnotation, not a Commit.
        Commit newest = TestRepository.Commit(repository, "3", new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Tag inner = repository.ApplyTag("inner", newest.Sha, tagger, "inner");
        TagAnnotation outer = repository.ObjectDatabase.CreateTagAnnotation("nested", inner.Annotation, tagger, "nested");
        repository.Refs.Add("refs/tags/nested", outer.Id);

        Assert.IsType<Commit>(annotated.Target);

        Assert.Equal(["inner", "nested", "annotated", "lightweight"], repository.GetTags());
    }

    [Fact]
    public void GetLatestVersions_PackageTags_ReturnsNewestPatchOfEachMajorMinor()
    {
        using Repository repository = InitTagged("1.10.0", "1.10.1", "1.11.0-preview.1", "1.11.0");

        Assert.Equal([new UnityVersion("1.11", "1.11.0"), new UnityVersion("1.10", "1.10.1")], repository.GetLatestVersions());
    }

    [Fact]
    public void GetLatestVersions_EditorTags_ReturnsNewestPatchOfEachMajorMinor()
    {
        using Repository repository = InitTagged("2022.3.0f1", "2022.3.1f1", "6000.0.0f1", "6000.0.1f1", "6000.1.0b2");

        Assert.Equal([new UnityVersion("6000.1", "6000.1.0b2"), new UnityVersion("6000.0", "6000.0.1f1"), new UnityVersion("2022.3", "2022.3.1f1")], repository.GetLatestVersions());
    }

    [Fact]
    public void GetLatestVersions_LowerPatchOnNewerCommit_ReturnsHighestPatch()
    {
        using Repository repository = InitTagged("2022.3.63f1", "2022.3.62f1");

        Assert.Equal([new UnityVersion("2022.3", "2022.3.63f1")], repository.GetLatestVersions());
    }

    [Fact]
    public void GetLatestVersions_SamePatchWithSuffixes_ReturnsNewestCommit()
    {
        using Repository repository = InitTagged("6000.7.0b11", "6000.7.0a1", "6000.7.0f1", "6000.7.0b2");

        Assert.Equal([new UnityVersion("6000.7", "6000.7.0b2")], repository.GetLatestVersions());
    }

    [Fact]
    public void GetLatestVersions_TagsWithoutMajorMinorPatch_AreIgnored()
    {
        using Repository repository = InitTagged("1.0.0", "latest", "1.1.0", "1.2");

        Assert.Equal([new UnityVersion("1.1", "1.1.0"), new UnityVersion("1.0", "1.0.0")], repository.GetLatestVersions());
    }

    /// <summary>
    /// Creates a repository with one commit per tag, a day apart: the last tag is the newest.
    /// </summary>
    private Repository InitTagged(params string[] tags)
    {
        Repository.Init(_path);
        var repository = new Repository(_path);
        DateTimeOffset when = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

        foreach (string tag in tags)
        {
            when = when.AddDays(1);
            repository.ApplyTag(tag, TestRepository.Commit(repository, tag, when).Sha);
        }

        return repository;
    }
}
