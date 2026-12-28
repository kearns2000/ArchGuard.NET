# CLI contract

Command: `archguard-net`

Package: `ArchGuard.Net.Cli`

| Exit code | Meaning |
|-----------|---------|
| 0 | Scan completed and policy passed |
| 1 | Scan completed and policy violations were found |
| 2 | Usage, configuration, input, scan or output error |

A failed scan must not look clean. No matched assemblies, malformed binaries and unwritable reports return 2. Native payloads such as `e_sqlite3.dll` are skipped. An explicit `--framework` that drops a first-party assembly returns 2.

A scan never writes its baseline. `baseline create` refuses overwrite. `baseline update` shows additions and removals first, then requires `--confirm` and writes atomically.

The CLI inspects metadata with Mono.Cecil. It does not load or execute target code, restore packages, build the solution or send telemetry.
