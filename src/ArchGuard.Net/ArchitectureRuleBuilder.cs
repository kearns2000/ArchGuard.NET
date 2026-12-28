using System.Reflection;
using ArchGuard.Reporting;
using ArchGuard.Rules;

namespace ArchGuard;

/// <summary>
/// Fluent builder for configuring architecture rules and baseline behaviour.
/// </summary>
public sealed class ArchitectureRuleBuilder
{
    private readonly Assembly[]? _assemblies;
    private readonly string[]? _assemblyPaths;
    private readonly List<ArchitectureRule> _rules = [];
    private string? _pendingSourceNamespace;
    private string? _baselinePath;
    private BaselineMode _baselineMode = BaselineMode.None;
    private CircularDependencyOptions? _cycleOptions;
    private string? _graphNamespaceRoot;
    private IReadOnlyList<string> _graphAllowedNamespaces = [];

    /// <summary>
    /// Last scanned type dependencies from the most recent evaluation, if any.
    /// </summary>
    public IReadOnlyList<TypeDependency> LastDependencies { get; private set; } = [];

    /// <summary>
    /// Grouped dependency edges from the last evaluation, including permitted edges.
    /// </summary>
    public IReadOnlyList<DependencyGraphEdge> LastGraphEdges { get; private set; } = [];

    internal ArchitectureRuleBuilder(Assembly[]? assemblies = null, string[]? assemblyPaths = null)
    {
        _assemblies = assemblies;
        _assemblyPaths = assemblyPaths;
    }

    /// <summary>
    /// Begins a namespace dependency prohibition rule for the given source namespace.
    /// </summary>
    public ArchitectureRuleBuilder NoNamespace(string sourceNamespace)
    {
        _pendingSourceNamespace = sourceNamespace;
        return this;
    }

    /// <summary>
    /// Completes a namespace prohibition rule: types under the pending source namespace
    /// must not depend on types under <paramref name="targetNamespace"/>.
    /// Prefer <see cref="ShouldNotDependOn"/> for new tests.
    /// </summary>
    public ArchitectureRuleBuilder ShouldDependOn(string targetNamespace) => ShouldNotDependOn(targetNamespace);

    /// <summary>
    /// Completes a namespace prohibition rule: types under the pending source namespace
    /// must not depend on types under <paramref name="targetNamespace"/>.
    /// </summary>
    public ArchitectureRuleBuilder ShouldNotDependOn(string targetNamespace)
    {
        if (_pendingSourceNamespace is null)
        {
            throw new InvalidOperationException("Call NoNamespace(...) before ShouldNotDependOn(...).");
        }

        _rules.Add(new NoDependencyRule(_pendingSourceNamespace, targetNamespace));
        _pendingSourceNamespace = null;
        return this;
    }

    /// <summary>
    /// Adds clean architecture layer dependency rules.
    /// </summary>
    public ArchitectureRuleBuilder EnforceLayers(Action<LayerRuleOptions> configure)
    {
        var options = new LayerRuleOptions();
        configure(options);
        options.Validate();
        _rules.Add(new LayerRule(options));
        return this;
    }

    /// <summary>
    /// Adds modular monolith boundary rules, including infrastructure leak checks.
    /// </summary>
    public ArchitectureRuleBuilder UseModularMonolith(Action<ModularMonolithOptions> configure)
    {
        var options = new ModularMonolithOptions();
        configure(options);
        options.Normalise();
        options.Validate();
        _rules.Add(new ModularMonolithRule(options));
        _rules.Add(new ModuleInfrastructureLeakRule(options));
        _graphNamespaceRoot ??= options.ModuleNamespaceRoot;
        if (_graphAllowedNamespaces.Count == 0)
        {
            _graphAllowedNamespaces = options.AllowedCrossModuleNamespaces;
        }

        return this;
    }

    /// <summary>
    /// Adds vertical slice boundary rules.
    /// </summary>
    public ArchitectureRuleBuilder UseVerticalSlices(Action<VerticalSliceOptions> configure)
    {
        var options = new VerticalSliceOptions();
        configure(options);
        options.Validate();
        _rules.Add(new VerticalSliceRule(options));
        _graphNamespaceRoot ??= options.FeatureNamespaceRoot;
        return this;
    }

    /// <summary>
    /// Adds opt-in circular dependency detection across assemblies or namespace groups.
    /// </summary>
    public ArchitectureRuleBuilder DetectCircularDependencies(Action<CircularDependencyOptions>? configure = null)
    {
        var options = new CircularDependencyOptions();
        configure?.Invoke(options);
        options.Normalise();
        options.Validate();
        _rules.Add(new CircularDependencyRule(options));
        _cycleOptions = options;
        return this;
    }

    /// <summary>
    /// Prevents API types from depending directly on EF Core.
    /// </summary>
    public ArchitectureRuleBuilder ApiShouldNotUseEfCoreDirectly(string apiNamespace)
    {
        if (string.IsNullOrWhiteSpace(apiNamespace))
        {
            throw new InvalidOperationException("The API namespace must be provided.");
        }

        _rules.Add(new ApiEfCoreRule(apiNamespace));
        return this;
    }

    /// <summary>
    /// Configures the path to the JSON baseline file.
    /// </summary>
    public ArchitectureRuleBuilder WithBaseline(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("The baseline file path must be provided.");
        }

        _baselinePath = path;
        if (_baselineMode == BaselineMode.None)
        {
            _baselineMode = BaselineMode.FailOnAnyViolation;
        }

        return this;
    }

    /// <summary>
    /// Only fail when violations are not already present in the baseline.
    /// </summary>
    public ArchitectureRuleBuilder FailOnlyOnNewViolations()
    {
        if (string.IsNullOrWhiteSpace(_baselinePath))
        {
            throw new InvalidOperationException("Call WithBaseline(...) before FailOnlyOnNewViolations().");
        }

        _baselineMode = BaselineMode.FailOnlyOnNewViolations;
        return this;
    }

    /// <summary>
    /// Write current violations to the baseline file without failing.
    /// </summary>
    public ArchitectureRuleBuilder UpdateBaseline()
    {
        if (string.IsNullOrWhiteSpace(_baselinePath))
        {
            throw new InvalidOperationException("Call WithBaseline(...) before UpdateBaseline().");
        }

        _baselineMode = BaselineMode.Update;
        return this;
    }

    /// <summary>
    /// Runs all configured rules and returns the scan result without writing a baseline file.
    /// </summary>
    public ArchitectureScanResult Evaluate()
    {
        ValidateConfiguration();
        var violations = EvaluateAllRules();
        return ApplyBaseline(violations, persistBaseline: false);
    }

    /// <summary>
    /// Evaluates rules and throws when violations should fail the test.
    /// </summary>
    public void Assert()
    {
        ValidateConfiguration();
        var violations = EvaluateAllRules();
        var result = ApplyBaseline(violations, persistBaseline: _baselineMode == BaselineMode.Update);

        if (result.BaselineMode == BaselineMode.Update)
        {
            return;
        }

        var shouldFail = result.BaselineMode switch
        {
            BaselineMode.FailOnlyOnNewViolations =>
                result.HasNewViolations ||
                (result.BaselinePath is not null && !File.Exists(result.BaselinePath) && result.HasViolations),
            BaselineMode.FailOnAnyViolation or BaselineMode.None => result.HasViolations,
            _ => result.HasViolations
        };

        if (shouldFail)
        {
            throw new ArchitectureAssertionException(Reporting.ArchitectureReportFormatter.FormatFailureMessage(result));
        }
    }

    private void ValidateConfiguration()
    {
        if (_pendingSourceNamespace is not null)
        {
            throw new InvalidOperationException(
                $"NoNamespace(\"{_pendingSourceNamespace}\") is incomplete. Call ShouldNotDependOn(...) to finish the rule.");
        }

        if (_rules.Count == 0)
        {
            throw new InvalidOperationException("No architecture rules were configured.");
        }

        var hasAssemblies = _assemblies is { Length: > 0 };
        var hasPaths = _assemblyPaths is { Length: > 0 };

        if (!hasAssemblies && !hasPaths)
        {
            throw new InvalidOperationException(
                "No assemblies were configured. Use ForAssemblies(...), ForAssemblyPaths(...), or ForAssembliesFromCurrentDirectory(...).");
        }
    }

    private List<ArchitectureViolation> EvaluateAllRules()
    {
        var standardDependencies = ScanDependencies(includeMicrosoftDependencies: false);
        var microsoftDependencies = RequiresMicrosoftDependencyScan
            ? ScanDependencies(includeMicrosoftDependencies: true)
            : standardDependencies;

        LastDependencies = standardDependencies;
        LastGraphEdges = BuildGraphEdges(standardDependencies);
        return EvaluateRules(standardDependencies, microsoftDependencies);
    }

    private CircularDependencyOptions CreateReportGraphOptions()
    {
        if (string.IsNullOrWhiteSpace(_graphNamespaceRoot))
        {
            return new CircularDependencyOptions();
        }

        var options = new CircularDependencyOptions
        {
            Scope = CycleDetectionScope.NamespaceGroups,
            NamespaceRoot = _graphNamespaceRoot,
            AllowedCrossGroupNamespaces = _graphAllowedNamespaces
        };
        options.Normalise();
        return options;
    }

    private bool RequiresMicrosoftDependencyScan => _rules.Any(rule => rule is ApiEfCoreRule);

    private IReadOnlyList<DependencyGraphEdge> BuildGraphEdges(IReadOnlyList<TypeDependency> dependencies)
    {
        var options = _cycleOptions ?? CreateReportGraphOptions();
        var graph = new CircularDependencyRule(options).BuildGraph(dependencies);
        return graph.Edges
            .Select(edge => new DependencyGraphEdge(
                edge.Source,
                edge.Target,
                edge.ExampleSourceType,
                edge.ExampleTargetType))
            .ToList();
    }

    private IReadOnlyList<TypeDependency> ScanDependencies(bool includeMicrosoftDependencies)
    {
        var scanner = new DependencyScanner(includeMicrosoftDependencies);

        if (_assemblyPaths is { Length: > 0 })
        {
            var existingPaths = _assemblyPaths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(File.Exists)
                .ToArray();

            if (existingPaths.Length == 0)
            {
                throw new InvalidOperationException(
                    "No assembly files were found at the configured paths. " +
                    "Check the path or search pattern and ensure the projects have been built.");
            }

            return scanner.ScanAssemblyPaths(existingPaths);
        }

        if (_assemblies is { Length: > 0 })
        {
            var assembliesWithLocation = _assemblies
                .Where(assembly => !string.IsNullOrEmpty(assembly.Location))
                .ToArray();

            if (assembliesWithLocation.Length == 0)
            {
                throw new InvalidOperationException(
                    "No assemblies with a file location were provided. " +
                    "Dynamic or single-file assemblies cannot be scanned. Use ForAssemblyPaths(...) instead.");
            }

            return scanner.ScanAssemblies(assembliesWithLocation);
        }

        throw new InvalidOperationException(
            "No assemblies were configured. Use ForAssemblies(...), ForAssemblyPaths(...), or ForAssembliesFromCurrentDirectory(...).");
    }

    private List<ArchitectureViolation> EvaluateRules(
        IReadOnlyList<TypeDependency> standardDependencies,
        IReadOnlyList<TypeDependency> microsoftDependencies)
    {
        var violations = new List<ArchitectureViolation>();

        foreach (var rule in _rules)
        {
            var dependencies = rule is ApiEfCoreRule ? microsoftDependencies : standardDependencies;
            violations.AddRange(rule.Evaluate(dependencies).Violations);
        }

        return violations
            .GroupBy(v => v.Fingerprint, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(v => v.Fingerprint, StringComparer.Ordinal)
            .ToList();
    }

    private ArchitectureScanResult ApplyBaseline(List<ArchitectureViolation> violations, bool persistBaseline)
    {
        if (_baselinePath is null || _baselineMode == BaselineMode.None)
        {
            return new ArchitectureScanResult(
                violations,
                violations,
                [],
                [],
                _baselinePath,
                _baselineMode);
        }

        var baseline = BaselineStore.Load(_baselinePath);

        if (_baselineMode == BaselineMode.Update)
        {
            if (persistBaseline)
            {
                var updated = new ArchitectureBaseline
                {
                    Version = 1,
                    GeneratedAtUtc = DateTimeOffset.UtcNow,
                    Violations = violations
                };

                BaselineStore.Save(_baselinePath, updated);
            }

            return new ArchitectureScanResult(
                violations,
                [],
                [],
                [],
                _baselinePath,
                BaselineMode.Update,
                persistBaseline ? violations.Count : null);
        }

        var (newViolations, baselineViolations, stale) = BaselineStore.Compare(violations, baseline);

        if (_baselineMode == BaselineMode.FailOnAnyViolation)
        {
            return new ArchitectureScanResult(
                violations,
                violations,
                baselineViolations,
                stale,
                _baselinePath,
                _baselineMode);
        }

        return new ArchitectureScanResult(
            violations,
            newViolations,
            baselineViolations,
            stale,
            _baselinePath,
            _baselineMode);
    }
}
