namespace ArchGuard.Rules;

internal abstract class ArchitectureRule
{
    public abstract string RuleId { get; }
    public abstract string RuleName { get; }

    public abstract RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies);
}
