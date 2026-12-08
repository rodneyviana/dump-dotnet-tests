#!/usr/bin/env bash
# Optionally cleans and trusts the dev certificate, then restores and builds every target framework.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

# dotnet global tools install here but aren't always on PATH in non-interactive shells.
export PATH="$PATH:$HOME/.dotnet/tools"

CONFIGURATION="${CONFIGURATION:-Debug}"

CLEAN=false
TRUST_DEV_CERT=false

for arg in "$@"; do
  case "$arg" in
    --clean) CLEAN=true ;;
    --trust-dev-cert) TRUST_DEV_CERT=true ;;
    -h|--help)
      echo "Usage: $0 [--clean] [--trust-dev-cert]"
      echo "  --clean           Remove bin/ and obj/ under src/ before building."
      echo "  --trust-dev-cert  Trust and verify the current user's local HTTPS development certificate."
      exit 0
      ;;
    *)
      echo "Unknown argument: $arg" >&2
      echo "Usage: $0 [--clean] [--trust-dev-cert]" >&2
      exit 1
      ;;
  esac
done

if [[ "$TRUST_DEV_CERT" == true ]]; then
  echo "Trusting the ASP.NET Core HTTPS development certificate for the current user..."
  dotnet dev-certs https --trust
  dotnet dev-certs https --check --trust
fi

if [[ "$CLEAN" == true ]]; then
  echo "Removing bin/ and obj/ under src/..."
  find src -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
fi

echo "Restoring..."
dotnet restore NetExtDumpLab.sln

echo "Building ($CONFIGURATION)..."
dotnet build NetExtDumpLab.sln -c "$CONFIGURATION" --no-restore

echo "Build complete."
