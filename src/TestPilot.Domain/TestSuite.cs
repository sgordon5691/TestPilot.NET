namespace TestPilot.Domain;

public sealed record TestSuite
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<TestCase> TestCases { get; init; }
}
