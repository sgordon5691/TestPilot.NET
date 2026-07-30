using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using TestPilot.Domain;

namespace TestPilot.NUnit;

/// <summary>
/// Streams an NUnit3 test-run XML document (as produced by the NUnit console runner or
/// `dotnet test --logger nunit`) into a Domain <see cref="TestRun"/>, without materializing
/// the whole document in memory.
/// </summary>
internal static class NUnitResultXmlReader
{
    public static async Task<TestRun> ReadAsync(Stream resultFile, CancellationToken cancellationToken)
    {
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(resultFile, settings);

        // NUnit engine versions vary in exact timestamp/duration formatting, so these
        // fall back to safe defaults rather than throwing on a boundary parsing quirk.
        var timestamp = DateTimeOffset.UtcNow;
        var duration = TimeSpan.Zero;
        string? suiteId = null;
        var results = new List<TestCaseResult>();

        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (reader.Name)
            {
                case "test-run":
                    timestamp = ParseTimestamp(reader.GetAttribute("start-time"), timestamp);
                    duration = ParseDuration(reader.GetAttribute("duration"), duration);
                    break;

                // A single result file normally covers one assembly. If several assembly
                // suites are present, all their test-cases are still flattened into this
                // one TestRun, but SuiteId is taken from the first assembly encountered.
                case "test-suite" when suiteId is null && reader.GetAttribute("type") == "Assembly":
                    suiteId = reader.GetAttribute("name");
                    break;

                case "test-case":
                    using (var subtreeReader = reader.ReadSubtree())
                    {
                        var element = XElement.Load(subtreeReader);
                        results.Add(ParseTestCase(element));
                    }

                    break;
            }
        }

        return new TestRun
        {
            Id = Guid.NewGuid().ToString(),
            SuiteId = suiteId ?? "unknown",
            Timestamp = timestamp,
            Duration = duration,
            Results = results,
        };
    }

    private static TestCaseResult ParseTestCase(XElement element)
    {
        var testCaseId = (string?)element.Attribute("fullname")
            ?? (string?)element.Attribute("name")
            ?? "unknown";

        return new TestCaseResult
        {
            TestCaseId = testCaseId,
            Outcome = ParseOutcome((string?)element.Attribute("result")),
            Duration = ParseDuration((string?)element.Attribute("duration"), TimeSpan.Zero),
            Failure = ParseFailure(element.Element("failure")),
        };
    }

    private static Failure? ParseFailure(XElement? failureElement)
    {
        if (failureElement is null)
        {
            return null;
        }

        return new Failure
        {
            Message = (string?)failureElement.Element("message") ?? string.Empty,
            StackTrace = (string?)failureElement.Element("stack-trace"),
        };
    }

    private static TestOutcome ParseOutcome(string? result) => result switch
    {
        "Passed" => TestOutcome.Passed,
        "Failed" => TestOutcome.Failed,
        "Skipped" => TestOutcome.Skipped,
        _ => TestOutcome.Inconclusive,
    };

    private static DateTimeOffset ParseTimestamp(string? value, DateTimeOffset fallback)
    {
        if (value is null)
        {
            return fallback;
        }

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : fallback;
    }

    private static TimeSpan ParseDuration(string? value, TimeSpan fallback)
    {
        if (value is null)
        {
            return fallback;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : fallback;
    }
}
