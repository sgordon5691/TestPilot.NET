using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace TestPilot.Analyzers.Playwright;

/// <summary>
/// Flags <c>Task.Delay(...)</c> calls inside methods that take a <c>Microsoft.Playwright.IPage</c>
/// parameter - a common raw-Playwright test signature. Playwright auto-waits for elements and
/// state; a hard-coded delay in that context is almost always standing in for one of its
/// built-in wait/assertion APIs (e.g. <c>Expect(locator).ToBeVisibleAsync()</c>), making tests
/// both slower than necessary and still prone to timing-dependent flakiness.
///
/// Scoped to methods with an <c>IPage</c> parameter only; test classes that instead use the
/// <c>Microsoft.Playwright.NUnit</c>/<c>.MSTest</c> base classes' ambient <c>Page</c> property
/// aren't covered yet.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardCodedDelayAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "PW0001";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Avoid Task.Delay in Playwright tests",
        messageFormat: "Avoid Task.Delay in a Playwright test method; prefer Playwright's built-in "
            + "auto-waiting or an explicit wait/assertion API instead of a fixed delay",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Playwright already waits for elements and state; a fixed delay is slower than "
            + "necessary and can still fail intermittently under load.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (method.Name != "Delay" || method.ContainingType?.ToDisplayString() != "System.Threading.Tasks.Task")
        {
            return;
        }

        if (context.ContainingSymbol is not IMethodSymbol containingMethod)
        {
            return;
        }

        var hasPageParameter = containingMethod.Parameters
            .Any(p => p.Type.ToDisplayString() == "Microsoft.Playwright.IPage");

        if (!hasPageParameter)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }
}
