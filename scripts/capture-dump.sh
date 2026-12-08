#!/usr/bin/env bash
# Runs ScenarioHost + LoadGenerator for each target framework and captures a dotnet-dump
# snapshot while the load generator's slow HTTP/WCF calls are still in flight.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

# dotnet global tools (dotnet-dump) install here but aren't always on PATH in non-interactive shells.
export PATH="$PATH:$HOME/.dotnet/tools"

# Optional .env at the repo root (gitignored) - see .env.example. Values already present in the
# environment still win, since set -a + source only fills in variables the file defines.
if [[ -f "$REPO_ROOT/.env" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$REPO_ROOT/.env"
  set +a
fi

TFMS="${TFMS:-net6.0 net8.0 net9.0 net10.0}"
HTTP_PORT="${HTTP_PORT:-5080}"
HTTPS_PORT="${HTTPS_PORT:-5443}"
HOLD_SECONDS="${HOLD_SECONDS:-400}"
SETTLE_SECONDS="${SETTLE_SECONDS:-5}"
SLOW_COUNT="${SLOW_COUNT:-3}"
SQL_CONNECTION_STRING="${SQL_CONNECTION_STRING:-}"
OUT_DIR="${OUT_DIR:-$REPO_ROOT/dumps}"
READY_FILE="$REPO_ROOT/scenario-host.ready"

# Prefer the repo-local tool manifest (.config/dotnet-tools.json) so dotnet-dump always
# matches the Microsoft-installed SDKs; fall back to a global install on PATH otherwise.
if [[ -f "$REPO_ROOT/.config/dotnet-tools.json" ]]; then
  dotnet tool restore >/dev/null
  DOTNET_DUMP_CMD=(dotnet dotnet-dump)
elif command -v dotnet-dump >/dev/null 2>&1; then
  DOTNET_DUMP_CMD=(dotnet-dump)
else
  echo "dotnet-dump is required (run: dotnet tool restore, or: dotnet tool install --global dotnet-dump)" >&2
  exit 1
fi

HOST_PID=""

cleanup() {
  if [[ -n "$HOST_PID" ]] && kill -0 "$HOST_PID" 2>/dev/null; then
    kill "$HOST_PID" 2>/dev/null || true
    wait "$HOST_PID" 2>/dev/null || true
  fi
  rm -f "$READY_FILE"
}
trap cleanup EXIT

wait_for_ready() {
  local timeout_seconds=60
  local waited=0
  while [[ ! -f "$READY_FILE" ]]; do
    if ! kill -0 "$HOST_PID" 2>/dev/null; then
      echo "ScenarioHost exited before becoming ready; see $1" >&2
      return 1
    fi
    if (( waited >= timeout_seconds )); then
      echo "Timed out waiting for $READY_FILE" >&2
      return 1
    fi
    sleep 1
    waited=$((waited + 1))
  done
}

for tfm in $TFMS; do
  echo "=== $tfm ==="
  tfm_dir="$OUT_DIR/$tfm"
  mkdir -p "$tfm_dir"
  timestamp="$(date -u +%Y%m%dT%H%M%SZ)"
  host_log="$tfm_dir/scenario-host.$timestamp.log"
  dump_file="$tfm_dir/scenario-host.$timestamp.dmp"
  manifest_file="$tfm_dir/scenario-host.$timestamp.manifest.json"

  rm -f "$READY_FILE"

  sql_args=()
  if [[ -n "$SQL_CONNECTION_STRING" ]]; then
    sql_args=(--sql-connection-string "$SQL_CONNECTION_STRING")
  fi

  dotnet run --project src/ScenarioHost/ScenarioHost.csproj -f "$tfm" -- \
    --http-port "$HTTP_PORT" --https-port "$HTTPS_PORT" --ready-file "$READY_FILE" \
    "${sql_args[@]}" >"$host_log" 2>&1 &
  HOST_PID=$!

  if ! wait_for_ready "$host_log"; then
    echo "Skipping $tfm - see $host_log for details" >&2
    kill "$HOST_PID" 2>/dev/null || true
    wait "$HOST_PID" 2>/dev/null || true
    HOST_PID=""
    continue
  fi

  actual_pid="$(sed -n 's/^pid=\([0-9]*\).*/\1/p' "$READY_FILE")"
  echo "ScenarioHost ($tfm) ready, pid=$actual_pid"

  dotnet run --project src/LoadGenerator/LoadGenerator.csproj -- \
    --http-base "http://127.0.0.1:$HTTP_PORT" --https-base "https://127.0.0.1:$HTTPS_PORT" \
    --hold-seconds "$HOLD_SECONDS" --slow-count "$SLOW_COUNT" &
  LOADGEN_PID=$!

  echo "Letting slow HTTP/WCF calls reach the server before capturing ($SETTLE_SECONDS s)..."
  sleep "$SETTLE_SECONDS"

  echo "Collecting dump: $dump_file"
  "${DOTNET_DUMP_CMD[@]}" collect -p "$actual_pid" -o "$dump_file"

  cat >"$manifest_file" <<EOF
{
  "targetFramework": "$tfm",
  "pid": $actual_pid,
  "httpPort": $HTTP_PORT,
  "httpsPort": $HTTPS_PORT,
  "capturedAtUtc": "$timestamp",
  "dumpFile": "$(basename "$dump_file")",
  "hostLog": "$(basename "$host_log")",
  "sqlEnabled": $([[ -n "$SQL_CONNECTION_STRING" ]] && echo true || echo false)
}
EOF

  wait "$LOADGEN_PID" || true

  kill "$HOST_PID" 2>/dev/null || true
  wait "$HOST_PID" 2>/dev/null || true
  HOST_PID=""

  echo "Done: $dump_file"
done

echo "All done. Dumps under $OUT_DIR/<tfm>/"
