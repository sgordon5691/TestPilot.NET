using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags a <c>static</c> field that is neither <c>readonly</c> nor <c>const</c>, declared in a
/// class that contains at least one test method. Static mutable state persists across every
/// test executed in the same run, making it a classic source of order-dependent flakiness.
///
/// <c>readonly</c> only guarantees the field's own reference doesn't change - a
/// <c>static readonly List&lt;T&gt;</c> can still have its contents mutated by one test and
/// leak into the next. That deeper case is deliberately out of scope here.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SharedMutableStateAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0004";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Static mutable field in a test class",
        messageFormat: "Field '{0}' is static and mutable; shared state between tests can cause order-dependent "
            + "failures. Make it 'readonly'/'const', or reset it in a per-test setup method.",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A static, non-readonly field is shared by every test that runs in the same process. One "
            + "test mutating it can change the outcome of another, depending on run order.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeField, SyntaxKind.FieldDeclaration);
    }

    private static void AnalyzeField(SyntaxNodeAnalysisContext context)
    {
        var fieldDeclaration = (FieldDeclarationSyntax)context.Node;

        foreach (var variable in fieldDeclaration.Declaration.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not IFieldSymbol fieldSymbol)
            {
                continue;
            }

            if (!fieldSymbol.IsStatic || fieldSymbol.IsReadOnly || fieldSymbol.IsConst)
            {
                continue;
            }

            var isInTestClass = fieldSymbol.ContainingType.GetMembers()
                .OfType<IMethodSymbol>()
                .Any(m => m.IsTestMethod());

            if (!isInTestClass)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, variable.Identifier.GetLocation(), fieldSymbol.Name));
        }
    }
}
