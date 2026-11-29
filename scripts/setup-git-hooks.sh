#!/usr/bin/env bash
# Points git to the versioned hooks in .githooks (run once per clone).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
git -C "$ROOT" config core.hooksPath .githooks
chmod +x "$ROOT"/.githooks/* "$ROOT/scripts/check-commit-message.sh"
echo "Hooks do git ativados: mensagens de commit serão validadas (Conventional Commits)."
