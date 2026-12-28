# Limitations

- Scanning uses compiled assemblies. Source-only projects must be built first.
- Automatic discovery skips package assets from `*.deps.json`, known vendor names such as `Newtonsoft.Json`, and strong-named copies that sit beside unsigned first-party outputs when no deps file is present.
- The 1.1.0 scanner keeps 1.0.0 dependency identity. Named attribute properties and fields are not reported as extra edges.
- Layer and namespace rules compare namespace prefixes, not project files.
- Method body analysis is best-effort.
- Portable PDB locations are used only when a trustworthy repository-relative path is available. Otherwise GitHub annotations omit file and line.
- Architecture Guardian (`ArchitectureGuardian.Cli`) publishes the command `archguard`. ArchGuard.NET uses `archguard-net` so the two tools do not share a command name. The package ID `ArchGuard.Net.Cli` was unused on nuget.org when checked on 28 December 2026.
- .NET 8 is a compatibility target. Microsoft support ended on 10 November 2026.
