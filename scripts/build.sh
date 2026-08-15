#!/usr/bin/env bash
# Cleans (optional), restores, and builds the whole solution across every target framework.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

# dotnet global tools install here but aren't always on PATH in non-interactive shells.
export PATH="$PATH:$HOME/.dotnet/tools"

CONFIGURATION="${CONFIGURATION:-Debug}"

if [[ "${1:-}" == "--clean" ]]; then
  echo "Removing bin/ and obj/ under src/..."
  find src -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
fi

echo "Restoring..."
dotnet restore NetExtDumpLab.sln

echo "Building ($CONFIGURATION)..."
dotnet build NetExtDumpLab.sln -c "$CONFIGURATION" --no-restore

echo "Build complete."
