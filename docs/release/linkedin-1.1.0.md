# LinkedIn launch draft

ArchGuard.NET 1.1.0 lets a legacy .NET modular monolith keep its existing architecture debt visible without letting the next forbidden dependency through.

In the sample, Claims already uses Submissions infrastructure. After one reviewed baseline, CI stays green. A later Billing change that talks to Claims directly fails, reports the new dependency separately from the accepted one, and passes again once Billing uses the Submissions contract.

The same rules run from the `archguard-net` CLI or from C# tests.

This draft is unpublished.
