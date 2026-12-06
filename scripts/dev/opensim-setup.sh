#!/usr/bin/env bash
# ============================================================================
# OpenSimulator 0.9.3.0 yerel test grid'i — köksüz (sudo'suz) kurulum (Faz 03)
# ============================================================================
# Sandbox ortamında gerçek OpenSimulator standalone kurar ve çalışır halde
# bırakır. Tüm bileşenler kullanıcı dizinlerine iner; sistem değişikliği yoktur.
#
# Kullanım:
#   bash scripts/dev/opensim-setup.sh            # kurulum (idempotent) + başlatma
#   bash scripts/dev/opensim-setup.sh status     # grid durumu
#   bash scripts/dev/opensim-setup.sh stop        # grid'i durdur
#
# Kurulum sonrası:
#   Login URI : http://127.0.0.1:9000/   (region: TestDunya, 256x256, 1000x1000)
#   Kullanıcı : Test Bir / test1234  ve  Iki Kisilik / test1234
#   (scripts/dev/opensim-create-user.py ile yeni kullanıcı eklenebilir)
#
# Teknik notlar (2026-12-05 sandbox deneyiminden):
#   - OpenSim 0.9.3.0 resmi dağıtımı net8.0 hedefler → .NET 8 runtime gerekir
#     (sandbox .NET 10 SDK'ya sahip; 8'i rootless dotnet-install.sh ile kurarız).
#   - System.Drawing (VectorRenderModule) libgdiplus ister → Debian 13 deb'inden
#     köksüz çıkarılır, LD_LIBRARY_PATH ile verilir.
#   - Etkileşimli konsol TTY imleç sorguları gönderir (script komutlarıyla
#     çöker); `-console=basic` düz stdin okur → FIFO ile komut gönderilir.
#   - TAZE DB'de eşzamanlı servis migration'ları yarışır ("no such table: users"
#     — OpenSim'in kendi mesajına göre ilk çalıştırmada güvenle yok sayılır);
#     ikinci açılış temiz kalkar. İlk açılışta estate sihirbazı varsayılanlarla
#     (Test User / test / TestDunya estate) yanıtlanır.
# ============================================================================
set -euo pipefail

OPENSIM_ROOT=/tmp/opensim
OPENSIM_DIR=$OPENSIM_ROOT/opensim-0.9.3.0
BIN=$OPENSIM_DIR/bin
DOTNET8=/tmp/dotnet8
GDIPLUS=/tmp/gdiplus/extracted/usr/lib
FIFO=/tmp/osim.in
LOG=/tmp/osim.log

say() { printf '\n==> %s\n' "$*"; }
fail() { printf 'HATA: %s\n' "$*" >&2; exit 1; }

ensure_dotnet8() {
  if [ ! -x "$DOTNET8/dotnet" ]; then
    say ".NET 8 runtime kuruluyor (resmi dotnet-install.sh, köksüz)…"
    curl -sL --max-time 120 -o /tmp/dotnet-install.sh \
      "https://dotnet.microsoft.com/download/dotnet/scripts/v1/dotnet-install.sh" \
      || curl -sL --max-time 120 -o /tmp/dotnet-install.sh \
        "https://raw.githubusercontent.com/dotnet/install-scripts/main/dotnet-install.sh"
    bash /tmp/dotnet-install.sh --runtime dotnet --channel 8.0 --install-dir "$DOTNET8" --no-path
  fi
  "$DOTNET8/dotnet" --list-runtimes | grep -q "Microsoft.NETCore.App 8" || fail ".NET 8 runtime kurulamadı"
}

ensure_gdiplus() {
  # Debian 13 (sandbox) üzerinde doğrulandı; bağımlılıklar (cairo, libexif,
  # libgif, libjpeg, libpng16, fontconfig, freetype, glib, X11) sistemde mevcut.
  if [ ! -e "$GDIPLUS/libgdiplus.so.0" ]; then
    say "libgdiplus kuruluyor (Debian 13 deb'inden köksüz çıkarım)…"
    mkdir -p /tmp/gdiplus && cd /tmp/gdiplus
    curl -sL --max-time 120 -o libgdiplus.deb \
      "http://deb.debian.org/debian/pool/main/libg/libgdiplus/libgdiplus_6.1+dfsg-1+b1_amd64.deb"
    dpkg-deb -x libgdiplus.deb /tmp/gdiplus/extracted 2>/dev/null \
      || { ar x libgdiplus.deb && mkdir -p extracted && tar -xf data.tar.* -C extracted/; }
  fi
}

ensure_opensim() {
  if [ ! -d "$BIN" ]; then
    say "OpenSimulator 0.9.3.0 resmi dağıtımı indiriliyor (opensimulator.org/dist)…"
    mkdir -p "$OPENSIM_ROOT" && cd "$OPENSIM_ROOT"
    curl -sL --max-time 500 -o opensim-0.9.3.0.tar.gz \
      "http://opensimulator.org/dist/opensim-0.9.3.0.tar.gz"
    tar -xzf opensim-0.9.3.0.tar.gz
  fi
  [ -f "$BIN/OpenSim.dll" ] || fail "OpenSim dağıtımı açılamadı"
}

ensure_region_config() {
  if [ ! -f "$BIN/Regions/Regions.ini" ]; then
    say "Test region yapılandırması yazılıyor (TestDunya, 256x256 @ 1000,1000)…"
    cat > "$BIN/Regions/Regions.ini" <<'EOF'
;; Faz 03 test region'ı — sandbox OpenSimulator standalone (scripts/dev/opensim-setup.sh)
[TestDunya]
RegionUUID = 6f2a4a70-1111-4c11-9e20-7a1b2c3d4e5f
Location = 1000,1000
InternalAddress = 0.0.0.0
InternalPort = 9000
AllowAlternatePorts = False
ExternalHostName = 127.0.0.1
SizeX = 256
SizeY = 256
SizeZ = 256
MaxPrims = 15000
MaxAgents = 100
EOF
  fi
}

port_open() {
  python3 - <<'PY'
import socket, sys
s = socket.socket(); s.settimeout(2)
try:
    s.connect(("127.0.0.1", 9000)); sys.exit(0)
except Exception:
    sys.exit(1)
finally:
    s.close()
PY
}

start_sim() {
  rm -f "$FIFO" "$LOG" && mkfifo "$FIFO"
  # Kalıcı yazar: FIFO'ya yazar bağlı değilken tail okuma tarafını açamaz,
  # dotnet hiç başlamaz (temiz açılışta görüldü — Faz 12 düzeltmesi). Uzun bir
  # sleep süreci yazıcı ucunu açık tutar; komutlar yine FIFO'ya yazılır.
  (sleep 100000 > "$FIFO" 2>/dev/null &)
  sleep 0.3
  (LD_LIBRARY_PATH="$GDIPLUS" tail -f "$FIFO" \
    | LD_LIBRARY_PATH="$GDIPLUS" "$DOTNET8/dotnet" "$BIN/OpenSim.dll" -console=basic \
      > "$LOG" 2>&1 &)
}

stop_sim() {
  if port_open; then
    say "Grid düzgünce kapatılıyor…"
    echo "shutdown" > "$FIFO" 2>/dev/null || true
    for _ in $(seq 1 30); do port_open || break; sleep 1; done
  fi
  for pid in $(pgrep -f "OpenSim.dll" || true); do kill "$pid" 2>/dev/null || true; done
  pkill -f "tail -f $FIFO" 2>/dev/null || true
  sleep 1
}

wait_for_logins() {
  for _ in $(seq 1 120); do
    grep -aq "LOGINS ENABLED" "$LOG" 2>/dev/null && port_open && return 0
    sleep 2
  done
  return 1
}

cmd_setup() {
  ensure_dotnet8
  ensure_gdiplus
  ensure_opensim
  ensure_region_config
  stop_sim

  if [ ! -f "$BIN/userprofiles.db" ]; then
    say "İLK açılış (taze DB): migration'lar + estate varsayılanları (Test User / test)…"
    say "  (Eşzamanlı migration yarışması birinci açılışta normaldir; ikinci açılış temizdir.)"
    start_sim
    printf '\n\n\n\n\n\n\n\n' > "$FIFO"   # estate sihirbazı: varsayılanlar (enter'lar)
    for _ in $(seq 1 90); do
      grep -aq "LOGINS ENABLED" "$LOG" 2>/dev/null && break
      port_open || break                    # beklenmedik çıkarsa ikinci denemeye geç
      sleep 2
    done
    stop_sim
  fi

  say "Grid başlatılıyor (temiz açılış)…"
  start_sim
  wait_for_logins || { tail -30 "$LOG"; fail "Grid açılmadı (log: $LOG)"; }
  say "Grid hazır: login URI http://127.0.0.1:9000/ | region TestDunya"

  users_missing=0
  python3 - <<'PY' || users_missing=1
import sqlite3
db = sqlite3.connect("/tmp/opensim/opensim-0.9.3.0/bin/userprofiles.db")
rows = {f"{a} {b}" for a, b in db.execute("SELECT FirstName, LastName FROM UserAccounts")}
missing = [u for u in ("Test Bir", "Iki Kisilik") if u not in rows]
raise SystemExit(1 if missing else 0)
PY
  if [ "$users_missing" -ne 0 ]; then
    say "Test avatarları oluşturuluyor (Test Bir / Iki Kisilik, parola test1234)…"
    python3 "$(dirname "$0")/opensim-create-user.py" Test Bir test1234
    python3 "$(dirname "$0")/opensim-create-user.py" Iki Kisilik test1234
  else
    say "Test avatarları zaten mevcut."
  fi

  cat <<'EOF'

OpenSimulator 0.9.3.0 standalone HAZIR (gerçek grid):
  Login URI : http://127.0.0.1:9000/
  Region    : TestDunya (256x256, 1000x1000)
  Kullanıcı : "Test Bir" / test1234  |  "Iki Kisilik" / test1234
  Log       : /tmp/osim.log   | Konsol: echo "komut" > /tmp/osim.in

Gateway'i gerçek grid'e bağlamak için (appsettings.Development.json hazır):
  TEST_GRID_LOGIN_URI='http://127.0.0.1:9000/' TEST_GRID_FIRST='Test' \
  TEST_GRID_LAST='Bir' TEST_GRID_PASSWORD='test1234' \
  dotnet test tests/gateway --filter GridLoginIntegration
EOF
}

case "${1:-setup}" in
  setup)  cmd_setup ;;
  stop)  stop_sim; say "Grid durduruldu." ;;
  status)
    if port_open; then echo "ÇALIŞIYOR — http://127.0.0.1:9000/ (log: $LOG)"; else echo "DURDURULDU"; fi ;;
  reset-positions)
    # Test avatarlarını spawn çevresine döndür (hareket testleri avatarı +X yönünde
    # sürükler; bölge kenarına (x≈256) yapışınca hareket ölçümü duvara karşı sürünme
    # olur — GridEventBridgeIntegrationTests belgelenmiş ön koşulu).
    if [ ! -f "$OPENSIM_DIR/bin/griduser.db" ]; then
      fail "griduser.db yok — önce: bash scripts/dev/opensim-setup.sh"
    fi
    # SIRA KRİTİK: önce açık oturumlar atılır — kick, kapanan avatarın GÜNCEL konumunu
    # GridUser'a geri yazar; DB güncellemesi bundan SONRA yapılmalı (yoksa ezilir).
    if port_open; then
      echo "kick user Test Bir" > "$FIFO" 2>/dev/null || true
      echo "kick user Iki Kisilik" > "$FIFO" 2>/dev/null || true
      # SIZAN OTURUM UYARISI: kapanan oturum GÜNCEL konumu GridUser'a geri yazar;
      # beklenmezse DB güncellemesi ezilir (bulgu). Yazımın tamamlanması beklenir.
      sleep 12
    fi
    python3 - <<'PY'
import sqlite3
db = sqlite3.connect("/tmp/opensim/opensim-0.9.3.0/bin/griduser.db")
# A (Test Bir) 120,128'e BATIYA bakar (hareket testleri +X yönünde sürükler; batıya
# bakış sürüklenmeyi dengeler); B (Iki Kisilik) 136,128'de spawn yakını.
db.execute("UPDATE GridUser SET LastPosition='<120, 128, 30>', LastLookAt='<-0.999, 0.042, 0>' WHERE UserID LIKE '1d5f67b7%'")
db.execute("UPDATE GridUser SET LastPosition='<136, 128, 30>', LastLookAt='<0.999, 0.042, 0>' WHERE UserID LIKE 'e6762a02%'")
db.commit()
print("  GridUser konumları sıfırlandı: Test Bir <120,128,30> batıya bakar | Iki Kisilik <136,128,30>")
PY
    say "Avatar konumları sıfırlandı (sonraki login geçerli)." ;;
  *) fail "Bilinmeyen komut: $1 (setup | stop | status | reset-positions)" ;;
esac
