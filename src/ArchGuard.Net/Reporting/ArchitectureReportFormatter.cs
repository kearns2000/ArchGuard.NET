namespace ArchGuard.Reporting;

/// <summary>
/// Formats architecture scan results for test failures and CI output.
/// </summary>
public static class ArchitectureReportFormatter
{
    /// <summary>
    /// Builds a readable failure message for the given scan result.
    /// </summary>
    public static string FormatFailureMessage(ArchitectureScanResult result)
    {
        if (result.BaselineMode == BaselineMode.Update && result.BaselineWriteCount is not null)
        {
            return $"ArchGuard.NET updated the baseline with {result.BaselineWriteCount} violation(s).\n" +
                   $"  File: {result.BaselinePath}";
        }

        if (result.BaselineMode == BaselineMode.FailOnlyOnNewViolations &&
            result.BaselinePath is not null &&
            !File.Exists(result.BaselinePath) &&
            result.HasViolations)
        {
            return BuildMissingBaselineMessage(result);
        }

        var violationsToReport = result.BaselineMode switch
        {
            BaselineMode.FailOnlyOnNewViolations => result.NewViolations,
            BaselineMode.FailOnAnyViolation or BaselineMode.None => result.Violations,
            BaselineMode.Update => [],
            _ => result.Violations
        };

        if (violationsToReport.Count == 0)
        {
            return "ArchGuard.NET found no architecture violations.";
        }

        var builder = new System.Text.StringBuilder();
        var headline = result.BaselineMode == BaselineMode.FailOnlyOnNewViolations
            ? $"ArchGuard.NET found {violationsToReport.Count} new architecture violation(s)."
            : $"ArchGuard.NET found {violationsToReport.Count} architecture violation(s).";
        builder.AppendLine(headline);
        builder.AppendLine();

        if (result.BaselinePath is not null && result.BaselineMode == BaselineMode.FailOnlyOnNewViolations)
        {
            builder.AppendLine("Baseline:");
            builder.AppendLine($"  File: {result.BaselinePath}");
            builder.AppendLine($"  Suppressed existing violations: {result.BaselineViolations.Count}");
            builder.AppendLine($"  Stale baseline entries: {result.StaleBaselineViolations.Count}");
            builder.AppendLine();
        }

        foreach (var group in violationsToReport.GroupBy(v => v.RuleId).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var ruleName = group.First().RuleName;
            builder.AppendLine($"{group.Key} {ruleName}");

            foreach (var violation in group.OrderBy(v => v.SourceType, StringComparer.Ordinal))
            {
                builder.Append("  ").Append(violation.SourceType);
                if (!string.IsNullOrEmpty(violation.TargetType))
                {
                    builder.AppendLine();
                    builder.Append("    depends on ").Append(violation.TargetType);
                }

                builder.AppendLine();
            }

            builder.AppendLine();
        }

        if (result.BaselinePath is not null && result.BaselineMode == BaselineMode.FailOnlyOnNewViolations)
        {
            builder.AppendLine("To accept the current violations temporarily, run the test with UpdateBaseline().");
        }

        return builder.ToString().TrimEnd();
    }

    private static string BuildMissingBaselineMessage(ArchitectureScanResult result)
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine($"ArchGuard.NET found {result.Violations.Count} architecture violation(s), but no baseline file exists.");
        builder.AppendLine();
        builder.AppendLine("Baseline:");
        builder.AppendLine($"  File: {result.BaselinePath}");
        builder.AppendLine("  The baseline file was not found.");
        builder.AppendLine();
        builder.AppendLine("Create a baseline by running the test with UpdateBaseline():");
        builder.AppendLine();
        builder.AppendLine("  .WithBaseline(\"architecture-baseline.json\")");
        builder.AppendLine("  .UpdateBaseline()");
        builder.AppendLine("  .Assert();");
        builder.AppendLine();
        builder.AppendLine("All current violations are treated as new until a baseline exists.");
        return builder.ToString().TrimEnd();
    }
}
