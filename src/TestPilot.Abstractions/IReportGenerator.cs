using TestPilot.Domain;

namespace TestPilot.Abstractions;

public interface IReportGenerator
{
    string Format { get; }

    Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken);
}
