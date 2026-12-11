#!/usr/bin/env bash
# Reset the demo data: POST /api/v1/ops/reset with the admin token.
set -euo pipefail

export TOOLCHAIN_HELPERS_ONLY=1
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/lib/toolchain.sh
. "$SCRIPT_DIR/scripts/lib/toolchain.sh"
# shellcheck source=scripts/lib/env.sh
. "$SCRIPT_DIR/scripts/lib/env.sh"
require_cmd curl

load_demo_env
[[ -n "${DEMO_ADMIN_TOKEN:-}" ]] ||
  die "DEMO_ADMIN_TOKEN is empty. Run ./dev.sh once to generate .run/secrets.env, or export the token."

body_file="$(mktemp)"
trap 'rm -f "$body_file"' EXIT

status="$(curl -sS -X POST -o "$body_file" -w '%{http_code}' \
  -H "Authorization: Bearer $DEMO_ADMIN_TOKEN" \
  -H "Accept: application/json" \
  "$API_URL/api/v1/ops/reset" 2>/dev/null || true)"

case "$status" in
  2??)
    cat "$body_file"
    printf '\n'
    ;;
  401 | 403)
    die "the Api at $API_URL rejected the admin token (HTTP $status). Check DEMO_ADMIN_TOKEN against .run/secrets.env."
    ;;
  000 | "")
    die "the Api is not reachable at $API_URL. Start it with ./dev.sh."
    ;;
  *)
    cat "$body_file" >&2
    printf '\n' >&2
    die "reset failed with HTTP $status from $API_URL/api/v1/ops/reset."
    ;;
esac
