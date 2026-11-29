#!/usr/bin/env bash
# Builds PlayStation Hub: Angular UI, self-contained backend and (optionally) the Tauri desktop package.
#
# Usage: scripts/build.sh [--skip-desktop] [--skip-frontend-if-built] [--rid linux-x64]
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RID="linux-x64"
SKIP_DESKTOP=false
SKIP_FRONTEND_IF_BUILT=false

while [[ $# -gt 0 ]]; do
  case "$1" in
    --skip-desktop) SKIP_DESKTOP=true ;;
    --skip-frontend-if-built) SKIP_FRONTEND_IF_BUILT=true ;;
    --rid) RID="$2"; shift ;;
    *) echo "Opção desconhecida: $1" >&2; exit 2 ;;
  esac
  shift
done

FRONTEND="$ROOT/src/frontend/playstation-hub-ui"
FRONTEND_DIST="$FRONTEND/dist/playstation-hub-ui/browser"
BACKEND_OUT="$ROOT/artifacts/backend/$RID"

step() { printf '\n\033[1;34m==> %s\033[0m\n' "$1"; }

if [[ "$SKIP_FRONTEND_IF_BUILT" == true && -f "$FRONTEND_DIST/index.html" ]]; then
  step "Interface Angular já compilada (use sem --skip-frontend-if-built para recompilar)"
else
  step "Compilando a interface Angular"
  (cd "$FRONTEND" && { [[ -d node_modules ]] || npm ci; } && npx ng build --configuration production)
fi

step "Publicando o backend autocontido ($RID)"
rm -rf "$BACKEND_OUT"
dotnet publish "$ROOT/src/backend/PlayStationHub.Api/PlayStationHub.Api.csproj" \
  --configuration Release \
  --runtime "$RID" \
  --self-contained true \
  --output "$BACKEND_OUT" \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=None \
  -p:GenerateDocumentationFile=false

step "Copiando a interface para o backend"
cp -r "$FRONTEND_DIST" "$BACKEND_OUT/wwwroot"

if [[ "$SKIP_DESKTOP" == false ]]; then
  step "Empacotando o aplicativo desktop (Tauri)"
  (cd "$ROOT/src/desktop" && { [[ -d node_modules ]] || npm ci; } && npx tauri build)
  echo "Pacotes gerados em: $ROOT/src/desktop/src-tauri/target/release/bundle"
fi

step "Concluído. Backend em: $BACKEND_OUT"
