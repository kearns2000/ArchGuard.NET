using System.Text.Json;

namespace ArchGuard.Tests;

public class BaselineTests : IDisposable
{
    private readonly string _baselinePath;
    private readonly List<string> _pathsToDelete = [];

    public BaselineTests()
    {
        _baselinePath = Path.Combine(Path.GetTempPath(), $"archguard-baseline-{Guid.NewGuid():N}.json");
        _pathsToDelete.Add(_baselinePath);
    }

    public void Dispose()
    {
        foreach (var path in _pathsToDelete)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void No_baseline_means_all_violations_fail()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Assert();

        var ex = Assert.Throws<ArchitectureAssertionException>(act);
        Assert.Contains("architecture violation", ex.Message);
    }

    [Fact]
    public void Missing_baseline_in_fail_only_new_mode_fails_with_helpful_output()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .FailOnlyOnNewViolations()
            .Assert();

        var ex = Assert.Throws<ArchitectureAssertionException>(act);
        Assert.Contains("no baseline file exists", ex.Message);
        Assert.Contains("UpdateBaseline()", ex.Message);
    }

    [Fact]
    public void Existing_baseline_suppresses_matching_violations()
    {
        var initial = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.NotEmpty(initial.Violations);

        ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .UpdateBaseline()
            .Assert();

        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .FailOnlyOnNewViolations()
            .Evaluate();

        Assert.True(result.HasViolations);
        Assert.False(result.HasNewViolations);
        Assert.NotEmpty(result.BaselineViolations);
    }

    [Fact]
    public void New_violation_not_in_baseline_fails()
    {
        ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .UpdateBaseline()
            .Assert();

        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .NoNamespace("MyApp.Application")
                .ShouldDependOn("MyApp.Domain")
            .WithBaseline(_baselinePath)
            .FailOnlyOnNewViolations()
            .Assert();

        Assert.Throws<ArchitectureAssertionException>(act);
    }

    [Fact]
    public void UpdateBaseline_writes_valid_json_baseline_file()
    {
        ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .UpdateBaseline()
            .Assert();

        Assert.True(File.Exists(_baselinePath));

        var json = File.ReadAllText(_baselinePath);
        var baseline = JsonSerializer.Deserialize<ArchitectureBaseline>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        Assert.NotNull(baseline);
        Assert.Equal(1, baseline!.Version);
        Assert.NotEmpty(baseline.Violations);
        Assert.All(baseline.Violations, v => Assert.False(string.IsNullOrWhiteSpace(v.Fingerprint)));
    }

    [Fact]
    public void Stale_baseline_entries_are_detected()
    {
        ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .NoNamespace("MyApp.Application")
                .ShouldDependOn("MyApp.Domain")
            .WithBaseline(_baselinePath)
            .UpdateBaseline()
            .Assert();

        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .FailOnlyOnNewViolations()
            .Evaluate();

        Assert.NotEmpty(result.StaleBaselineViolations);
    }

    [Fact]
    public void Fingerprints_are_deterministic()
    {
        var first = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        var second = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Equal(
            first.Violations.Select(v => v.Fingerprint),
            second.Violations.Select(v => v.Fingerprint));
    }

    [Fact]
    public void Assertion_output_groups_violations_by_rule_id()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .Assert();

        var ex = Assert.Throws<ArchitectureAssertionException>(act);
        Assert.Contains("SF003", ex.Message);
        Assert.Contains("SF004", ex.Message);
    }

    [Fact]
    public void Corrupt_baseline_file_fails_with_helpful_output()
    {
        File.WriteAllText(_baselinePath, "{ not valid json");

        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .WithBaseline(_baselinePath)
            .FailOnlyOnNewViolations()
            .Assert();

        var ex = Assert.Throws<ArchitectureAssertionException>(act);
        Assert.Contains("could not read the baseline file", ex.Message);
    }

    [Fact]
    public void UpdateBaseline_without_WithBaseline_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .UpdateBaseline();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void FailOnlyOnNewViolations_without_WithBaseline_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .FailOnlyOnNewViolations();

        Assert.Throws<InvalidOperationException>(act);
    }
}
