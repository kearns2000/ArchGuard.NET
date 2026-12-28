using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ArchGuard.Cli;

internal static class SourceLocationLookup
{
    public static IReadOnlyDictionary<string, SourceLocation> Resolve(
        IReadOnlyList<string> assemblyPaths,
        string workingDirectory)
    {
        var locations = new Dictionary<string, SourceLocation>(StringComparer.Ordinal);
        foreach (var path in assemblyPaths)
        {
            try
            {
                using var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters
                {
                    ReadSymbols = File.Exists(Path.ChangeExtension(path, ".pdb")),
                    InMemory = true
                });

                foreach (var type in assembly.MainModule.Types.SelectMany(Flatten))
                {
                    var point = FirstSequencePoint(type);
                    if (point is null)
                    {
                        continue;
                    }

                    var relative = ToRepositoryRelative(point.Document.Url, workingDirectory);
                    locations[type.FullName.Replace('/', '+')] = new SourceLocation(relative, point.StartLine);
                }
            }
            catch (Exception)
            {
                // Missing symbols must not fail the scan. Annotations fall back to a general location.
            }
        }

        return locations;
    }

    private static IEnumerable<TypeDefinition> Flatten(TypeDefinition type)
    {
        yield return type;
        foreach (var nested in type.NestedTypes.SelectMany(Flatten))
        {
            yield return nested;
        }
    }

    private static SequencePoint? FirstSequencePoint(TypeDefinition type)
    {
        foreach (var method in type.Methods.Where(m => m.HasBody))
        {
            var point = method.DebugInformation?.SequencePoints
                .FirstOrDefault(p => p is not null && !p.IsHidden);
            if (point is not null)
            {
                return point;
            }
        }

        return null;
    }

    private static string? ToRepositoryRelative(string documentUrl, string workingDirectory)
    {
        if (string.IsNullOrWhiteSpace(documentUrl) || !File.Exists(documentUrl))
        {
            return null;
        }

        var full = Path.GetFullPath(documentUrl);
        var root = Path.GetFullPath(workingDirectory);
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Path.GetRelativePath(root, full).Replace('\\', '/');
    }
}
