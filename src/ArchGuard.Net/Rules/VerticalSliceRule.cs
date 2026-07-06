using ArchGuard;

namespace ArchGuard.Rules;

internal sealed class VerticalSliceRule : ArchitectureRule
{
    public const string Id = "SF005";
    public const string Name = "Vertical slice cross-feature dependency";

    private readonly VerticalSliceOptions _options;

    public VerticalSliceRule(VerticalSliceOptions options)
    {
        _options = options;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var violations = new List<ArchitectureViolation>();
        var root = _options.FeatureNamespaceRoot.TrimEnd('.');

        foreach (var dependency in dependencies)
        {
            var sourceFeature = GetFeatureName(dependency.SourceType, root);
            var targetFeature = GetFeatureName(dependency.TargetType, root);

            if (sourceFeature is null || targetFeature is null || sourceFeature == targetFeature)
            {
                continue;
            }

            if (_options.AllowSharedKernel &&
                !string.IsNullOrWhiteSpace(_options.SharedKernelNamespace) &&
                NamespaceHelper.StartsWithNamespace(dependency.TargetType, _options.SharedKernelNamespace))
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
                $"{dependency.SourceType} must not depend directly on another feature type {dependency.TargetType}."));
        }

        return new RuleResult { Violations = violations };
    }

    private static string? GetFeatureName(string typeName, string featureRoot)
    {
        if (!NamespaceHelper.StartsWithNamespace(typeName, featureRoot))
        {
            return null;
        }

        var remainder = typeName[featureRoot.Length..].TrimStart('.');
        if (string.IsNullOrEmpty(remainder))
        {
            return null;
        }

        var dotIndex = remainder.IndexOf('.');
        return dotIndex < 0 ? remainder : remainder[..dotIndex];
    }
}
