namespace ArchGuard.Tests;

public class ApiEfCoreRuleTests
{
    [Fact]
    public void Api_direct_ef_core_dependency_is_reported()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .ApiShouldNotUseEfCoreDirectly("MyApp.Api")
            .Evaluate();

        Assert.Contains(result.Violations, v => v.RuleId == "SF006");
        Assert.Contains(
            result.Violations,
            v => v.SourceType.Contains("MyApp.Api", StringComparison.Ordinal));
    }
}
