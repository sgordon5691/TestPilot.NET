using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestPilot.Domain;

namespace TestPilot.Infrastructure;

/// <summary>
/// Converts compiler-produced <see cref="Microsoft.CodeAnalysis.Diagnostic"/> instances into
/// the Domain's framework-agnostic <see cref="Diagnostic"/> model, so Roslyn analyzer output
/// and result-analysis diagnostics report through the same <c>IReportGenerator</c> path.
/// </summary>
public static class RoslynDiagnosticMapper
{
    public static Diagnostic ToDomainDiagnostic(Microsoft.CodeAnalysis.Diagnostic diagnostic, Microsoft.CodeAnalysis.Compilation compilation)
    {
        SourceLocation? location = null;
        string? testCaseId = null;

        if (diagnostic.Location.IsInSource)
        {
            var lineSpan = diagnostic.Location.GetLineSpan();
            location = new SourceLocation
            {
                FilePath = lineSpan.Path,
                Line = lineSpan.StartLinePosition.Line + 1,
            };

            testCaseId = FindEnclosingTestCaseId(diagnostic.Location, compilation);
        }

        return new Diagnostic
        {
            RuleId = diagnostic.Id,
            Severity = ToDomainSeverity(diagnostic.Severity),
            Message = diagnostic.GetMessage(),
            Location = location,
            TestCaseId = testCaseId,
        };
    }

    // Resolves the fully-qualified name of the method the diagnostic's location falls inside,
    // using the same "ContainingType.MethodName" format the framework adapters use for
    // TestCase.Id, so a Roslyn diagnostic's TestCaseId lines up with the rest of the domain
    // model instead of only being recoverable by parsing the method name out of the message text.
    private static string? FindEnclosingTestCaseId(Microsoft.CodeAnalysis.Location location, Microsoft.CodeAnalysis.Compilation compilation)
    {
        if (location.SourceTree is not { } tree)
        {
            return null;
        }

        var root = tree.GetRoot();
        var node = root.FindNode(location.SourceSpan);

        var methodDeclaration = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();

        if (methodDeclaration is null)
        {
            return null;
        }

        var semanticModel = compilation.GetSemanticModel(tree);

        if (semanticModel.GetDeclaredSymbol(methodDeclaration) is not { } methodSymbol)
        {
            return null;
        }

        return $"{methodSymbol.ContainingType.ToDisplayString()}.{methodSymbol.Name}";
    }

    private static DiagnosticSeverity ToDomainSeverity(Microsoft.CodeAnalysis.DiagnosticSeverity severity) => severity switch
    {
        Microsoft.CodeAnalysis.DiagnosticSeverity.Error => DiagnosticSeverity.Error,
        Microsoft.CodeAnalysis.DiagnosticSeverity.Warning => DiagnosticSeverity.Warning,
        _ => DiagnosticSeverity.Info,
    };
}
