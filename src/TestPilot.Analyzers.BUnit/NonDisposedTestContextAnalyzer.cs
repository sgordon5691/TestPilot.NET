using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers.BUnit;

/// <summary>
/// Flags a local bUnit context - <c>Bunit.BunitContext</c> (current) or <c>Bunit.TestContext</c>
/// (the pre-2.9 name, kept for codebases that haven't migrated yet) - created via <c>new(...)</c>
/// that isn't declared with a <c>using</c> declaration or statement. Both own the in-memory
/// renderer and DI container for a test; leaving either undisposed leaks that state across
/// tests within the same run.
///
/// Only the bare local-declaration form (<c>var ctx = new BunitContext();</c>) is flagged.
/// The older <c>using (var ctx = new BunitContext()) {{ }}</c> statement form is a different
/// syntax shape (its declaration lives inside the using-statement node, not as a standalone
/// local declaration) and never reaches this analyzer's registered syntax kind, so it is
/// correctly treated as already safe rather than needing separate handling.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NonDisposedTestContextAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "BUNIT0001";

    private static readonly ImmutableArray<string> ContextTypeFullNames = ImmutableArray.Create(
        "Bunit.BunitContext",
        "Bunit.TestContext");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "bUnit context should be disposed",
        messageFormat: "Local '{0}' creates a bUnit context that is never disposed; declare it "
            + "with 'using' so its renderer and DI container are cleaned up",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An undisposed bUnit context leaks its in-memory renderer and DI container across tests.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeLocalDeclaration, SyntaxKind.LocalDeclarationStatement);
    }

    private static void AnalyzeLocalDeclaration(SyntaxNodeAnalysisContext context)
    {
        var declaration = (LocalDeclarationStatementSyntax)context.Node;

        // "using var ctx = new TestContext();" already disposes correctly.
        if (declaration.UsingKeyword != default)
        {
            return;
        }

        foreach (var variable in declaration.Declaration.Variables)
        {
            if (variable.Initializer?.Value is not ObjectCreationExpressionSyntax objectCreation)
            {
                continue;
            }

            var typeInfo = context.SemanticModel.GetTypeInfo(objectCreation, context.CancellationToken);

            if (typeInfo.Type is not { } type || !ContextTypeFullNames.Contains(type.ToDisplayString()))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, variable.Identifier.GetLocation(), variable.Identifier.Text));
        }
    }
}
