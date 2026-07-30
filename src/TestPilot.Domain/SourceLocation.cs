namespace TestPilot.Domain;

public sealed record SourceLocation
{
    public required string FilePath { get; init; }
    public required int Line { get; init; }
}
