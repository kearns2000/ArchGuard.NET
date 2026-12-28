namespace ArchGuard.Cli.Tests;

public class DiscoveryTests
{
    [Fact]
    public void Multi_targeted_outputs_prefer_the_highest_framework()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-tfm-{Guid.NewGuid():N}");
        var net8 = Path.Combine(root, "bin", "Release", "net8.0");
        var net10 = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(net8);
        Directory.CreateDirectory(net10);
        WriteAssembly(Path.Combine(net8, "App.dll"), "App");
        WriteAssembly(Path.Combine(net10, "App.dll"), "App");

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null);

            Assert.Single(result.Selected);
            Assert.Contains("net10.0", result.Selected[0], StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Test_outputs_and_copied_dependencies_are_excluded()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-discovery-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "bin", "Release", "net10.0");
        var tests = Path.Combine(root, "csharp", "bin", "Release", "net10.0");
        Directory.CreateDirectory(app);
        Directory.CreateDirectory(tests);
        WriteAssembly(Path.Combine(app, "App.dll"), "App");
        WriteAssembly(Path.Combine(tests, "App.ArchitectureTests.dll"), "App.ArchitectureTests");
        WriteAssembly(Path.Combine(tests, "ArchGuard.Net.dll"), "ArchGuard.Net");
        WriteAssembly(Path.Combine(tests, "testhost.dll"), "testhost");
        WriteAssembly(Path.Combine(tests, "Newtonsoft.Json.dll"), "Newtonsoft.Json");

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null);

            Assert.Single(result.Selected);
            Assert.EndsWith("App.dll", result.Selected[0], StringComparison.OrdinalIgnoreCase);
            Assert.Contains(result.Skipped, s => s.Contains("test output directory", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Mixed_framework_cycle_keeps_both_first_party_assemblies()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-mixed-tfm-{Guid.NewGuid():N}");
        var net8 = Path.Combine(root, "bin", "Release", "net8.0");
        var net10 = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(net8);
        Directory.CreateDirectory(net10);
        WriteAssembly(Path.Combine(net10, "CycleA.dll"), "CycleA");
        WriteAssembly(Path.Combine(net8, "CycleB.dll"), "CycleB");

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null);

            Assert.Equal(2, result.Selected.Count);
            Assert.Contains(result.Selected, path => path.Contains("CycleA.dll", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result.Selected, path => path.Contains("CycleB.dll", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Explicit_framework_that_drops_a_first_party_assembly_is_an_error()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-incomplete-tfm-{Guid.NewGuid():N}");
        var net8 = Path.Combine(root, "bin", "Release", "net8.0");
        var net10 = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(net8);
        Directory.CreateDirectory(net10);
        WriteAssembly(Path.Combine(net10, "CycleA.dll"), "CycleA");
        WriteAssembly(Path.Combine(net8, "CycleB.dll"), "CycleB");

        try
        {
            var error = Assert.Throws<CliException>(() => AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root], Framework = "net10.0" },
                config: null,
                configDirectory: null));
            Assert.Contains("incomplete", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("CycleB", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Vendor_assembly_beside_first_party_output_is_skipped()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-vendor-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(app);
        WriteAssembly(Path.Combine(app, "App.dll"), "App");
        WriteAssembly(Path.Combine(app, "Newtonsoft.Json.dll"), "Newtonsoft.Json");
        File.WriteAllText(Path.Combine(app, "App.deps.json"), """
            {
              "targets": {
                ".NETCoreApp,Version=v10.0": {
                  "App/1.0.0": { "runtime": { "App.dll": {} } },
                  "Newtonsoft.Json/13.0.3": { "runtime": { "lib/net6.0/Newtonsoft.Json.dll": {} } }
                }
              },
              "libraries": {
                "App/1.0.0": { "type": "project" },
                "Newtonsoft.Json/13.0.3": { "type": "package" }
              }
            }
            """);

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null);

            Assert.Single(result.Selected);
            Assert.EndsWith("App.dll", result.Selected[0], StringComparison.OrdinalIgnoreCase);
            Assert.Contains(result.Skipped, s => s.Contains("Newtonsoft.Json.dll", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Copied_vendor_assembly_is_skipped_when_no_deps_file_is_present()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-vendor-dll-only-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(app);
        WriteAssembly(Path.Combine(app, "LegacyMonolith.dll"), "LegacyMonolith");
        WriteStrongNamedAssembly(Path.Combine(app, "Newtonsoft.Json.dll"), "Newtonsoft.Json");

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments(),
                config: null,
                configDirectory: null);

            Assert.Single(result.Selected);
            Assert.EndsWith("LegacyMonolith.dll", result.Selected[0], StringComparison.OrdinalIgnoreCase);
            Assert.Contains(result.Skipped, s => s.Contains("Newtonsoft.Json.dll", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(result.Selected, path => path.Contains("Newtonsoft.Json.dll", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Native_binary_beside_managed_assembly_is_skipped()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-native-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(app);
        WriteAssembly(Path.Combine(app, "App.dll"), "App");
        WriteNativeDll(Path.Combine(app, "e_sqlite3.dll"));

        try
        {
            var result = AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null);

            Assert.Single(result.Selected);
            Assert.EndsWith("App.dll", result.Selected[0], StringComparison.OrdinalIgnoreCase);
            Assert.Contains(result.Skipped, s => s.Contains("e_sqlite3.dll", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Malformed_managed_binary_still_fails_discovery()
    {
        var root = Path.Combine(Path.GetTempPath(), $"archguard-malformed-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "bin", "Release", "net10.0");
        Directory.CreateDirectory(app);
        WriteAssembly(Path.Combine(app, "App.dll"), "App");
        File.WriteAllText(Path.Combine(app, "Broken.dll"), "not a pe file");

        try
        {
            var error = Assert.Throws<CliException>(() => AssemblyDiscovery.Discover(
                root,
                new CliArguments { Inputs = [root] },
                config: null,
                configDirectory: null));
            Assert.Contains("malformed", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteAssembly(string path, string name)
    {
        var assembly = Mono.Cecil.AssemblyDefinition.CreateAssembly(
            new Mono.Cecil.AssemblyNameDefinition(name, new Version(1, 0, 0, 0)),
            name,
            Mono.Cecil.ModuleKind.Dll);
        assembly.MainModule.Types.Add(new Mono.Cecil.TypeDefinition(name, "Marker", Mono.Cecil.TypeAttributes.Public, assembly.MainModule.TypeSystem.Object));
        assembly.Write(path);
    }

    internal static void WriteStrongNamedAssembly(string path, string name)
    {
        var assembly = Mono.Cecil.AssemblyDefinition.CreateAssembly(
            new Mono.Cecil.AssemblyNameDefinition(name, new Version(1, 0, 0, 0)),
            name,
            Mono.Cecil.ModuleKind.Dll);
        assembly.MainModule.Types.Add(new Mono.Cecil.TypeDefinition(name, "Marker", Mono.Cecil.TypeAttributes.Public, assembly.MainModule.TypeSystem.Object));
        assembly.Write(path, new Mono.Cecil.WriterParameters { StrongNameKeyBlob = CreateStrongNameKey() });
    }

    private static byte[] CreateStrongNameKey()
    {
        using var rsa = new System.Security.Cryptography.RSACryptoServiceProvider(1024);
        return rsa.ExportCspBlob(true);
    }

    internal static void WriteNativeDll(string path)
    {
        var bytes = new byte[1024];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(bytes, 0x3C);
        bytes[0x80] = (byte)'P';
        bytes[0x81] = (byte)'E';
        BitConverter.GetBytes((ushort)0x014C).CopyTo(bytes, 0x84);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 0x86);
        BitConverter.GetBytes((ushort)0xE0).CopyTo(bytes, 0x94);
        BitConverter.GetBytes((ushort)0x2102).CopyTo(bytes, 0x96);
        BitConverter.GetBytes((ushort)0x10B).CopyTo(bytes, 0x98);
        bytes[0x9A] = 14;
        BitConverter.GetBytes(0x1000).CopyTo(bytes, 0xA8);
        BitConverter.GetBytes(0x1000).CopyTo(bytes, 0xAC);
        BitConverter.GetBytes(0x10000000).CopyTo(bytes, 0xB4);
        BitConverter.GetBytes(0x1000).CopyTo(bytes, 0xB8);
        BitConverter.GetBytes(0x200).CopyTo(bytes, 0xBC);
        BitConverter.GetBytes((ushort)4).CopyTo(bytes, 0xC0);
        BitConverter.GetBytes((ushort)4).CopyTo(bytes, 0xC8);
        BitConverter.GetBytes(0x2000).CopyTo(bytes, 0xD0);
        BitConverter.GetBytes(0x200).CopyTo(bytes, 0xD4);
        BitConverter.GetBytes((ushort)2).CopyTo(bytes, 0xDC);
        BitConverter.GetBytes(16).CopyTo(bytes, 0xF4);
        bytes[0x178] = (byte)'.';
        bytes[0x179] = (byte)'t';
        bytes[0x17A] = (byte)'e';
        bytes[0x17B] = (byte)'x';
        bytes[0x17C] = (byte)'t';
        BitConverter.GetBytes(0x200).CopyTo(bytes, 0x180);
        BitConverter.GetBytes(0x1000).CopyTo(bytes, 0x184);
        BitConverter.GetBytes(0x200).CopyTo(bytes, 0x188);
        BitConverter.GetBytes(0x200).CopyTo(bytes, 0x18C);
        BitConverter.GetBytes(0x60000020).CopyTo(bytes, 0x19C);
        bytes[0x200] = 0xC3;
        File.WriteAllBytes(path, bytes);
    }
}
