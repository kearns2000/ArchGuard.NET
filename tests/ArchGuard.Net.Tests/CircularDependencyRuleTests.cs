using ArchGuard.Graph;
using ArchGuard.Rules;

namespace ArchGuard.Tests;

public class CircularDependencyRuleTests
{
    [Fact]
    public void Cycle_rule_is_opt_in()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldNotDependOn("MyApp.Infrastructure")
            .Evaluate();

        Assert.DoesNotContain(result.Violations, v => v.RuleId == "SF007");
    }

    [Fact]
    public void Indirect_namespace_cycle_is_reported_with_real_path()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Cycles";
            })
            .Evaluate();

        Assert.Contains(result.Violations, v => v.RuleId == "SF007");
        Assert.Contains(result.Violations, v => v.Message.Contains("Billing → Claims → Submissions → Billing", StringComparison.Ordinal) ||
                                                v.Message.Contains("Claims → Submissions → Billing → Claims", StringComparison.Ordinal) ||
                                                v.Message.Contains("Submissions → Billing → Claims → Submissions", StringComparison.Ordinal));
        Assert.All(result.Violations.Where(v => v.RuleId == "SF007"), v =>
        {
            Assert.False(string.IsNullOrWhiteSpace(v.TargetType));
            Assert.Contains("Example:", v.Message);
        });
    }

    [Fact]
    public void Direct_cycle_is_reported()
    {
        var graph = GraphFrom(("A", "B"), ("B", "A"));
        var components = StronglyConnectedComponents.Find(graph);
        Assert.Contains(components, c => StronglyConnectedComponents.IsCyclic(graph, c));
        var cyclic = components.First(c => StronglyConnectedComponents.IsCyclic(graph, c));
        var path = StronglyConnectedComponents.FindClosedPath(graph, cyclic);
        Assert.Equal("A", path[0]);
        Assert.Equal("A", path[^1]);
        Assert.True(path.Count >= 3);
    }

    [Fact]
    public void Diamond_dag_is_not_a_cycle()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Dag";
            })
            .Evaluate();

        Assert.DoesNotContain(result.Violations, v => v.RuleId == "SF007");
    }

    [Fact]
    public void Claims_does_not_match_ClaimsHistory()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Cycles";
            })
            .Evaluate();

        Assert.DoesNotContain(result.Violations, v => v.SourceType == "ClaimsHistory" || v.TargetType == "ClaimsHistory");
        Assert.DoesNotContain(result.Violations, v => v.SourceType == "Claims" && v.TargetType == "ClaimsHistory");
        Assert.Contains(result.Violations, v => v.SourceType == "Billing" && v.TargetType == "Claims");
    }

    [Fact]
    public void Long_chain_without_back_edge_is_acyclic()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Chain";
            })
            .Evaluate();

        Assert.DoesNotContain(result.Violations, v => v.RuleId == "SF007");
    }

    [Fact]
    public void Disconnected_components_and_overlapping_cycles_are_detected()
    {
        var graph = GraphFrom(
            ("A", "B"), ("B", "A"),
            ("C", "D"), ("D", "E"), ("E", "C"),
            ("B", "C"),
            ("X", "Y"));

        var cyclic = StronglyConnectedComponents.Find(graph)
            .Where(c => StronglyConnectedComponents.IsCyclic(graph, c))
            .ToList();

        Assert.Equal(2, cyclic.Count);
        Assert.Contains(cyclic, c => c.Contains("A") && c.Contains("B"));
        Assert.Contains(cyclic, c => c.Contains("C") && c.Contains("D") && c.Contains("E"));
    }

    [Fact]
    public void Duplicate_edges_are_coalesced()
    {
        var graph = new DependencyGraph();
        graph.AddEdge(new GraphEdge("A", "B", "T2", "U2", "Asm", "Asm"));
        graph.AddEdge(new GraphEdge("A", "B", "T1", "U1", "Asm", "Asm"));
        Assert.Single(graph.Edges);
        Assert.Equal("T1", graph.Edges[0].ExampleSourceType);
    }

    [Fact]
    public void Shuffled_inputs_produce_the_same_cycle_path()
    {
        var first = GraphFrom(("Billing", "Claims"), ("Claims", "Submissions"), ("Submissions", "Billing"));
        var second = GraphFrom(("Submissions", "Billing"), ("Billing", "Claims"), ("Claims", "Submissions"));
        var path1 = ClosedPath(first);
        var path2 = ClosedPath(second);
        Assert.Equal(path1, path2);
        Assert.Equal("Billing → Claims → Submissions → Billing", string.Join(" → ", path1));
    }

    [Fact]
    public void New_edge_inside_accepted_component_has_distinct_fingerprint()
    {
        var baselinePath = Path.Combine(Path.GetTempPath(), $"archguard-cycle-{Guid.NewGuid():N}.json");
        try
        {
            ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .DetectCircularDependencies(options =>
                {
                    options.Scope = CycleDetectionScope.NamespaceGroups;
                    options.NamespaceRoot = "MyApp.Cycles";
                })
                .WithBaseline(baselinePath)
                .UpdateBaseline()
                .Assert();

            var accepted = ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .DetectCircularDependencies(options =>
                {
                    options.Scope = CycleDetectionScope.NamespaceGroups;
                    options.NamespaceRoot = "MyApp.Cycles";
                })
                .WithBaseline(baselinePath)
                .FailOnlyOnNewViolations()
                .Evaluate();

            Assert.False(accepted.HasNewViolations);

            var extra = ArchitectureRules
                .ForAssemblies(TestAssembly.Current)
                .DetectCircularDependencies(options =>
                {
                    options.Scope = CycleDetectionScope.NamespaceGroups;
                    options.NamespaceRoot = "MyApp.Cycles";
                })
                .Evaluate();

            var fingerprints = extra.Violations.Select(v => v.Fingerprint).ToHashSet();
            var baseline = System.Text.Json.JsonSerializer.Deserialize<ArchitectureBaseline>(File.ReadAllText(baselinePath), new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            Assert.NotNull(baseline);
            Assert.All(baseline!.Violations, v => Assert.Contains(v.Fingerprint, fingerprints));
        }
        finally
        {
            if (File.Exists(baselinePath))
            {
                File.Delete(baselinePath);
            }
        }
    }

    [Fact]
    public void Empty_namespace_root_throws()
    {
        var act = () => ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "";
            })
            .Evaluate();

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Exclusions_remove_groups_from_cycle_scope()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Cycles";
                options.ExcludedNamespaces = ["MyApp.Cycles.Submissions"];
            })
            .Evaluate();

        Assert.DoesNotContain(result.Violations, v => v.RuleId == "SF007");
    }

    private static DependencyGraph GraphFrom(params (string Source, string Target)[] edges)
    {
        var graph = new DependencyGraph();
        foreach (var (source, target) in edges)
        {
            graph.AddEdge(new GraphEdge(source, target, source + ".T", target + ".T", "Asm", "Asm"));
        }

        return graph;
    }

    private static IReadOnlyList<string> ClosedPath(DependencyGraph graph)
    {
        var component = StronglyConnectedComponents.Find(graph)
            .First(c => StronglyConnectedComponents.IsCyclic(graph, c));
        return StronglyConnectedComponents.FindClosedPath(graph, component);
    }
}
