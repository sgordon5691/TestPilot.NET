using LibGit2Sharp;

namespace TestPilot.Infrastructure;

public sealed class LibGit2SharpGitRepository : IGitRepository
{
    private readonly string _repositoryPath;

    public string WorkingDirectory { get; }

    public LibGit2SharpGitRepository(string path)
    {
        _repositoryPath = Repository.Discover(path)
            ?? throw new InvalidOperationException($"No git repository found at or above '{path}'.");

        using var repo = new Repository(_repositoryPath);
        WorkingDirectory = repo.Info.WorkingDirectory;
    }

    public IReadOnlyList<string> GetChangedFiles(string sinceRef)
    {
        using var repo = new Repository(_repositoryPath);

        var commit = repo.Lookup<Commit>(sinceRef)
            ?? throw new ArgumentException($"Unknown git ref '{sinceRef}'.", nameof(sinceRef));

        var changes = repo.Diff.Compare<TreeChanges>(commit.Tree, DiffTargets.WorkingDirectory);

        return changes.Select(c => c.Path).Distinct().ToList();
    }
}
