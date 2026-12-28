namespace ArchGuard.Tests;

public class DependencyScannerTests
{
    [Fact]
    public void ScanAssemblies_finds_type_dependencies()
    {
        var scanner = new DependencyScanner();
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.Contains(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.Order", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.SqlOrderRepository", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblies_ignores_system_dependencies_by_default()
    {
        var scanner = new DependencyScanner();
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.DoesNotContain(dependencies, d => d.TargetType.StartsWith("System.", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblies_includes_microsoft_when_configured()
    {
        var scanner = new DependencyScanner(includeMicrosoftDependencies: true);
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.Contains(
            dependencies,
            d => d.TargetType.Contains("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblies_detects_custom_attribute_dependencies()
    {
        var scanner = new DependencyScanner();
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.Contains(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.MarkedOrder", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.InfraMarkerAttribute", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblies_keeps_1_0_named_attribute_identity()
    {
        var scanner = new DependencyScanner();
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.Contains(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.MarkedWithRelated", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.InfraMarkerAttribute", StringComparison.Ordinal));
        Assert.DoesNotContain(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.MarkedWithRelated", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.SqlOrderRepository", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblies_detects_event_dependencies()
    {
        var scanner = new DependencyScanner();
        var dependencies = scanner.ScanAssemblies(TestAssembly.Current);

        Assert.Contains(
            dependencies,
            d => d.SourceType.Contains("MyApp.Domain.OrderChanged", StringComparison.Ordinal) &&
                 d.TargetType.Contains("MyApp.Infrastructure.SqlOrderRepository", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAssemblyPaths_throws_when_no_files_exist()
    {
        var act = () => new DependencyScanner().ScanAssemblyPaths("/missing/assembly.dll");

        Assert.Throws<InvalidOperationException>(act);
    }
}
