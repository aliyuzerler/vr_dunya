/**
 * Hareket komut denetleyicisi (Faz 08 — prompts/08 "Avatar ve hareket").
 *
 * Sorumluluk: dünya ekranı HUD basılı-tutma girdilerini, sözleşmedeki
 * `avatar.move` / `avatar.look` komutlarına (docs/contracts/WEBSOCKET.md
 * allowlist) rate-limit güvenli biçimde çevirir.
 *
 * Zamanlama modeli (test edilebilirlik için.tick ile sürülür; bileşen
 * setInterval(100ms) ile çağırır):
 * - Durum DEĞİŞTİYSE anında komut üretilir (bayrak basımı/bırakımı gecikmez).
 * - Aktif bayrak varken `resendIntervalMs` (250 ms) dolduğunda yeniden
 *   gönderilir — OpenSim hareket bayrakları basılı kaldığı sürece uygulanır;
 *   gateway rate limiti 30/sn, bizim tavanımız 10/sn + yeniden gönderim.
 * - Aktif bayrak yokken ve durum değişmemişken komut ÜRETİLMEZ (boş trafik yok).
 *
 * Bu sınıf WS, React veya ağdan habersizdir; çıktısı saf komut payload'ıdır.
 */

import type { AvatarLookPayload, AvatarMovePayload } from '@opensim-client/contracts';

/** Basılı tutma semantiğindeki hareket bayrakları (sözleşme ile aynı adlar). */
export type MovementFlag =
  'forward' | 'backward' | 'left' | 'right' | 'up' | 'down' | 'run' | 'fly';

export const MOVEMENT_FLAGS: readonly MovementFlag[] = [
  'forward',
  'backward',
  'left',
  'right',
  'up',
  'down',
  'run',
  'fly',
];

/** tick çıktısı: gönderilecek komut (yoksa null). Ayrımcı birleşim — kind ile daraltılır. */
export type MovementTickCommand =
  | { readonly kind: 'move'; readonly payload: AvatarMovePayload }
  | { readonly kind: 'look'; readonly payload: AvatarLookPayload };

export interface MovementControllerOptions {
  /** Yeniden gönderim aralığı (ms) — aktif bayrak sürerken. */
  readonly resendIntervalMs?: number;
}

const DEFAULT_RESEND_INTERVAL_MS = 250;

export class MovementController {
  private readonly resendIntervalMs: number;
  private readonly flags: Map<MovementFlag, boolean> = new Map(
    MOVEMENT_FLAGS.map((flag) => [flag, false]),
  );
  private yaw = 0;
  private pitch = 0;
  private dirty = false;
  private lookDirty = false;
  private lastSentAtMs: number | null = null;

  constructor(options: MovementControllerOptions = {}) {
    this.resendIntervalMs = options.resendIntervalMs ?? DEFAULT_RESEND_INTERVAL_MS;
  }

  /** Bayrak basılı/bırakıldı; bir sonraki tick'te komut üretilir. */
  setFlag(flag: MovementFlag, pressed: boolean): void {
    if (!this.flags.has(flag)) {
      return; // bilinmeyen bayrak yoksayılır (sözleşme dışı girdi)
    }
    const normalized = pressed === true;
    if (this.flags.get(flag) === normalized) {
      return; // aynı durum → değişiklik yok
    }
    this.flags.set(flag, normalized);
    this.dirty = true;
  }

  /** Bakış yönü oranı (-1..1); bir sonraki tick'te look komutu üretilir. */
  setLook(yaw: number, pitch: number): void {
    const clampedYaw = clamp(yaw);
    const clampedPitch = clamp(pitch);
    if (clampedYaw === this.yaw && clampedPitch === this.pitch) {
      return;
    }
    this.yaw = clampedYaw;
    this.pitch = clampedPitch;
    this.lookDirty = true;
  }

  /**
   * Tick: gerekliyse tek komut döndürür. Hem hareket hem look değişmişse
   * önce hareket gönderilir (look bir sonraki tick'te — trafiğin yayılması).
   */
  tick(nowMs: number): MovementTickCommand | null {
    const anyActive = [...this.flags.values()].some((pressed) => pressed);

    if (this.dirty) {
      this.dirty = false;
      // lookDirty BİLİNÇLİ temizlenmez: hem hareket hem bakış değiştiyse
      // önce hareket gidip bakış bir sonraki tick'te gider (trafik yayılımı).
      this.lastSentAtMs = nowMs;
      return { kind: 'move', payload: this.movePayload() };
    }

    if (
      anyActive &&
      (this.lastSentAtMs === null || nowMs - this.lastSentAtMs >= this.resendIntervalMs)
    ) {
      this.lastSentAtMs = nowMs;
      return { kind: 'move', payload: this.movePayload() };
    }

    if (this.lookDirty) {
      this.lookDirty = false;
      return { kind: 'look', payload: { yaw: this.yaw, pitch: this.pitch } };
    }

    return null;
  }

  /**
   * Bırakma/kaybetme: tüm bayrakları kapatır ve (aktif bayrak varsa)
   * durdurma komutu döndürür. Bağlantı kapanırken ve ekran dışında çağrılır.
   */
  releaseAll(): MovementTickCommand | null {
    let hadActive = false;
    for (const flag of MOVEMENT_FLAGS) {
      if (this.flags.get(flag) === true) {
        this.flags.set(flag, false);
        hadActive = true;
      }
    }
    this.dirty = false;
    this.lookDirty = false;
    this.yaw = 0;
    this.pitch = 0;
    if (!hadActive) {
      return null;
    }
    return { kind: 'move', payload: this.movePayload() };
  }

  /** Görünür durum: aktif bayrak kümesi (HUD görsel durumu için). */
  activeFlags(): ReadonlySet<MovementFlag> {
    return new Set(MOVEMENT_FLAGS.filter((flag) => this.flags.get(flag) === true));
  }

  private movePayload(): AvatarMovePayload {
    return {
      forward: this.flags.get('forward') === true,
      backward: this.flags.get('backward') === true,
      left: this.flags.get('left') === true,
      right: this.flags.get('right') === true,
      up: this.flags.get('up') === true,
      down: this.flags.get('down') === true,
      run: this.flags.get('run') === true,
      fly: this.flags.get('fly') === true,
    };
  }
}

function clamp(ratio: number): number {
  if (Number.isNaN(ratio)) {
    return 0;
  }
  return Math.min(1, Math.max(-1, ratio));
}
