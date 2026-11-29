#!/usr/bin/env bash
# Runs every automated test suite: .NET (unit, integration, architecture), Angular and Rust.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

printf '\n\033[1;34m==> Validador de mensagens de commit\033[0m\n'
"$ROOT/scripts/tests/check-commit-message.test.sh"

printf '\n\033[1;34m==> Testes .NET\033[0m\n'
dotnet test --solution "$ROOT/PlayStationHub.slnx"

printf '\n\033[1;34m==> Testes Angular\033[0m\n'
(cd "$ROOT/src/frontend/playstation-hub-ui" && npm test)

if command -v cargo >/dev/null 2>&1; then
  printf '\n\033[1;34m==> Testes Rust (desktop)\033[0m\n'
  (cd "$ROOT/src/desktop/src-tauri" && cargo test)
else
  echo "cargo não encontrado; testes do desktop ignorados."
fi
