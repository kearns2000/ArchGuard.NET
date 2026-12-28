#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$ROOT/../.." && pwd)"
WORKDIR="$(mktemp -d "${TMPDIR:-/tmp}/legacy-monolith-demo.XXXXXX")"
CLI_DLL="${ARCHGUARD_CLI:-$REPO/src/ArchGuard.Net.Cli/bin/Release/net10.0/ArchGuard.Net.Cli.dll}"

cleanup() { rm -rf "$WORKDIR"; }
trap cleanup EXIT

run_archguard_net() {
  if [[ -n "${ARCHGUARD_CMD:-}" ]]; then
    "$ARCHGUARD_CMD" "$@"
  else
    dotnet exec "$CLI_DLL" "$@"
  fi
}

if [[ -z "${ARCHGUARD_CMD:-}" && ! -f "$CLI_DLL" ]]; then
  echo "Build the CLI first: dotnet build src/ArchGuard.Net.Cli/ArchGuard.Net.Cli.csproj -c Release"
  exit 2
fi

mkdir -p "$WORKDIR/sample"
# Copy sources only so leftover test outputs cannot enter discovery.
tar -C "$ROOT" --exclude='./csharp/bin' --exclude='./csharp/obj' --exclude='./bin' --exclude='./obj' -cf - . | tar -C "$WORKDIR/sample" -xf -
cd "$WORKDIR/sample"
dotnet build LegacyMonolith.csproj -c Release --nologo

echo "== First scan =="
set +e
run_archguard_net scan --config archguard.json --input "$WORKDIR/sample"
FIRST=$?
set -e
if [[ "$FIRST" -ne 1 ]]; then
  echo "Expected the first scan to fail with exit 1, got $FIRST"
  exit 1
fi

echo "== Create baseline =="
run_archguard_net baseline create --config archguard.json --input "$WORKDIR/sample" --baseline architecture-baseline.json

echo "== Scan after baseline =="
run_archguard_net scan --config archguard.json --input "$WORKDIR/sample" --baseline architecture-baseline.json

echo "== Inject Billing violation =="
cp variants/BillingViolation.cs Modules/Billing/InvoicePoster.cs
dotnet build LegacyMonolith.csproj -c Release --nologo
set +e
run_archguard_net scan --config archguard.json --input "$WORKDIR/sample" --baseline architecture-baseline.json --html "$WORKDIR/failing.html" --mermaid "$WORKDIR/failing.md"
SECOND=$?
set -e
if [[ "$SECOND" -ne 1 ]]; then
  echo "Expected the new Billing dependency to fail with exit 1, got $SECOND"
  exit 1
fi

echo "== Restore permitted contract =="
cat > Modules/Billing/InvoicePoster.cs <<'EOF'
namespace Example.Modules.Billing.Features;

public sealed class InvoicePoster
{
    public Example.Modules.Submissions.Contracts.SubmissionSummary? Submission { get; set; }
}
EOF
dotnet build LegacyMonolith.csproj -c Release --nologo
run_archguard_net scan --config archguard.json --input "$WORKDIR/sample" --baseline architecture-baseline.json

echo "== Independent cycle =="
cp variants/CycleClaims.cs Modules/Claims/GetClaimHandler.cs
cp variants/CycleBilling.cs Modules/Billing/InvoicePoster.cs
dotnet build LegacyMonolith.csproj -c Release --nologo
set +e
run_archguard_net scan --config archguard.json --input "$WORKDIR/sample" --baseline architecture-baseline.json
CYCLE=$?
set -e
if [[ "$CYCLE" -ne 1 ]]; then
  echo "Expected the cycle scan to fail with exit 1, got $CYCLE"
  exit 1
fi

echo "Demo completed successfully."
