using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TestPilot.Analyzers;

namespace TestPilot.Infrastructure;

/// <summary>
/// Runs TestPilot's built-in Roslyn <see cref="DiagnosticAnalyzer"/>s against a compiled test
/// project and maps their output into the Domain diagnostic model.
/// </summary>
public static class RoslynAnalysisRunner
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(
        new EmptyTestMethodAnalyzer(),
        new ThreadSleepAnalyzer());

    public static async Task<IReadOnlyList<TestPilot.Domain.Diagnostic>> AnalyzeAsync(Compilation compilation, CancellationToken cancellationToken)
    {
        var compilationWithAnalyzers = compilation.WithAnalyzers(Analyzers, options: null);
        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync(cancellationToken);

        return diagnostics.Select(RoslynDiagnosticMapper.ToDomainDiagnostic).ToList();
    }
}
