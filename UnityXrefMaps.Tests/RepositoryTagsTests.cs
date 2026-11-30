using System;
using LibGit2Sharp;

namespace UnityXrefMaps.Tests
{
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
    }
}
