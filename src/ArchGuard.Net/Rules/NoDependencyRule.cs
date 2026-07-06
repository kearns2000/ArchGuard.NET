namespace ArchGuard.Rules;

internal sealed class NoDependencyRule : ArchitectureRule
{
    public const string Id = "SF001";
    public const string Name = "No namespace dependency";

    private readonly string _sourceNamespace;
    private readonly string _targetNamespace;

    public NoDependencyRule(string sourceNamespace, string targetNamespace)
    {
        _sourceNamespace = sourceNamespace;
        _targetNamespace = targetNamespace;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var violations = new List<ArchitectureViolation>();

        foreach (var dependency in dependencies)
        {
            if (!NamespaceHelper.StartsWithNamespace(dependency.SourceType, _sourceNamespace))
            {
                continue;
            }

            if (!NamespaceHelper.StartsWithNamespace(dependency.TargetType, _targetNamespace))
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
                $"{dependency.SourceType} depends on {dependency.TargetType}."));
        }

        return new RuleResult { Violations = violations };
    }
}
