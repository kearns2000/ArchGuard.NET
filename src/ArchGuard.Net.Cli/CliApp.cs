using System.Reflection;
using System.Text.Json;
using ArchGuard.Reporting;

namespace ArchGuard.Cli;

internal static class CliApp
{
    public static int Run(string[] args)
    {
        try
        {
            var arguments = CliArguments.Parse(args);
            if (arguments.Help)
            {
                Console.WriteLine(HelpText.General);
                return 0;
            }

            if (arguments.Version)
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                Console.WriteLine(version is null ? HelpText.Version : $"{version.Major}.{version.Minor}.{version.Build}");
                return 0;
            }

            return arguments.Command switch
            {
                "scan" => RunScan(arguments, persistBaseline: false, update: false),
                "init" => RunInit(arguments),
                "baseline" => RunBaseline(arguments),
                _ => throw new CliException($"Unknown command '{arguments.Command}'. Run archguard-net --help.")
            };
        }
        catch (CliException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (ArchitectureAssertionException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ArchGuard.NET could not complete the scan: " + ex.Message);
            return 2;
        }
    }

    private static int RunInit(CliArguments arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments.Preset))
        {
            throw new CliException("init requires --preset, for example --preset modular-monolith --root Example.Modules.");
        }

        var path = Path.GetFullPath("archguard.json");
        if (File.Exists(path))
        {
            throw new CliException("archguard.json already exists. Refusing to overwrite it.");
        }

        var config = ArchGuardConfig.FromPreset(arguments.Preset, arguments.Root);
        File.WriteAllText(path, JsonSerializer.Serialize(config, ArchGuardConfig.SerializerOptions));
        Console.WriteLine($"Wrote {path}");
        return 0;
    }

    private static int RunBaseline(CliArguments arguments)
    {
        return arguments.Subcommand switch
        {
            "create" => RunScan(arguments, persistBaseline: true, update: false),
            "update" => RunScan(arguments, persistBaseline: true, update: true),
            _ => throw new CliException("Use archguard-net baseline create or archguard-net baseline update.")
        };
    }

    private static int RunScan(CliArguments arguments, bool persistBaseline, bool update)
    {
        var workingDirectory = Directory.GetCurrentDirectory();
        var configPath = ResolveConfigPath(workingDirectory, arguments.ConfigPath);
        ArchGuardConfig? config = null;
        string? configDirectory = null;
        if (configPath is not null)
        {
            config = ArchGuardConfig.Load(configPath);
            configDirectory = Path.GetDirectoryName(configPath);
        }

        if (!string.IsNullOrWhiteSpace(arguments.Preset))
        {
            config = config is null
                ? ArchGuardConfig.FromPreset(arguments.Preset, arguments.Root)
                : config.WithPresetOverride(arguments.Preset, arguments.Root);
        }

        if (config is not null && !string.IsNullOrWhiteSpace(arguments.Root))
        {
            config.Root = arguments.Root;
            if (config.Rules.ModularMonolith is not null)
            {
                config.Rules.ModularMonolith.ModuleNamespaceRoot = arguments.Root;
            }

            if (config.Rules.Cycles is not null && config.Rules.Cycles.Scope == "namespaces")
            {
                config.Rules.Cycles.NamespaceRoot = arguments.Root;
            }
        }

        var baselinePath = ResolveCliPath(workingDirectory, arguments.BaselinePath);
        var htmlPath = ResolveCliPath(workingDirectory, arguments.HtmlPath);
        var mermaidPath = ResolveCliPath(workingDirectory, arguments.MermaidPath);
        EnsureDistinctPaths(configPath, baselinePath, htmlPath, mermaidPath);

        if (persistBaseline)
        {
            if (string.IsNullOrWhiteSpace(baselinePath))
            {
                throw new CliException("baseline commands require --baseline.");
            }

            if (!update && File.Exists(baselinePath))
            {
                throw new CliException($"Baseline '{baselinePath}' already exists. Create refuses to overwrite it. Use baseline update --confirm to replace it.");
            }

            if (update && !File.Exists(baselinePath))
            {
                throw new CliException($"Baseline '{baselinePath}' was requested for update but does not exist. Create it with archguard-net baseline create.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(baselinePath) && !File.Exists(baselinePath))
        {
            throw new CliException($"Baseline '{baselinePath}' was requested but does not exist. Create it with archguard-net baseline create.");
        }

        var discovery = AssemblyDiscovery.Discover(workingDirectory, arguments, config, configDirectory);
        PrintDiscovery(discovery, config);

        ArchitectureRuleBuilder builder;
        try
        {
            builder = ArchitectureRules.ForAssemblyPaths(discovery.Selected.ToArray());
            ConfigureRules(builder, config);
        }
        catch (InvalidOperationException ex)
        {
            throw new CliException(ex.Message);
        }

        if (!string.IsNullOrWhiteSpace(baselinePath) && !persistBaseline)
        {
            _ = BaselineStore.LoadRequired(baselinePath);
            builder.WithBaseline(baselinePath).FailOnlyOnNewViolations();
        }

        ArchitectureScanResult result;
        try
        {
            result = builder.Evaluate();
        }
        catch (Exception ex) when (ex is BadImageFormatException or InvalidOperationException or IOException)
        {
            throw new CliException("The scan failed and must not be treated as clean: " + ex.Message);
        }

        if (persistBaseline)
        {
            return WriteBaseline(baselinePath!, result, update, arguments.Confirm);
        }

        var failed = result.BaselineMode == BaselineMode.FailOnlyOnNewViolations
            ? result.HasNewViolations
            : result.HasViolations;

        WriteConsole(result, failed);
        WriteReports(result, builder, discovery, config, htmlPath, mermaidPath);

        if (arguments.GitHub)
        {
            var locations = SourceLocationLookup.Resolve(discovery.Selected, workingDirectory);
            GitHubOutput.Write(result, locations, Console.Out, Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY"));
        }

        return failed ? 1 : 0;
    }

    private static int WriteBaseline(string baselinePath, ArchitectureScanResult result, bool update, bool confirm)
    {
        ArchitectureBaseline? existing = null;
        if (update && File.Exists(baselinePath))
        {
            existing = BaselineStore.LoadRequired(baselinePath);
        }

        var current = result.Violations;
        if (update)
        {
            var previous = existing?.Violations ?? [];
            var previousKeys = previous.Select(v => v.Fingerprint).ToHashSet(StringComparer.Ordinal);
            var currentKeys = current.Select(v => v.Fingerprint).ToHashSet(StringComparer.Ordinal);
            var added = current.Where(v => !previousKeys.Contains(v.Fingerprint)).ToList();
            var removed = previous.Where(v => !currentKeys.Contains(v.Fingerprint)).ToList();
            Console.WriteLine($"Baseline additions: {added.Count}");
            foreach (var item in added)
            {
                Console.WriteLine($"  + {item.RuleId} {item.SourceType} -> {item.TargetType}");
            }

            Console.WriteLine($"Baseline removals: {removed.Count}");
            foreach (var item in removed)
            {
                Console.WriteLine($"  - {item.RuleId} {item.SourceType} -> {item.TargetType}");
            }

            if (!confirm)
            {
                throw new CliException("baseline update requires --confirm after you have reviewed the additions and removals.");
            }
        }

        var baseline = new ArchitectureBaseline
        {
            Version = 1,
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            Violations = current
        };
        BaselineStore.SaveAtomic(baselinePath, baseline);
        Console.WriteLine($"Wrote {current.Count} violation(s) to {baselinePath}");
        Console.WriteLine("A fixed violation can be suppressed again until its stale baseline entry is removed.");
        return 0;
    }

    private static void ConfigureRules(ArchitectureRuleBuilder builder, ArchGuardConfig? config)
    {
        if (config is null)
        {
            builder.DetectCircularDependencies(options => options.Scope = CycleDetectionScope.Assemblies);
            return;
        }

        var rulesAdded = false;
        foreach (var rule in config.Rules.NoDependencies)
        {
            if (string.IsNullOrWhiteSpace(rule.Source) || string.IsNullOrWhiteSpace(rule.Target))
            {
                throw new CliException("Each noDependencies rule requires source and target namespaces.");
            }

            builder.NoNamespace(rule.Source).ShouldNotDependOn(rule.Target);
            rulesAdded = true;
        }

        if (config.Rules.Layers.Count > 0)
        {
            builder.EnforceLayers(options =>
            {
                foreach (var layer in config.Rules.Layers)
                {
                    options.Layer(layer.Name, layer.Namespace);
                }

                foreach (var restriction in config.Rules.LayerRestrictions)
                {
                    options.Layer(restriction.Layer).MayNotDependOn(restriction.MayNotDependOn.ToArray());
                }
            });
            rulesAdded = true;
        }

        if (config.Rules.ModularMonolith is not null)
        {
            builder.UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = config.Rules.ModularMonolith.ModuleNamespaceRoot;
                options.AllowedCrossModuleNamespaces = config.Rules.ModularMonolith.AllowedCrossModuleNamespaces;
            });
            rulesAdded = true;
        }

        if (config.Rules.VerticalSlices is not null)
        {
            builder.UseVerticalSlices(options =>
            {
                options.FeatureNamespaceRoot = config.Rules.VerticalSlices.FeatureNamespaceRoot;
                options.AllowSharedKernel = config.Rules.VerticalSlices.AllowSharedKernel;
                options.SharedKernelNamespace = config.Rules.VerticalSlices.SharedKernelNamespace;
            });
            rulesAdded = true;
        }

        if (config.Rules.ApiEfCore is not null)
        {
            builder.ApiShouldNotUseEfCoreDirectly(config.Rules.ApiEfCore.ApiNamespace);
            rulesAdded = true;
        }

        if (config.Rules.Cycles is { Enabled: true })
        {
            builder.DetectCircularDependencies(options =>
            {
                options.Scope = config.Rules.Cycles.Scope == "namespaces"
                    ? CycleDetectionScope.NamespaceGroups
                    : CycleDetectionScope.Assemblies;
                options.NamespaceRoot = string.IsNullOrWhiteSpace(config.Rules.Cycles.NamespaceRoot)
                    ? config.Root ?? string.Empty
                    : config.Rules.Cycles.NamespaceRoot;
                options.AllowedCrossGroupNamespaces = config.Rules.Cycles.AllowedCrossGroupNamespaces;
                options.ExcludedNamespaces = config.Rules.Cycles.ExcludedNamespaces;
                options.ExcludedAssemblies = config.Rules.Cycles.ExcludedAssemblies;
            });
            rulesAdded = true;
        }

        if (!rulesAdded)
        {
            throw new CliException("Configuration does not enable any rules. An empty scope would otherwise pass silently.");
        }
    }

    private static IReadOnlyList<string> DescribeRules(ArchGuardConfig? config)
    {
        if (config is null)
        {
            return ["SF007"];
        }

        var rules = new List<string>();
        if (config.Rules.NoDependencies.Count > 0)
        {
            rules.Add("SF001");
        }

        if (config.Rules.Layers.Count > 0)
        {
            rules.Add("SF002");
        }

        if (config.Rules.ModularMonolith is not null)
        {
            rules.Add("SF003");
            rules.Add("SF004");
        }

        if (config.Rules.VerticalSlices is not null)
        {
            rules.Add("SF005");
        }

        if (config.Rules.ApiEfCore is not null)
        {
            rules.Add("SF006");
        }

        if (config.Rules.Cycles is { Enabled: true })
        {
            rules.Add("SF007");
        }

        return rules.Count == 0 ? ["none"] : rules;
    }

    private static void PrintDiscovery(DiscoveryResult discovery, ArchGuardConfig? config)
    {
        Console.WriteLine("Assemblies selected:");
        foreach (var path in discovery.Selected)
        {
            Console.WriteLine("  " + path);
        }

        Console.WriteLine("Rules:");
        if (config is null)
        {
            Console.WriteLine("  SF007 circular dependencies across assemblies");
            Console.WriteLine("  Scope: assembly cycles across discovered first-party outputs");
        }
        else
        {
            Console.WriteLine("  " + (config.Preset ?? "custom configuration"));
        }

        if (discovery.Skipped.Count > 0)
        {
            Console.WriteLine("Skipped inputs:");
            foreach (var skipped in discovery.Skipped.Take(50))
            {
                Console.WriteLine("  " + skipped);
            }

            if (discovery.Skipped.Count > 50)
            {
                Console.WriteLine($"  ... {discovery.Skipped.Count - 50} more skipped input(s)");
            }
        }
    }

    private static void WriteConsole(ArchitectureScanResult result, bool failed)
    {
        if (!failed)
        {
            Console.WriteLine("ArchGuard.NET found no new architecture violations.");
            if (result.BaselinePath is not null)
            {
                Console.WriteLine($"  Accepted existing violations: {result.BaselineViolations.Count}");
                Console.WriteLine($"  Stale baseline entries: {result.StaleBaselineViolations.Count}");
                if (result.StaleBaselineViolations.Count > 0)
                {
                    Console.WriteLine("  A fixed violation can be suppressed again until its stale baseline entry is removed.");
                }
            }

            return;
        }

        Console.WriteLine(ArchitectureReportFormatter.FormatFailureMessage(result));
    }

    private static void WriteReports(
        ArchitectureScanResult result,
        ArchitectureRuleBuilder builder,
        DiscoveryResult discovery,
        ArchGuardConfig? config,
        string? htmlPath,
        string? mermaidPath)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(htmlPath))
            {
                HtmlArchitectureReportWriter.Write(result, htmlPath, new HtmlReportContext
                {
                    Assemblies = discovery.Selected.Select(Path.GetFileNameWithoutExtension).Where(n => n is not null).Cast<string>().ToList(),
                    Rules = DescribeRules(config),
                    GraphEdges = builder.LastGraphEdges,
                    ScopeNote = discovery.ScopeNote
                });
            }

            if (!string.IsNullOrWhiteSpace(mermaidPath))
            {
                MermaidDependencyGraphWriter.WriteFullGraph(result, builder.LastGraphEdges, mermaidPath);
            }
        }
        catch (Exception ex)
        {
            throw new CliException("Could not write the requested report: " + ex.Message);
        }
    }

    private static string? ResolveConfigPath(string workingDirectory, string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var resolved = Path.IsPathRooted(explicitPath)
                ? Path.GetFullPath(explicitPath)
                : Path.GetFullPath(Path.Combine(workingDirectory, explicitPath));
            if (!File.Exists(resolved))
            {
                throw new CliException($"Configuration file '{explicitPath}' was not found.");
            }

            return resolved;
        }

        var discovered = Path.Combine(workingDirectory, "archguard.json");
        return File.Exists(discovered) ? discovered : null;
    }

    private static string? ResolveCliPath(string workingDirectory, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(workingDirectory, path));
    }

    private static void EnsureDistinctPaths(params string?[] paths)
    {
        var resolved = paths.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Path.GetFullPath(p!)).ToList();
        if (resolved.Count != resolved.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        {
            throw new CliException("Configuration, baseline and report paths must be different files.");
        }
    }
}
