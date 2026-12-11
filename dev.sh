#!/usr/bin/env bash
# Start MockErp, Api and the web app, wait until they answer, print the URLs
# and the demo admin token, then stay in the foreground until Ctrl+C.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/lib/toolchain.sh
. "$SCRIPT_DIR/scripts/lib/toolchain.sh"
# shellcheck source=scripts/lib/env.sh
. "$SCRIPT_DIR/scripts/lib/env.sh"
cd "$REPO_ROOT"

RUN_DIR="$REPO_ROOT/.run"
LOG_DIR="$RUN_DIR/logs"
SECRETS_FILE="$RUN_DIR/secrets.env"
WAIT_SECONDS=45

load_env_file "$REPO_ROOT/.env"
export API_URL="${API_URL:-http://localhost:5080}"
export MOCKERP_URL="${MOCKERP_URL:-http://localhost:5090}"
export WEB_URL="${WEB_URL:-http://localhost:5173}"

hex48() { od -An -N24 -tx1 /dev/urandom | tr -d ' \n'; }

mkdir -p "$RUN_DIR" "$LOG_DIR"
chmod 700 "$RUN_DIR"
if [[ ! -f "$SECRETS_FILE" ]]; then
  (
    umask 077
    {
      printf 'DEMO_ADMIN_TOKEN=%s\n' "$(hex48)"
      printf 'MOCKERP_CLIENT_ID=%s\n' "northwoods-storefront"
      printf 'MOCKERP_CLIENT_SECRET=%s\n' "$(hex48)"
      printf 'MOCKERP_SERVICE_USER=%s\n' "svc-storefront"
      printf 'MOCKERP_SERVICE_PASSWORD=%s\n' "$(hex48)"
      printf 'ERP_EVENTS_SECRET=%s\n' "$(hex48)"
    } >"$SECRETS_FILE"
  )
  chmod 600 "$SECRETS_FILE"
  log "Generated demo credentials into .run/secrets.env"
fi
if ! grep -q '^ERP_EVENTS_SECRET=' "$SECRETS_FILE"; then
  (
    umask 077
    printf 'ERP_EVENTS_SECRET=%s\n' "$(hex48)" >>"$SECRETS_FILE"
  )
  log "Added ERP_EVENTS_SECRET to .run/secrets.env"
fi
load_env_file "$SECRETS_FILE"
export DEMO_ADMIN_TOKEN MOCKERP_CLIENT_ID MOCKERP_CLIENT_SECRET MOCKERP_SERVICE_USER MOCKERP_SERVICE_PASSWORD ERP_EVENTS_SECRET

# One inbox and one outbox folder per trading partner profile; the Api watches the inboxes.
export EDI_ROOT="${EDI_ROOT:-$REPO_ROOT/edi}"
for profile in "$EDI_ROOT"/partners/*.json; do
  [[ -e "$profile" ]] || continue
  partner="$(basename "$profile" .json)"
  mkdir -p "$EDI_ROOT/inbox/$partner" "$EDI_ROOT/outbox/$partner"
done

url_port() {
  local rest="${1#*://}"
  rest="${rest%%/*}"
  if [[ "$rest" == *:* ]]; then printf '%s' "${rest##*:}"; else printf '80'; fi
}

port_in_use() {
  local port="$1"
  if command -v ss >/dev/null 2>&1; then
    [[ -n "$(ss -H -ltn "sport = :$port" 2>/dev/null)" ]]
  elif command -v lsof >/dev/null 2>&1; then
    lsof -iTCP:"$port" -sTCP:LISTEN -t >/dev/null 2>&1
  else
    (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null
  fi
}

for pair in "MockErp:$MOCKERP_URL" "Api:$API_URL" "web:$WEB_URL"; do
  port="$(url_port "${pair#*:}")"
  if port_in_use "$port"; then
    die "port $port is already in use (needed by ${pair%%:*}); stop the process using it and try again."
  fi
done

PIDS=()
NAMES=()
CLEANED=0

stop_children() {
  [[ "$CLEANED" == 1 ]] && return 0
  CLEANED=1
  trap '' INT TERM
  local pid i
  for pid in "${PIDS[@]}"; do
    kill -TERM -- "-$pid" 2>/dev/null || true
  done
  for i in 1 2 3 4 5 6 7 8 9 10; do
    local alive=0
    for pid in "${PIDS[@]}"; do
      if kill -0 -- "-$pid" 2>/dev/null; then alive=1; fi
    done
    [[ "$alive" == 0 ]] && break
    sleep 0.5
  done
  for pid in "${PIDS[@]}"; do
    kill -KILL -- "-$pid" 2>/dev/null || true
  done
  wait 2>/dev/null || true
}
trap stop_children EXIT
trap 'exit 0' INT TERM

start_child() {
  local name="$1"
  shift
  setsid "$@" >>"$LOG_DIR/$name.log" 2>&1 &
  PIDS+=("$!")
  NAMES+=("$name")
}

check_children_alive() {
  local i
  for i in "${!PIDS[@]}"; do
    if ! kill -0 "${PIDS[$i]}" 2>/dev/null; then
      die "${NAMES[$i]} exited during startup; see .run/logs/${NAMES[$i]}.log"
    fi
  done
}

wait_for() {
  local label="$1" logname="$2" deadline=$((SECONDS + WAIT_SECONDS))
  shift 2
  until "$@" >/dev/null 2>&1; do
    check_children_alive
    if ((SECONDS >= deadline)); then
      die "$label did not become ready within ${WAIT_SECONDS}s; see .run/logs/$logname.log"
    fi
    sleep 0.5
  done
}

dotnet build DealerQuoteToOrder.slnx --nologo -v q

start_child mockerp env \
  ASPNETCORE_URLS="$MOCKERP_URL" ASPNETCORE_ENVIRONMENT=Development \
  API_URL="$API_URL" ERP_EVENTS_SECRET="$ERP_EVENTS_SECRET" \
  dotnet run --no-build --project src/MockErp

start_child api env \
  ASPNETCORE_URLS="$API_URL" ASPNETCORE_ENVIRONMENT=Development \
  DATABASE_PATH="$RUN_DIR/northwoods.db" \
  ERP_EVENTS_SECRET="$ERP_EVENTS_SECRET" EDI_ROOT="$EDI_ROOT" \
  dotnet run --no-build --project src/Api

start_child web env VITE_API_PROXY_TARGET="$API_URL" \
  npm --prefix web run dev

wait_for "MockErp" mockerp curl -fsS --max-time 2 "$MOCKERP_URL/health"
wait_for "Api" api curl -fsS --max-time 2 "$API_URL/health"
wait_for "web" web curl -s --max-time 2 -o /dev/null "$WEB_URL"

print_dealer_tokens() {
  local body line id name token first_token=""
  body="$(curl -fsS --max-time 5 -H "Authorization: Bearer $DEMO_ADMIN_TOKEN" -H "Accept: application/json" \
    "$API_URL/api/v1/ops/agent/tokens" 2>/dev/null)" || {
    warn "could not read the dealer tokens from $API_URL/api/v1/ops/agent/tokens"
    return 0
  }
  printf '\n  Dealer tokens (for the MCP server; derived from the admin token, never written to disk)\n'
  while IFS= read -r line || [[ -n "$line" ]]; do
    id="$(printf '%s' "$line" | sed -n 's/.*"customerId":"\([^"]*\)".*/\1/p')"
    name="$(printf '%s' "$line" | sed -n 's/.*"customerName":"\([^"]*\)".*/\1/p')"
    token="$(printf '%s' "$line" | sed -n 's/.*"token":"\([^"]*\)".*/\1/p')"
    [[ -n "$id" && -n "$token" ]] || continue
    printf '  %-11s %s  (%s)\n' "$id" "$token" "$name"
    if [[ "$id" == "HOMETOWN" || -z "$first_token" ]]; then first_token="$token"; fi
  done < <(printf '%s' "$body" | sed 's/},{/}\n{/g')
  [[ -n "$first_token" ]] || return 0
  printf '\n  MCP client configuration (stdio; the token below acts as Hometown Lumber):\n'
  printf '    {"mcpServers": {"northwoods-storefront": {\n'
  printf '      "command": "dotnet",\n'
  printf '      "args": ["run", "--project", "%s/src/McpServer"],\n' "$REPO_ROOT"
  printf '      "env": {"API_URL": "%s", "DEALER_TOKEN": "%s"}\n' "$API_URL" "$first_token"
  printf '    }}}\n'
}

printf '\n'
printf '  %-11s %s\n' "Storefront" "$WEB_URL"
printf '  %-11s %s\n' "Api" "$API_URL"
printf '  %-11s %s\n' "MockErp" "$MOCKERP_URL"
printf '  %-11s %s  (also in .run/secrets.env)\n' "Admin token" "$DEMO_ADMIN_TOKEN"
printf '  %-11s %s\n' "EDI inbox" "$EDI_ROOT/inbox/<partner>/"
printf '  %-11s %s\n' "EDI outbox" "$EDI_ROOT/outbox/<partner>/"
printf '  %-11s %s\n' "Logs" ".run/logs/"
print_dealer_tokens
printf '\nPress Ctrl+C to stop.\n'

while true; do
  wait -n || true
  check_children_alive
done
