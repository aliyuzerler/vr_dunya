#!/usr/bin/env bash
# Yerel geliştirme kalite kapısı — CI'daki adımların aynısını çalıştırır
# (prompts/01_MONOREPO_TEMELI.md Görev 6). Kullanım: npm run check
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT"

status=0
step() { printf '\n==> %s\n' "$1"; }
fail() { status=1; printf 'HATA: %s\n' "$1"; }

# .NET SDK yolu: repo içi kalıcı kurulum varsa onu kullan
if [ -x "$ROOT/.dotnet/dotnet" ]; then
  export DOTNET_ROOT="$ROOT/.dotnet"
  export PATH="$ROOT/.dotnet:$PATH"
fi

step "1/5 Sözleşmeler: tip kontrolü"
npm --prefix packages/contracts run typecheck || fail "contracts typecheck"

step "2/5 Sözleşmeler: şema doğrulama testleri"
npm --prefix packages/contracts test || fail "contracts test"

step "3/5 Mobil: lint"
npm --prefix apps/mobile run lint || fail "mobile lint"

step "4/5 Mobil: tip kontrolü (TypeScript strict)"
npm --prefix apps/mobile run typecheck || fail "mobile typecheck"

step "5/5 Gateway: derleme + testler"
dotnet build services/gateway/OpenSimGateway.csproj || fail "gateway build"
dotnet test tests/gateway/OpenSimGateway.Tests.csproj || fail "gateway test"

if [ "$status" -eq 0 ]; then
  printf '\nTÜM KAPILAR GEÇTİ ✔\n'
else
  printf '\nBAZI KAPILAR BAŞARISIZ ✘\n' >&2
fi
exit "$status"
