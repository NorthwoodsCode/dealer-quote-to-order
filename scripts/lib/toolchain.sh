#!/usr/bin/env bash
# Install-free toolchain guard, sourced by the repository scripts.
#
# Resolves REPO_ROOT, puts ~/.dotnet and the nvm-selected Node on PATH when
# they exist, and stops with a clear message when the .NET SDK or Node major
# version does not match global.json or .nvmrc. It never installs anything and
# prints nothing on success.
#
# Set TOOLCHAIN_HELPERS_ONLY=1 before sourcing to get REPO_ROOT and the helper
# functions without the dotnet and node checks.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export REPO_ROOT

log() { printf '%s\n' "$*" >&2; }
warn() { printf 'warning: %s\n' "$*" >&2; }
die() {
  printf 'error: %s\n' "$*" >&2
  exit 1
}
require_cmd() {
  command -v "$1" >/dev/null 2>&1 || die "required command not found on PATH: $1"
}

toolchain_use_dotnet() {
  if [[ -x "$HOME/.dotnet/dotnet" ]]; then
    export DOTNET_ROOT="$HOME/.dotnet"
    export PATH="$HOME/.dotnet:$PATH"
  fi
  export DOTNET_CLI_TELEMETRY_OPTOUT=1
  export DOTNET_NOLOGO=1

  local expected expected_major found found_major install_hint
  expected="$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$REPO_ROOT/global.json" | head -n 1)"
  [[ -n "$expected" ]] || die "could not read sdk.version from $REPO_ROOT/global.json"
  expected_major="${expected%%.*}"

  install_hint="install the matching SDK into ~/.dotnet with Microsoft's dotnet-install script (dotnet-install.sh --channel ${expected_major}.0 --install-dir ~/.dotnet)"
  command -v dotnet >/dev/null 2>&1 ||
    die "dotnet was not found. Expected SDK $expected (major $expected_major); $install_hint."
  found="$(dotnet --version 2>/dev/null | head -n 1 || true)"
  found_major="${found%%.*}"
  [[ "$found_major" == "$expected_major" ]] ||
    die "wrong .NET SDK major version: expected $expected (major $expected_major), found '${found:-none}'; $install_hint."
}

toolchain_use_node() {
  local expected expected_major nvm_dir found found_major hint selected_node
  expected="$(tr -d '[:space:]' <"$REPO_ROOT/.nvmrc")"
  expected="${expected#v}"
  expected_major="${expected%%.*}"

  nvm_dir="${NVM_DIR:-$HOME/.nvm}"
  if [[ -s "$nvm_dir/nvm.sh" ]]; then
    export NVM_DIR="$nvm_dir"
    # "npm --prefix <dir> run ..." exports npm_config_prefix to the scripts it starts, and nvm
    # refuses to switch versions while it is set (Playwright starts dev.sh that way). The
    # variable means nothing to these scripts, so drop it before nvm sees it.
    unset npm_config_prefix
    # nvm.sh is not written for nounset or errexit, so relax both around it.
    set +eu
    # shellcheck disable=SC1091
    . "$NVM_DIR/nvm.sh" --no-use >/dev/null 2>&1
    pushd "$REPO_ROOT" >/dev/null
    nvm use --silent >/dev/null 2>&1
    # nvm leaves an nvm entry that is already on PATH where it is, so a stale node earlier on
    # PATH (a symlink in ~/.local/bin, say) would still win. Resolve the .nvmrc version to its
    # node binary (not "current", which nvm reads from whatever node answers) and put it first.
    selected_node="$(nvm which "$expected" 2>/dev/null || true)"
    popd >/dev/null
    set -eu
    if [[ -n "$selected_node" && -x "$selected_node" ]]; then
      export PATH="$(dirname "$selected_node"):$PATH"
    fi
    hint="run: nvm install $expected_major"
  else
    hint="install Node $expected_major LTS (nvm is not available)"
  fi

  command -v node >/dev/null 2>&1 ||
    die "node was not found. Expected Node $expected_major (from .nvmrc); $hint."
  found="$(node --version | head -n 1)"
  found_major="${found#v}"
  found_major="${found_major%%.*}"
  [[ "$found_major" == "$expected_major" ]] ||
    die "wrong Node major version: expected $expected_major (from .nvmrc), found $found; $hint."
}

if [[ "${TOOLCHAIN_HELPERS_ONLY:-0}" != "1" ]]; then
  toolchain_use_dotnet
  toolchain_use_node
fi
