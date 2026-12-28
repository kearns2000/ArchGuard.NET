using System.Text;
using ArchGuard.Reporting;

namespace ArchGuard.Cli;

internal static class GitHubOutput
{
    public const int DefaultAnnotationLimit = 20;

    public static void Write(
        ArchitectureScanResult result,
        IReadOnlyDictionary<string, SourceLocation> locations,
        TextWriter output,
        string? summaryPath,
        int annotationLimit = DefaultAnnotationLimit)
    {
        var failing = result.BaselineMode == BaselineMode.FailOnlyOnNewViolations
            ? result.NewViolations
            : result.Violations;

        var emitted = 0;
        foreach (var violation in failing)
        {
            if (emitted >= annotationLimit)
            {
                break;
            }

            locations.TryGetValue(violation.SourceType, out var location);
            output.WriteLine(FormatError(violation, location));
            emitted++;
        }

        if (failing.Count > annotationLimit)
        {
            output.WriteLine($"::notice::{EscapeData($"{failing.Count - annotationLimit} additional violation(s) were omitted from annotations. See the uploaded report for the full list.")}");
        }

        if (result.BaselineViolations.Count > 0)
        {
            output.WriteLine($"::notice::{EscapeData($"{result.BaselineViolations.Count} accepted baseline violation(s) were suppressed.")}");
        }

        if (!string.IsNullOrWhiteSpace(summaryPath))
        {
            File.AppendAllText(summaryPath, BuildSummary(result, failing));
        }
    }

    internal static string FormatError(ArchitectureViolation violation, SourceLocation? location)
    {
        var title = EscapeProperty($"{violation.RuleId} {violation.RuleName}");
        var message = EscapeData(
            $"{violation.SourceType} depends on {violation.TargetType}. {Remediation(violation)}");

        if (location is { File: not null, Line: > 0 })
        {
            return $"::error file={EscapeProperty(location.File)},line={location.Line},title={title}::{message}";
        }

        return $"::error title={title}::{message}";
    }

    internal static string EscapeData(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c == '%' || char.IsControl(c))
            {
                builder.Append('%');
                builder.Append(((int)c).ToString("X2"));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    internal static string EscapeProperty(string value) =>
        EscapeData(value)
            .Replace(":", "%3A", StringComparison.Ordinal)
            .Replace(",", "%2C", StringComparison.Ordinal);

    private static string Remediation(ArchitectureViolation violation) =>
        violation.RuleId == "SF007"
            ? "Break the cycle by removing one directed dependency."
            : "Remove the forbidden dependency or use a permitted contract.";

    private static string BuildSummary(ArchitectureScanResult result, IReadOnlyList<ArchitectureViolation> failing)
    {
        var builder = new StringBuilder();
        builder.AppendLine("## ArchGuard.NET");
        builder.AppendLine();
        builder.AppendLine($"- New or failing violations: {failing.Count}");
        builder.AppendLine($"- Accepted violations: {result.BaselineViolations.Count}");
        builder.AppendLine($"- Stale baseline entries: {result.StaleBaselineViolations.Count}");
        builder.AppendLine();
        foreach (var violation in failing)
        {
            builder.AppendLine($"- `{EscapeMarkdown(violation.RuleId)}` {EscapeMarkdown(violation.SourceType)} → {EscapeMarkdown(violation.TargetType ?? string.Empty)}");
        }

        return builder.ToString();
    }

    private static string EscapeMarkdown(string value) =>
        value.Replace("`", "'", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}

internal sealed record SourceLocation(string? File, int Line);
