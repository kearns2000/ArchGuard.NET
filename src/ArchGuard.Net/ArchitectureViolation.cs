namespace ArchGuard;

/// <summary>
/// Represents a single architecture rule violation detected during a scan.
/// </summary>
public sealed record ArchitectureViolation
{
    /// <summary>Stable rule identifier, for example SF001.</summary>
    public required string RuleId { get; init; }

    /// <summary>Human-readable rule name.</summary>
    public required string RuleName { get; init; }

    /// <summary>Assembly containing the violating source type.</summary>
    public required string SourceAssembly { get; init; }

    /// <summary>Full name of the violating source type.</summary>
    public required string SourceType { get; init; }

    /// <summary>Assembly containing the dependency target, if applicable.</summary>
    public string? TargetAssembly { get; init; }

    /// <summary>Full name of the dependency target type, if applicable.</summary>
    public string? TargetType { get; init; }

    /// <summary>Descriptive violation message.</summary>
    public required string Message { get; init; }

    /// <summary>Deterministic SHA256 fingerprint for baseline comparison.</summary>
    public required string Fingerprint { get; init; }

    internal static string ComputeFingerprint(
        string ruleId,
        string sourceAssembly,
        string sourceType,
        string? targetAssembly,
        string? targetType)
    {
        var input = $"{ruleId}|{sourceAssembly}|{sourceType}|{targetAssembly ?? string.Empty}|{targetType ?? string.Empty}";
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    internal static ArchitectureViolation Create(
        string ruleId,
        string ruleName,
        string sourceAssembly,
        string sourceType,
        string? targetAssembly,
        string? targetType,
        string message)
    {
        return new ArchitectureViolation
        {
            RuleId = ruleId,
            RuleName = ruleName,
            SourceAssembly = sourceAssembly,
            SourceType = sourceType,
            TargetAssembly = targetAssembly,
            TargetType = targetType,
            Message = message,
            Fingerprint = ComputeFingerprint(ruleId, sourceAssembly, sourceType, targetAssembly, targetType)
        };
    }
}
