using ArchGuard.Reporting;

namespace ArchGuard.Tests;

public class MermaidDependencyGraphWriterTests : IDisposable
{
    private readonly string _outputPath;

    public MermaidDependencyGraphWriterTests()
    {
        _outputPath = Path.Combine(Path.GetTempPath(), $"archguard-graph-{Guid.NewGuid():N}.md");
    }

    public void Dispose()
    {
        if (File.Exists(_outputPath))
        {
            File.Delete(_outputPath);
        }
    }

    [Fact]
    public void Write_creates_mermaid_graph_file()
    {
        var result = ArchitectureRules
            .ForAssemblies(TestAssembly.Current)
            .NoNamespace("MyApp.Domain")
                .ShouldDependOn("MyApp.Infrastructure")
            .Evaluate();

        MermaidDependencyGraphWriter.Write(result, _outputPath);

        Assert.True(File.Exists(_outputPath));
        var content = File.ReadAllText(_outputPath);
        Assert.Contains("```mermaid", content);
        Assert.Contains("flowchart LR", content);
        Assert.Contains("-->", content);
    }
}
