using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.Reporting.Markdown;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotMarkdownReporting(this IServiceCollection services)
    {
        return services.AddSingleton<IReportGenerator, MarkdownReportGenerator>();
    }
}
