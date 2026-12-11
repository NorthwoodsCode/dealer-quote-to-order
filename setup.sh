#!/usr/bin/env bash
# One-time network step: restore .NET tools, NuGet packages and npm packages.
# The Playwright Chromium download (tests/e2e) is the one browser download and
# happens here only. The WebAssembly workload is installed by the milestone
# that needs it.
set -euo pipefail

# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scripts/lib/toolchain.sh"
cd "$REPO_ROOT"

log "dotnet $(dotnet --version)"
log "node $(node --version)"

dotnet tool restore
dotnet restore DealerQuoteToOrder.slnx

if [[ -f web/package-lock.json ]]; then
  npm ci --prefix web
else
  die "web/package-lock.json is missing: the web app is not part of this checkout."
fi

if [[ -f tests/e2e/package-lock.json ]]; then
  npm ci --prefix tests/e2e
  npx --prefix tests/e2e playwright install chromium
fi

log "Setup complete."
log "Next: run ./dev.sh to start the storefront, Api and MockErp."
