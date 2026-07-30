namespace TestPilot.Domain;

public sealed record AnalysisResult
{
    public required string SuiteId { get; init; }
    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }
    public TestHealthMetrics? Metrics { get; init; }
}
