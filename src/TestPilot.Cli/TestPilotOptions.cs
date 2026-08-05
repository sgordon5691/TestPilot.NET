namespace TestPilot.Cli;

/// <summary>
/// Bound from a "testpilot.json" file in the current directory, if present. CLI flags always
/// take precedence over these values; these only fill in defaults when a flag is omitted.
/// </summary>
public sealed class TestPilotOptions
{
    public string? Format { get; set; }

    public string? HistoryDirectory { get; set; }

    public string? Project { get; set; }

    public string? Framework { get; set; }

    public string[]? DisabledAnalyzers { get; set; }

    public string[]? AnalyzerPlugins { get; set; }
}
