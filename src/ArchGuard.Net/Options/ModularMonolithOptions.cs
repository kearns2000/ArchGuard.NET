namespace ArchGuard;

/// <summary>
/// Configuration for modular monolith boundary rules.
/// </summary>
public sealed class ModularMonolithOptions
{
    /// <summary>Root namespace for modules, for example MyApp.Modules.</summary>
    public string ModuleNamespaceRoot { get; set; } = string.Empty;

    /// <summary>
    /// Namespace fragments that may be referenced across module boundaries,
    /// for example .Contracts and .Client.
    /// </summary>
    public IReadOnlyList<string> AllowedCrossModuleNamespaces { get; set; } = [];

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(ModuleNamespaceRoot))
        {
            throw new InvalidOperationException("ModuleNamespaceRoot must be configured for modular monolith rules.");
        }
    }

    internal void Normalise()
    {
        AllowedCrossModuleNamespaces = AllowedCrossModuleNamespaces
            .Select(fragment =>
            {
                if (string.IsNullOrWhiteSpace(fragment))
                {
                    throw new InvalidOperationException("AllowedCrossModuleNamespaces entries must not be empty.");
                }

                return fragment.StartsWith('.') ? fragment : "." + fragment;
            })
            .ToList();
    }
}
