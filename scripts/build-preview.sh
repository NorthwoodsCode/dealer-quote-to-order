#!/usr/bin/env bash
# Build the browser-only preview: publish Domain.Wasm (scripts/publish-wasm.sh copies its
# _framework folder into web/public/_framework), then run the preview build into web/dist.
# Set VITE_BASE_PATH, VITE_COMMIT and VITE_BUILD_DATE in the environment to override the defaults.
set -euo pipefail

# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib/toolchain.sh"
cd "$REPO_ROOT"

log "==> publish Domain.Wasm"
"$REPO_ROOT/scripts/publish-wasm.sh"

log "==> web build:preview"
npm --prefix web run build:preview

log "Preview built in web/dist. Serve it with: npm --prefix web run preview:serve"
