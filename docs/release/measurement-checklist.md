# Post-release measurement checklist

Do not invent results. Record observed values after 1.1.0 is published.

- Repeat the same NuGet searches on nuget.org and note the date, query and whether `ArchGuard.Net` or `ArchGuard.Net.Cli` appears. Suggested queries: `architecture tests`, `architecture-tests`, `modular-monolith`, `circular-dependencies`, `baseline`.
- After six weeks, record NuGet version downloads for 1.1.0. Treat those figures as download events, not unique users.
- Record client mix if nuget.org or a package feed exposes it. If it does not, mark the item unverified.
- Record GitHub engagement that actually occurred: stars, forks, issues and discussion, with the date checked.
- Record whether users still invoke the old `archguard` command, which Architecture Guardian (`ArchitectureGuardian.Cli`) publishes. The 1.1.0 command is `archguard-net`.
