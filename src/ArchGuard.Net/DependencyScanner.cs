using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ArchGuard;

/// <summary>
/// Scans compiled assemblies for type-level dependencies using Mono.Cecil.
/// </summary>
public sealed class DependencyScanner
{
    private readonly HashSet<string> _ignoredTargetPrefixes =
    [
        "System.",
        "Microsoft.",
        "netstandard",
        "mscorlib"
    ];

    private readonly bool _includeMicrosoftDependencies;

    /// <summary>
    /// Creates a dependency scanner. Set includeMicrosoftDependencies for rules that inspect Microsoft packages.
    /// </summary>
    public DependencyScanner(bool includeMicrosoftDependencies = false)
    {
        _includeMicrosoftDependencies = includeMicrosoftDependencies;
    }

    /// <summary>
    /// Scans assemblies loaded from the given paths.
    /// </summary>
    public IReadOnlyList<TypeDependency> ScanAssemblyPaths(params string[] assemblyPaths)
    {
        if (assemblyPaths.Length == 0)
        {
            throw new InvalidOperationException("At least one assembly path must be provided.");
        }

        var distinctPaths = assemblyPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var existingPaths = distinctPaths.Where(File.Exists).ToArray();
        if (existingPaths.Length == 0)
        {
            throw new InvalidOperationException("No assembly files were found at the provided paths.");
        }

        using var resolver = new DefaultAssemblyResolver();
        var scannedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in existingPaths)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory) && scannedDirectories.Add(directory))
            {
                resolver.AddSearchDirectory(directory);
            }
        }

        var dependencies = new List<TypeDependency>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var path in existingPaths)
        {
            using var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters
            {
                AssemblyResolver = resolver,
                InMemory = true
            });

            ScanAssembly(assembly, dependencies, seen);
        }

        return dependencies
            .OrderBy(d => d.SourceAssembly, StringComparer.Ordinal)
            .ThenBy(d => d.SourceType, StringComparer.Ordinal)
            .ThenBy(d => d.TargetAssembly, StringComparer.Ordinal)
            .ThenBy(d => d.TargetType, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Scans the given loaded assemblies using each assembly's file location.
    /// </summary>
    public IReadOnlyList<TypeDependency> ScanAssemblies(params Assembly[] assemblies)
    {
        if (assemblies.Length == 0)
        {
            throw new InvalidOperationException("At least one assembly must be provided.");
        }

        var paths = assemblies
            .Select(a => a.Location)
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (paths.Length == 0)
        {
            throw new InvalidOperationException(
                "No assemblies with a file location were provided. Dynamic assemblies cannot be scanned.");
        }

        return ScanAssemblyPaths(paths);
    }

    private void ScanAssembly(AssemblyDefinition assembly, List<TypeDependency> dependencies, HashSet<string> seen)
    {
        foreach (var type in assembly.MainModule.Types)
        {
            if (type.Name == "<Module>" || IsCompilerGenerated(type))
            {
                continue;
            }

            ScanType(assembly, type, dependencies, seen);
        }
    }

    private void ScanType(
        AssemblyDefinition sourceAssembly,
        TypeDefinition type,
        List<TypeDependency> dependencies,
        HashSet<string> seen)
    {
        var sourceAssemblyName = sourceAssembly.Name.Name;
        var sourceTypeName = type.FullName.Replace('/', '+');

        AddTypeReference(sourceAssemblyName, sourceTypeName, type.BaseType, dependencies, seen);
        ScanCustomAttributes(sourceAssemblyName, sourceTypeName, type.CustomAttributes, dependencies, seen);

        if (type.HasInterfaces)
        {
            foreach (var iface in type.Interfaces)
            {
                AddTypeReference(sourceAssemblyName, sourceTypeName, iface.InterfaceType, dependencies, seen);
            }
        }

        if (type.HasFields)
        {
            foreach (var field in type.Fields)
            {
                AddTypeReference(sourceAssemblyName, sourceTypeName, field.FieldType, dependencies, seen);
                ScanCustomAttributes(sourceAssemblyName, sourceTypeName, field.CustomAttributes, dependencies, seen);
            }
        }

        if (type.HasProperties)
        {
            foreach (var property in type.Properties)
            {
                AddTypeReference(sourceAssemblyName, sourceTypeName, property.PropertyType, dependencies, seen);
                ScanCustomAttributes(sourceAssemblyName, sourceTypeName, property.CustomAttributes, dependencies, seen);
            }
        }

        if (type.HasMethods)
        {
            foreach (var method in type.Methods)
            {
                AddTypeReference(sourceAssemblyName, sourceTypeName, method.ReturnType, dependencies, seen);
                ScanCustomAttributes(sourceAssemblyName, sourceTypeName, method.CustomAttributes, dependencies, seen);

                if (method.HasParameters)
                {
                    foreach (var parameter in method.Parameters)
                    {
                        AddTypeReference(sourceAssemblyName, sourceTypeName, parameter.ParameterType, dependencies, seen);
                    }
                }

                if (method.HasBody)
                {
                    ScanMethodBody(sourceAssemblyName, sourceTypeName, method.Body, dependencies, seen);
                }
            }
        }

        if (type.HasNestedTypes)
        {
            foreach (var nested in type.NestedTypes)
            {
                ScanType(sourceAssembly, nested, dependencies, seen);
            }
        }
    }

    private void ScanCustomAttributes(
        string sourceAssemblyName,
        string sourceTypeName,
        IEnumerable<CustomAttribute> customAttributes,
        List<TypeDependency> dependencies,
        HashSet<string> seen)
    {
        foreach (var attribute in customAttributes)
        {
            AddTypeReference(sourceAssemblyName, sourceTypeName, attribute.AttributeType, dependencies, seen);

            if (!attribute.HasConstructorArguments)
            {
                continue;
            }

            foreach (var argument in attribute.ConstructorArguments)
            {
                if (argument.Value is TypeReference typeReference)
                {
                    AddTypeReference(sourceAssemblyName, sourceTypeName, typeReference, dependencies, seen);
                }
            }
        }
    }

    private void ScanMethodBody(
        string sourceAssemblyName,
        string sourceTypeName,
        Mono.Cecil.Cil.MethodBody body,
        List<TypeDependency> dependencies,
        HashSet<string> seen)
    {
        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case TypeReference typeRef:
                    AddTypeReference(sourceAssemblyName, sourceTypeName, typeRef, dependencies, seen);
                    break;
                case MethodReference methodRef:
                    AddTypeReference(sourceAssemblyName, sourceTypeName, methodRef.DeclaringType, dependencies, seen);
                    if (methodRef is GenericInstanceMethod genericMethod)
                    {
                        foreach (var arg in genericMethod.GenericArguments)
                        {
                            AddTypeReference(sourceAssemblyName, sourceTypeName, arg, dependencies, seen);
                        }
                    }
                    break;
                case FieldReference fieldRef:
                    AddTypeReference(sourceAssemblyName, sourceTypeName, fieldRef.DeclaringType, dependencies, seen);
                    break;
            }
        }
    }

    private void AddTypeReference(
        string sourceAssemblyName,
        string sourceTypeName,
        TypeReference? typeReference,
        List<TypeDependency> dependencies,
        HashSet<string> seen)
    {
        if (typeReference is null)
        {
            return;
        }

        foreach (var resolved in ResolveTypeReferences(typeReference))
        {
            if (ShouldIgnore(resolved))
            {
                continue;
            }

            var targetAssembly = resolved.Scope?.Name ?? sourceAssemblyName;
            var targetType = resolved.FullName.Replace('/', '+');

            if (string.Equals(sourceTypeName, targetType, StringComparison.Ordinal))
            {
                continue;
            }

            var key = $"{sourceAssemblyName}|{sourceTypeName}|{targetAssembly}|{targetType}";
            if (!seen.Add(key))
            {
                continue;
            }

            dependencies.Add(new TypeDependency(sourceAssemblyName, sourceTypeName, targetAssembly, targetType));
        }
    }

    private IEnumerable<TypeReference> ResolveTypeReferences(TypeReference typeReference)
    {
        if (typeReference is GenericInstanceType genericInstance)
        {
            yield return genericInstance.ElementType;

            foreach (var arg in genericInstance.GenericArguments)
            {
                foreach (var nested in ResolveTypeReferences(arg))
                {
                    yield return nested;
                }
            }

            yield break;
        }

        if (typeReference is ArrayType arrayType)
        {
            foreach (var nested in ResolveTypeReferences(arrayType.ElementType))
            {
                yield return nested;
            }

            yield break;
        }

        if (typeReference is ByReferenceType byRef)
        {
            foreach (var nested in ResolveTypeReferences(byRef.ElementType))
            {
                yield return nested;
            }

            yield break;
        }

        if (typeReference is PointerType pointer)
        {
            foreach (var nested in ResolveTypeReferences(pointer.ElementType))
            {
                yield return nested;
            }

            yield break;
        }

        if (typeReference is TypeSpecification typeSpec &&
            typeReference is RequiredModifierType or OptionalModifierType)
        {
            foreach (var nested in ResolveTypeReferences(typeSpec.ElementType))
            {
                yield return nested;
            }

            yield break;
        }

        yield return typeReference;
    }

    private bool ShouldIgnore(TypeReference typeReference)
    {
        var fullName = typeReference.FullName.Replace('/', '+');
        var scopeName = typeReference.Scope?.Name ?? string.Empty;

        if (scopeName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
            scopeName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!_includeMicrosoftDependencies)
        {
            foreach (var prefix in _ignoredTargetPrefixes)
            {
                if (fullName.StartsWith(prefix, StringComparison.Ordinal) ||
                    scopeName.StartsWith(prefix.TrimEnd('.'), StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }
        else
        {
            if (fullName.StartsWith("System.", StringComparison.Ordinal) ||
                scopeName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                scopeName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCompilerGenerated(TypeDefinition type) =>
        type.CustomAttributes.Any(a => a.AttributeType.FullName is "System.Runtime.CompilerServices.CompilerGeneratedAttribute");
}
