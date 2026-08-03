namespace TestPilot.Domain;

public sealed record TestCase
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string FullyQualifiedName { get; init; }
    public required string FilePath { get; init; }
}
