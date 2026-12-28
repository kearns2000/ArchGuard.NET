using ArchGuard.Graph;

namespace ArchGuard.Rules;

internal sealed class CircularDependencyRule : ArchitectureRule
{
    public const string Id = "SF007";
    public const string Name = "Circular dependency";

    private readonly CircularDependencyOptions _options;

    public CircularDependencyRule(CircularDependencyOptions options)
    {
        _options = options;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var graph = BuildGraph(dependencies);
        var violations = new List<ArchitectureViolation>();
        var scope = _options.ScopeKey;

        foreach (var component in StronglyConnectedComponents.Find(graph))
        {
            if (!StronglyConnectedComponents.IsCyclic(graph, component))
            {
                continue;
            }

            var path = StronglyConnectedComponents.FindClosedPath(graph, component);
            var pathText = path.Count == 0
                ? string.Join(" → ", component)
                : string.Join(" → ", path);
            var members = component.ToHashSet(StringComparer.Ordinal);

            foreach (var edge in graph.Edges)
            {
                if (!members.Contains(edge.Source) || !members.Contains(edge.Target))
                {
                    continue;
                }

                if (component.Count == 1 &&
                    !string.Equals(edge.Source, edge.Target, StringComparison.Ordinal))
                {
                    continue;
                }

                var sourceAssembly = scope;
                var targetAssembly = scope;
                violations.Add(ArchitectureViolation.Create(
                    RuleId,
                    RuleName,
                    sourceAssembly,
                    edge.Source,
                    targetAssembly,
                    edge.Target,
                    $"{edge.Source} → {edge.Target} participates in cycle {pathText}. " +
                    $"Example: {edge.ExampleSourceType} depends on {edge.ExampleTargetType}."));
            }
        }

        return new RuleResult
        {
            Violations = violations
                .OrderBy(v => v.Fingerprint, StringComparer.Ordinal)
                .ToList()
        };
    }

    internal DependencyGraph BuildGraph(IReadOnlyList<TypeDependency> dependencies)
    {
        var graph = new DependencyGraph();

        foreach (var dependency in dependencies)
        {
            if (IsExcluded(dependency))
            {
                continue;
            }

            var source = ResolveGroup(dependency.SourceType, dependency.SourceAssembly);
            var target = ResolveGroup(dependency.TargetType, dependency.TargetAssembly);
            if (source is null || target is null)
            {
                continue;
            }

            graph.AddNode(source);
            graph.AddNode(target);

            if (string.Equals(source, target, StringComparison.Ordinal))
            {
                continue;
            }

            if (IsAllowedCrossGroupTarget(dependency.TargetType, target))
            {
                continue;
            }

            graph.AddEdge(new GraphEdge(
                source,
                target,
                dependency.SourceType,
                dependency.TargetType,
                dependency.SourceAssembly,
                dependency.TargetAssembly));
        }

        return graph;
    }

    private string? ResolveGroup(string typeName, string assemblyName)
    {
        if (_options.Scope == CycleDetectionScope.Assemblies)
        {
            return string.IsNullOrWhiteSpace(assemblyName) ? null : assemblyName;
        }

        return ModuleHelper.GetModuleName(typeName, _options.NamespaceRoot.TrimEnd('.'));
    }

    private bool IsExcluded(TypeDependency dependency)
    {
        foreach (var assembly in _options.ExcludedAssemblies)
        {
            if (string.Equals(dependency.SourceAssembly, assembly, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dependency.TargetAssembly, assembly, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var ns in _options.ExcludedNamespaces)
        {
            if (NamespaceHelper.StartsWithNamespace(dependency.SourceType, ns) ||
                NamespaceHelper.StartsWithNamespace(dependency.TargetType, ns))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsAllowedCrossGroupTarget(string targetType, string targetGroup)
    {
        if (_options.Scope != CycleDetectionScope.NamespaceGroups ||
            _options.AllowedCrossGroupNamespaces.Count == 0)
        {
            return false;
        }

        var prefix = $"{_options.NamespaceRoot.TrimEnd('.')}.{targetGroup}";
        foreach (var fragment in _options.AllowedCrossGroupNamespaces)
        {
            if (NamespaceHelper.StartsWithNamespace(targetType, prefix + fragment))
            {
                return true;
            }
        }

        return false;
    }
}
