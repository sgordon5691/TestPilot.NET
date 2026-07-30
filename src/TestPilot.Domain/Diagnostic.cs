namespace TestPilot.Domain;

public sealed record Diagnostic
{
    public required string RuleId { get; init; }
    public required DiagnosticSeverity Severity { get; init; }
    public required string Message { get; init; }
    public string? TestCaseId { get; init; }
    public SourceLocation? Location { get; init; }
}
