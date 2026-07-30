using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace TestPilot.Analyzers;

/// <summary>
/// Flags calls to <c>Thread.Sleep</c> in test code: fixed delays slow down the suite and
/// are a common source of timing-dependent flakiness under load.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThreadSleepAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "TP0002";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Avoid Thread.Sleep in tests",
        messageFormat: "Avoid calling Thread.Sleep in test code; it slows down the suite and can cause timing-dependent flakiness",
        category: "TestPilot.Quality",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Thread.Sleep introduces a fixed delay that slows down suites and can fail intermittently "
            + "under load. Prefer polling helpers or framework-specific async wait utilities.");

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

        if (method.Name != "Sleep" || method.ContainingType?.ToDisplayString() != "System.Threading.Thread")
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }
}
