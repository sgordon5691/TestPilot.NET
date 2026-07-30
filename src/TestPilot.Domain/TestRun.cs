namespace TestPilot.Domain;

public sealed record TestRun
{
    public required string Id { get; init; }
    public required string SuiteId { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required TimeSpan Duration { get; init; }
    public required IReadOnlyList<TestCaseResult> Results { get; init; }
}
