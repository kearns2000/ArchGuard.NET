using ArchGuard.Cli;

namespace ArchGuard.Cli.Tests;

public class CliContractTests
{
    [Fact]
    public void Help_and_version_succeed()
    {
        var help = CaptureOutput(() => CliApp.Run(["--help"]));
        var version = CliApp.Run(["--version"]);
        Assert.Equal(0, help.ExitCode);
        Assert.Equal(0, version);
        Assert.Contains("archguard-net --help", help.StdOut);
        Assert.Contains("archguard-net scan --config archguard.json", help.StdOut);
        Assert.DoesNotContain("archguard --help", help.StdOut.Replace("archguard-net", string.Empty));
    }

    [Fact]
    public void Unknown_option_returns_usage_error()
    {
        Assert.Equal(2, CliApp.Run(["--not-a-real-flag"]));
    }

    [Fact]
    public void Missing_assemblies_return_error_rather_than_success()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli empty {Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            Assert.Equal(2, CliApp.Run(["scan"]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Init_refuses_overwrite_and_unknown_keys_are_rejected()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard-cli-init-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            Assert.Equal(0, CliApp.Run(["init", "--preset", "modular-monolith", "--root", "Example.Modules"]));
            Assert.True(File.Exists("archguard.json"));
            Assert.Equal(2, CliApp.Run(["init", "--preset", "modular-monolith", "--root", "Example.Modules"]));

            File.WriteAllText("archguard.json", """{ "preset": "modular-monolith", "root": "Example.Modules", "unexpected": true }""");
            Assert.Equal(2, CliApp.Run(["scan", "--config", "archguard.json"]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Baseline_create_refuses_overwrite_and_update_requires_confirm()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli baseline {Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        WriteCyclicAssemblies(directory);
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            var baseline = Path.Combine(directory, "architecture-baseline.json");
            Assert.Equal(0, CliApp.Run(["baseline", "create", "--input", directory, "--baseline", baseline]));
            Assert.Equal(2, CliApp.Run(["baseline", "create", "--input", directory, "--baseline", baseline]));

            File.Delete(Path.Combine(directory, "CycleB.dll"));
            WriteAssembly(Path.Combine(directory, "CycleB.dll"), "CycleB", "CycleA.Missing");
            var before = File.ReadAllText(baseline);
            var output = CaptureOutput(() => CliApp.Run(["baseline", "update", "--input", directory, "--baseline", baseline]));
            Assert.Equal(2, output.ExitCode);
            Assert.Contains("Baseline additions:", output.StdOut);
            Assert.Contains("Baseline removals:", output.StdOut);
            Assert.Contains("--confirm", output.StdErr);
            Assert.Equal(before, File.ReadAllText(baseline));

            Assert.Equal(0, CliApp.Run(["baseline", "update", "--input", directory, "--baseline", baseline, "--confirm"]));
            Assert.NotEqual(before, File.ReadAllText(baseline));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Requested_missing_baseline_is_an_error()
    {
        var directory = CreateScanDirectory();
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            Assert.Equal(2, CliApp.Run(["scan", "--input", directory, "--baseline", "missing-baseline.json"]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Report_cannot_overwrite_baseline_path()
    {
        var directory = CreateScanDirectory();
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            Assert.Equal(2, CliApp.Run(["scan", "--input", directory, "--baseline", "same.json", "--html", "same.json"]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void GitHub_escaping_prevents_command_injection()
    {
        var violation = new ArchitectureViolation
        {
            RuleId = "SF001",
            RuleName = "No namespace dependency",
            SourceAssembly = "X",
            SourceType = "Type\n::error::injected",
            TargetAssembly = "X",
            TargetType = "Other,Type:Name",
            Message = "bad",
            Fingerprint = "abc"
        };

        var line = GitHubOutput.FormatError(violation, new SourceLocation("src/File,Name.cs", 12));
        Assert.DoesNotContain("\n::error::injected", line);
        Assert.Contains("%0A", line);
        Assert.Contains("%2C", line);
        Assert.StartsWith("::error ", line);

        var control = GitHubOutput.EscapeData("tab\there\u0001bell");
        Assert.Equal("tab%09here%01bell", control);
    }

    [Fact]
    public void Mixed_framework_cycle_scan_fails_instead_of_passing()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli mixed {Guid.NewGuid():N}");
        var net8 = Path.Combine(directory, "bin", "Release", "net8.0");
        var net10 = Path.Combine(directory, "bin", "Release", "net10.0");
        Directory.CreateDirectory(net8);
        Directory.CreateDirectory(net10);
        WriteAssembly(Path.Combine(net10, "CycleA.dll"), "CycleA", "CycleB");
        WriteAssembly(Path.Combine(net8, "CycleB.dll"), "CycleB", "CycleA");
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            Assert.Equal(1, CliApp.Run(["scan", "--input", directory]));
            Assert.Equal(2, CliApp.Run(["scan", "--input", directory, "--framework", "net10.0"]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Native_output_does_not_abort_scan_of_managed_assembly()
    {
        var directory = CreateScanDirectory();
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            DiscoveryTests.WriteNativeDll(Path.Combine(directory, "e_sqlite3.dll"));
            Assert.Equal(1, CliApp.Run(["scan", "--input", directory]));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Vendor_assembly_is_not_selected_during_scan()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli vendor {Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        WriteAssembly(Path.Combine(directory, "App.dll"), "App", "App");
        WriteAssembly(Path.Combine(directory, "Newtonsoft.Json.dll"), "Newtonsoft.Json", "Newtonsoft.Json");
        File.WriteAllText(Path.Combine(directory, "App.deps.json"), """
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
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            var output = CaptureOutput(() => CliApp.Run(["scan", "--input", directory]));
            Assert.Equal(0, output.ExitCode);
            Assert.Contains("App.dll", output.StdOut);
            Assert.DoesNotContain("Newtonsoft.Json.dll", output.StdOut.Split("Skipped inputs:")[0]);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Dll_only_vendor_copy_is_not_selected_during_scan()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli vendor dll only {Guid.NewGuid():N}");
        var output = Path.Combine(directory, "bin", "Release", "net10.0");
        Directory.CreateDirectory(output);
        WriteAssembly(Path.Combine(output, "LegacyMonolith.dll"), "LegacyMonolith", "LegacyMonolith");
        DiscoveryTests.WriteStrongNamedAssembly(Path.Combine(output, "Newtonsoft.Json.dll"), "Newtonsoft.Json");
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            var captured = CaptureOutput(() => CliApp.Run(["scan"]));
            Assert.Equal(0, captured.ExitCode);
            Assert.Contains("LegacyMonolith.dll", captured.StdOut);
            Assert.DoesNotContain("Newtonsoft.Json.dll", captured.StdOut.Split("Skipped inputs:")[0]);
            Assert.Contains("Newtonsoft.Json.dll", captured.StdOut);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Preset_overrides_discovered_and_explicit_config()
    {
        var directory = CreateScanDirectory();
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            File.WriteAllText("archguard.json", """
                {
                  "rules": {
                    "noDependencies": [
                      { "source": "CycleA", "target": "CycleB" }
                    ]
                  }
                }
                """);

            var discovered = CaptureOutput(() => CliApp.Run(["scan", "--input", directory]));
            Assert.Equal(1, discovered.ExitCode);
            Assert.Contains("SF001", discovered.StdOut);

            var overridden = CaptureOutput(() => CliApp.Run(["scan", "--input", directory, "--preset", "modular-monolith", "--root", "Cycle"]));
            Assert.Equal(0, overridden.ExitCode);
            Assert.Contains("modular-monolith", overridden.StdOut);

            var explicitConfig = CaptureOutput(() => CliApp.Run(["scan", "--config", "archguard.json", "--input", directory, "--preset", "modular-monolith", "--root", "Cycle"]));
            Assert.Equal(0, explicitConfig.ExitCode);
            Assert.Contains("modular-monolith", explicitConfig.StdOut);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Scan_of_cycle_fixture_fails_and_writes_reports_before_exit()
    {
        var directory = CreateScanDirectory();
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(directory);
            var html = Path.Combine(directory, "out", "architecture.html");
            var mermaid = Path.Combine(directory, "out", "dependencies.md");
            var exit = CliApp.Run(["scan", "--input", directory, "--html", html, "--mermaid", mermaid]);
            Assert.Equal(1, exit);
            Assert.True(File.Exists(html));
            Assert.True(File.Exists(mermaid));
            var htmlText = File.ReadAllText(html);
            Assert.Contains("Outcome:", htmlText);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static CapturedOutput CaptureOutput(Func<int> action)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var previousOut = Console.Out;
        var previousError = Console.Error;
        Console.SetOut(stdout);
        Console.SetError(stderr);
        try
        {
            return new CapturedOutput(action(), stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }
    }

    private sealed record CapturedOutput(int ExitCode, string StdOut, string StdErr);

    private static string CreateScanDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"archguard cli scan {Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var source = Path.Combine(AppContext.BaseDirectory, "ArchGuard.Net.Tests.dll");
        if (!File.Exists(source))
        {
            // CLI tests do not reference the library tests; emit two cyclic assemblies instead.
            WriteCyclicAssemblies(directory);
            return directory;
        }

        File.Copy(source, Path.Combine(directory, "ArchGuard.Net.Tests.dll"));
        return directory;
    }

    private static void WriteCyclicAssemblies(string directory)
    {
        WriteAssembly(Path.Combine(directory, "CycleA.dll"), "CycleA", "CycleB");
        WriteAssembly(Path.Combine(directory, "CycleB.dll"), "CycleB", "CycleA");
    }

    private static void WriteAssembly(string path, string name, string referenced)
    {
        var assembly = Mono.Cecil.AssemblyDefinition.CreateAssembly(
            new Mono.Cecil.AssemblyNameDefinition(name, new Version(1, 0, 0, 0)),
            name,
            Mono.Cecil.ModuleKind.Dll);
        var module = assembly.MainModule;
        var type = new Mono.Cecil.TypeDefinition(name, "Type", Mono.Cecil.TypeAttributes.Public, module.TypeSystem.Object);
        module.Types.Add(type);
        var reference = new Mono.Cecil.AssemblyNameReference(referenced, new Version(1, 0, 0, 0));
        module.AssemblyReferences.Add(reference);
        type.Fields.Add(new Mono.Cecil.FieldDefinition(
            "Dependency",
            Mono.Cecil.FieldAttributes.Public,
            new Mono.Cecil.TypeReference(referenced, "Type", module, reference)));
        assembly.Write(path);
    }
}
