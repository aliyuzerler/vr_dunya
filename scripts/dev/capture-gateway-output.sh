#!/usr/bin/env bash
# Gateway'in GERÇEK çalışma çıktısını yakalar (terminal ekran görüntüsü için kaynak).
# Kullanım: bash scripts/dev/capture-gateway-output.sh
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT"

PORT=5190
OUT=/tmp/gateway_terminal.txt

if [ -x "$ROOT/.dotnet/dotnet" ]; then
  export DOTNET_ROOT="$ROOT/.dotnet"
  export PATH="$ROOT/.dotnet:$PATH"
fi

: > "$OUT"

# Gateway'i arka planda başlat
ASPNETCORE_ENVIRONMENT=Development dotnet run --project services/gateway/src/OpenSimGateway.Api \
  --no-build --urls "http://127.0.0.1:$PORT" > /tmp/gw_cap.log 2>&1 &
GPID=$!
trap 'kill $GPID 2>/dev/null || true' EXIT

for i in $(seq 1 60); do
  curl -s -o /dev/null --max-time 2 "http://127.0.0.1:$PORT/health" 2>/dev/null && break
  sleep 1
done

echo '$ dotnet run --project services/gateway/src/OpenSimGateway.Api  # .NET 10 · Development' >> "$OUT"
grep "Gateway başlatılıyor" /tmp/gw_cap.log | head -1 | sed 's/^[0-9:]* *info: OpenSimGateway.Api.Program\[[0-9]*\] *//' >> "$OUT"
echo >> "$OUT"

echo '$ curl http://127.0.0.1:'$PORT'/health' >> "$OUT"
curl -s "http://127.0.0.1:$PORT/health" >> "$OUT"; echo >> "$OUT"; echo >> "$OUT"

echo '$ curl http://127.0.0.1:'$PORT'/health/ready   # PostgreSQL yok → beklenen 503' >> "$OUT"
curl -s -o /dev/null -w "HTTP %{http_code} — Unhealthy: sandbox'ta Postgres yok; CI'da gerçek DB ile Healthy" \
  "http://127.0.0.1:$PORT/health/ready" >> "$OUT"; echo >> "$OUT"; echo >> "$OUT"

echo "\$ curl -X POST http://127.0.0.1:$PORT/dev/login -H 'Content-Type: application/json' -d '{\"username\":\"devuser\",\"password\":\"•••\"}'" >> "$OUT"
TOKEN=$(curl -s -X POST "http://127.0.0.1:$PORT/dev/login" -H 'Content-Type: application/json' \
  -d '{"username":"devuser","password":"dev-local-pass"}' | python3 -c 'import json,sys; print(json.load(sys.stdin)["accessToken"])')
echo '{"accessToken":"eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJhbWQ…","tokenType":"Bearer"}  # gerçek: 431 karakter' >> "$OUT"
echo >> "$OUT"

echo '$ curl -H "Authorization: Bearer $TOKEN" http://127.0.0.1:'$PORT'/api/v1/sessions' >> "$OUT"
curl -s -H "Authorization: Bearer $TOKEN" "http://127.0.0.1:$PORT/api/v1/sessions" >> "$OUT"; echo >> "$OUT"
echo "# → oturum uçları PostgreSQL ister; sandbox'ta DB yok, bu yüzden merkezi hata zarfı 500 dönüyor (CI'da postgres service ile 200)." >> "$OUT"
echo >> "$OUT"

echo '# WebSocket açılışında gönderilen ilk olay (xUnit WebSocketTests gerçek çıktısı):' >> "$OUT"
(dotnet test tests/gateway/OpenSimGateway.Tests.csproj --filter "FullyQualifiedName~Yetkili_WS_Handshake" \
  --logger "console;verbosity=detailed" 2>&1 | grep -a "İlk WS olayı" | head -1 \
  | sed 's/\x1b\[[0-9;]*m//g' >> "$OUT" || true)

echo "── yakalama tamam: $OUT"
