namespace ArchGuard.Rules;

internal sealed class ApiEfCoreRule : ArchitectureRule
{
    public const string Id = "SF006";
    public const string Name = "API direct EF Core dependency";

    private readonly string _apiNamespace;

    public ApiEfCoreRule(string apiNamespace)
    {
        _apiNamespace = apiNamespace;
    }

    public override string RuleId => Id;
    public override string RuleName => Name;

    public override RuleResult Evaluate(IReadOnlyList<TypeDependency> dependencies)
    {
        var violations = new List<ArchitectureViolation>();

        foreach (var dependency in dependencies)
        {
            if (!NamespaceHelper.StartsWithNamespace(dependency.SourceType, _apiNamespace))
            {
                continue;
            }

            if (!IsEfCoreDependency(dependency.TargetType, dependency.TargetAssembly))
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
                $"{dependency.SourceType} must not depend directly on EF Core type {dependency.TargetType}."));
        }

        return new RuleResult { Violations = violations };
    }

    private static bool IsEfCoreDependency(string targetType, string? targetAssembly)
    {
        if (NamespaceHelper.StartsWithNamespace(targetType, "Microsoft.EntityFrameworkCore"))
        {
            return true;
        }

        if (!string.Equals(targetAssembly, "Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
        {
            return false;
        }

        return targetType is "DbContext" ||
               targetType.StartsWith("DbSet`", StringComparison.Ordinal);
    }
}
