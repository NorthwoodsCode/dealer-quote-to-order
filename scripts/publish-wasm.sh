#!/usr/bin/env bash
# Publishes src/Domain.Wasm and copies its _framework folder into web/public/_framework, where the
# preview build serves it. Idempotent and install-free; Linux only. Compressed twins are skipped.
set -euo pipefail

# shellcheck source=scripts/lib/toolchain.sh
. "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib/toolchain.sh"
cd "$REPO_ROOT"

dotnet publish src/Domain.Wasm -c Release --nologo -v quiet

PUBLISHED="src/Domain.Wasm/bin/Release/net10.0/publish/wwwroot/_framework"
TARGET="web/public/_framework"
[[ -d "$PUBLISHED" ]] || die "publish produced no $PUBLISHED"

rm -rf "$TARGET"
mkdir -p "$TARGET"
find "$PUBLISHED" -type f ! -name '*.br' ! -name '*.gz' -printf '%P\n' | while IFS= read -r file; do
  mkdir -p "$TARGET/$(dirname "$file")"
  cp "$PUBLISHED/$file" "$TARGET/$file"
done

count="$(find "$TARGET" -type f | wc -l)"
bytes="$(find "$TARGET" -type f -printf '%s\n' | awk '{ total += $1 } END { print total + 0 }')"
log "Copied $count files ($bytes bytes) to $TARGET"
