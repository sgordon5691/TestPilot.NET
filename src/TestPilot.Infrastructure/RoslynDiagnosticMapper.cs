using TestPilot.Domain;

namespace TestPilot.Infrastructure;

/// <summary>
/// Converts compiler-produced <see cref="Microsoft.CodeAnalysis.Diagnostic"/> instances into
/// the Domain's framework-agnostic <see cref="Diagnostic"/> model, so Roslyn analyzer output
/// and result-analysis diagnostics report through the same <c>IReportGenerator</c> path.
/// </summary>
public static class RoslynDiagnosticMapper
{
    public static Diagnostic ToDomainDiagnostic(Microsoft.CodeAnalysis.Diagnostic diagnostic)
    {
        SourceLocation? location = null;

        if (diagnostic.Location.IsInSource)
        {
            var lineSpan = diagnostic.Location.GetLineSpan();
            location = new SourceLocation
            {
                FilePath = lineSpan.Path,
                Line = lineSpan.StartLinePosition.Line + 1,
            };
        }

        return new Diagnostic
        {
            RuleId = diagnostic.Id,
            Severity = ToDomainSeverity(diagnostic.Severity),
            Message = diagnostic.GetMessage(),
            Location = location,
        };
    }

    private static DiagnosticSeverity ToDomainSeverity(Microsoft.CodeAnalysis.DiagnosticSeverity severity) => severity switch
    {
        Microsoft.CodeAnalysis.DiagnosticSeverity.Error => DiagnosticSeverity.Error,
        Microsoft.CodeAnalysis.DiagnosticSeverity.Warning => DiagnosticSeverity.Warning,
        _ => DiagnosticSeverity.Info,
    };
}
