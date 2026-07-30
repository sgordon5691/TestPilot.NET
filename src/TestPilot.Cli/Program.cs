using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TestPilot.Application;
using TestPilot.Cli;
using TestPilot.Infrastructure;
using TestPilot.MSTest;
using TestPilot.NUnit;
using TestPilot.Reporting.Console;
using TestPilot.Reporting.Json;
using TestPilot.Reporting.Markdown;
using TestPilot.XUnit;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddJsonFile("testpilot.json", optional: true, reloadOnChange: false);
builder.Services.Configure<TestPilotOptions>(builder.Configuration);
builder.Services.AddTestPilotCli();
builder.Services.AddTestPilotApplication();
builder.Services.AddTestPilotInfrastructure();
builder.Services.AddTestPilotNUnit();
builder.Services.AddTestPilotXUnit();
builder.Services.AddTestPilotMSTest();
builder.Services.AddTestPilotConsoleReporting();
builder.Services.AddTestPilotJsonReporting();
builder.Services.AddTestPilotMarkdownReporting();

using var host = builder.Build();

var rootCommand = new RootCommand("TestPilot.NET - a test intelligence platform for .NET.");
rootCommand.Subcommands.Add(AnalyzeCommand.Create(host.Services));
rootCommand.Subcommands.Add(ChangedFilesCommand.Create());

return await rootCommand.Parse(args).InvokeAsync();
