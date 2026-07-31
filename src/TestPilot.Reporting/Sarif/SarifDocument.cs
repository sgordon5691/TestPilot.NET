using System.Text.Json.Serialization;

namespace TestPilot.Reporting.Sarif;

internal sealed record SarifLog
{
    [JsonPropertyName("$schema")]
    public string Schema { get; init; } = "https://raw.githubusercontent.com/oasis-tcs/sarif-spec/master/Schemata/sarif-schema-2.1.0.json";

    public string Version { get; init; } = "2.1.0";

    public required IReadOnlyList<SarifRun> Runs { get; init; }
}

internal sealed record SarifRun
{
    public required SarifTool Tool { get; init; }

    public required IReadOnlyList<SarifResult> Results { get; init; }
}

internal sealed record SarifTool
{
    public required SarifDriver Driver { get; init; }
}

internal sealed record SarifDriver
{
    public string Name { get; init; } = "TestPilot.NET";

    public string InformationUri { get; init; } = "https://github.com/sgordon5691/TestPilot.NET";

    public required IReadOnlyList<SarifRule> Rules { get; init; }
}

internal sealed record SarifRule
{
    public required string Id { get; init; }

    public SarifMessage? ShortDescription { get; init; }
}

internal sealed record SarifResult
{
    public required string RuleId { get; init; }

    public required string Level { get; init; }

    public required SarifMessage Message { get; init; }

    public IReadOnlyList<SarifLocation>? Locations { get; init; }
}

internal sealed record SarifMessage
{
    public required string Text { get; init; }
}

internal sealed record SarifLocation
{
    public required SarifPhysicalLocation PhysicalLocation { get; init; }
}

internal sealed record SarifPhysicalLocation
{
    public required SarifArtifactLocation ArtifactLocation { get; init; }

    public SarifRegion? Region { get; init; }
}

internal sealed record SarifArtifactLocation
{
    public required string Uri { get; init; }
}

internal sealed record SarifRegion
{
    public required int StartLine { get; init; }
}
