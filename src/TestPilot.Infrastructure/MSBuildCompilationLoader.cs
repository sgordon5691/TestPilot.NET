using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace TestPilot.Infrastructure;

/// <summary>
/// Loads a real Roslyn <see cref="Compilation"/> for a test project via MSBuildWorkspace.
/// Callers must invoke <see cref="MSBuildEnvironment.EnsureRegistered"/> first.
/// </summary>
public static class MSBuildCompilationLoader
{
    public static async Task<Compilation> LoadCompilationAsync(FileInfo projectFile, CancellationToken cancellationToken)
    {
        using var workspace = MSBuildWorkspace.Create();
        var failures = new List<string>();
        workspace.RegisterWorkspaceFailedHandler(e => failures.Add(e.Diagnostic.Message));

        var project = await workspace.OpenProjectAsync(projectFile.FullName, cancellationToken: cancellationToken);
        var compilation = await project.GetCompilationAsync(cancellationToken);

        return compilation
            ?? throw new InvalidOperationException(
                $"Failed to build a compilation for project '{projectFile.FullName}'. "
                + string.Join(" | ", failures));
    }
}
