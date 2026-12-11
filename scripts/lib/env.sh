#!/usr/bin/env bash
# Shared environment loading for dev.sh and demo-reset.sh. Requires
# scripts/lib/toolchain.sh to be sourced first (REPO_ROOT, die).
set -euo pipefail

# load_env_file FILE: export KEY=VALUE lines from FILE. Comments and blank
# lines are ignored, one pair of surrounding quotes is stripped, and a
# variable that is already set to a non-empty value in the environment wins.
load_env_file() {
  local file="$1" line key value
  [[ -f "$file" ]] || return 0
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    [[ "$line" =~ ^[[:space:]]*([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]] || continue
    key="${BASH_REMATCH[1]}"
    value="${BASH_REMATCH[2]}"
    if [[ "$value" =~ ^\"(.*)\"$ || "$value" =~ ^\'(.*)\'$ ]]; then
      value="${BASH_REMATCH[1]}"
    fi
    if [[ -z "${!key:-}" ]]; then
      export "$key=$value"
    fi
  done <"$file"
}

# load_demo_env: .env, then .run/secrets.env, then the URL defaults.
load_demo_env() {
  load_env_file "$REPO_ROOT/.env"
  load_env_file "$REPO_ROOT/.run/secrets.env"
  export API_URL="${API_URL:-http://localhost:5080}"
  export MOCKERP_URL="${MOCKERP_URL:-http://localhost:5090}"
  export WEB_URL="${WEB_URL:-http://localhost:5173}"
}
