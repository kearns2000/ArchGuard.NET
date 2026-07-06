namespace ArchGuard.Tests;

public class AssemblyLoadingTests
{
    [Fact]
    public void ForAssemblyPaths_scans_built_test_assembly()
    {
        var result = ArchitectureRules
            .ForAssemblyPaths(TestAssembly.Current.Location!)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Contains(result.Violations, v => v.RuleId == "SF001");
    }

    [Fact]
    public void ForAssembliesFromCurrentDirectory_finds_test_assembly()
    {
        var previousDirectory = Directory.GetCurrentDirectory();
        var testDirectory = Path.GetDirectoryName(TestAssembly.Current.Location)!;

        try
        {
            Directory.SetCurrentDirectory(testDirectory);

            var result = ArchitectureRules
                .ForAssembliesFromCurrentDirectory("ArchGuard.Net.Tests.dll", SearchOption.TopDirectoryOnly)
                .NoNamespace("MyApp.Domain")
                    .ShouldDependOn("MyApp.Infrastructure")
                .Evaluate();

            Assert.Contains(result.Violations, v => v.RuleId == "SF001");
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
        }
    }
}
