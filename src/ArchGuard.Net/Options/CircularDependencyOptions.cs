namespace ArchGuard;

/// <summary>
/// Scope used when grouping types for circular dependency detection.
/// </summary>
public enum CycleDetectionScope
{
    /// <summary>Treat each scanned assembly as a graph node.</summary>
    Assemblies,

    /// <summary>Treat the next namespace segment under <see cref="CircularDependencyOptions.NamespaceRoot"/> as a graph node.</summary>
    NamespaceGroups
}

/// <summary>
/// Configuration for opt-in circular dependency detection (SF007).
/// </summary>
public sealed class CircularDependencyOptions
{
    /// <summary>Whether cycles are detected across assemblies or namespace groups.</summary>
    public CycleDetectionScope Scope { get; set; } = CycleDetectionScope.Assemblies;

    /// <summary>
    /// Namespace root used when <see cref="Scope"/> is <see cref="CycleDetectionScope.NamespaceGroups"/>.
    /// The next complete segment identifies the group, so Example.Modules.Claims does not match Example.Modules.ClaimsHistory.
    /// </summary>
    public string NamespaceRoot { get; set; } = string.Empty;

    /// <summary>
    /// Namespace fragments that may be referenced across groups and are omitted from the cycle graph,
    /// for example .Contracts and .Client.
    /// </summary>
    public IReadOnlyList<string> AllowedCrossGroupNamespaces { get; set; } = [];

    /// <summary>Namespace prefixes excluded from cycle detection.</summary>
    public IReadOnlyList<string> ExcludedNamespaces { get; set; } = [];

    /// <summary>Assembly names excluded from cycle detection.</summary>
    public IReadOnlyList<string> ExcludedAssemblies { get; set; } = [];

    internal void Normalise()
    {
        AllowedCrossGroupNamespaces = AllowedCrossGroupNamespaces
            .Select(fragment =>
            {
                if (string.IsNullOrWhiteSpace(fragment))
                {
                    throw new InvalidOperationException("AllowedCrossGroupNamespaces entries must not be empty.");
                }

                return fragment.StartsWith('.') ? fragment : "." + fragment;
            })
            .ToList();
    }

    internal void Validate()
    {
        if (Scope == CycleDetectionScope.NamespaceGroups && string.IsNullOrWhiteSpace(NamespaceRoot))
        {
            throw new InvalidOperationException(
                "NamespaceRoot must be configured when cycle detection uses namespace groups.");
        }
    }

    internal string ScopeKey =>
        Scope == CycleDetectionScope.Assemblies
            ? "assemblies"
            : NamespaceRoot.TrimEnd('.');
}
