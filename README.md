# TestPilot.NET

> **Making automated tests smarter.**

TestPilot.NET is an open-source **test intelligence platform** for .NET that sits on top of your existing test framework (NUnit today; xUnit and MSTest planned) and tells you things your test runner won't: which tests are flaky, which are slow relative to the rest of your suite, and where your test *source* itself has quality problems like empty tests or `Thread.Sleep`-based waits.

It doesn't run your tests. It reads the results your framework already produces, optionally looks at your test project's source via Roslyn, and reports on the health of your suite.

---

## Status: V1 available

The core pipeline works end-to-end today: **parse NUnit results → analyze test health → report**, plus real Roslyn-based source analysis and basic git integration. See [What's in V1](#whats-in-v1) below for the exact feature list, and [Roadmap](#roadmap) for what's next.

---

## Quick start

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (build and runtime).

```bash
git clone https://github.com/sgordon5691/TestPilot.NET.git
cd TestPilot.NET
dotnet build TestPilot.slnx
```

The repo includes a small sample NUnit project at `Test Projects/SampleApp.Tests` with a deliberate mix of a slow test, an empty test, and a flaky test, so you can see TestPilot do something interesting immediately:

```bash
# 1. Run the sample project's tests and produce an NUnit3 XML result file.
#    --results-directory pins down where the logger's relative path resolves, regardless
#    of your current directory - a known quirk of the NUnit test logger, not TestPilot.
dotnet test "Test Projects/SampleApp.Tests" --results-directory "Test Projects/SampleApp.Tests" --logger "nunit;LogFilePath=result.xml"

# 2. Analyze it.
dotnet run --project src/TestPilot.Cli -- analyze "Test Projects/SampleApp.Tests/result.xml" --project "Test Projects/SampleApp.Tests/SampleApp.Tests.csproj"
```

You should see output like:

```
TestPilot.NET Analysis Report
Suite: SampleApp.Tests.dll

Health Metrics:
  Flakiness Score:   0.0 %
  Average Duration:  00:00:00.2177069
  Runs Analyzed:     1

Diagnostics (3):
  [INFO] SLOW001: Test averages 208ms, 4.8x the suite average of 44ms. (TestCase: SampleApp.Tests.CalculatorTests.SlowOperation_CompletesEventually)
  [WARNING] TP0001: Test method 'NotImplementedYet' has an empty body and does not verify anything
  [WARNING] TP0002: Avoid calling Thread.Sleep in test code; it slows down the suite and can cause timing-dependent flakiness
```

Run steps 1–2 a few more times in a row and you'll also see `FLAKY001` appear once the sample's intentionally non-deterministic test has landed on both outcomes across your accumulated run history.

Point it at your own NUnit project the same way — swap the paths for your own test project's `.csproj` and result file.

---

## Usage

### `testpilot analyze`

```
testpilot analyze <result-file> [--format console|json|markdown] [--output <path>] [--history-dir <dir>] [--project <csproj>]
```

| Option | Description |
|---|---|
| `<result-file>` | Path to an NUnit3 XML result file (required). |
| `--format` | `console` (default), `json`, or `markdown`. |
| `--output` | Write the report to a file instead of stdout. |
| `--history-dir` | Directory for TestPilot's local run-history store. Default: `.testpilot`. |
| `--project` | Path to the test project's `.csproj`. Enables real Roslyn-based test discovery and the built-in Roslyn analyzers (`TP0001`, `TP0002`). Without it, TestPilot still runs the history-based analyzers (`FLAKY001`, `SLOW001`), just without source-level diagnostics. |

### `testpilot changed-files`

```
testpilot changed-files --since <ref> [--repo <path>]
```

Lists files changed since a given git ref (commit SHA, branch, tag), including uncommitted changes — the building block for future test-impact analysis (not implemented yet).

### Configuration file

Drop a `testpilot.json` in your working directory to set defaults instead of repeating flags:

```json
{
  "format": "markdown",
  "historyDirectory": ".testpilot",
  "project": "MyProject.Tests/MyProject.Tests.csproj"
}
```

CLI flags always override `testpilot.json`, which overrides the built-in defaults.

### Diagnostics reference

| Rule ID | Source | What it flags |
|---|---|---|
| `FLAKY001` | Application analyzer | A test with both passing and failing outcomes across recorded history. |
| `SLOW001` | Application analyzer | A test averaging more than 3x the suite's own average duration. |
| `TP0001` | Roslyn analyzer | A `[Test]`-attributed method with an empty body. |
| `TP0002` | Roslyn analyzer | A call to `Thread.Sleep` in test code. |

---

## What's in V1

- **NUnit adapter** — streaming NUnit3 XML result parsing; Roslyn-based discovery of `[Test]`-attributed methods.
- **Analysis pipeline** — pluggable `IAnalyzer` pipeline; ships `FLAKY001` and `SLOW001`.
- **Roslyn analyzers** — `TP0001` (empty test) and `TP0002` (`Thread.Sleep` usage), runnable both by TestPilot's own CLI and as a normal analyzer package in an IDE/build.
- **Reporting** — Console, JSON, and Markdown report generators.
- **Run history** — local, append-only JSON-Lines store (`.testpilot/history/`) so flaky/slow detection improves as you accumulate runs.
- **Real source discovery** — `--project` loads your test project via MSBuildWorkspace for genuine Roslyn-based analysis, not just result-file parsing.
- **Git integration (basic)** — `changed-files` lists what changed since a ref, via LibGit2Sharp.
- **Configuration** — `testpilot.json` for repo-committed defaults.

### Not yet built

- xUnit / MSTest adapters
- HTML / SARIF reporters
- Test-impact analysis (mapping changed files to affected tests)
- AI-assisted insights
- Additional Roslyn analyzers (poor naming, shared mutable state, duplicate tests, improper async usage, etc.)

---

## Architecture

Clean Architecture, dependency direction enforced by an automated test suite (`TestPilot.ArchitectureTests`):

```
Presentation (Cli)
      ↓
Application (analysis pipeline, built-in analyzers)
      ↓
Domain (models, zero external dependencies)
      ↑
Infrastructure / NUnit adapter / Reporting / Roslyn analyzers
```

`Domain` and `Application` never reference NUnit, Roslyn, Git, MSBuild, or any AI provider directly — those live in `Infrastructure` and the adapter/reporting/analyzer projects, isolated behind interfaces defined in `Domain`/`Abstractions`.

```
src/
  TestPilot.Domain            Core models: TestSuite, TestCase, TestRun, Diagnostic, AnalysisResult, ...
  TestPilot.Application        AnalysisPipeline, FlakyTestAnalyzer, SlowTestAnalyzer
  TestPilot.Abstractions       Plugin contracts: ITestFrameworkAdapter, IAnalyzer, IReportGenerator, IHistoryStore
  TestPilot.Infrastructure      History store, MSBuildWorkspace loader, git integration, Roslyn diagnostic mapping
  TestPilot.Analyzers            Roslyn DiagnosticAnalyzers (TP0001, TP0002)
  TestPilot.NUnit                NUnit result parsing + test discovery
  TestPilot.Reporting.Console
  TestPilot.Reporting.Json
  TestPilot.Reporting.Markdown
  TestPilot.Cli                   Composition root / CLI entry point

tests/
  TestPilot.Domain.Tests, TestPilot.Application.Tests, TestPilot.NUnit.Tests,
  TestPilot.Infrastructure.Tests, TestPilot.Analyzers.Tests, TestPilot.Reporting.Tests,
  TestPilot.ArchitectureTests, TestPilot.Cli.IntegrationTests
```

Building the solution (`dotnet build TestPilot.slnx`) and running the full test suite (`dotnet test TestPilot.slnx`) requires only the .NET 8 SDK.

---

## Roadmap

**Done (V1):**
- Core architecture, NUnit adapter, analysis pipeline, Roslyn analyzers, all three reporters, run history, real source discovery, basic git integration, configuration file.

**Next:**
- Test-impact analysis built on the existing `changed-files` primitive
- Additional Roslyn analyzers (naming, shared state, duplicate tests, async usage)
- HTML and SARIF reporters
- xUnit and MSTest adapters

**Later:**
- Optional AI-assisted insights (never required — everything above works without one)
- IDE extensions (VS Code, Visual Studio, Rider)
- Web dashboard

---

## Contributing

Contributions, suggestions, feature requests, and bug reports are welcome. Formal contribution guidelines will be published as the project matures; for now, issues and PRs are the best way to get involved.

---

## License

MIT — see [LICENSE](LICENSE).
