#!/usr/bin/env bash
# Replay a recorded agent task against the running Api and print each step as it happens.
# Usage: ./agent-replay.sh [task-id]   (default: reorder-swap-double)
# Reset the demo first (./demo-reset.sh): a replay adds to whatever the customer's cart already holds.
set -euo pipefail

export TOOLCHAIN_HELPERS_ONLY=1
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/lib/toolchain.sh
. "$SCRIPT_DIR/scripts/lib/toolchain.sh"
# shellcheck source=scripts/lib/env.sh
. "$SCRIPT_DIR/scripts/lib/env.sh"
require_cmd curl

TASK_ID="${1:-reorder-swap-double}"
[[ "$TASK_ID" =~ ^[a-z0-9-]{1,64}$ ]] ||
  die "task id '$TASK_ID' is not valid: use lowercase letters, digits and hyphens (see evals/tasks/)."

MAX_WAIT_SECONDS=120

load_demo_env
[[ -n "${DEMO_ADMIN_TOKEN:-}" ]] ||
  die "DEMO_ADMIN_TOKEN is empty. Run ./dev.sh once to generate .run/secrets.env, or export the token."

body_file="$(mktemp)"
trap 'rm -f "$body_file"' EXIT

status="$(curl -sS -X POST -o "$body_file" -w '%{http_code}' \
  -H "Authorization: Bearer $DEMO_ADMIN_TOKEN" \
  -H "Accept: application/json" \
  -H "Content-Type: application/json" \
  --data "{\"taskId\":\"$TASK_ID\"}" \
  "$API_URL/api/v1/ops/agent/replay" 2>/dev/null || true)"

case "$status" in
  202) ;;
  401 | 403)
    die "the Api at $API_URL rejected the admin token (HTTP $status). Check DEMO_ADMIN_TOKEN against .run/secrets.env."
    ;;
  404)
    die "no replay task '$TASK_ID'. The tasks are the files in evals/tasks/."
    ;;
  409)
    die "a replay is already running. Wait for it to finish, or run ./demo-reset.sh to cancel it."
    ;;
  000 | "")
    die "the Api is not reachable at $API_URL. Start it with ./dev.sh."
    ;;
  *)
    cat "$body_file" >&2
    printf '\n' >&2
    die "starting the replay failed with HTTP $status from $API_URL/api/v1/ops/agent/replay."
    ;;
esac

# json_field NAME: the first value of "NAME" in the response body, strings unquoted.
json_field() {
  sed -n "s/.*\"$1\":\"\\{0,1\\}\\([^\",}]*\\).*/\\1/p" "$body_file" | head -n 1
}

total="$(json_field steps)"
customer="$(json_field customerId)"
log "Replaying '$TASK_ID' for ${customer:-?} (${total:-?} tool calls, channel replay)."

last_step=-1
deadline=$((SECONDS + MAX_WAIT_SECONDS))
while true; do
  status="$(curl -sS -o "$body_file" -w '%{http_code}' \
    -H "Authorization: Bearer $DEMO_ADMIN_TOKEN" \
    -H "Accept: application/json" \
    "$API_URL/api/v1/agent/status" 2>/dev/null || true)"
  [[ "$status" == 200 ]] || die "the status route answered HTTP ${status:-000}; the Api may have stopped."

  if ! grep -q '"active":true' "$body_file"; then
    break
  fi
  step="$(json_field step)"
  if [[ -n "$step" && "$step" != "$last_step" ]]; then
    printf 'step %s of %s\n' "$step" "$total"
    last_step="$step"
  fi
  ((SECONDS < deadline)) || die "the replay did not finish within ${MAX_WAIT_SECONDS}s."
  sleep 0.3
done

printf 'step %s of %s\n' "$total" "$total"
printf 'Replay of %s finished. Open the storefront cart as the customer, or the Agent section of the ops page, to see the result.\n' "$TASK_ID"
