using System.Reflection;
using System.Text.Json;

namespace ArchGuard.Tests;

public class BaselineCompatibilityTests
{
    [Fact]
    public void Version_1_0_0_baseline_suppresses_the_original_finding()
    {
        var fixture = ResolveFixturePath();
        var baseline = Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1.0.0-sf001-baseline.json");
        if (!File.Exists(baseline))
        {
            baseline = Path.Combine(AppContext.BaseDirectory, "v1.0.0-sf001-baseline.json");
        }

        Assert.True(File.Exists(baseline), "The 1.0.0 baseline fixture must be copied to the test output.");

        var current = ArchitectureRules
            .ForAssemblyPaths(fixture)
            .NoNamespace("Legacy.Domain")
                .ShouldDependOn("Legacy.Modules.Submissions.Infrastructure")
            .Evaluate();

        Assert.Contains(current.Violations, v => v.Fingerprint == "7506345fd05777bf714a78f2bddf0e87b4c37096f2a9008a23da09be5829b133");

        var result = ArchitectureRules
            .ForAssemblyPaths(fixture)
            .NoNamespace("Legacy.Domain")
                .ShouldNotDependOn("Legacy.Modules.Submissions.Infrastructure")
            .WithBaseline(baseline)
            .FailOnlyOnNewViolations()
            .Evaluate();

        Assert.False(result.HasNewViolations);
        Assert.Single(result.BaselineViolations);
        Assert.Empty(result.StaleBaselineViolations);
    }

    [Fact]
    public void Version_1_0_0_baseline_is_not_invalidated_by_named_attribute_arguments()
    {
        var dependencies = new DependencyScanner().ScanAssemblies(TestAssembly.Current);
        Assert.DoesNotContain(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.MarkedWithRelated", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.SqlOrderRepository", StringComparison.Ordinal));

        var baseline = Path.Combine(Path.GetTempPath(), $"architecture-baseline-test-{Guid.NewGuid():N}.json");
        try
        {
            ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldNotDependOn("MyApp.Infrastructure")
                .WithBaseline(baseline)
                .UpdateBaseline()
                .Assert();

            var stored = JsonSerializer.Deserialize<ArchitectureBaseline>(File.ReadAllText(baseline), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            Assert.NotNull(stored);
            Assert.DoesNotContain(
                stored.Violations,
                v => v.SourceType.Contains("MyApp.Domain.MarkedWithRelated", StringComparison.Ordinal) &&
                     (v.TargetType ?? string.Empty).Contains("MyApp.Infrastructure.SqlOrderRepository", StringComparison.Ordinal));

            var result = ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .NoNamespace("MyApp.Domain")
                    .ShouldNotDependOn("MyApp.Infrastructure")
                .WithBaseline(baseline)
                .FailOnlyOnNewViolations()
                .Evaluate();

            Assert.False(result.HasNewViolations);
            Assert.DoesNotContain(
                result.NewViolations,
                v => v.SourceType.Contains("MyApp.Domain.MarkedWithRelated", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(baseline))
            {
                File.Delete(baseline);
            }
        }
    }

    [Fact]
    public void Public_signatures_from_1_0_0_remain_available()
    {
        var builder = ArchitectureRules.ForAssemblies(TestAssembly.Current);
        Assert.NotNull(builder.GetType().GetMethod("ShouldDependOn"));
        Assert.NotNull(builder.GetType().GetMethod("ShouldNotDependOn"));
        Assert.NotNull(builder.GetType().GetMethod("Evaluate"));
        Assert.NotNull(builder.GetType().GetMethod("Assert"));
        Assert.NotNull(builder.GetType().GetMethod("WithBaseline"));
        Assert.NotNull(builder.GetType().GetMethod("FailOnlyOnNewViolations"));
        Assert.NotNull(builder.GetType().GetMethod("UpdateBaseline"));
        Assert.Equal("ArchGuard", typeof(ArchitectureRules).Namespace);
    }

    [Fact]
    public void Scanning_does_not_execute_target_code()
    {
        var marker = Path.Combine(Path.GetTempPath(), $"archguard-noexec-{Guid.NewGuid():N}.txt");
        var assemblyPath = Path.Combine(AppContext.BaseDirectory, "ArchGuard.Fixtures.NoExecute.dll");
        Assert.True(File.Exists(assemblyPath));
        Environment.SetEnvironmentVariable("ARCHGUARD_NOEXECUTE_MARKER", marker);

        try
        {
            _ = new DependencyScanner().ScanAssemblyPaths(assemblyPath);
            Assert.False(File.Exists(marker), "Scanning must not run module initialisers in the target assembly.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("ARCHGUARD_NOEXECUTE_MARKER", null);
            if (File.Exists(marker))
            {
                File.Delete(marker);
            }
        }
    }

    private static string ResolveFixturePath()
    {
        var candidate = Path.Combine(AppContext.BaseDirectory, "Fixture.dll");
        if (File.Exists(candidate))
        {
            return candidate;
        }

        throw new FileNotFoundException("Fixture.dll from the 1.0.0 compatibility project was not copied to the test output.");
    }
}
