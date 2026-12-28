namespace ArchGuard.Graph;

/// <summary>
/// Directed edge in a grouped dependency graph, with an example type pair from the scan.
/// </summary>
internal sealed record GraphEdge(
    string Source,
    string Target,
    string ExampleSourceType,
    string ExampleTargetType,
    string ExampleSourceAssembly,
    string ExampleTargetAssembly);

/// <summary>
/// Directed graph used for cycle detection and full dependency reports.
/// </summary>
internal sealed class DependencyGraph
{
    private readonly Dictionary<string, Dictionary<string, GraphEdge>> _edges = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Nodes =>
        _nodes.OrderBy(n => n, StringComparer.Ordinal).ToArray();

    private readonly SortedSet<string> _nodes = new(StringComparer.Ordinal);

    public IReadOnlyList<GraphEdge> Edges =>
        _edges
            .SelectMany(pair => pair.Value.Values)
            .OrderBy(e => e.Source, StringComparer.Ordinal)
            .ThenBy(e => e.Target, StringComparer.Ordinal)
            .ToList();

    public void AddNode(string node)
    {
        if (!string.IsNullOrWhiteSpace(node))
        {
            _nodes.Add(node);
        }
    }

    public void AddEdge(GraphEdge edge)
    {
        if (string.Equals(edge.Source, edge.Target, StringComparison.Ordinal))
        {
            AddNode(edge.Source);
            return;
        }

        AddNode(edge.Source);
        AddNode(edge.Target);

        if (!_edges.TryGetValue(edge.Source, out var targets))
        {
            targets = new Dictionary<string, GraphEdge>(StringComparer.Ordinal);
            _edges[edge.Source] = targets;
        }

        if (!targets.ContainsKey(edge.Target))
        {
            targets[edge.Target] = edge;
        }
        else
        {
            var existing = targets[edge.Target];
            var candidateKey = $"{edge.ExampleSourceType}|{edge.ExampleTargetType}";
            var existingKey = $"{existing.ExampleSourceType}|{existing.ExampleTargetType}";
            if (string.CompareOrdinal(candidateKey, existingKey) < 0)
            {
                targets[edge.Target] = edge;
            }
        }
    }

    public IReadOnlyList<string> Successors(string node)
    {
        if (!_edges.TryGetValue(node, out var targets))
        {
            return [];
        }

        return targets.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
    }

    public GraphEdge? GetEdge(string source, string target)
    {
        if (_edges.TryGetValue(source, out var targets) && targets.TryGetValue(target, out var edge))
        {
            return edge;
        }

        return null;
    }
}
