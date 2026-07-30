# TestPilot.NET Analysis Report

**Suite:** MyTests.dll

## Health Metrics

| Metric | Value |
| --- | --- |
| Flakiness Score | 5.0 % |
| Average Duration | 00:00:01.2340000 |
| Runs Analyzed | 10 |

## Diagnostics (2)

| Severity | Rule | Test Case | Message |
| --- | --- | --- | --- |
| Warning | FLAKY001 | MyNamespace.MyTests.Flaky | Test failed intermittently across recent runs. |
| Info | SLOW002 | MyNamespace.MyTests.Slow | Test is slower than the suite average. |
