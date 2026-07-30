namespace TestPilot.Domain;

public sealed record Failure
{
    public required string Message { get; init; }
    public string? StackTrace { get; init; }
    public string? ExceptionType { get; init; }
}
