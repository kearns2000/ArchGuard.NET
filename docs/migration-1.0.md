# Migration from 1.0.0

Existing package ID, namespace, public signatures, rule IDs SF001 to SF006 and JSON baselines remain valid.

`ShouldDependOn`, `ShouldNotDependOn`, `Evaluate`, `Assert`, `WithBaseline`, `FailOnlyOnNewViolations` and `UpdateBaseline` are unchanged.

You do not need to recreate a 1.0.0 baseline after upgrading. A 1.0.0 baseline continues to suppress the findings the published 1.0.0 scanner recorded. Named attribute property and field type arguments are not treated as new debt.

SF007 is opt-in. Existing C# tests do not start detecting cycles unless they call `DetectCircularDependencies`.
