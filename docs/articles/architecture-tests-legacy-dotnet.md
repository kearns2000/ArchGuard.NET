# How to Introduce Architecture Tests into a Legacy .NET Application Without Fixing 500 Existing Violations

The number 500 is an illustrative scenario. The walkthrough below uses the smaller LegacyMonolith sample and its real scan behaviour.

A legacy modular monolith rarely starts clean. In the sample, `Claims` already uses `Submissions.Infrastructure.SubmissionDbContext`. That dependency compiles. It is still a boundary leak.

## First failing scan

Build the sample, then scan the compiled assembly:

```bash
dotnet build samples/LegacyMonolith/LegacyMonolith.csproj -c Release
archguard-net scan --config samples/LegacyMonolith/archguard.json --input samples/LegacyMonolith
```

The first scan fails. The useful part is the named dependency, not a demand to repair every historical leak before CI can help.

## Reviewed baseline

Create the baseline once, read the JSON, and commit it:

```bash
archguard-net baseline create --config archguard.json --baseline architecture-baseline.json
```

The next scan passes and still reports the accepted violation separately from new work.

## The next failing change

A later Billing change that uses `GetClaimHandler` adds a second forbidden dependency. CI fails on that new fingerprint and leaves the accepted Claims debt visible. The same result occurs if an AI assistant wrote the Billing change. The guard checks the compiled dependency, not the author.

## Permitted contract

Point Billing at `Submissions.Contracts.SubmissionSummary`. Rebuild and scan. The new violation disappears. The original accepted leak remains until the team chooses to fix it.

## Stale entries

When a baselined violation is fixed, ArchGuard reports a stale entry. Remove that entry. Until you do, the same violation could be suppressed again if it returns.

## Keeping debt from growing

Run `archguard-net scan --baseline architecture-baseline.json` in CI. Do not run `baseline update` on every pull request. Review changes to `archguard.json`, the baseline and the workflow so a change cannot quietly weaken the policy.

## Limitations

Scanning needs a build. Method body analysis is best-effort. The sample is intentionally small. The 500-violation figure is not a measurement from this repository.

Sample: [`samples/LegacyMonolith`](../../samples/LegacyMonolith)
