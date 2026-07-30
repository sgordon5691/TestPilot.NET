namespace TestPilot.Domain;

public sealed record TestCaseResult
{
    public required string TestCaseId { get; init; }
    public required TestOutcome Outcome { get; init; }
    public required TimeSpan Duration { get; init; }
    public Failure? Failure { get; init; }
}
