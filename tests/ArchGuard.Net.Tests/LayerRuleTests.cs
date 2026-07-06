namespace ArchGuard.Tests;

public class LayerRuleTests
{
    [Fact]
    public void Domain_must_not_depend_on_infrastructure_layer()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .EnforceLayers(options =>
            {
                options.Layer("Domain", "MyApp.Domain");
                options.Layer("Infrastructure", "MyApp.Infrastructure");
                options.Layer("Application", "MyApp.Application");
                options.Layer("Domain").MayNotDependOn("Infrastructure", "Application");
            })
            .Evaluate();

        Assert.Contains(result.Violations, v => v.RuleId == "SF002");
        Assert.Contains(
            result.Violations,
            v => v.SourceType.Contains("MyApp.Domain.Order", StringComparison.Ordinal));
    }

    [Fact]
    public void Unknown_layer_in_restriction_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .EnforceLayers(options =>
            {
                options.Layer("Domain", "MyApp.Domain");
                options.Layer("Domain").MayNotDependOn("Infrastructure");
            })
            .Evaluate();

        var ex = Assert.Throws<InvalidOperationException>(act);
        Assert.Contains("Infrastructure", ex.Message);
    }
}
