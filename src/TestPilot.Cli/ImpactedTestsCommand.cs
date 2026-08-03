using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TestPilot.Abstractions;
using TestPilot.Infrastructure;

namespace TestPilot.Cli;

/// <summary>
/// Wires "testpilot impacted-tests": combines the git changed-files primitive with real
/// Roslyn-based test discovery and call-graph analysis to print the fully-qualified names of
/// tests actually affected by what changed since a given ref, one per line - pipeable straight
/// into `dotnet test --filter`.
/// </summary>
internal static class ImpactedTestsCommand
{
    public static Command Create(IServiceProvider services)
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

        var projectOption = new Option<FileInfo?>("--project")
        {
            Description = "Path to the test project (.csproj) for source-based test discovery "
                + "and call-graph analysis. Falls back to testpilot.json when omitted.",
        };

        var frameworkOption = new Option<string?>("--framework")
        {
            Description = "Test framework the project uses: nunit, xunit, or mstest. Falls "
                + "back to testpilot.json, then \"nunit\", when omitted.",
        };

        var command = new Command("impacted-tests", "List tests impacted by files changed since a given git ref.")
        {
            sinceOption,
            repoOption,
            projectOption,
            frameworkOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var since = parseResult.GetValue(sinceOption)!;
            var repoPath = parseResult.GetValue(repoOption) ?? Directory.GetCurrentDirectory();
            var project = parseResult.GetValue(projectOption);
            var framework = parseResult.GetValue(frameworkOption);

            return await RunAsync(services, since, repoPath, project, framework, cancellationToken);
        });

        return command;
    }

    private static async Task<int> RunAsync(
        IServiceProvider services,
        string since,
        string repoPath,
        FileInfo? projectFromCli,
        string? frameworkFromCli,
        CancellationToken cancellationToken)
    {
        var configuredOptions = services.GetRequiredService<IOptions<TestPilotOptions>>().Value;

        var project = projectFromCli ?? (configuredOptions.Project is { } configuredProject ? new FileInfo(configuredProject) : null);
        var framework = frameworkFromCli ?? configuredOptions.Framework ?? "nunit";

        if (project is null)
        {
            await Console.Error.WriteLineAsync("--project is required (or set \"project\" in testpilot.json).");
            return 1;
        }

        var adapter = services.GetServices<ITestFrameworkAdapter>()
            .FirstOrDefault(a => string.Equals(a.FrameworkName, framework, StringComparison.OrdinalIgnoreCase));

        if (adapter is null)
        {
            await Console.Error.WriteLineAsync($"Unknown test framework '{framework}'. Expected nunit, xunit, or mstest.");
            return 1;
        }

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

        MSBuildEnvironment.EnsureRegistered();
        var compilation = await MSBuildCompilationLoader.LoadCompilationAsync(project, cancellationToken);
        var testCases = adapter.DiscoverTests(compilation);

        var changedFileFullPaths = changedFiles
            .Select(f => Path.GetFullPath(Path.Combine(gitRepository.WorkingDirectory, f)))
            .ToList();

        var impactedTests = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, changedFileFullPaths);

        foreach (var testCase in impactedTests)
        {
            await Console.Out.WriteLineAsync(testCase.FullyQualifiedName.AsMemory(), cancellationToken);
        }

        return 0;
    }
}
