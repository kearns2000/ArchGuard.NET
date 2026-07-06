using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArchGuard;

internal static class BaselineStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static ArchitectureBaseline? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ArchitectureBaseline>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new ArchitectureAssertionException(
                $"ArchGuard.NET could not read the baseline file '{path}'. " +
                "The file may be corrupt or not valid JSON. " +
                "Repair the file or regenerate it with UpdateBaseline().",
                ex);
        }
    }

    public static void Save(string path, ArchitectureBaseline baseline)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(baseline, SerializerOptions);
        File.WriteAllText(path, json);
    }

    public static (IReadOnlyList<ArchitectureViolation> New, IReadOnlyList<ArchitectureViolation> Baseline, IReadOnlyList<ArchitectureViolation> Stale) Compare(
        IReadOnlyList<ArchitectureViolation> current,
        ArchitectureBaseline? baseline)
    {
        if (baseline is null || baseline.Violations.Count == 0)
        {
            return (current, [], []);
        }

        var baselineByFingerprint = baseline.Violations
            .GroupBy(v => v.Fingerprint)
            .ToDictionary(g => g.Key, g => g.First());

        var currentFingerprints = current.Select(v => v.Fingerprint).ToHashSet();

        var newViolations = current
            .Where(v => !baselineByFingerprint.ContainsKey(v.Fingerprint))
            .ToList();

        var baselineViolations = current
            .Where(v => baselineByFingerprint.ContainsKey(v.Fingerprint))
            .ToList();

        var stale = baseline.Violations
            .Where(v => !currentFingerprints.Contains(v.Fingerprint))
            .ToList();

        return (newViolations, baselineViolations, stale);
    }
}
