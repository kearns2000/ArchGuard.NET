using Mono.Cecil;

namespace ArchGuard.Tests;

public class AssemblyCycleScannerTests
{
    [Fact]
    public void Scanner_detects_cycles_across_controlled_assembly_metadata()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard-asmcycle-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var pathA = Path.Combine(directory, "CycleA.dll");
            var pathB = Path.Combine(directory, "CycleB.dll");
            WriteAssembly(pathA, "CycleA", "CycleA.Types", "TypeA", "CycleB", "CycleB.Types", "TypeB");
            WriteAssembly(pathB, "CycleB", "CycleB.Types", "TypeB", "CycleA", "CycleA.Types", "TypeA");

            var result = ArchitectureRules
                .ForAssemblyPaths(pathA, pathB)
                .DetectCircularDependencies(options => options.Scope = CycleDetectionScope.Assemblies)
                .Evaluate();

            Assert.Contains(result.Violations, v => v.RuleId == "SF007" && v.SourceType == "CycleA" && v.TargetType == "CycleB");
            Assert.Contains(result.Violations, v => v.RuleId == "SF007" && v.SourceType == "CycleB" && v.TargetType == "CycleA");
            Assert.Contains(result.Violations, v => v.Message.Contains("CycleA → CycleB → CycleA", StringComparison.Ordinal) ||
                                                    v.Message.Contains("CycleB → CycleA → CycleB", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void New_edge_inside_accepted_assembly_cycle_fails_baseline()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard-asmcycle-edge-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var baselinePath = Path.Combine(directory, "baseline.json");
        try
        {
            var pathA = Path.Combine(directory, "CycleA.dll");
            var pathB = Path.Combine(directory, "CycleB.dll");
            var pathC = Path.Combine(directory, "CycleC.dll");
            WriteAssembly(pathA, "CycleA", "CycleA.Types", "TypeA", "CycleB", "CycleB.Types", "TypeB");
            WriteAssembly(pathB, "CycleB", "CycleB.Types", "TypeB", "CycleC", "CycleC.Types", "TypeC");
            WriteAssembly(pathC, "CycleC", "CycleC.Types", "TypeC", "CycleA", "CycleA.Types", "TypeA");

            ArchitectureRules
                .ForAssemblyPaths(pathA, pathB, pathC)
                .DetectCircularDependencies(options => options.Scope = CycleDetectionScope.Assemblies)
                .WithBaseline(baselinePath)
                .UpdateBaseline()
                .Assert();

            WriteAssembly(
                pathA,
                "CycleA",
                "CycleA.Types",
                "TypeA",
                "CycleB",
                "CycleB.Types",
                "TypeB",
                extraReferencedAssembly: "CycleC",
                extraReferencedNamespace: "CycleC.Types",
                extraReferencedType: "TypeC");

            var result = ArchitectureRules
                .ForAssemblyPaths(pathA, pathB, pathC)
                .DetectCircularDependencies(options => options.Scope = CycleDetectionScope.Assemblies)
                .WithBaseline(baselinePath)
                .FailOnlyOnNewViolations()
                .Evaluate();

            Assert.True(result.HasNewViolations);
            Assert.Contains(result.NewViolations, v => v.RuleId == "SF007" && v.SourceType == "CycleA" && v.TargetType == "CycleC");
            Assert.Equal(3, result.BaselineViolations.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void WriteAssembly(
        string path,
        string assemblyName,
        string ns,
        string typeName,
        string referencedAssembly,
        string referencedNamespace,
        string referencedType,
        string? extraReferencedAssembly = null,
        string? extraReferencedNamespace = null,
        string? extraReferencedType = null)
    {
        var assembly = AssemblyDefinition.CreateAssembly(
            new AssemblyNameDefinition(assemblyName, new Version(1, 0, 0, 0)),
            assemblyName,
            ModuleKind.Dll);
        var module = assembly.MainModule;
        var type = new TypeDefinition(ns, typeName, Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Class, module.TypeSystem.Object);
        module.Types.Add(type);

        AddDependency(module, type, "Dependency", referencedAssembly, referencedNamespace, referencedType);
        if (extraReferencedAssembly is not null && extraReferencedNamespace is not null && extraReferencedType is not null)
        {
            AddDependency(module, type, "ExtraDependency", extraReferencedAssembly, extraReferencedNamespace, extraReferencedType);
        }

        assembly.Write(path);
    }

    private static void AddDependency(
        ModuleDefinition module,
        TypeDefinition type,
        string fieldName,
        string referencedAssembly,
        string referencedNamespace,
        string referencedType)
    {
        var referenced = new AssemblyNameReference(referencedAssembly, new Version(1, 0, 0, 0));
        module.AssemblyReferences.Add(referenced);
        var target = new TypeReference(referencedNamespace, referencedType, module, referenced);
        type.Fields.Add(new FieldDefinition(fieldName, Mono.Cecil.FieldAttributes.Public, target));
    }
}
