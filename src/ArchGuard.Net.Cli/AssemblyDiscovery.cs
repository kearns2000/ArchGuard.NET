using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchGuard.Cli;

internal sealed class DiscoveryResult
{
    public required IReadOnlyList<string> Selected { get; init; }
    public required IReadOnlyList<string> Skipped { get; init; }
    public required string ScopeNote { get; init; }
}

internal static class AssemblyDiscovery
{
    private static readonly string[] SkipDirectoryNames =
    [
        "obj", "ref", "refint", "refs", ".git", "node_modules"
    ];

    public static DiscoveryResult Discover(
        string workingDirectory,
        CliArguments arguments,
        ArchGuardConfig? config,
        string? configDirectory)
    {
        var skipped = new List<string>();
        var candidates = new List<string>();
        var explicitFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var inputs = arguments.Inputs.Count > 0
            ? arguments.Inputs
            : config?.Inputs ?? [];

        if (inputs.Count > 0)
        {
            foreach (var input in inputs)
            {
                var resolved = ResolveInput(workingDirectory, configDirectory, arguments.Inputs.Count > 0, input);
                if (File.Exists(resolved) && resolved.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(resolved);
                    explicitFiles.Add(resolved);
                    continue;
                }

                if (!Directory.Exists(resolved))
                {
                    throw new CliException($"Input path '{input}' was not found. Build the solution, then pass an existing directory or assembly.");
                }

                candidates.AddRange(Directory.GetFiles(resolved, "*.dll", SearchOption.AllDirectories));
            }
        }
        else
        {
            candidates.AddRange(Directory.GetFiles(workingDirectory, "*.dll", SearchOption.AllDirectories));
        }

        var include = arguments.Includes.Count > 0 ? arguments.Includes : config?.Include ?? [];
        var exclude = arguments.Excludes.Concat(config?.Exclude ?? []).ToList();
        var framework = arguments.Framework ?? config?.Framework;
        var configuration = arguments.Configuration ?? config?.Configuration;

        var distinctCandidates = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var testDirectories = FindTestOutputDirectories(distinctCandidates);
        var inspected = new List<(string Path, string Name, bool HasPublicKey)>();
        foreach (var path in distinctCandidates.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var reason = SkipReason(path, include, exclude, allowNonBin: inputs.Count > 0, testDirectories);
            if (reason is not null)
            {
                skipped.Add($"{path}: {reason}");
                continue;
            }

            var inspection = InspectAssembly(path);
            if (inspection.Kind == AssemblyKind.Native)
            {
                skipped.Add($"{path}: native or unmanaged binary");
                continue;
            }

            if (inspection.Kind != AssemblyKind.Managed || string.IsNullOrWhiteSpace(inspection.Name))
            {
                throw new CliException($"Could not read assembly metadata from '{path}'. The file may be malformed.");
            }

            inspected.Add((path, inspection.Name, inspection.HasPublicKey));
        }

        var vendorIndex = VendorIndex.Build(distinctCandidates, inspected);
        var filtered = new List<(string Path, string Name, string? Tfm, string? Config)>();
        foreach (var item in inspected)
        {
            if (!explicitFiles.Contains(item.Path) && vendorIndex.IsVendor(item.Path, item.Name, item.HasPublicKey))
            {
                skipped.Add($"{item.Path}: vendor or copied package assembly");
                continue;
            }

            filtered.Add((item.Path, item.Name, InferTfm(item.Path), InferConfiguration(item.Path)));
        }

        if (!string.IsNullOrWhiteSpace(configuration))
        {
            filtered = KeepMatching(filtered, item => item.Config, configuration, skipped, "configuration");
        }
        else
        {
            var configs = filtered.Select(f => f.Config).Where(c => c is not null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (configs.Contains("Release", StringComparer.OrdinalIgnoreCase))
            {
                filtered = KeepMatching(filtered, item => item.Config, "Release", skipped, "configuration", allowMissing: true);
            }
        }

        var namesBeforeFramework = filtered.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(framework))
        {
            filtered = KeepMatching(filtered, item => item.Tfm, framework, skipped, "framework");
            EnsureCompleteSelection(namesBeforeFramework, filtered, framework);
        }
        else
        {
            filtered = PreferHighestTfmPerAssembly(filtered, skipped);
        }

        var selected = new List<string>();
        foreach (var group in filtered.GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            var ordered = group
                .OrderByDescending(g => Score(g.Path))
                .ThenBy(g => g.Path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            selected.Add(ordered[0].Path);
            foreach (var duplicate in ordered.Skip(1))
            {
                skipped.Add($"{duplicate.Path}: duplicate output for assembly '{group.Key}'");
            }
        }

        if (selected.Count == 0)
        {
            throw new CliException(
                "No first-party assemblies were found. Build the solution, or pass --input with the output directory. " +
                "Intermediate, reference, test and vendor outputs are excluded from automatic discovery.");
        }

        selected.Sort(StringComparer.OrdinalIgnoreCase);
        var scope = inputs.Count > 0
            ? "Explicit inputs were scanned after exclusions and target-framework selection."
            : "Automatic discovery scanned first-party build outputs in the working directory.";
        return new DiscoveryResult
        {
            Selected = selected,
            Skipped = skipped,
            ScopeNote = scope
        };
    }

    private static List<(string Path, string Name, string? Tfm, string? Config)> PreferHighestTfmPerAssembly(
        List<(string Path, string Name, string? Tfm, string? Config)> items,
        List<string> skipped)
    {
        var kept = new List<(string Path, string Name, string? Tfm, string? Config)>();
        foreach (var group in items.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            var copies = group.ToList();
            var tfms = copies
                .Select(copy => copy.Tfm)
                .Where(tfm => tfm is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (tfms.Count <= 1)
            {
                kept.AddRange(copies);
                continue;
            }

            var preferred = tfms
                .OrderByDescending(ParseTfm)
                .ThenByDescending(tfm => tfm, StringComparer.OrdinalIgnoreCase)
                .First()!;
            foreach (var copy in copies)
            {
                if (copy.Tfm is null || string.Equals(copy.Tfm, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    kept.Add(copy);
                }
                else
                {
                    skipped.Add($"{copy.Path}: skipped because framework '{copy.Tfm}' is not the highest available copy of '{copy.Name}'");
                }
            }
        }

        return kept;
    }

    private static void EnsureCompleteSelection(
        HashSet<string> namesBeforeFramework,
        List<(string Path, string Name, string? Tfm, string? Config)> filtered,
        string framework)
    {
        var remaining = filtered.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = namesBeforeFramework
            .Where(name => !remaining.Contains(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (missing.Count == 0)
        {
            return;
        }

        throw new CliException(
            $"The selected framework '{framework}' does not include first-party {(missing.Count == 1 ? "assembly" : "assemblies")} " +
            $"{string.Join(", ", missing.Select(name => $"'{name}'"))}. " +
            "Scanning an incomplete set could hide a dependency cycle. " +
            "Pass a framework that includes every discovered assembly, or omit --framework to keep each assembly's highest available target.");
    }

    private static List<(string Path, string Name, string? Tfm, string? Config)> KeepMatching(
        List<(string Path, string Name, string? Tfm, string? Config)> items,
        Func<(string Path, string Name, string? Tfm, string? Config), string?> selector,
        string expected,
        List<string> skipped,
        string label,
        bool allowMissing = false)
    {
        var kept = new List<(string Path, string Name, string? Tfm, string? Config)>();
        foreach (var item in items)
        {
            var value = selector(item);
            if (value is null && allowMissing)
            {
                kept.Add(item);
                continue;
            }

            if (string.Equals(value, expected, StringComparison.OrdinalIgnoreCase))
            {
                kept.Add(item);
            }
            else
            {
                skipped.Add($"{item.Path}: skipped because {label} '{value ?? "unknown"}' does not match '{expected}'");
            }
        }

        return kept;
    }

    private static string ResolveInput(string workingDirectory, string? configDirectory, bool cliInput, string input)
    {
        if (Path.IsPathRooted(input))
        {
            return Path.GetFullPath(input);
        }

        var root = cliInput || configDirectory is null ? workingDirectory : configDirectory;
        return Path.GetFullPath(Path.Combine(root, input));
    }

    private static HashSet<string> FindTestOutputDirectories(IEnumerable<string> candidates)
    {
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in candidates)
        {
            var fileName = Path.GetFileName(path);
            if (fileName.Equals("testhost.dll", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith("Tests.dll", StringComparison.OrdinalIgnoreCase))
            {
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    directories.Add(directory);
                }
            }
        }

        return directories;
    }

    private static string? SkipReason(
        string path,
        IReadOnlyList<string> include,
        IReadOnlyList<string> exclude,
        bool allowNonBin,
        HashSet<string> testDirectories)
    {
        var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Any(p => SkipDirectoryNames.Contains(p, StringComparer.OrdinalIgnoreCase)))
        {
            return "intermediate or reference output";
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && testDirectories.Contains(directory))
        {
            return "test output directory";
        }

        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith("Tests.dll", StringComparison.OrdinalIgnoreCase) ||
            fileName.Contains("testhost", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("Mono.Cecil", StringComparison.OrdinalIgnoreCase))
        {
            return "test, vendor or framework assembly";
        }

        if (include.Count > 0 && !include.Any(pattern => GlobMatch(fileName, pattern)))
        {
            return "did not match include glob";
        }

        if (exclude.Any(pattern => GlobMatch(fileName, pattern)))
        {
            return "matched exclude glob";
        }

        if (!allowNonBin &&
            !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
            include.Count == 0)
        {
            return "not a conventional build output";
        }

        return null;
    }

    private static AssemblyInspection InspectAssembly(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata)
            {
                return new AssemblyInspection(AssemblyKind.Native, null, false);
            }

            var reader = pe.GetMetadataReader();
            var definition = reader.GetAssemblyDefinition();
            var name = reader.GetString(definition.Name);
            return new AssemblyInspection(AssemblyKind.Managed, name, !definition.PublicKey.IsNil);
        }
        catch (Exception ex) when (ex is BadImageFormatException or IOException or InvalidOperationException)
        {
            return new AssemblyInspection(AssemblyKind.Malformed, null, false);
        }
    }

    private static string? InferTfm(string path)
    {
        var match = Regex.Match(path, @"[/\\](net\d+\.\d+)[/\\]", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static Version ParseTfm(string? tfm)
    {
        if (string.IsNullOrWhiteSpace(tfm) || !tfm.StartsWith("net", StringComparison.OrdinalIgnoreCase))
        {
            return new Version(0, 0);
        }

        return Version.TryParse(tfm[3..], out var version) ? version : new Version(0, 0);
    }

    private static string? InferConfiguration(string path)
    {
        if (path.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            return "Release";
        }

        if (path.Contains($"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            return "Debug";
        }

        return null;
    }

    private static int Score(string path)
    {
        var score = 0;
        if (path.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            score += 2;
        }

        return score;
    }

    private static bool GlobMatch(string fileName, string pattern)
    {
        var regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(fileName, regex, RegexOptions.IgnoreCase);
    }

    private enum AssemblyKind
    {
        Managed,
        Native,
        Malformed
    }

    private readonly record struct AssemblyInspection(AssemblyKind Kind, string? Name, bool HasPublicKey);

    private sealed class VendorIndex
    {
        private readonly Dictionary<string, DirectoryVendorInfo> _directories;

        private VendorIndex(Dictionary<string, DirectoryVendorInfo> directories)
        {
            _directories = directories;
        }

        public static VendorIndex Build(
            IEnumerable<string> candidates,
            IReadOnlyList<(string Path, string Name, bool HasPublicKey)> inspected)
        {
            var directories = candidates
                .Select(Path.GetDirectoryName)
                .Where(directory => !string.IsNullOrWhiteSpace(directory))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Cast<string>();

            var map = new Dictionary<string, DirectoryVendorInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var directory in directories)
            {
                map[directory] = DirectoryVendorInfo.Read(directory);
            }

            foreach (var item in inspected)
            {
                var directory = Path.GetDirectoryName(item.Path);
                if (string.IsNullOrEmpty(directory) || !map.TryGetValue(directory, out var info))
                {
                    continue;
                }

                if (!item.HasPublicKey)
                {
                    info.HasUnsignedAssembly = true;
                }
            }

            return new VendorIndex(map);
        }

        public bool IsVendor(string path, string assemblyName, bool hasPublicKey)
        {
            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) || !_directories.TryGetValue(directory, out var info))
            {
                return IsKnownVendorName(assemblyName);
            }

            var fileName = Path.GetFileName(path);
            if (info.PackageFiles.Contains(fileName) || IsKnownVendorName(assemblyName) || IsKnownVendorName(Path.GetFileNameWithoutExtension(fileName)))
            {
                return true;
            }

            if (info.HasDepsFile)
            {
                if (info.PrimaryAssemblies.Contains(assemblyName) ||
                    info.PrimaryFiles.Contains(fileName) ||
                    info.ProjectFiles.Contains(fileName))
                {
                    return false;
                }

                return true;
            }

            return hasPublicKey &&
                   info.HasUnsignedAssembly &&
                   !HasFirstPartyMarker(directory, assemblyName);
        }

        private static bool IsKnownVendorName(string name) =>
            name.StartsWith("Newtonsoft.", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Newtonsoft.Json", StringComparison.OrdinalIgnoreCase);

        private static bool HasFirstPartyMarker(string directory, string assemblyName)
        {
            return File.Exists(Path.Combine(directory, assemblyName + ".deps.json")) ||
                   File.Exists(Path.Combine(directory, assemblyName + ".runtimeconfig.json"));
        }
    }

    private sealed class DirectoryVendorInfo
    {
        public bool HasDepsFile { get; init; }
        public bool HasUnsignedAssembly { get; set; }
        public HashSet<string> PackageFiles { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ProjectFiles { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PrimaryFiles { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PrimaryAssemblies { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public static DirectoryVendorInfo Read(string directory)
        {
            var depsFiles = Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.deps.json")
                : [];
            var info = new DirectoryVendorInfo
            {
                HasDepsFile = depsFiles.Length > 0
            };

            foreach (var depsFile in depsFiles)
            {
                var primary = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(depsFile));
                if (!string.IsNullOrWhiteSpace(primary))
                {
                    info.PrimaryAssemblies.Add(primary);
                    info.PrimaryFiles.Add(primary + ".dll");
                }

                ReadDepsFile(depsFile, info);
            }

            return info;
        }

        private static void ReadDepsFile(string path, DirectoryVendorInfo info)
        {
            try
            {
                using var stream = File.OpenRead(path);
                using var document = JsonDocument.Parse(stream);
                if (!document.RootElement.TryGetProperty("libraries", out var libraries) ||
                    libraries.ValueKind != JsonValueKind.Object ||
                    !document.RootElement.TryGetProperty("targets", out var targets) ||
                    targets.ValueKind != JsonValueKind.Object)
                {
                    return;
                }

                var packageLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var projectLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var library in libraries.EnumerateObject())
                {
                    var type = library.Value.TryGetProperty("type", out var typeElement)
                        ? typeElement.GetString()
                        : null;
                    if (string.Equals(type, "package", StringComparison.OrdinalIgnoreCase))
                    {
                        packageLibraries.Add(library.Name);
                    }
                    else if (string.Equals(type, "project", StringComparison.OrdinalIgnoreCase))
                    {
                        projectLibraries.Add(library.Name);
                    }
                }

                foreach (var target in targets.EnumerateObject())
                {
                    if (target.Value.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    foreach (var library in target.Value.EnumerateObject())
                    {
                        if (!library.Value.TryGetProperty("runtime", out var runtime) ||
                            runtime.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        foreach (var asset in runtime.EnumerateObject())
                        {
                            var fileName = Path.GetFileName(asset.Name.Replace('/', Path.DirectorySeparatorChar));
                            if (string.IsNullOrWhiteSpace(fileName) ||
                                !fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (packageLibraries.Contains(library.Name))
                            {
                                info.PackageFiles.Add(fileName);
                            }
                            else if (projectLibraries.Contains(library.Name))
                            {
                                info.ProjectFiles.Add(fileName);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // A malformed deps file should not abort discovery of a valid first-party assembly.
            }
        }
    }
}
