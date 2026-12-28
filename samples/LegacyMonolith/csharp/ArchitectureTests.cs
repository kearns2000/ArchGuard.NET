using ArchGuard;
using Xunit;

public sealed class ArchitectureTests
{
    [Fact]
    public void Modules_should_not_introduce_new_violations()
    {
        var sampleOutput = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..",
            "bin", "Release", "net10.0", "LegacyMonolith.dll"));

        ArchitectureRules
            .ForAssemblyPaths(sampleOutput)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "Example.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "Example.Modules";
                options.AllowedCrossGroupNamespaces = [".Contracts", ".Client"];
            })
            .WithBaseline(Path.Combine(AppContext.BaseDirectory, "architecture-baseline.json"))
            .FailOnlyOnNewViolations()
            .Assert();
    }
}
