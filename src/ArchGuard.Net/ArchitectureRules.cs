using System.Reflection;

namespace ArchGuard;

/// <summary>
/// Entry point for defining and evaluating architecture rules.
/// </summary>
public static class ArchitectureRules
{
    /// <summary>
    /// Creates a rule builder for the given loaded assemblies.
    /// </summary>
    public static ArchitectureRuleBuilder ForAssemblies(params Assembly[] assemblies) =>
        new(assemblies: assemblies);

    /// <summary>
    /// Creates a rule builder for assemblies at the given file paths.
    /// </summary>
    public static ArchitectureRuleBuilder ForAssemblyPaths(params string[] assemblyPaths) =>
        new(assemblyPaths: assemblyPaths);

    /// <summary>
    /// Creates a rule builder for assemblies matching a search pattern in the current directory.
    /// </summary>
    /// <param name="searchPattern">File name pattern, for example MyCompany.*.dll.</param>
    /// <param name="searchOption">Whether to search only the current directory or all subdirectories.</param>
    public static ArchitectureRuleBuilder ForAssembliesFromCurrentDirectory(
        string searchPattern = "*.dll",
        SearchOption searchOption = SearchOption.TopDirectoryOnly)
    {
        var directory = Directory.GetCurrentDirectory();
        var paths = Directory.GetFiles(directory, searchPattern, searchOption);
        if (paths.Length == 0)
        {
            throw new InvalidOperationException(
                $"No assembly files matched '{searchPattern}' in '{directory}'. " +
                "Check the search pattern and SearchOption, and ensure the projects have been built.");
        }

        return new ArchitectureRuleBuilder(assemblyPaths: paths);
    }
}
