using TestPilot.Domain;

namespace TestPilot.Abstractions;

public interface IHistoryStore
{
    Task AppendAsync(TestRun run, CancellationToken cancellationToken);

    Task<IReadOnlyList<TestRun>> GetHistoryAsync(string suiteId, CancellationToken cancellationToken);
}
