namespace ArchGuard.Cli;

internal static class HelpText
{
    public const string Version = "1.1.0";

    public static string General =>
        """
        ArchGuard.NET scans compiled assemblies for architecture violations.

        Usage:
          archguard-net --help
          archguard-net --version
          archguard-net scan
          archguard-net init --preset modular-monolith --root Example.Modules
          archguard-net scan --config archguard.json
          archguard-net baseline create --config archguard.json --baseline architecture-baseline.json
          archguard-net scan --config archguard.json --baseline architecture-baseline.json --html artifacts/architecture.html --mermaid artifacts/dependencies.md
          archguard-net scan --config archguard.json --baseline architecture-baseline.json --github
          archguard-net baseline update --config archguard.json --baseline architecture-baseline.json --confirm

        Options:
          --config <file>           Configuration file. Paths inside it are relative to that file.
          --input <path>            Directory or assembly to scan. May be repeated.
          --include <glob>          Include assembly file names. May be repeated.
          --exclude <glob>          Exclude assembly file names. May be repeated.
          --framework <tfm>         Select one target framework, for example net10.0.
          --configuration <name>    Select Debug or Release outputs.
          --baseline <file>         Baseline JSON. Relative paths use the working directory.
          --html <file>             Write an HTML report.
          --mermaid <file>          Write a Mermaid dependency report.
          --github                  Emit GitHub Actions annotations.
          --preset <name>           Override rules with clean-architecture, modular-monolith or vertical-slice.
          --root <namespace>        Namespace root for the selected preset.
          --confirm                 Required by baseline update after additions and removals are shown.

        Paths:
          Configuration paths are resolved relative to the config file.
          Other CLI paths are resolved relative to the working directory.

        Exit codes:
          0  Scan completed and policy passed
          1  Scan completed and policy violations were found
          2  Usage, configuration, input, scan or output error

        A scan never writes its baseline. Baseline updates print additions and removals, then require --confirm.
        Target assemblies are inspected with metadata only and are never executed.
        """;
}
