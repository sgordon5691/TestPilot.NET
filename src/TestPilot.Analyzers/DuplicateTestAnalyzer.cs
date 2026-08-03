using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags a test method whose body is structurally identical (ignoring whitespace and comments)
/// to an earlier test method declared in the same class - a common copy-paste-and-rename smell
/// that usually means the test should be parameterized or the duplicate removed. Only the
/// second (and later) occurrence of a duplicate is reported, so N identical tests produce N-1
/// diagnostics rather than one per pair.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DuplicateTestAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0005";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Duplicate test method body",
        messageFormat: "Test method '{0}' has the same body as test method '{1}'; consider parameterizing or removing the duplicate",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Two tests with identical bodies verify the same thing twice under different names, adding "
            + "maintenance cost without adding coverage.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
    }

    private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
    {
        var classDeclaration = (ClassDeclarationSyntax)context.Node;

        var testMethods = classDeclaration.Members
            .OfType<MethodDeclarationSyntax>()
            .Where(m => context.SemanticModel.GetDeclaredSymbol(m, context.CancellationToken) is { } symbol && symbol.IsTestMethod())
            .Select(m => (Method: m, Body: GetComparableBody(m)))
            .Where(t => t.Body is not null)
            .ToList();

        for (var i = 0; i < testMethods.Count; i++)
        {
            for (var j = i + 1; j < testMethods.Count; j++)
            {
                if (!testMethods[i].Body!.IsEquivalentTo(testMethods[j].Body!, topLevel: false))
                {
                    continue;
                }

                var earlier = testMethods[i].Method;
                var later = testMethods[j].Method;

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    later.Identifier.GetLocation(),
                    later.Identifier.Text,
                    earlier.Identifier.Text));

                break;
            }
        }
    }

    // A block body with at least one statement, or an expression body - either way, something
    // with actual content to compare. Empty blocks are excluded: two empty tests are already
    // covered by EmptyTestMethodAnalyzer (TP0001) and comparing them here would just be noise.
    private static SyntaxNode? GetComparableBody(MethodDeclarationSyntax method) => method.Body switch
    {
        { Statements.Count: > 0 } block => block,
        _ => method.ExpressionBody?.Expression,
    };
}
