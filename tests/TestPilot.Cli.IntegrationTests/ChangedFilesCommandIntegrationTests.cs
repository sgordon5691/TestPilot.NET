using LibGit2Sharp;

namespace TestPilot.Cli.IntegrationTests;

public class ChangedFilesCommandIntegrationTests
{
    private string _repoPath = null!;

    [SetUp]
    public void SetUp()
    {
        _repoPath = Path.Combine(Path.GetTempPath(), "testpilot-it-git", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_repoPath);
        Repository.Init(_repoPath);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_repoPath))
        {
            foreach (var file in Directory.EnumerateFiles(_repoPath, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_repoPath, recursive: true);
        }
    }

    private string CommitFile(string relativePath, string content)
    {
        var fullPath = Path.Combine(_repoPath, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);

        using var repo = new Repository(_repoPath);
        Commands.Stage(repo, relativePath);

        var signature = new Signature("Test", "test@example.com", DateTimeOffset.UtcNow);
        return repo.Commit($"Add {relativePath}", signature, signature).Sha;
    }

    [Test]
    public async Task ChangedFiles_ReportsFileModifiedSinceGivenRef()
    {
        var commitSha = CommitFile("a.txt", "hello");
        File.WriteAllText(Path.Combine(_repoPath, "a.txt"), "modified");
        CommitFile("b.txt", "new file");

        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null, "changed-files", "--since", commitSha, "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        var files = stdOut.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.That(files, Is.EquivalentTo(new[] { "a.txt", "b.txt" }));
    }

    [Test]
    public async Task ChangedFiles_WithUnknownRef_ReturnsExitCode1()
    {
        CommitFile("a.txt", "hello");

        var (exitCode, _, stdErr) = await CliProcess.RunAsync(
            null, "changed-files", "--since", "not-a-real-ref", "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(1));
        Assert.That(stdErr, Does.Contain("Unknown git ref"));
    }

    [Test]
    public async Task ChangedFiles_WithNoRepository_ReturnsExitCode1()
    {
        var nonRepoPath = Path.Combine(Path.GetTempPath(), "testpilot-it-not-a-repo", Guid.NewGuid().ToString());
        Directory.CreateDirectory(nonRepoPath);

        try
        {
            var (exitCode, _, stdErr) = await CliProcess.RunAsync(
                null, "changed-files", "--since", "HEAD", "--repo", nonRepoPath);

            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(stdErr, Does.Contain("No git repository found"));
        }
        finally
        {
            Directory.Delete(nonRepoPath, recursive: true);
        }
    }
}
