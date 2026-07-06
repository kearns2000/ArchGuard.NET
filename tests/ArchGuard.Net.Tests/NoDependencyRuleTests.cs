namespace ArchGuard.Tests;

public class NoDependencyRuleTests
{
    [Fact]
    public void Domain_must_not_depend_on_infrastructure()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Contains(result.Violations, v => v.RuleId == "SF001");
        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF001" &&
                 v.SourceType.Contains("MyApp.Domain.MarkedOrder", StringComparison.Ordinal));
        Assert.All(result.Violations.Where(v => v.RuleId == "SF001"),
            v => Assert.StartsWith("MyApp.Domain", v.SourceType, StringComparison.Ordinal));
    }
}
