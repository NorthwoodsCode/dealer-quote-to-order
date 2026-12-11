#!/usr/bin/env bash
# Pre-push audit. Prints PASS or FAIL per check and exits non-zero on any FAIL.
# Flags: --no-tests skips check 1 (./test.sh); --no-hand-written passes that flag on to ./test.sh so the
# tests that depend on a hand-written zone Brandon has not committed yet are left out.
set -euo pipefail

# Helpers only for the audit's own shell: not exported, and cleared again, so the ./test.sh it
# launches runs the full dotnet and Node guard instead of inheriting whatever is on PATH.
TOOLCHAIN_HELPERS_ONLY=1
# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib/toolchain.sh"
unset TOOLCHAIN_HELPERS_ONLY
cd "$REPO_ROOT"

run_tests=1
test_args=()
for arg in "$@"; do
  case "$arg" in
    --no-tests) run_tests=0 ;;
    --no-hand-written) test_args+=(--no-hand-written) ;;
    *) die "unknown option: $arg (use --no-tests or --no-hand-written)" ;;
  esac
done

if [[ -d "$HOME/.local/bin" ]]; then
  export PATH="$HOME/.local/bin:$PATH"
fi

WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

RESULTS=()
FAILED=0

record() {
  local name="$1" status="$2"
  RESULTS+=("$status  $name")
  if [[ "$status" == FAIL ]]; then FAILED=$((FAILED + 1)); fi
  log "$status: $name"
}

# run_check NAME FUNCTION: run FUNCTION and record PASS or FAIL.
run_check() {
  local name="$1" fn="$2"
  log "--- $name"
  if "$fn"; then record "$name" PASS; else record "$name" FAIL; fi
}

check_tests() {
  "$REPO_ROOT/test.sh" ${test_args[@]+"${test_args[@]}"}
}

check_clean_tree() {
  local dirty
  dirty="$(git status --porcelain)"
  if [[ -n "$dirty" ]]; then
    log "Uncommitted or untracked changes:"
    log "$dirty"
    return 1
  fi
}

check_gitleaks() {
  require_cmd gitleaks
  local ok=0 config="$WORK_DIR/gitleaks.toml"
  # The working-tree scan skips .run/, which holds the git-ignored demo
  # credentials that dev.sh generates on purpose, and the coding assistant's
  # git-ignored worktree folder.
  cat >"$config" <<'TOML'
[extend]
useDefault = true

[[allowlists]]
paths = ['''(^|/)\.run/''', '''(^|/)\.claude/worktrees/''']
TOML
  gitleaks git --no-banner --redact --exit-code 1 . || ok=1
  gitleaks dir --no-banner --redact --exit-code 1 --config "$config" . || ok=1
  return "$ok"
}

check_banned_terms() {
  local terms_file="${BANNED_TERMS_FILE:-docs/private/banned-terms.txt}"
  local active="$WORK_DIR/terms.txt"
  if [[ ! -f "$terms_file" ]]; then
    log "Banned-terms file not found: $terms_file"
    log "Brandon: list the real company, product and person names to keep out of the repo, one per line."
    return 1
  fi
  tr -d '\r' <"$terms_file" | grep -v -E '^[[:space:]]*(#|$)' >"$active" || true
  if [[ ! -s "$active" ]]; then
    log "Banned-terms file has no terms: $terms_file"
    log "Brandon: list the real company, product and person names to keep out of the repo, one per line."
    return 1
  fi

  local failed=0 hits revs commit

  hits="$(grep -r -I -i -F -n -f "$active" \
    --exclude-dir=.git --exclude-dir=node_modules --exclude-dir=bin \
    --exclude-dir=obj --exclude-dir=.run --exclude-dir=.claude . 2>/dev/null |
    grep -v -e '^\./web/dist/' -e '^\./docs/private/' || true)"
  if [[ -n "$hits" ]]; then
    log "Banned terms in the working tree:"
    log "$hits"
    failed=1
  fi

  revs="$(git rev-list --all)"
  if [[ -n "$revs" ]]; then
    # shellcheck disable=SC2086
    hits="$(git grep -I -i -F -n -f "$active" $revs 2>/dev/null | head -n 50 || true)"
    if [[ -n "$hits" ]]; then
      log "Banned terms in tracked history (first 50 hits):"
      log "$hits"
      failed=1
    fi
    for commit in $revs; do
      hits="$(git log -1 --format=%B "$commit" | grep -i -F -f "$active" || true)"
      if [[ -n "$hits" ]]; then
        log "Banned terms in commit message $commit:"
        log "$hits"
        failed=1
      fi
    done
  fi
  return "$failed"
}

check_todo_markers() {
  local a="TO""DO" b="FI""XME" c="HA""CK" hits
  # CLAUDE.md is excluded as well: its rules quote these words by name.
  hits="$(git grep -n -I -E -e "\\b($a|$b|$c)\\b" -- . ':(exclude)docs/KNOWN_GAPS.md' ':(exclude)CLAUDE.md' || true)"
  if [[ -n "$hits" ]]; then
    log "Work markers found outside docs/KNOWN_GAPS.md:"
    log "$hits"
    return 1
  fi
}

check_demo_labels() {
  local failed=0 file count=0
  shopt -s nullglob
  local pages=(web/src/pages/*Page.tsx)
  shopt -u nullglob
  if [[ ${#pages[@]} -eq 0 ]]; then
    log "No files match web/src/pages/*Page.tsx"
    return 1
  fi
  for file in "${pages[@]}"; do
    count=$((count + 1))
    if ! grep -q -E "^export const demoClass[^=]*=[[:space:]]*'(real|simulated|concept)'" "$file"; then
      log "$file: missing 'export const demoClass' with a value of 'real', 'simulated' or 'concept'"
      failed=1
    fi
  done
  local label=web/src/app/DemoClassLabel.tsx
  if [[ ! -f "$label" ]]; then
    log "$label is missing"
    failed=1
  else
    grep -q -F "Simulated" "$label" || { log "$label does not contain \"Simulated\""; failed=1; }
    grep -q -F "Concept: not implemented" "$label" || { log "$label does not contain \"Concept: not implemented\""; failed=1; }
  fi
  return "$failed"
}

if [[ "$run_tests" == 1 ]]; then
  run_check "tests (./test.sh)" check_tests
fi
run_check "working tree clean" check_clean_tree
run_check "secret scan (gitleaks)" check_gitleaks
run_check "banned terms" check_banned_terms
run_check "work markers" check_todo_markers
run_check "demo-class labels" check_demo_labels

log ""
log "Audit summary"
printf '  %s\n' "${RESULTS[@]}" >&2
if [[ "$FAILED" -gt 0 ]]; then
  log "$FAILED check(s) failed."
  exit 1
fi
log "All checks passed."
