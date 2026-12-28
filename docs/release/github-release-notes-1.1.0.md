# ArchGuard.NET 1.1.0

ArchGuard.NET 1.1.0 adds a zero-code CLI, .NET 8 compatibility and opt-in cycle detection.

A team can build a modular monolith, accept existing violations once, and have CI fail only when a new forbidden dependency appears. The sample Claims handler already uses Submissions infrastructure. After baselining, a Billing change that reaches into Claims fails with the new dependency shown separately from accepted debt.

Packages:

- `ArchGuard.Net` 1.1.0
- `ArchGuard.Net.Cli` 1.1.0, command `archguard-net`

Existing 1.0.0 baselines remain valid. SF007 is opt-in for library callers.
