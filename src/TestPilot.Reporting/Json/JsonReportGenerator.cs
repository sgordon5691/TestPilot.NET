using System.Text.Json;
using System.Text.Json.Serialization;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Reporting.Json;

public sealed class JsonReportGenerator : IReportGenerator
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public string Format => "json";

    public Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken)
        => JsonSerializer.SerializeAsync(output, result, Options, cancellationToken);
}
