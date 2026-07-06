namespace ArchGuard.Tests;

public class ScanQualityTests
{
    [Fact]
    public void Namespace_prefix_does_not_match_similar_sibling_namespaces()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Modules")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.DoesNotContain(
            result.Violations,
            v => v.SourceType.Contains("MyApp.ModulesExtended", StringComparison.Ordinal));
    }

    [Fact]
    public void ShouldNotDependOn_alias_matches_ShouldDependOn()
    {
        var shouldDependOn = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        var shouldNotDependOn = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldNotDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Equal(
            shouldDependOn.Violations.Select(v => v.Fingerprint),
            shouldNotDependOn.Violations.Select(v => v.Fingerprint));
    }

    [Fact]
    public void Cross_module_infrastructure_dependency_is_reported_only_by_SF004()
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

        Assert.DoesNotContain(
            result.Violations,
            v => v.RuleId == "SF003" &&
                 (v.TargetType?.Contains("SubmissionDbContext", StringComparison.Ordinal) ?? false));
    }

    [Fact]
    public void Layer_rule_uses_longest_matching_prefix()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .EnforceLayers(options =>
            {
                options.Layer("Application", "MyApp.Application");
                options.Layer("Services", "MyApp.Application.Services");
                options.Layer("Domain", "MyApp.Domain");
                options.Layer("Services").MayNotDependOn("Domain");
            })
            .Evaluate();

        Assert.Contains(
            result.Violations,
            v => v.RuleId == "SF002" &&
                 v.SourceType.Contains("OrderQueryService", StringComparison.Ordinal));
    }

    [Fact]
    public void FailOnAnyViolation_ignores_baseline_for_pass_fail_decision()
    {
        var baselinePath = Path.Combine(Path.GetTempPath(), $"archguard-fail-any-{Guid.NewGuid():N}.json");

        try
        {
            ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldDependOn("MyApp.Infrastructure")
                .WithBaseline(baselinePath)
                .UpdateBaseline()
                .Assert();

            var act = () => ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldDependOn("MyApp.Infrastructure")
                .WithBaseline(baselinePath)
                .Assert();

            Assert.Throws<ArchitectureAssertionException>(act);
        }
        finally
        {
            if (File.Exists(baselinePath))
            {
                File.Delete(baselinePath);
            }
        }
    }

    [Fact]
    public void UpdateBaseline_evaluate_does_not_write_baseline_file()
    {
        var baselinePath = Path.Combine(Path.GetTempPath(), $"archguard-evaluate-{Guid.NewGuid():N}.json");

        try
        {
            ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldDependOn("MyApp.Infrastructure")
                .WithBaseline(baselinePath)
                .UpdateBaseline()
                .Evaluate();

            Assert.False(File.Exists(baselinePath));

            ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldDependOn("MyApp.Infrastructure")
                .WithBaseline(baselinePath)
                .UpdateBaseline()
                .Assert();

            Assert.True(File.Exists(baselinePath));
        }
        finally
        {
            if (File.Exists(baselinePath))
            {
                File.Delete(baselinePath);
            }
        }
    }

    [Fact]
    public void Mermaid_writer_handles_violations_without_target_type()
    {
        var violation = new ArchitectureViolation
        {
            RuleId = "SF001",
            RuleName = "Test",
            SourceAssembly = "Test",
            SourceType = "MyApp.Domain.Standalone",
            TargetAssembly = null,
            TargetType = null,
            Message = "Test",
            Fingerprint = "abc"
        };

        var result = new ArchitectureScanResult(
            [violation],
            [violation],
            [],
            [],
            null,
            BaselineMode.None);

        var outputPath = Path.Combine(Path.GetTempPath(), $"archguard-mermaid-{Guid.NewGuid():N}.md");

        try
        {
            Reporting.MermaidDependencyGraphWriter.Write(result, outputPath);
            var content = File.ReadAllText(outputPath);
            Assert.Contains("Domain", content);
            Assert.DoesNotContain("-->", content);
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }
}
