namespace ArchGuard;

/// <summary>
/// Result of an architecture scan, including baseline comparison when configured.
/// </summary>
public sealed class ArchitectureScanResult
{
    internal ArchitectureScanResult(
        IReadOnlyList<ArchitectureViolation> allViolations,
        IReadOnlyList<ArchitectureViolation> newViolations,
        IReadOnlyList<ArchitectureViolation> baselineViolations,
        IReadOnlyList<ArchitectureViolation> staleBaselineViolations,
        string? baselinePath,
        BaselineMode baselineMode,
        int? baselineWriteCount = null)
    {
        Violations = allViolations;
        NewViolations = newViolations;
        BaselineViolations = baselineViolations;
        StaleBaselineViolations = staleBaselineViolations;
        BaselinePath = baselinePath;
        BaselineMode = baselineMode;
        BaselineWriteCount = baselineWriteCount;
        HasViolations = allViolations.Count > 0;
        HasNewViolations = newViolations.Count > 0;
    }

    /// <summary>All violations found during the scan.</summary>
    public IReadOnlyList<ArchitectureViolation> Violations { get; }

    /// <summary>Violations not present in the baseline file.</summary>
    public IReadOnlyList<ArchitectureViolation> NewViolations { get; }

    /// <summary>Violations suppressed because they exist in the baseline.</summary>
    public IReadOnlyList<ArchitectureViolation> BaselineViolations { get; }

    /// <summary>Baseline entries that no longer match any current violation.</summary>
    public IReadOnlyList<ArchitectureViolation> StaleBaselineViolations { get; }

    /// <summary>True when any violation was found.</summary>
    public bool HasViolations { get; }

    /// <summary>True when at least one violation is not in the baseline.</summary>
    public bool HasNewViolations { get; }

    /// <summary>Path to the baseline file, if configured.</summary>
    public string? BaselinePath { get; }

    /// <summary>Baseline mode used for this scan.</summary>
    public BaselineMode BaselineMode { get; }

    /// <summary>Number of violations written when baseline was updated.</summary>
    public int? BaselineWriteCount { get; }
}
