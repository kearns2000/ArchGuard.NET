using ArchGuard;

namespace ArchGuard.Rules;

internal sealed class LayerRule : ArchitectureRule
{
    public const string Id = "SF002";
    public const string Name = "Layer dependency rule";

    private readonly LayerRuleOptions _options;

    public LayerRule(LayerRuleOptions options)
    {
        _options = options;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var violations = new List<ArchitectureViolation>();
        var layerByPrefix = _options.Layers
            .OrderByDescending(kv => kv.Value.Length)
            .ToList();

        foreach (var dependency in dependencies)
        {
            var sourceLayer = FindLayer(dependency.SourceType, layerByPrefix);
            if (sourceLayer is null)
            {
                continue;
            }

            if (!_options.Restrictions.TryGetValue(sourceLayer, out var forbiddenLayers))
            {
                continue;
            }

            var targetLayer = FindLayer(dependency.TargetType, layerByPrefix);
            if (targetLayer is null || !forbiddenLayers.Contains(targetLayer))
            {
                continue;
            }

            violations.Add(ArchitectureViolation.Create(
                RuleId,
                RuleName,
                dependency.SourceAssembly,
                dependency.SourceType,
                dependency.TargetAssembly,
                dependency.TargetType,
                $"{dependency.SourceType} in layer '{sourceLayer}' must not depend on {dependency.TargetType} in layer '{targetLayer}'."));
        }

        return new RuleResult { Violations = violations };
    }

    private static string? FindLayer(string typeName, List<KeyValuePair<string, string>> layers)
    {
        foreach (var (name, prefix) in layers)
        {
            if (NamespaceHelper.StartsWithNamespace(typeName, prefix))
            {
                return name;
            }
        }

        return null;
    }
}
