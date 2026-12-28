using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArchGuard.Cli;

internal sealed class ArchGuardConfig
{
    public string? Preset { get; set; }
    public string? Root { get; set; }
    public string? Framework { get; set; }
    public string? Configuration { get; set; }
    public List<string> Inputs { get; set; } = [];
    public List<string> Include { get; set; } = [];
    public List<string> Exclude { get; set; } = [];
    public RuleConfig Rules { get; set; } = new();

    public static ArchGuardConfig Load(string path)
    {
        try
        {
            var json = File.ReadAllText(path);
            var config = JsonSerializer.Deserialize<ArchGuardConfig>(json, SerializerOptions);
            if (config is null)
            {
                throw new CliException($"Configuration file '{path}' is empty or invalid.");
            }

            config.Validate();
            return config;
        }
        catch (JsonException ex)
        {
            throw new CliException($"Configuration file '{path}' is invalid: {ex.Message}");
        }
    }

    public void Validate()
    {
        if (!string.IsNullOrWhiteSpace(Preset) &&
            Preset is not ("clean-architecture" or "modular-monolith" or "vertical-slice"))
        {
            throw new CliException($"Unknown preset '{Preset}'. Use clean-architecture, modular-monolith or vertical-slice.");
        }

        if (Preset is "modular-monolith" or "vertical-slice" &&
            string.IsNullOrWhiteSpace(Root) &&
            string.IsNullOrWhiteSpace(Rules.ModularMonolith?.ModuleNamespaceRoot) &&
            string.IsNullOrWhiteSpace(Rules.VerticalSlices?.FeatureNamespaceRoot) &&
            string.IsNullOrWhiteSpace(Rules.Cycles?.NamespaceRoot))
        {
            throw new CliException($"Preset '{Preset}' requires --root or a namespace root in configuration.");
        }

        if (Rules.Cycles is { Enabled: true, Scope: "namespaces" } &&
            string.IsNullOrWhiteSpace(Rules.Cycles.NamespaceRoot) &&
            string.IsNullOrWhiteSpace(Root))
        {
            throw new CliException("Cycle detection with namespace scope requires a namespace root.");
        }
    }

    public ArchGuardConfig WithPresetOverride(string preset, string? root)
    {
        var overlay = FromPreset(preset, string.IsNullOrWhiteSpace(root) ? Root : root);
        overlay.Framework = Framework;
        overlay.Configuration = Configuration;
        overlay.Inputs = Inputs;
        overlay.Include = Include;
        overlay.Exclude = Exclude;
        overlay.Validate();
        return overlay;
    }

    public static ArchGuardConfig FromPreset(string preset, string? root)
    {
        var config = new ArchGuardConfig
        {
            Preset = preset,
            Root = root
        };

        switch (preset)
        {
            case "clean-architecture":
                var prefix = string.IsNullOrWhiteSpace(root) ? "Example" : root.TrimEnd('.');
                config.Rules.Layers =
                [
                    new LayerConfig { Name = "Api", Namespace = prefix + ".Api" },
                    new LayerConfig { Name = "Application", Namespace = prefix + ".Application" },
                    new LayerConfig { Name = "Domain", Namespace = prefix + ".Domain" },
                    new LayerConfig { Name = "Infrastructure", Namespace = prefix + ".Infrastructure" }
                ];
                config.Rules.LayerRestrictions =
                [
                    new LayerRestrictionConfig { Layer = "Domain", MayNotDependOn = ["Application", "Infrastructure", "Api"] },
                    new LayerRestrictionConfig { Layer = "Application", MayNotDependOn = ["Api"] },
                    new LayerRestrictionConfig { Layer = "Infrastructure", MayNotDependOn = ["Api"] }
                ];
                break;
            case "modular-monolith":
                if (string.IsNullOrWhiteSpace(root))
                {
                    throw new CliException("Preset modular-monolith requires --root, for example Example.Modules.");
                }

                config.Rules.ModularMonolith = new ModularMonolithConfig
                {
                    ModuleNamespaceRoot = root,
                    AllowedCrossModuleNamespaces = [".Contracts", ".Client"]
                };
                config.Rules.Cycles = new CycleConfig
                {
                    Enabled = true,
                    Scope = "namespaces",
                    NamespaceRoot = root,
                    AllowedCrossGroupNamespaces = [".Contracts", ".Client"]
                };
                break;
            case "vertical-slice":
                if (string.IsNullOrWhiteSpace(root))
                {
                    throw new CliException("Preset vertical-slice requires --root, for example Example.Features.");
                }

                config.Rules.VerticalSlices = new VerticalSliceConfig
                {
                    FeatureNamespaceRoot = root
                };
                config.Rules.Cycles = new CycleConfig
                {
                    Enabled = true,
                    Scope = "namespaces",
                    NamespaceRoot = root
                };
                break;
            default:
                throw new CliException($"Unknown preset '{preset}'. Use clean-architecture, modular-monolith or vertical-slice.");
        }

        config.Validate();
        return config;
    }

    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
}

internal sealed class RuleConfig
{
    public List<NoDependencyConfig> NoDependencies { get; set; } = [];
    public List<LayerConfig> Layers { get; set; } = [];
    public List<LayerRestrictionConfig> LayerRestrictions { get; set; } = [];
    public ModularMonolithConfig? ModularMonolith { get; set; }
    public VerticalSliceConfig? VerticalSlices { get; set; }
    public ApiEfCoreConfig? ApiEfCore { get; set; }
    public CycleConfig? Cycles { get; set; }
}

internal sealed class NoDependencyConfig
{
    public string Source { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
}

internal sealed class LayerConfig
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
}

internal sealed class LayerRestrictionConfig
{
    public string Layer { get; set; } = string.Empty;
    public List<string> MayNotDependOn { get; set; } = [];
}

internal sealed class ModularMonolithConfig
{
    public string ModuleNamespaceRoot { get; set; } = string.Empty;
    public List<string> AllowedCrossModuleNamespaces { get; set; } = [];
}

internal sealed class VerticalSliceConfig
{
    public string FeatureNamespaceRoot { get; set; } = string.Empty;
    public bool AllowSharedKernel { get; set; }
    public string SharedKernelNamespace { get; set; } = string.Empty;
}

internal sealed class ApiEfCoreConfig
{
    public string ApiNamespace { get; set; } = string.Empty;
}

internal sealed class CycleConfig
{
    public bool Enabled { get; set; }
    public string Scope { get; set; } = "assemblies";
    public string NamespaceRoot { get; set; } = string.Empty;
    public List<string> AllowedCrossGroupNamespaces { get; set; } = [];
    public List<string> ExcludedNamespaces { get; set; } = [];
    public List<string> ExcludedAssemblies { get; set; } = [];
}
