namespace TestPilot.Infrastructure;

/// <summary>
/// Minimal git primitive needed for test-impact analysis: which files changed. Kept as an
/// interface (rather than a bare static class, like <see cref="MSBuildCompilationLoader"/>)
/// since a future test-impact analyzer would want to substitute a fake for unit testing.
/// </summary>
public interface IGitRepository
{
    /// <summary>
    /// Files changed between <paramref name="sinceRef"/> and the current working directory
    /// (including uncommitted changes).
    /// </summary>
    IReadOnlyList<string> GetChangedFiles(string sinceRef);
}
