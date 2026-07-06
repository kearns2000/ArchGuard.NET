namespace ArchGuard.Tests;

public class ModularMonolithRuleTests
{
    [Fact]
    public void Cross_module_dependency_is_reported()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .Evaluate();

        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF003" &&
                 v.SourceType.Contains("MyApp.Modules.Claims.Features.GetClaimHandler", StringComparison.Ordinal));
    }

    [Fact]
    public void Allowed_contracts_and_client_dependencies_are_permitted()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .Evaluate();

        Assert.DoesNotContain(
            result.Violations,
            v => v.RuleId == "SF003" &&
                 v.SourceType.Contains("MyApp.Modules.Submissions.Features.CreateSubmissionHandler", StringComparison.Ordinal));
    }

    [Fact]
    public void Module_infrastructure_leak_is_reported()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .Evaluate();

        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF004" &&
                 (v.TargetType?.Contains("SubmissionDbContext", StringComparison.Ordinal) ?? false));
    }
}
