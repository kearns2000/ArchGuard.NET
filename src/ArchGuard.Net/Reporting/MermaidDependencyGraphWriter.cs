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

        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, builder.ToString());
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
}
