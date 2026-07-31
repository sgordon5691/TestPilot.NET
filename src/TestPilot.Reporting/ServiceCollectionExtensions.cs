using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;
using TestPilot.Reporting.Console;
using TestPilot.Reporting.Html;
using TestPilot.Reporting.Json;
using TestPilot.Reporting.Markdown;
using TestPilot.Reporting.Sarif;

namespace TestPilot.Reporting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotReporting(this IServiceCollection services)
    {
        return services
            .AddSingleton<IReportGenerator, ConsoleReportGenerator>()
            .AddSingleton<IReportGenerator, JsonReportGenerator>()
            .AddSingleton<IReportGenerator, MarkdownReportGenerator>()
            .AddSingleton<IReportGenerator, SarifReportGenerator>()
            .AddSingleton<IReportGenerator, HtmlReportGenerator>();
    }
}
