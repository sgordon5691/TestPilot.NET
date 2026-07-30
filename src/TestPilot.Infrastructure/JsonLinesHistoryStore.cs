using System.Text.Json;
using System.Text.Json.Serialization;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Infrastructure;

/// <summary>
/// Append-only local history store: one JSON-Lines file per suite under
/// "{rootDirectory}/history/{suiteId}.jsonl", one line per <see cref="TestRun"/>.
/// </summary>
public sealed class JsonLinesHistoryStore : IHistoryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _historyDirectory;

    public JsonLinesHistoryStore(string? rootDirectory = null)
    {
        _historyDirectory = Path.Combine(rootDirectory ?? ".testpilot", "history");
    }

    public async Task AppendAsync(TestRun run, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_historyDirectory);

        var line = JsonSerializer.Serialize(run, Options);
        await File.AppendAllTextAsync(GetPathForSuite(run.SuiteId), line + "\n", cancellationToken);
    }

    public async Task<IReadOnlyList<TestRun>> GetHistoryAsync(string suiteId, CancellationToken cancellationToken)
    {
        var path = GetPathForSuite(suiteId);

        if (!File.Exists(path))
        {
            return [];
        }

        var runs = new List<TestRun>();

        await foreach (var line in File.ReadLinesAsync(path, cancellationToken))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var run = JsonSerializer.Deserialize<TestRun>(line, Options);
            if (run is not null)
            {
                runs.Add(run);
            }
        }

        return runs;
    }

    private string GetPathForSuite(string suiteId)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var safeName = new string(suiteId.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());
        return Path.Combine(_historyDirectory, $"{safeName}.jsonl");
    }
}
