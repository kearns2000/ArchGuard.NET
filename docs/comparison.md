# Comparison

Checked on 28 December 2026.

| Topic | ArchGuard.Net 1.1.0 | NetArchTest.Rules 1.3.2 | TngTech.ArchUnitNET 0.13.5 |
|-------|---------------------|-------------------------|----------------------------|
| Framework compatibility | Library targets `net8.0` and `net10.0`. CLI targets `net10.0` and inspects compiled outputs. | `netstandard2.0`, compatible with .NET Framework 4.6.1+ and .NET Core 2.0+. Source: [NuGet](https://www.nuget.org/packages/NetArchTest.Rules) and the [project file](https://github.com/BenMorris/NetArchTest/blob/master/src/NetArchTest.Rules/NetArchTest.Rules.csproj). | `netstandard2.0` and `net462`. Source: [NuGet](https://www.nuget.org/packages/TngTech.ArchUnitNET) and the [project file](https://github.com/TNG/ArchUnitNET/blob/main/ArchUnitNET/ArchUnitNET.csproj). |
| Rule expressiveness | Built-in namespace, layer, modular monolith, vertical slice, EF Core API and cycle rules. | Fluent type predicates and conditions, plus custom rules and policies. Source: [README](https://github.com/BenMorris/NetArchTest). | Fluent rules over types, members, slices and more. Source: [user guide](https://archunitnet.readthedocs.io/en/stable/guide/). |
| Baseline handling | Built-in JSON baseline that fails only on new fingerprints. | No built-in baseline found in the README or repository search. A custom implementation would be required. | No built-in baseline found in the README, user guide or repository search. A custom implementation would be required. |
| Modular boundaries | Built-in modular monolith and vertical slice rules. | Custom rules using namespace predicates. | Custom rules, including slice matching. |
| Cycle detection | Built-in SF007 for assemblies or namespace groups. | No built-in cycle rule found in the README. | Built-in `Slices().Matching("Module.(*)").Should().BeFreeOfCycles()`. Source: [user guide](https://archunitnet.readthedocs.io/en/stable/guide/). |
| Reporting | Console, HTML, Mermaid and GitHub annotations. | Test result objects; reporting is left to the caller. | Failure messages through test framework extensions. |
| CLI | Built-in `archguard-net` tool. | No CLI found. | No CLI found. |
| CI | Baseline-aware exit codes and a consumer workflow example. | Runs inside the consumer's test project. | Runs inside the consumer's test project. |

Matching rule example for "presentation must not depend on data":

```csharp
// ArchGuard.Net
ArchitectureRules
    .ForAssemblies(typeof(MyApp.Api.Marker).Assembly)
    .NoNamespace("MyApp.Api")
        .ShouldNotDependOn("MyApp.Data")
    .Assert();
```

```csharp
// NetArchTest.Rules
var result = Types.InCurrentDomain()
    .That()
    .ResideInNamespace("MyApp.Api")
    .ShouldNot()
    .HaveDependencyOn("MyApp.Data")
    .GetResult();
```

```csharp
// TngTech.ArchUnitNET
Types().That().ResideInNamespace("MyApp.Api")
    .Should().NotDependOnAny(Types().That().ResideInNamespace("MyApp.Data"))
    .Check(architecture);
```

Choose ArchGuard.Net when the immediate need is a baseline for a legacy modular monolith and a scan that does not require a test project.

Choose NetArchTest.Rules when a small fluent API for type, naming and dependency conventions is enough and the wider .NET Standard reach matters.

Choose TngTech.ArchUnitNET when the rules need to inspect members, slices and a richer architecture model, including built-in cycle checks.

This comparison does not claim performance or exclusivity. Unlisted features should be treated as unverified.
