using System.CommandLine;
using TestPilot.Infrastructure;

namespace TestPilot.Cli;

/// <summary>
/// Wires "testpilot changed-files": lists files changed since a given git ref, one per line.
/// The building block for future test-impact analysis (mapping changed files to affected
/// tests) - not attempted yet, this just exposes the underlying git primitive.
/// </summary>
internal static class ChangedFilesCommand
{
    public static Command Create()
    {
        var sinceOption = new Option<string>("--since")
        {
            Description = "Git ref (commit SHA, branch, tag) to diff against.",
            Required = true,
        };

        var repoOption = new Option<string?>("--repo")
        {
            Description = "Path within the git repository (default: current directory).",
        };

        var command = new Command("changed-files", "List files changed since a given git ref.")
        {
            sinceOption,
            repoOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var since = parseResult.GetValue(sinceOption)!;
            var repoPath = parseResult.GetValue(repoOption) ?? Directory.GetCurrentDirectory();

            IGitRepository gitRepository;
            try
            {
                gitRepository = new LibGit2SharpGitRepository(repoPath);
            }
            catch (InvalidOperationException ex)
            {
                await Console.Error.WriteLineAsync(ex.Message);
                return 1;
            }

            IReadOnlyList<string> changedFiles;
            try
            {
                changedFiles = gitRepository.GetChangedFiles(since);
            }
            catch (ArgumentException ex)
            {
                await Console.Error.WriteLineAsync(ex.Message);
                return 1;
            }

            foreach (var file in changedFiles)
            {
                await Console.Out.WriteLineAsync(file.AsMemory(), cancellationToken);
            }

            return 0;
        });

        return command;
    }
}
