namespace ArchGuard.Tests;

public class BuilderValidationTests
{
    [Fact]
    public void No_rules_configured_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void No_assemblies_configured_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies()
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Missing_assembly_paths_throw()
    {
        var act = () => ArchitectureRules
            .ForAssemblyPaths("/path/that/does/not/exist.dll")
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Empty_modular_monolith_root_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "";
            })
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Empty_vertical_slice_root_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = "";
            })
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Incomplete_NoNamespace_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
            .Evaluate();

        var ex = Assert.Throws<InvalidOperationException>(act);
        Assert.Contains("ShouldNotDependOn", ex.Message);
    }

    [Fact]
    public void ForAssembliesFromCurrentDirectory_throws_when_no_files_match()
    {
        var previousDirectory = Directory.GetCurrentDirectory();
        var emptyDirectory = Path.Combine(Path.GetTempPath(), $"archguard-empty-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDirectory);

        try
        {
            Directory.SetCurrentDirectory(emptyDirectory);
            var act = () => ArchitectureRules.ForAssembliesFromCurrentDirectory("Nope.*.dll");
            var ex = Assert.Throws<InvalidOperationException>(act);
            Assert.Contains("No assembly files matched", ex.Message);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(emptyDirectory, recursive: true);
        }
    }

    [Fact]
    public void Allowed_cross_module_fragment_without_dot_is_normalised()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = ["Contracts", ".Client"];
            })
            .Evaluate();

        Assert.DoesNotContain(
            result.Violations,
            v => v.RuleId == "SF003" &&
                 v.SourceType.Contains("CreateSubmissionHandler", StringComparison.Ordinal));
    }
}
