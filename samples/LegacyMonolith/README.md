# LegacyMonolith sample

This fictional modular monolith has Claims, Submissions and Billing in one assembly so module cycles can be demonstrated without circular project references.

The default sources contain one accepted violation: `Example.Modules.Claims.Features.GetClaimHandler` uses `Example.Modules.Submissions.Infrastructure.SubmissionDbContext`.

Run the repeatable demo from the repository root after building the CLI:

```bash
dotnet build src/ArchGuard.Net.Cli/ArchGuard.Net.Cli.csproj -c Release
bash samples/LegacyMonolith/run-demo.sh
```

The script copies the sample to a temporary directory, so the working tree stays unchanged.

The optional C# tests live in `csharp/` and use the same modular monolith and cycle policy as `archguard.json`. Build the sample first, then run the tests. Create `csharp/architecture-baseline.json` once from a reviewed scan before expecting those tests to pass.
