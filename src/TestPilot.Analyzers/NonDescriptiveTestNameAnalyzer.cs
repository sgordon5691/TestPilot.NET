using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags test-attributed methods (NUnit <c>[Test]</c>, xUnit <c>[Fact]</c>, MSTest
/// <c>[TestMethod]</c>) whose name is still a generic placeholder like "Test", "Test1", or
/// "Test12" - the default name an IDE/template leaves behind, never renamed to describe what
/// the test actually verifies.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NonDescriptiveTestNameAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0003";

    private static readonly Regex GenericNamePattern = new("^Test[0-9]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Test method has a non-descriptive name",
        messageFormat: "Test method '{0}' has a generic, non-descriptive name; rename it to describe what it verifies",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A test named 'Test', 'Test1', etc. gives no indication of what it verifies, making failures "
            + "harder to triage and duplication harder to spot.");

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

        if (context.SemanticModel.GetDeclaredSymbol(methodDeclaration, context.CancellationToken) is not { } methodSymbol)
        {
            return;
        }

        if (!methodSymbol.IsTestMethod())
        {
            return;
        }

        if (!GenericNamePattern.IsMatch(methodSymbol.Name))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, methodDeclaration.Identifier.GetLocation(), methodSymbol.Name));
    }
}
