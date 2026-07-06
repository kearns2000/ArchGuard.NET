using ArchGuard;

namespace ArchGuard.Rules;

internal sealed class ModuleInfrastructureLeakRule : ArchitectureRule
{
    public const string Id = "SF004";
    public const string Name = "Module infrastructure leak";

    private readonly ModularMonolithOptions _options;

    public ModuleInfrastructureLeakRule(ModularMonolithOptions options)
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

            if (targetModule is null)
            {
                continue;
            }

            if (!ModuleHelper.IsInfrastructureNamespace(dependency.TargetType, root, targetModule))
            {
                continue;
            }

            if (sourceModule == targetModule)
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
                $"{dependency.SourceType} must not depend on another module's infrastructure type {dependency.TargetType}."));
        }

        return new RuleResult { Violations = violations };
    }
}
