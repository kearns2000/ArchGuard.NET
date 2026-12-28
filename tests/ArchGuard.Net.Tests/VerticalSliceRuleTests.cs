namespace ArchGuard.Tests;

public class VerticalSliceRuleTests
{
    [Fact]
    public void Cross_feature_dependency_is_reported()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = "MyApp.Features";
                options.AllowSharedKernel = false;
            })
            .Evaluate();

        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF005" &&
                 v.SourceType.Contains("CreateOrderHandler", StringComparison.Ordinal) &&
                 (v.TargetType?.Contains("CancelOrderRequest", StringComparison.Ordinal) ?? false));
    }

    [Fact]
    public void Shared_kernel_outside_feature_root_is_allowed_when_configured()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = "MyApp.Features";
                options.AllowSharedKernel = true;
                options.SharedKernelNamespace = "MyApp.Shared";
            })
            .Evaluate();

        Assert.DoesNotContain(
            result.Violations,
            v => v.RuleId == "SF005" &&
                 (v.TargetType?.StartsWith("MyApp.Shared", StringComparison.Ordinal) ?? false));
    }

    [Fact]
    public void Shared_kernel_under_feature_root_is_reported_when_not_allowed()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = "MyApp.Features";
                options.AllowSharedKernel = false;
            })
            .Evaluate();

        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF005" &&
                 (v.TargetType?.Contains("MyApp.Features.Shared.KernelService", StringComparison.Ordinal) ?? false));
    }

    [Fact]
    public void Shared_kernel_under_feature_root_is_allowed_when_configured()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = "MyApp.Features";
                options.AllowSharedKernel = true;
                options.SharedKernelNamespace = "MyApp.Features.Shared";
            })
            .Evaluate();

        Assert.DoesNotContain(
            result.Violations,
            v => v.RuleId == "SF005" &&
                 (v.TargetType?.Contains("MyApp.Features.Shared.KernelService", StringComparison.Ordinal) ?? false));
    }
}
