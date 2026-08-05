using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TestPilot.Abstractions;
using TestPilot.Application;
using TestPilot.Domain;
using TestPilot.Infrastructure;

namespace TestPilot.Cli;

/// <summary>
/// Wires "testpilot analyze": parse an NUnit result file, append it to run history,
/// analyze the suite's health, and write a report in the requested format. When --project
/// is given, also loads the real Compilation for source-based test discovery and runs
/// TestPilot's built-in Roslyn analyzers plus any --analyzer-plugins against it, merging their
/// diagnostics into the report.
/// </summary>
internal static class AnalyzeCommand
{
    public static Command Create(IServiceProvider services)
    {
        var resultFileArgument = new Argument<FileInfo>("result-file")
        {
            Description = "Path to an NUnit3 XML test result file.",
        };

        var formatOption = new Option<string?>("--format")
        {
            Description = "Report format: console, json, markdown, sarif, or html. Falls back to testpilot.json, "
                + "then \"console\", when omitted.",
        };

        var outputOption = new Option<FileInfo?>("--output")
        {
            Description = "Write the report to this file instead of standard output.",
        };

        var historyDirOption = new Option<string?>("--history-dir")
        {
            Description = "Directory for TestPilot's local run-history store. Falls back to "
                + "testpilot.json, then \".testpilot\", when omitted.",
        };

        var projectOption = new Option<FileInfo?>("--project")
        {
            Description = "Path to the test project (.csproj) for real source-based test discovery "
                + "and Roslyn analyzers (TP0001, TP0002). Falls back to testpilot.json when omitted; "
                + "without either, the suite is derived from run history only and Roslyn diagnostics "
                + "are omitted.",
        };

        var frameworkOption = new Option<string?>("--framework")
        {
            Description = "Test framework the result file came from: nunit, xunit, or mstest. Falls "
                + "back to testpilot.json, then \"nunit\", when omitted.",
        };

        var disableAnalyzersOption = new Option<string?>("--disable-analyzers")
        {
            Description = "Comma-separated Roslyn rule IDs to skip (e.g. TP0003,BUNIT0001). Falls back to "
                + "testpilot.json's \"disabledAnalyzers\" array when omitted; no rules are disabled by default.",
        };

        var analyzerPluginsOption = new Option<string?>("--analyzer-plugins")
        {
            Description = "Comma-separated paths to third-party analyzer DLLs to load and run alongside "
                + "TestPilot's built-in analyzers. Runs arbitrary code from the given files - only point "
                + "this at DLLs you trust, the same as installing any analyzer NuGet package. Falls back to "
                + "testpilot.json's \"analyzerPlugins\" array when omitted; none are loaded by default.",
        };

        var command = new Command("analyze", "Parse an NUnit result file, analyze test health, and produce a report.")
        {
            resultFileArgument,
            formatOption,
            outputOption,
            historyDirOption,
            projectOption,
            frameworkOption,
            disableAnalyzersOption,
            analyzerPluginsOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var resultFile = parseResult.GetValue(resultFileArgument)!;
            var format = parseResult.GetValue(formatOption);
            var output = parseResult.GetValue(outputOption);
            var historyDir = parseResult.GetValue(historyDirOption);
            var project = parseResult.GetValue(projectOption);
            var framework = parseResult.GetValue(frameworkOption);
            var disabledAnalyzers = parseResult.GetValue(disableAnalyzersOption);
            var analyzerPlugins = parseResult.GetValue(analyzerPluginsOption);

            return await RunAsync(services, resultFile, format, output, historyDir, project, framework, disabledAnalyzers, analyzerPlugins, cancellationToken);
        });

        return command;
    }

    private static async Task<int> RunAsync(
        IServiceProvider services,
        FileInfo resultFile,
        string? formatFromCli,
        FileInfo? output,
        string? historyDirFromCli,
        FileInfo? projectFromCli,
        string? frameworkFromCli,
        string? disabledAnalyzersFromCli,
        string? analyzerPluginsFromCli,
        CancellationToken cancellationToken)
    {
        var configuredOptions = services.GetRequiredService<IOptions<TestPilotOptions>>().Value;

        var format = formatFromCli ?? configuredOptions.Format ?? "console";
        var historyDir = historyDirFromCli ?? configuredOptions.HistoryDirectory;
        var project = projectFromCli ?? (configuredOptions.Project is { } configuredProject ? new FileInfo(configuredProject) : null);
        var framework = frameworkFromCli ?? configuredOptions.Framework ?? "nunit";
        var disabledAnalyzers = disabledAnalyzersFromCli?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? configuredOptions.DisabledAnalyzers
            ?? [];
        var analyzerPlugins = analyzerPluginsFromCli?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? configuredOptions.AnalyzerPlugins
            ?? [];

        var reportGenerator = services.GetServices<IReportGenerator>()
            .FirstOrDefault(g => string.Equals(g.Format, format, StringComparison.OrdinalIgnoreCase));

        if (reportGenerator is null)
        {
            await Console.Error.WriteLineAsync($"Unknown report format '{format}'. Expected console, json, markdown, sarif, or html.");
            return 1;
        }

        var adapter = services.GetServices<ITestFrameworkAdapter>()
            .FirstOrDefault(a => string.Equals(a.FrameworkName, framework, StringComparison.OrdinalIgnoreCase));

        if (adapter is null)
        {
            await Console.Error.WriteLineAsync($"Unknown test framework '{framework}'. Expected nunit, xunit, or mstest.");
            return 1;
        }

        await using var inputStream = resultFile.OpenRead();
        var run = await adapter.ParseResultsAsync(inputStream, cancellationToken);

        IHistoryStore historyStore = historyDir is null
            ? services.GetRequiredService<IHistoryStore>()
            : new JsonLinesHistoryStore(historyDir);

        await historyStore.AppendAsync(run, cancellationToken);
        var history = await historyStore.GetHistoryAsync(run.SuiteId, cancellationToken);

        TestSuite suite;
        IReadOnlyList<Diagnostic> roslynDiagnostics = [];

        if (project is null)
        {
            suite = BuildSyntheticSuite(run.SuiteId, history);
        }
        else
        {
            MSBuildEnvironment.EnsureRegistered();
            var compilation = await MSBuildCompilationLoader.LoadCompilationAsync(project, cancellationToken);

            suite = new TestSuite
            {
                Id = run.SuiteId,
                Name = run.SuiteId,
                TestCases = adapter.DiscoverTests(compilation),
            };

            try
            {
                roslynDiagnostics = await RoslynAnalysisRunner.AnalyzeAsync(compilation, disabledAnalyzers, analyzerPlugins, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                await Console.Error.WriteLineAsync(ex.Message);
                return 1;
            }
        }

        var pipeline = services.GetRequiredService<AnalysisPipeline>();
        var analysisResult = await pipeline.AnalyzeAsync(suite, history, cancellationToken);

        if (roslynDiagnostics.Count > 0)
        {
            analysisResult = analysisResult with
            {
                Diagnostics = analysisResult.Diagnostics.Concat(roslynDiagnostics).ToList(),
            };
        }

        await using var outputStream = output is not null
            ? output.Create()
            : Console.OpenStandardOutput();

        await reportGenerator.GenerateAsync(analysisResult, outputStream, cancellationToken);

        return 0;
    }

    /// <summary>
    /// Used when --project is omitted: derives the suite's test cases from the parsed run
    /// history instead of real Roslyn discovery. Name/FullyQualifiedName fall back to the raw
    /// TestCaseId since no source is available to resolve them properly.
    /// </summary>
    private static TestSuite BuildSyntheticSuite(string suiteId, IReadOnlyList<TestRun> history)
    {
        var testCaseIds = history.SelectMany(run => run.Results).Select(r => r.TestCaseId).Distinct();

        return new TestSuite
        {
            Id = suiteId,
            Name = suiteId,
            TestCases = testCaseIds
                .Select(id => new TestCase { Id = id, Name = id, FullyQualifiedName = id, FilePath = string.Empty })
                .ToList(),
        };
    }
}
