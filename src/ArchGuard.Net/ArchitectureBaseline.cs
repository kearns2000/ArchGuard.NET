namespace ArchGuard;

/// <summary>
/// Serialised baseline of accepted architecture violations.
/// </summary>
public sealed class ArchitectureBaseline
{
    /// <summary>Baseline schema version.</summary>
    public int Version { get; init; } = 1;

    /// <summary>UTC timestamp when the baseline was generated.</summary>
    public DateTimeOffset GeneratedAtUtc { get; init; }

    /// <summary>Accepted violations stored by fingerprint.</summary>
    public IReadOnlyList<ArchitectureViolation> Violations { get; init; } = [];
}
