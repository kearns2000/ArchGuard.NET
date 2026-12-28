namespace ArchGuard.Reporting;

/// <summary>
/// Writes a simple Mermaid dependency graph from scan results.
/// </summary>
public static class MermaidDependencyGraphWriter
{
    /// <summary>
    /// Writes a Mermaid flowchart to the given file path based on violation dependencies.
    /// </summary>
    public static void Write(ArchitectureScanResult result, string outputPath)
    {
        var edges = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var violation in result.Violations)
        {
            if (string.IsNullOrEmpty(violation.TargetType))
            {
                edges.Add($"    {SanitiseNode(ExtractGraphNode(violation.SourceType))}");
                continue;
            }

            var source = SanitiseNode(ExtractGraphNode(violation.SourceType));
            var target = SanitiseNode(ExtractGraphNode(violation.TargetType));

            if (!string.Equals(source, target, StringComparison.Ordinal))
            {
                edges.Add($"    {source} --> {target}");
            }
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("```mermaid");
        builder.AppendLine("flowchart LR");

        foreach (var edge in edges)
        {
            builder.AppendLine(edge);
        }

        builder.AppendLine("```");
        WriteFile(outputPath, builder.ToString());
    }

    /// <summary>
    /// Writes a full dependency view for the selected scope, including permitted edges.
    /// Cyclic and forbidden edges are highlighted. The diagram is the scanned graph, not the entire solution.
    /// </summary>
    public static void WriteFullGraph(
        ArchitectureScanResult result,
        IReadOnlyList<DependencyGraphEdge> graphEdges,
        string outputPath,
        int maxNodes = ReportText.DefaultMaxGraphNodes)
    {
        var content = RenderFullGraph(result, graphEdges, maxNodes);
        WriteFile(outputPath, content);
    }

    /// <summary>
    /// Renders a full Mermaid dependency view as Markdown.
    /// </summary>
    public static string RenderFullGraph(
        ArchitectureScanResult result,
        IReadOnlyList<DependencyGraphEdge> graphEdges,
        int maxNodes = ReportText.DefaultMaxGraphNodes)
    {
        var forbidden = result.Violations
            .Where(v => v.RuleId != "SF007" && !string.IsNullOrEmpty(v.TargetType))
            .Select(v => $"{ReportNode(v.SourceType)}|{ReportNode(v.TargetType!)}")
            .ToHashSet(StringComparer.Ordinal);

        var cyclic = result.Violations
            .Where(v => v.RuleId == "SF007" && !string.IsNullOrEmpty(v.TargetType))
            .Select(v => $"{v.SourceType}|{v.TargetType}")
            .ToHashSet(StringComparer.Ordinal);

        var nodes = graphEdges
            .SelectMany(e => new[] { e.Source, e.Target })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<string> omittedNodes = [];
        if (nodes.Count > maxNodes)
        {
            omittedNodes = nodes.Skip(maxNodes).ToList();
            var keep = nodes.Take(maxNodes).ToHashSet(StringComparer.Ordinal);
            graphEdges = graphEdges.Where(e => keep.Contains(e.Source) && keep.Contains(e.Target)).ToList();
            nodes = nodes.Take(maxNodes).ToList();
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("# Dependency graph");
        builder.AppendLine();
        builder.AppendLine("This diagram shows the scanned scope only. It is not a graph of the entire solution.");
        if (omittedNodes.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine($"The diagram was truncated. {omittedNodes.Count} node(s) were omitted after the first {maxNodes} names in ordinal order: {string.Join(", ", omittedNodes)}.");
        }

        builder.AppendLine();
        builder.AppendLine("```mermaid");
        builder.AppendLine("flowchart LR");

        foreach (var node in nodes)
        {
            builder.AppendLine($"    {ReportText.StableNodeId(node)}[\"{ReportText.MermaidLabel(node)}\"]");
        }

        foreach (var edge in graphEdges
                     .OrderBy(e => e.Source, StringComparer.Ordinal)
                     .ThenBy(e => e.Target, StringComparer.Ordinal))
        {
            var sourceId = ReportText.StableNodeId(edge.Source);
            var targetId = ReportText.StableNodeId(edge.Target);
            var kind = Classify(edge, cyclic, forbidden);
            builder.AppendLine($"    {sourceId} -->|{kind}| {targetId}");
        }

        builder.AppendLine("```");
        builder.AppendLine();
        builder.AppendLine("Legend:");
        builder.AppendLine("- permitted: allowed dependency in the selected scope");
        builder.AppendLine("- forbidden: dependency that failed a configured rule");
        builder.AppendLine("- cyclic: directed edge that participates in a cycle");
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

        var sourceNode = ReportNode(edge.ExampleSourceType);
        var targetNode = ReportNode(edge.ExampleTargetType);
        if (forbidden.Contains($"{sourceNode}|{targetNode}") ||
            forbidden.Contains($"{edge.Source}|{edge.Target}"))
        {
            return "forbidden";
        }

        return "permitted";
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

        if (segments.Length >= 2)
        {
            return segments[^1];
        }

        return namespacePart;
    }

    private static string ReportNode(string typeName)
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

    private static string SanitiseNode(string name)
    {
        var sanitised = new string(name
            .Select(c => char.IsLetterOrDigit(c) ? c : '_')
            .ToArray());

        if (sanitised.Length == 0)
        {
            return "Node";
        }

        if (char.IsDigit(sanitised[0]))
        {
            return "N_" + sanitised;
        }

        return sanitised;
    }

    private static void WriteFile(string outputPath, string content)
    {
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, content);
    }
}
