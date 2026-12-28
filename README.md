![ArchGuard.NET](https://raw.githubusercontent.com/kearns2000/ArchGuard.NET/main/icon.png)

# ArchGuard.NET

[![NuGet](https://img.shields.io/nuget/v/ArchGuard.Net?style=flat&logo=nuget)](https://www.nuget.org/packages/ArchGuard.Net)
[![Build](https://github.com/kearns2000/ArchGuard.NET/actions/workflows/ci.yml/badge.svg)](https://github.com/kearns2000/ArchGuard.NET/actions/workflows/ci.yml)
[![Licence: MIT](https://img.shields.io/badge/Licence-MIT-blue?style=flat)](LICENSE)

ArchGuard.NET helps a modular monolith stop architecture drift. After a normal build, you can scan compiled assemblies, accept the existing violations once, and let CI reject the next forbidden dependency.

The sample in [`samples/LegacyMonolith`](samples/LegacyMonolith) is the scenario used throughout this release. A legacy `Claims` handler already uses `Submissions.Infrastructure.SubmissionDbContext`. After baselining, the build passes. A later `Billing` change introduces a second forbidden dependency. CI identifies the new dependency, shows the accepted debt separately and fails. Switching Billing to a permitted contract restores the green build. The same guard applies whether a person or an AI assistant wrote the change.

## First five minutes

Build the application, then scan it. You do not need a test project for the CLI path.

```bash
dotnet build -c Release
archguard-net scan --config archguard.json
```

A first scan of the sample reports the existing Claims to Submissions infrastructure dependency and exits with code 1. After a reviewed baseline:

```text
ArchGuard.NET found no new architecture violations.
  Accepted existing violations: 1
  Stale baseline entries: 0
```

A later Billing change that reaches into Claims fails CI:

```text
ArchGuard.NET found 1 new architecture violation(s).

Baseline:
  File: architecture-baseline.json
  Suppressed existing violations: 1
  Stale baseline entries: 0

SF003 Modular monolith cross-module dependency
  Example.Modules.Billing.Features.InvoicePoster
    depends on Example.Modules.Claims.Features.GetClaimHandler
```

Accepted debt stays visible. Only the new dependency fails the build.

## CLI quick start

Install the tool globally, or pin it in the repository:

```bash
dotnet tool install --global ArchGuard.Net.Cli
# or
dotnet new tool-manifest
dotnet tool install ArchGuard.Net.Cli
```

Then:

```bash
archguard-net --help
archguard-net --version
archguard-net init --preset modular-monolith --root Example.Modules
archguard-net scan --config archguard.json
archguard-net baseline create --config archguard.json --baseline architecture-baseline.json
archguard-net scan --config archguard.json --baseline architecture-baseline.json --html artifacts/architecture.html --mermaid artifacts/dependencies.md
archguard-net scan --config archguard.json --baseline architecture-baseline.json --github
archguard-net baseline update --config archguard.json --baseline architecture-baseline.json --confirm
```

`baseline create` refuses to overwrite an existing file. `baseline update` prints additions and removals, then writes only when `--confirm` is supplied. Refresh accepted debt only with that explicit command, never as a routine CI step.

Configuration paths are resolved relative to the config file. Other CLI paths are resolved relative to the working directory.

See [configuration](docs/configuration.md), [reports](docs/reports.md), [exit codes](docs/cli.md) and [cycle semantics](docs/cycles.md).

## C# quick start

```bash
dotnet new xunit -n MyCompany.Architecture.Tests
dotnet add MyCompany.Architecture.Tests package ArchGuard.Net
```

```csharp
using ArchGuard;
using Xunit;

public sealed class ArchitectureTests
{
    [Fact]
    public void Modules_should_not_introduce_new_violations()
    {
        ArchitectureRules
            .ForAssembliesFromCurrentDirectory("MyCompany.*.dll", SearchOption.AllDirectories)
            .UseModularMonolith(options =>
            {
                options.ModuleNamespaceRoot = "MyCompany.App.Modules";
                options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
            })
            .WithBaseline("architecture-baseline.json")
            .FailOnlyOnNewViolations()
            .Assert();
    }
}
```

Create the baseline once, from a reviewed scan, then commit it:

```csharp
ArchitectureRules
    .ForAssembliesFromCurrentDirectory("MyCompany.*.dll", SearchOption.AllDirectories)
    .UseModularMonolith(options =>
    {
        options.ModuleNamespaceRoot = "MyCompany.App.Modules";
        options.AllowedCrossModuleNamespaces = [".Contracts", ".Client"];
    })
    .WithBaseline("architecture-baseline.json")
    .UpdateBaseline()
    .Assert();
```

Do not leave `UpdateBaseline()` enabled in the test that CI runs. The C# and CLI paths share the same scanner, rules and fingerprints.

## Baseline behaviour

Commit `architecture-baseline.json`. Existing fingerprints are suppressed. New fingerprints fail. Stale entries are reported so a fixed violation can be removed from the baseline. Until that stale entry is removed, the same violation could be suppressed again if it returns.

A missing or invalid baseline requested by the CLI is an error. A scan never writes the baseline.

## Installation

```bash
dotnet add package ArchGuard.Net
```

The library targets `net8.0` and `net10.0`. The CLI targets `net10.0` and can inspect .NET 8 and .NET 10 outputs without executing them. Microsoft support for .NET 8 ended on 10 November 2026; `net8.0` remains a compatibility target.

## Rule reference

| Rule ID | Name |
|---------|------|
| SF001 | No namespace dependency |
| SF002 | Layer dependency rule |
| SF003 | Modular monolith cross-module dependency |
| SF004 | Module infrastructure leak |
| SF005 | Vertical slice cross-feature dependency |
| SF006 | API direct EF Core dependency |
| SF007 | Circular dependency |

SF007 is opt-in for library callers. A bare CLI scan checks assembly cycles. Namespace-group cycles use the next complete segment under the configured root, so `Claims` does not match `ClaimsHistory`.

## Further reading

- [Configuration](docs/configuration.md)
- [CLI contract](docs/cli.md)
- [Reports](docs/reports.md)
- [Cycle semantics](docs/cycles.md)
- [Migration from 1.0.0](docs/migration-1.0.md)
- [Troubleshooting](docs/troubleshooting.md)
- [Limitations](docs/limitations.md)
- [Comparison with other tools](docs/comparison.md)
- [Sample](samples/LegacyMonolith)
- [Consumer GitHub Actions workflow](.github/examples/consumer-architecture.yml)

Maintainer publishing instructions live in [PUBLISHING.md](PUBLISHING.md).

## Building from source

```bash
git clone https://github.com/kearns2000/ArchGuard.NET.git
cd ArchGuard.NET
dotnet build -c Release
dotnet test ArchGuard.NET.slnx -c Release --framework net10.0
dotnet test tests/ArchGuard.Net.Tests/ArchGuard.Net.Tests.csproj -c Release --framework net8.0
```

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md).

## Licence

MIT. See [LICENSE](LICENSE).
