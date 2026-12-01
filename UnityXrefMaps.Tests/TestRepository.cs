using System;
using System.IO;
using LibGit2Sharp;

namespace UnityXrefMaps.Tests
{
    /// <summary>
    /// Helpers to build throwaway local repositories in tests.
    /// </summary>
    internal static class TestRepository
    {
        public static string NewTempPath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

        public static Commit Commit(Repository repository, string message, DateTimeOffset when)
        {
            Signature author = new("Author", "author@example.com", when);

            return repository.Commit(message, author, author, new CommitOptions { AllowEmptyCommit = true });
        }

        public static void Delete(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            // Make everything writable first: object files are read-only on some platforms and a test may chmod folders.
            foreach (string entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
            {
                if (!OperatingSystem.IsWindows() && Directory.Exists(entry))
                {
                    File.SetUnixFileMode(entry, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }
                else if (File.Exists(entry))
                {
                    File.SetAttributes(entry, FileAttributes.Normal);
                }
            }

            Directory.Delete(path, recursive: true);
        }
    }
}
