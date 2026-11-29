#!/usr/bin/env bash
# Tests for scripts/check-commit-message.sh.
set -uo pipefail

CHECK="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/check-commit-message.sh"
TMP="$(mktemp)"
trap 'rm -f "$TMP" "$TMP.err"' EXIT
failures=0

expect() {
  local expected="$1" message="$2"
  printf '%b' "$message" > "$TMP"
  if "$CHECK" "$TMP" 2>"$TMP.err"; then actual=accept; else actual=reject; fi
  # A rejection must come from the validator's own explanation, never from a script error.
  if [[ "$actual" == reject ]] && ! grep -q "Conventional Commits" "$TMP.err"; then
    echo "FALHOU: rejeição sem mensagem do validador: $(cat "$TMP.err")"
    failures=$((failures + 1))
  fi
  if [[ "$actual" != "$expected" ]]; then
    echo "FALHOU: esperado $expected para: $(printf '%b' "$message" | head -1)"
    failures=$((failures + 1))
  fi
}

expect accept 'feat: adiciona descoberta do console'
expect accept 'feat(console): adiciona descoberta do console'
expect accept 'fix(remote-play)!: corrige encerramento da sessão'
expect accept 'chore(deps/nuget): atualiza EF Core'
expect accept 'docs: explica HTTPS\n\nCorpo com detalhes.\n\nRefs: #12'
expect accept '\n\nfeat: aceita linhas em branco iniciais'
expect accept 'feat: ignora comentários\n# Please enter the commit message'
expect accept 'Merge branch '"'"'main'"'"' into feat/x'
expect accept 'Revert "feat: algo"'
expect accept 'fixup! feat: algo'

expect reject ''
expect reject '# só comentário'
expect reject 'adiciona descoberta do console'
expect reject 'Feat: tipo com maiúscula'
expect reject 'feature: tipo inválido'
expect reject 'feat:sem espaço'
expect reject 'feat(Console): escopo com maiúscula'
expect reject 'feat(): escopo vazio'
expect reject 'feat: termina com ponto.'
expect reject 'feat: '
expect reject 'feat: cabeçalho\ncorpo sem linha em branco'
expect reject "feat: $(printf 'x%.0s' {1..100})"

if [[ $failures -gt 0 ]]; then
  echo "$failures caso(s) falharam."
  exit 1
fi
echo "check-commit-message: todos os casos passaram."
