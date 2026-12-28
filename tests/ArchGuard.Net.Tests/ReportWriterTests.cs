using ArchGuard.Reporting;

namespace ArchGuard.Tests;

public class ReportWriterTests : IDisposable
{
    private readonly string _directory;

    public ReportWriterTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"archguard-reports-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Html_and_full_mermaid_include_outcome_and_encode_hostile_labels()
    {
        var builder = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .DetectCircularDependencies(options =>
            {
                options.Scope = CycleDetectionScope.NamespaceGroups;
                options.NamespaceRoot = "MyApp.Cycles";
            });
        var result = builder.Evaluate();
        var htmlPath = Path.Combine(_directory, "report.html");
        var mermaidPath = Path.Combine(_directory, "graph.md");

        HtmlArchitectureReportWriter.Write(result, htmlPath, new HtmlReportContext
        {
            Assemblies = ["ArchGuard.Net.Tests"],
            Rules = ["SF007"],
            GraphEdges = builder.LastGraphEdges,
            ScopeNote = "Namespace groups under MyApp.Cycles"
        });
        MermaidDependencyGraphWriter.WriteFullGraph(result, builder.LastGraphEdges, mermaidPath);

        var html = File.ReadAllText(htmlPath);
        var mermaid = File.ReadAllText(mermaidPath);
        Assert.Contains("Outcome:", html);
        Assert.Contains("New violations", html);
        Assert.Contains("Accepted violations", html);
        Assert.Contains("Stale baseline entries", html);
        Assert.Contains("<svg", html);
        Assert.Contains("Text alternative", html);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("flowchart LR", mermaid);
        Assert.Contains("cyclic", mermaid);
        Assert.Contains("scanned scope only", mermaid);
        Assert.Contains(">cyclic<", html);

        var modular = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyApp.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            });
        var modularResult = modular.Evaluate();
        var modularHtml = HtmlArchitectureReportWriter.Render(modularResult, new HtmlReportContext
        {
            Assemblies = ["ArchGuard.Net.Tests"],
            Rules = ["SF003", "SF004"],
            GraphEdges = modular.LastGraphEdges
        });
        var modularMermaid = MermaidDependencyGraphWriter.RenderFullGraph(modularResult, modular.LastGraphEdges);
        Assert.Contains("forbidden", modularHtml);
        Assert.Contains("|forbidden|", modularMermaid);
        Assert.DoesNotContain("|permitted|", modularMermaid);
        Assert.Contains("module", modularHtml);
        Assert.Contains(modular.LastGraphEdges, e => e.Source == "Claims" && e.Target == "Submissions");
        Assert.DoesNotContain("cdn", modularHtml, StringComparison.OrdinalIgnoreCase);

        var hostile = new ArchitectureViolation
        {
            RuleId = "SF001",
            RuleName = "No namespace dependency",
            SourceAssembly = "X",
            SourceType = "<script>alert(1)</script>",
            TargetAssembly = "X",
            TargetType = "Target\" onclick=\"alert(1)",
            Message = "<img src=x onerror=alert(1)>",
            Fingerprint = "abc"
        };
        var hostileResult = new ArchitectureScanResult([hostile], [hostile], [], [], null, BaselineMode.None);
        var encoded = HtmlArchitectureReportWriter.Render(hostileResult);
        Assert.DoesNotContain("<script>alert(1)</script>", encoded);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", encoded);
        Assert.Contains("&lt;img src=x onerror=alert(1)&gt;", encoded);
    }

    [Fact]
    public void Full_graph_reports_omitted_nodes_when_truncated()
    {
        var edges = Enumerable.Range(0, 12)
            .Select(i => new DependencyGraphEdge($"N{i:00}", $"N{i + 1:00}", $"N{i:00}.T", $"N{i + 1:00}.T"))
            .ToList();
        var result = new ArchitectureScanResult([], [], [], [], null, BaselineMode.None);
        var markdown = MermaidDependencyGraphWriter.RenderFullGraph(result, edges, maxNodes: 5);
        var html = HtmlArchitectureReportWriter.Render(result, new HtmlReportContext
        {
            GraphEdges = edges,
            MaxGraphNodes = 5
        });
        Assert.Contains("omitted", markdown);
        Assert.Contains("N05", markdown);
        Assert.Contains("N12", markdown);
        Assert.Contains("omitted", html);
        Assert.Contains("N05", html);
        Assert.Contains("N12", html);
    }

    [Fact]
    public void Counts_match_evaluation_result()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldNotDependOn("MyApp.Infrastructure")
            .Evaluate();
        var html = HtmlArchitectureReportWriter.Render(result);
        Assert.Contains($"New violations ({result.Violations.Count})", html);
        var message = ArchitectureReportFormatter.FormatFailureMessage(result);
        Assert.Contains(result.Violations.Count.ToString(), message);
    }
}
