using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags a test method declared <c>async void</c> instead of <c>async Task</c>/<c>async
/// ValueTask</c>. Exceptions thrown after the first <c>await</c> in an <c>async void</c> method
/// escape to the SynchronizationContext instead of being observable by the caller, so the test
/// runner can't catch them - a genuinely failing async test can silently report as passed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidTestMethodAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0006";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Async test method returns void",
        messageFormat: "Test method '{0}' is 'async void'; exceptions thrown after the first await won't be observed by the test runner. Use 'async Task' instead.",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An 'async void' method can't be awaited, so the test runner has no way to observe an "
            + "exception thrown after the first await - the test can fail silently.");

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

        if (!methodSymbol.IsAsync || !methodSymbol.ReturnsVoid)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, methodDeclaration.Identifier.GetLocation(), methodSymbol.Name));
    }
}
