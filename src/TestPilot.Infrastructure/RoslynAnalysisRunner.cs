using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TestPilot.Analyzers;
using TestPilot.Analyzers.BUnit;
using TestPilot.Analyzers.Playwright;

namespace TestPilot.Infrastructure;

/// <summary>
/// Runs TestPilot's built-in Roslyn <see cref="DiagnosticAnalyzer"/>s, plus any third-party
/// plugin analyzers loaded via <see cref="AnalyzerPluginLoader"/>, against a compiled test
/// project and maps their output into the Domain diagnostic model. All built-in analyzers run
/// together regardless of which libraries the project actually uses - each one only reports
/// when its target symbols (e.g. Bunit.TestContext, Microsoft.Playwright.IPage) are present, so
/// this is harmless for projects that don't reference them. Callers can selectively disable
/// individual rules by ID via <paramref name="disabledRuleIds"/> in <see cref="AnalyzeAsync"/> -
/// excluded analyzers (built-in or plugin) are dropped before running, not just filtered out of
/// the output afterward.
/// </summary>
public static class RoslynAnalysisRunner
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> BuiltInAnalyzers = ImmutableArray.Create<DiagnosticAnalyzer>(
        new EmptyTestMethodAnalyzer(),
        new ThreadSleepAnalyzer(),
        new NonDescriptiveTestNameAnalyzer(),
        new SharedMutableStateAnalyzer(),
        new DuplicateTestAnalyzer(),
        new AsyncVoidTestMethodAnalyzer(),
        new NonDisposedTestContextAnalyzer(),
        new HardCodedDelayAnalyzer());

    public static async Task<IReadOnlyList<TestPilot.Domain.Diagnostic>> AnalyzeAsync(
        Compilation compilation,
        IReadOnlyCollection<string> disabledRuleIds,
        IReadOnlyCollection<string> pluginPaths,
        CancellationToken cancellationToken)
    {
        var allAnalyzers = BuiltInAnalyzers.AddRange(AnalyzerPluginLoader.LoadFrom(pluginPaths));

        var selectedAnalyzers = allAnalyzers
            .Where(a => !a.SupportedDiagnostics.Any(d => disabledRuleIds.Contains(d.Id)))
            .ToImmutableArray();

        if (selectedAnalyzers.IsEmpty)
        {
            return [];
        }

        var compilationWithAnalyzers = compilation.WithAnalyzers(selectedAnalyzers, options: null);
        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync(cancellationToken);

        return diagnostics.Select(d => RoslynDiagnosticMapper.ToDomainDiagnostic(d, compilation)).ToList();
    }
}
