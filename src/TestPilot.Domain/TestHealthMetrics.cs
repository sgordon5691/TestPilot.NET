namespace TestPilot.Domain;

public sealed record TestHealthMetrics
{
    public required string SuiteId { get; init; }
    public required double FlakinessScore { get; init; }
    public required TimeSpan AverageDuration { get; init; }
    public required int TotalRunsAnalyzed { get; init; }
}
