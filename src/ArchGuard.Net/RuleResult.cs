namespace ArchGuard;

internal sealed class RuleResult
{
    public required IReadOnlyList<ArchitectureViolation> Violations { get; init; }
}
