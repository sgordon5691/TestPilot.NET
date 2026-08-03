using LibGit2Sharp;
using TestPilot.Infrastructure;

namespace TestPilot.Infrastructure.Tests;

public class LibGit2SharpGitRepositoryTests
{
    private string _repoPath = null!;

    [SetUp]
    public void SetUp()
    {
        _repoPath = Path.Combine(Path.GetTempPath(), "testpilot-git-tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_repoPath);
        Repository.Init(_repoPath);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_repoPath))
        {
            // .git contains read-only pack files on some platforms; clear attributes before deleting.
            foreach (var file in Directory.EnumerateFiles(_repoPath, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_repoPath, recursive: true);
        }
    }

    private Commit CommitFile(string relativePath, string content)
    {
        var fullPath = Path.Combine(_repoPath, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);

        using var repo = new Repository(_repoPath);
        Commands.Stage(repo, relativePath);

        var signature = new Signature("Test", "test@example.com", DateTimeOffset.UtcNow);
        return repo.Commit($"Add {relativePath}", signature, signature);
    }

    [Test]
    public void GetChangedFiles_WithNoChangesSinceRef_ReturnsEmpty()
    {
        var commit = CommitFile("a.txt", "hello");
        var gitRepository = new LibGit2SharpGitRepository(_repoPath);

        var changed = gitRepository.GetChangedFiles(commit.Sha);

        Assert.That(changed, Is.Empty);
    }

    [Test]
    public void GetChangedFiles_WithUncommittedModification_ReportsTheFile()
    {
        var commit = CommitFile("a.txt", "hello");
        File.WriteAllText(Path.Combine(_repoPath, "a.txt"), "modified");

        var gitRepository = new LibGit2SharpGitRepository(_repoPath);
        var changed = gitRepository.GetChangedFiles(commit.Sha);

        Assert.That(changed, Is.EquivalentTo(new[] { "a.txt" }));
    }

    [Test]
    public void GetChangedFiles_ComparesAgainstAnEarlierCommit_AcrossMultipleCommits()
    {
        var firstCommit = CommitFile("a.txt", "hello");
        CommitFile("b.txt", "world");

        var gitRepository = new LibGit2SharpGitRepository(_repoPath);
        var changed = gitRepository.GetChangedFiles(firstCommit.Sha);

        Assert.That(changed, Is.EquivalentTo(new[] { "b.txt" }));
    }

    [Test]
    public void GetChangedFiles_WithUnknownRef_ThrowsArgumentException()
    {
        CommitFile("a.txt", "hello");
        var gitRepository = new LibGit2SharpGitRepository(_repoPath);

        Assert.That(
            () => gitRepository.GetChangedFiles("not-a-real-ref"),
            Throws.ArgumentException);
    }

    [Test]
    public void WorkingDirectory_IsTheRepositoryRoot_EvenWhenConstructedFromASubdirectory()
    {
        CommitFile("a.txt", "hello");
        var subdirectory = Path.Combine(_repoPath, "sub");
        Directory.CreateDirectory(subdirectory);

        var gitRepository = new LibGit2SharpGitRepository(subdirectory);

        Assert.That(
            Path.GetFullPath(gitRepository.WorkingDirectory).TrimEnd(Path.DirectorySeparatorChar),
            Is.EqualTo(Path.GetFullPath(_repoPath).TrimEnd(Path.DirectorySeparatorChar)));
    }

    [Test]
    public void Constructor_DiscoversRepositoryFromASubdirectory()
    {
        CommitFile("a.txt", "hello");
        var subdirectory = Path.Combine(_repoPath, "sub");
        Directory.CreateDirectory(subdirectory);

        Assert.That(() => new LibGit2SharpGitRepository(subdirectory), Throws.Nothing);
    }

    [Test]
    public void Constructor_WithNoRepository_ThrowsInvalidOperationException()
    {
        var nonRepoPath = Path.Combine(Path.GetTempPath(), "testpilot-git-tests-none", Guid.NewGuid().ToString());
        Directory.CreateDirectory(nonRepoPath);

        try
        {
            Assert.That(
                () => new LibGit2SharpGitRepository(nonRepoPath),
                Throws.InvalidOperationException);
        }
        finally
        {
            Directory.Delete(nonRepoPath, recursive: true);
        }
    }
}
