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

            if (!IsEfCoreDependency(dependency.TargetType))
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

    private static bool IsEfCoreDependency(string targetType)
    {
        if (NamespaceHelper.StartsWithNamespace(targetType, "Microsoft.EntityFrameworkCore"))
        {
            return true;
        }

        if (targetType is "Microsoft.EntityFrameworkCore.DbContext" or "DbContext")
        {
            return true;
        }

        if (targetType.StartsWith("Microsoft.EntityFrameworkCore.DbSet`", StringComparison.Ordinal) ||
            targetType.StartsWith("DbSet`", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }
}
