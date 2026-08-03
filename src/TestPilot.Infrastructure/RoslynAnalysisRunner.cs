using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TestPilot.Analyzers;
using TestPilot.Analyzers.BUnit;
using TestPilot.Analyzers.Playwright;

namespace TestPilot.Infrastructure;

/// <summary>
/// Runs TestPilot's built-in Roslyn <see cref="DiagnosticAnalyzer"/>s against a compiled test
/// project and maps their output into the Domain diagnostic model. All built-in analyzers run
/// together regardless of which libraries the project actually uses - each one only reports
/// when its target symbols (e.g. Bunit.TestContext, Microsoft.Playwright.IPage) are present, so
/// this is harmless for projects that don't reference them. A plugin system for selectively
/// loading only some analyzer packages is future work, not needed for V1.
/// </summary>
public static class RoslynAnalysisRunner
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(
        new EmptyTestMethodAnalyzer(),
        new ThreadSleepAnalyzer(),
        new NonDescriptiveTestNameAnalyzer(),
        new SharedMutableStateAnalyzer(),
        new DuplicateTestAnalyzer(),
        new AsyncVoidTestMethodAnalyzer(),
        new NonDisposedTestContextAnalyzer(),
        new HardCodedDelayAnalyzer());

    public static async Task<IReadOnlyList<TestPilot.Domain.Diagnostic>> AnalyzeAsync(Compilation compilation, CancellationToken cancellationToken)
    {
        var compilationWithAnalyzers = compilation.WithAnalyzers(Analyzers, options: null);
        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync(cancellationToken);

        return diagnostics.Select(d => RoslynDiagnosticMapper.ToDomainDiagnostic(d, compilation)).ToList();
    }
}
