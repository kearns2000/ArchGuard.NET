using ArchGuard;

namespace ArchGuard.Rules;

internal sealed class ModularMonolithRule : ArchitectureRule
{
    public const string Id = "SF003";
    public const string Name = "Modular monolith cross-module dependency";

    private readonly ModularMonolithOptions _options;

    public ModularMonolithRule(ModularMonolithOptions options)
    {
        _options = options;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var violations = new List<ArchitectureViolation>();
        var root = _options.ModuleNamespaceRoot.TrimEnd('.');

        foreach (var dependency in dependencies)
        {
            var sourceModule = ModuleHelper.GetModuleName(dependency.SourceType, root);
            var targetModule = ModuleHelper.GetModuleName(dependency.TargetType, root);

            if (sourceModule is null || targetModule is null || sourceModule == targetModule)
            {
                continue;
            }

            if (IsAllowedCrossModuleTarget(dependency.TargetType, targetModule))
            {
                continue;
            }

            if (ModuleHelper.IsInfrastructureNamespace(dependency.TargetType, root, targetModule))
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
                $"{dependency.SourceType} must not depend directly on {dependency.TargetType} across module boundaries."));
        }

        return new RuleResult { Violations = violations };
    }

    private bool IsAllowedCrossModuleTarget(string targetType, string targetModule)
    {
        var modulePrefix = $"{_options.ModuleNamespaceRoot.TrimEnd('.')}.{targetModule}";

        foreach (var fragment in _options.AllowedCrossModuleNamespaces)
        {
            var allowedPrefix = modulePrefix + fragment;
            if (NamespaceHelper.StartsWithNamespace(targetType, allowedPrefix))
            {
                return true;
            }
        }

        return false;
    }
}

internal static class ModuleHelper
{
    public static string? GetModuleName(string typeName, string moduleRoot)
    {
        if (!NamespaceHelper.StartsWithNamespace(typeName, moduleRoot))
        {
            return null;
        }

        var remainder = typeName[moduleRoot.Length..].TrimStart('.');
        if (string.IsNullOrEmpty(remainder))
        {
            return null;
        }

        var dotIndex = remainder.IndexOf('.');
        return dotIndex < 0 ? remainder : remainder[..dotIndex];
    }

    public static bool IsInfrastructureNamespace(string typeName, string moduleRoot, string moduleName)
    {
        var infrastructurePrefix = $"{moduleRoot.TrimEnd('.')}.{moduleName}.Infrastructure";
        return NamespaceHelper.StartsWithNamespace(typeName, infrastructurePrefix);
    }
}
