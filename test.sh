#!/usr/bin/env bash
# Run every test suite and linter, stopping at the first failure.
# Flags: --dotnet-only, --web-only, --e2e (also run the Playwright suite in
# tests/e2e: typecheck, format check and the browser tests; it starts the stack
# through dev.sh unless one is already running), --e2e-preview (typecheck, format check and the
# Playwright preview suite in tests/e2e/preview against web/dist; run scripts/build-preview.sh first).
# --no-hand-written leaves out the tests that depend on a hand-written zone Brandon has not committed
# yet: the .NET tests with the trait DependsOn=HandWritten and the Playwright specs titled [hand-written].
set -euo pipefail

# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scripts/lib/toolchain.sh"
cd "$REPO_ROOT"

run_dotnet=1
run_web=1
run_e2e=0
run_e2e_preview=0
run_hand_written=1
for arg in "$@"; do
  case "$arg" in
    --dotnet-only) run_web=0 ;;
    --web-only) run_dotnet=0 ;;
    --e2e) run_e2e=1 ;;
    --e2e-preview) run_e2e_preview=1 ;;
    --no-hand-written) run_hand_written=0 ;;
    *) die "unknown option: $arg (use --dotnet-only, --web-only, --e2e, --e2e-preview or --no-hand-written)" ;;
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
  if [[ "$run_hand_written" == 1 ]]; then
    step "dotnet test" dotnet test DealerQuoteToOrder.slnx
  else
    step "dotnet test (without the tests that depend on the hand-written zones)" \
      dotnet test DealerQuoteToOrder.slnx -- --filter-not-trait "DependsOn=HandWritten"
  fi
fi
if [[ "$run_web" == 1 ]]; then
  step "web lint" npm --prefix web run lint
  step "web format:check" npm --prefix web run format:check
  step "web typecheck" npm --prefix web run typecheck
  step "web test" npm --prefix web run test
fi
if [[ "$run_e2e" == 1 ]]; then
  step "e2e typecheck" npm --prefix tests/e2e run typecheck
  step "e2e format:check" npm --prefix tests/e2e run format:check
  if [[ "$run_hand_written" == 1 ]]; then
    step "e2e test" npm --prefix tests/e2e test
  else
    step "e2e test (without the [hand-written] specs)" npm --prefix tests/e2e test -- --grep-invert "\\[hand-written\\]"
  fi
fi
if [[ "$run_e2e_preview" == 1 ]]; then
  [[ -d web/dist ]] || die "web/dist does not exist: run scripts/build-preview.sh before ./test.sh --e2e-preview"
  step "e2e typecheck" npm --prefix tests/e2e run typecheck
  step "e2e format:check" npm --prefix tests/e2e run format:check
  if [[ "$run_hand_written" == 1 ]]; then
    step "e2e preview test" npm --prefix tests/e2e run test:preview
  else
    step "e2e preview test (without the [hand-written] specs)" npm --prefix tests/e2e run test:preview -- --grep-invert "\\[hand-written\\]"
  fi
fi

log "All checks passed."
