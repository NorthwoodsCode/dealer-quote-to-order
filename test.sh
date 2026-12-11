#!/usr/bin/env bash
# Run every test suite and linter, stopping at the first failure.
# Flags: --dotnet-only, --web-only.
set -euo pipefail

# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scripts/lib/toolchain.sh"
cd "$REPO_ROOT"

run_dotnet=1
run_web=1
for arg in "$@"; do
  case "$arg" in
    --dotnet-only) run_web=0 ;;
    --web-only) run_dotnet=0 ;;
    *) die "unknown option: $arg (use --dotnet-only or --web-only)" ;;
  esac
done

step() {
  local name="$1"
  shift
  log "==> $name"
  if ! "$@"; then
    log "FAILED: $name"
    exit 1
  fi
}

if [[ "$run_dotnet" == 1 ]]; then
  step "dotnet test" dotnet test DealerQuoteToOrder.slnx
fi
if [[ "$run_web" == 1 ]]; then
  step "web lint" npm --prefix web run lint
  step "web format:check" npm --prefix web run format:check
  step "web typecheck" npm --prefix web run typecheck
  step "web test" npm --prefix web run test
fi

log "All checks passed."
