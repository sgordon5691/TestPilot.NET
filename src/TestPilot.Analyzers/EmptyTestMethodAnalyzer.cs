using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags NUnit <c>[Test]</c>-attributed methods with an empty body - they compile and
/// "pass" while verifying nothing, which is a common way for a test to silently rot.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyTestMethodAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0001";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Test method has an empty body",
        messageFormat: "Test method '{0}' has an empty body and does not verify anything",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Empty test methods provide no verification and should be implemented or removed.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var methodDeclaration = (MethodDeclarationSyntax)context.Node;

        if (methodDeclaration.Body is not { Statements.Count: 0 })
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(methodDeclaration, context.CancellationToken) is not { } methodSymbol)
        {
            return;
        }

        var isTest = methodSymbol.GetAttributes()
            .Any(a => a.AttributeClass?.ToDisplayString() == "NUnit.Framework.TestAttribute");

        if (!isTest)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, methodDeclaration.Identifier.GetLocation(), methodSymbol.Name));
    }
}
