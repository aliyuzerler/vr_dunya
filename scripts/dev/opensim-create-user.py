#!/usr/bin/env python3
"""OpenSim konsolu üzerinden deterministik kullanıcı oluşturma (bekle-gönder).

FIFO (/tmp/osim.in) üzerinden komut gönderir, typescript günlüğünde
(/tmp/osim.log) beklenen istem metnini görünce yanıtı yazar. Böylece
konsol istemleri ile girdi yazma arasındaki yarış durumu ortadan kalkar.

Kullanım:
  python3 opensim-create-user.py <ad> <soyad> <parola>
"""
import subprocess
import sys
import time

FIFO = "/tmp/osim.in"
LOG = "/tmp/osim.log"


def send(line: str) -> None:
    subprocess.run(["bash", "-c", f"printf '%s\\n' {line!r} > {FIFO}"], check=True)
    # repr() ile kaçış güvenli olur; echo yerine printf kullandık


def wait_for(marker: str, timeout: float = 25.0) -> bool:
    deadline = time.time() + timeout
    while time.time() < deadline:
        try:
            with open(LOG, encoding="utf-8", errors="replace") as f:
                if marker in f.read():
                    return True
        except FileNotFoundError:
            pass
        time.sleep(0.4)
    return False


def tail_position() -> int:
    try:
        return len(open(LOG, "rb").read())
    except FileNotFoundError:
        return 0


def main() -> int:
    if len(sys.argv) != 4:
        print(__doc__)
        return 2
    first, last, password = sys.argv[1:4]

    # Bekleme işaretleri yalnız KOMUT GÖNDERİLDİKTEN sonraki yeni çıktıda
    # aranmalı; eski eşleşmeler yanlış tetikler. Bu yüzden komut öncesi
    # günlük uzunluğu alınır ve yeni pencere içinde beklenir.
    pos = tail_position()
    send(f"create user {first} {last} {password}")

    def wait_new(marker: str, timeout: float = 25.0) -> bool:
        deadline = time.time() + timeout
        while time.time() < deadline:
            try:
                with open(LOG, encoding="utf-8", errors="replace") as f:
                    f.seek(0)
                    data = f.read()
                # pos bayttan sonraki bölümde ara (UTF-8 kayması yüzeysel)
                if marker in data[pos:]:
                    return True
            except FileNotFoundError:
                pass
            time.sleep(0.4)
        return False

    steps = [
        ("Email []:", ""),                       # boş e-posta (enter)
        ("User ID (enter for random) []:", ""),   # rastgele UUID (enter)
        ("Model name []:", ""),                  # varsayılan görünüm (enter)
    ]
    for marker, answer in steps:
        if not wait_new(marker):
            print(f"HATA: istem beklenemedi: {marker!r}", file=sys.stderr)
            return 1
        send(answer)
        time.sleep(0.5)

    ok = wait_new(f"Account {first} {last}", 20.0) or wait_new("created successfully", 20.0)
    if ok:
        print(f"OK: {first} {last} oluşturuldu")
        return 0
    print(f"UYARI: doğrulama satırı bulunamadı; günlüğü elle kontrol edin", file=sys.stderr)
    return 1


if __name__ == "__main__":
    sys.exit(main())
