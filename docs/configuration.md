# Configuration

`archguard.json` is optional. A bare `archguard-net scan` discovers first-party build outputs and checks assembly cycles.

`archguard-net init --preset modular-monolith --root Example.Modules` writes a new file and refuses to overwrite an existing one.

Supported presets:

- `clean-architecture`
- `modular-monolith`
- `vertical-slice`

Unknown keys are rejected. An empty rule set is rejected so a scan cannot pass silently.

Precedence is explicit flags, then configuration, then defaults. `--preset` overrides the rules from a discovered or explicit `archguard.json`. Discovery fields such as inputs and framework stay on the config unless a matching flag is supplied.

Configuration paths such as `inputs` are resolved relative to the config file. CLI paths such as `--html` and `--baseline` are resolved relative to the working directory.

If `archguard.json` is present in the working directory, scan uses it unless `--config` is supplied.
