namespace ArchGuard.Reporting;

/// <summary>
/// A grouped dependency edge used by full-graph reports.
/// </summary>
/// <param name="Source">Source group or assembly.</param>
/// <param name="Target">Target group or assembly.</param>
/// <param name="ExampleSourceType">Example source type observed for this edge.</param>
/// <param name="ExampleTargetType">Example target type observed for this edge.</param>
public sealed record DependencyGraphEdge(
    string Source,
    string Target,
    string ExampleSourceType,
    string ExampleTargetType);
