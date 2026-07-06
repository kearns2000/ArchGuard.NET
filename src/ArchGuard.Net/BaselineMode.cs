namespace ArchGuard;

/// <summary>
/// Controls how baseline comparison affects test outcomes.
/// </summary>
public enum BaselineMode
{
    /// <summary>No baseline comparison; all violations fail.</summary>
    None,

    /// <summary>All violations fail regardless of baseline.</summary>
    FailOnAnyViolation,

    /// <summary>Only violations not in the baseline fail.</summary>
    FailOnlyOnNewViolations,

    /// <summary>Write current violations to the baseline file without failing.</summary>
    Update
}
