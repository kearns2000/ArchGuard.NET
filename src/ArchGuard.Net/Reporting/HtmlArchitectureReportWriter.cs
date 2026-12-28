using System.Text;

namespace ArchGuard.Reporting;

/// <summary>
/// Writes a self-contained HTML architecture report that works offline.
/// </summary>
public static class HtmlArchitectureReportWriter
{
    /// <summary>
    /// Writes an HTML report for the given scan result.
    /// </summary>
    public static void Write(
        ArchitectureScanResult result,
        string outputPath,
        HtmlReportContext? context = null)
    {
        var html = Render(result, context);
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, html);
    }

    /// <summary>
    /// Renders a self-contained HTML report.
    /// </summary>
    public static string Render(ArchitectureScanResult result, HtmlReportContext? context = null)
    {
        context ??= new HtmlReportContext();
        var outcome = ResolveOutcome(result);
        var newCount = result.BaselineMode == BaselineMode.FailOnlyOnNewViolations
            ? result.NewViolations.Count
            : result.Violations.Count;
        var accepted = result.BaselineViolations;
        var stale = result.StaleBaselineViolations;
        var failing = result.BaselineMode == BaselineMode.FailOnlyOnNewViolations
            ? result.NewViolations
            : result.Violations;

        var builder = new StringBuilder();
        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"en-GB\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\" />");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />");
        builder.AppendLine("<title>ArchGuard.NET architecture report</title>");
        builder.AppendLine("<style>");
        builder.AppendLine("body{font-family:Segoe UI,Helvetica,Arial,sans-serif;margin:2rem;color:#1b1b1b;background:#fff;line-height:1.45;}");
        builder.AppendLine("h1,h2,h3{color:#102a43;}");
        builder.AppendLine(".banner{padding:1rem 1.25rem;border:2px solid #102a43;margin-bottom:1.5rem;}");
        builder.AppendLine(".fail{border-color:#9b1c1c;background:#fde8e8;}");
        builder.AppendLine(".pass{border-color:#0f6b3c;background:#e5f6ec;}");
        builder.AppendLine(".muted{color:#334e68;}");
        builder.AppendLine("table{border-collapse:collapse;width:100%;margin:1rem 0;}");
        builder.AppendLine("th,td{border:1px solid #bcccdc;padding:0.4rem 0.6rem;text-align:left;vertical-align:top;}");
        builder.AppendLine("th{background:#f0f4f8;}");
        builder.AppendLine(".tag{display:inline-block;border:1px solid #102a43;padding:0 0.4rem;margin-right:0.3rem;font-size:0.85rem;}");
        builder.AppendLine("svg text{font-family:Segoe UI,Helvetica,Arial,sans-serif;font-size:12px;fill:#102a43;}");
        builder.AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body>");
        builder.AppendLine($"<div class=\"banner {(outcome == "Passed" ? "pass" : "fail")}\">");
        builder.AppendLine($"<h1>Outcome: {ReportText.Html(outcome)}</h1>");
        builder.AppendLine($"<p>New or failing violations: {newCount}. Accepted violations: {accepted.Count}. Stale baseline entries: {stale.Count}.</p>");
        builder.AppendLine("<p>Status is shown in text as well as colour.</p>");
        builder.AppendLine("</div>");

        builder.AppendLine("<h2>Scan scope</h2>");
        builder.AppendLine("<ul>");
        builder.AppendLine($"<li>Assemblies: {ReportText.Html(string.Join(", ", context.Assemblies))}</li>");
        builder.AppendLine($"<li>Rules: {ReportText.Html(string.Join(", ", context.Rules))}</li>");
        builder.AppendLine($"<li>Scope note: {ReportText.Html(context.ScopeNote)}</li>");
        builder.AppendLine("</ul>");

        WriteViolationSection(builder, "New violations", failing);
        WriteViolationSection(builder, "Accepted violations", accepted);
        WriteViolationSection(builder, "Stale baseline entries", stale);

        builder.AppendLine("<h2>Dependency visual</h2>");
        builder.AppendLine("<p>The diagram is generated from the scanned scope. Labels are also listed in the text alternative.</p>");
        builder.AppendLine(RenderSvg(context.GraphEdges, result, context.MaxGraphNodes, out var omitted));
        if (omitted.Count > 0)
        {
            builder.AppendLine($"<p>The diagram was truncated. {omitted.Count} node(s) were omitted: {ReportText.Html(string.Join(", ", omitted))}.</p>");
        }

        builder.AppendLine("<h3>Text alternative</h3>");
        builder.AppendLine("<ul>");
        foreach (var edge in context.GraphEdges
                     .OrderBy(e => e.Source, StringComparer.Ordinal)
                     .ThenBy(e => e.Target, StringComparer.Ordinal))
        {
            builder.AppendLine($"<li>{ReportText.Html(edge.Source)} depends on {ReportText.Html(edge.Target)}. Example: {ReportText.Html(edge.ExampleSourceType)} to {ReportText.Html(edge.ExampleTargetType)}.</li>");
        }

        if (context.GraphEdges.Count == 0)
        {
            builder.AppendLine("<li>No grouped dependency edges were recorded for this scan.</li>");
        }

        builder.AppendLine("</ul>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");
        return builder.ToString();
    }

    private static string ResolveOutcome(ArchitectureScanResult result)
    {
        if (result.BaselineMode == BaselineMode.FailOnlyOnNewViolations)
        {
            return result.HasNewViolations ? "Failed" : "Passed";
        }

        return result.HasViolations ? "Failed" : "Passed";
    }

    private static void WriteViolationSection(
        StringBuilder builder,
        string title,
        IReadOnlyList<ArchitectureViolation> violations)
    {
        builder.AppendLine($"<h2>{ReportText.Html(title)} ({violations.Count})</h2>");
        if (violations.Count == 0)
        {
            builder.AppendLine("<p>None.</p>");
            return;
        }

        foreach (var ruleGroup in violations.GroupBy(v => v.RuleId).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var ruleName = ruleGroup.First().RuleName;
            builder.AppendLine($"<h3>{ReportText.Html(ruleGroup.Key)} {ReportText.Html(ruleName)}</h3>");

            foreach (var moduleGroup in ruleGroup
                         .GroupBy(ModuleLabel)
                         .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                builder.AppendLine($"<p><span class=\"tag\">module</span> {ReportText.Html(moduleGroup.Key)}</p>");
                builder.AppendLine("<table><thead><tr><th>Source</th><th>Target</th><th>Detail</th><th>Remediation</th></tr></thead><tbody>");
                foreach (var violation in moduleGroup.OrderBy(v => v.SourceType, StringComparer.Ordinal).ThenBy(v => v.TargetType, StringComparer.Ordinal))
                {
                    builder.AppendLine("<tr>");
                    builder.AppendLine($"<td>{ReportText.Html(violation.SourceType)}</td>");
                    builder.AppendLine($"<td>{ReportText.Html(violation.TargetType)}</td>");
                    builder.AppendLine($"<td>{ReportText.Html(violation.Message)}</td>");
                    builder.AppendLine($"<td>{ReportText.Html(Remediation(violation))}</td>");
                    builder.AppendLine("</tr>");
                }

                builder.AppendLine("</tbody></table>");
            }
        }
    }

    private static string Remediation(ArchitectureViolation violation) =>
        violation.RuleId switch
        {
            "SF007" => "Remove one directed dependency on the cycle, then refresh the baseline only after review.",
            "SF004" => "Depend on the other module's contracts instead of its infrastructure.",
            "SF003" => "Move the dependency behind an allowed contract or client boundary.",
            _ => "Remove the forbidden dependency or route it through a permitted contract."
        };

    private static string RenderSvg(
        IReadOnlyList<DependencyGraphEdge> edges,
        ArchitectureScanResult result,
        int maxNodes,
        out IReadOnlyList<string> omitted)
    {
        var nodes = edges
            .SelectMany(e => new[] { e.Source, e.Target })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        omitted = [];
        if (nodes.Count > maxNodes)
        {
            omitted = nodes.Skip(maxNodes).ToList();
            var keep = nodes.Take(maxNodes).ToHashSet(StringComparer.Ordinal);
            edges = edges.Where(e => keep.Contains(e.Source) && keep.Contains(e.Target)).ToList();
            nodes = nodes.Take(maxNodes).ToList();
        }

        var cyclic = result.Violations
            .Where(v => v.RuleId == "SF007" && !string.IsNullOrEmpty(v.TargetType))
            .Select(v => $"{v.SourceType}|{v.TargetType}")
            .ToHashSet(StringComparer.Ordinal);
        var forbidden = result.Violations
            .Where(v => v.RuleId != "SF007" && !string.IsNullOrEmpty(v.TargetType))
            .Select(v => $"{ExtractGraphNode(v.SourceType)}|{ExtractGraphNode(v.TargetType!)}")
            .ToHashSet(StringComparer.Ordinal);

        const int width = 920;
        var height = Math.Max(160, 80 + nodes.Count * 36);
        var builder = new StringBuilder();
        builder.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"Dependency graph\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");
        builder.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"#ffffff\" />");

        var positions = new Dictionary<string, (int X, int Y)>(StringComparer.Ordinal);
        for (var i = 0; i < nodes.Count; i++)
        {
            var x = 40 + (i % 3) * 290;
            var y = 40 + (i / 3) * 70;
            positions[nodes[i]] = (x, y);
            builder.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"220\" height=\"36\" fill=\"#f0f4f8\" stroke=\"#102a43\" />");
            builder.AppendLine($"<text x=\"{x + 8}\" y=\"{y + 23}\">{ReportText.Html(nodes[i])}</text>");
        }

        foreach (var edge in edges)
        {
            if (!positions.TryGetValue(edge.Source, out var from) || !positions.TryGetValue(edge.Target, out var to))
            {
                continue;
            }

            var kind = Classify(edge, cyclic, forbidden);
            var colour = kind == "permitted" ? "#243b53" : "#9b1c1c";
            var label = kind;
            builder.AppendLine($"<line x1=\"{from.X + 220}\" y1=\"{from.Y + 18}\" x2=\"{to.X}\" y2=\"{to.Y + 18}\" stroke=\"{colour}\" stroke-width=\"2\" />");
            builder.AppendLine($"<text x=\"{(from.X + to.X) / 2}\" y=\"{(from.Y + to.Y) / 2}\">{label}</text>");
        }

        builder.AppendLine("</svg>");
        builder.AppendLine("<p>Legend: permitted edges use a dark line; forbidden and cyclic edges use a dark red line and a text label.</p>");
        return builder.ToString();
    }

    private static string Classify(
        DependencyGraphEdge edge,
        HashSet<string> cyclic,
        HashSet<string> forbidden)
    {
        if (cyclic.Contains($"{edge.Source}|{edge.Target}"))
        {
            return "cyclic";
        }

        var sourceNode = ExtractGraphNode(edge.ExampleSourceType);
        var targetNode = ExtractGraphNode(edge.ExampleTargetType);
        if (forbidden.Contains($"{sourceNode}|{targetNode}") ||
            forbidden.Contains($"{edge.Source}|{edge.Target}"))
        {
            return "forbidden";
        }

        return "permitted";
    }

    private static string ModuleLabel(ArchitectureViolation violation)
    {
        if (violation.RuleId == "SF007")
        {
            return violation.SourceType;
        }

        var lastDot = violation.SourceType.LastIndexOf('.');
        if (lastDot < 0)
        {
            return violation.SourceType;
        }

        var segments = violation.SourceType[..lastDot].Split('.');
        var modules = Array.FindIndex(segments, s => string.Equals(s, "Modules", StringComparison.Ordinal));
        if (modules >= 0 && modules + 1 < segments.Length)
        {
            return segments[modules + 1];
        }

        var features = Array.FindIndex(segments, s => string.Equals(s, "Features", StringComparison.Ordinal));
        if (features >= 0 && features + 1 < segments.Length)
        {
            return segments[features + 1];
        }

        return segments.Length >= 2 ? segments[^1] : violation.SourceType;
    }

    private static string ExtractGraphNode(string typeName)
    {
        var lastDot = typeName.LastIndexOf('.');
        if (lastDot < 0)
        {
            return typeName;
        }

        var namespacePart = typeName[..lastDot];
        var segments = namespacePart.Split('.');
        var modules = Array.FindIndex(segments, s => string.Equals(s, "Modules", StringComparison.Ordinal));
        if (modules >= 0 && modules + 1 < segments.Length)
        {
            return segments[modules + 1];
        }

        var features = Array.FindIndex(segments, s => string.Equals(s, "Features", StringComparison.Ordinal));
        if (features >= 0 && features + 1 < segments.Length)
        {
            return segments[features + 1];
        }

        return segments.Length >= 2 ? segments[^1] : namespacePart;
    }
}

/// <summary>
/// Additional context for HTML and full-graph reports.
/// </summary>
public sealed class HtmlReportContext
{
    /// <summary>Selected assembly names.</summary>
    public IReadOnlyList<string> Assemblies { get; init; } = [];

    /// <summary>Rule identifiers included in the scan.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];

    /// <summary>Human-readable description of the scan scope.</summary>
    public string ScopeNote { get; init; } = "Scanned assemblies supplied to ArchGuard.NET.";

    /// <summary>Grouped edges for the selected scope, including permitted edges.</summary>
    public IReadOnlyList<DependencyGraphEdge> GraphEdges { get; init; } = [];

    /// <summary>Maximum nodes to draw before truncation.</summary>
    public int MaxGraphNodes { get; init; } = ReportText.DefaultMaxGraphNodes;
}
