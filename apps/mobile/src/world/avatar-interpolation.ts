/**
 * Avatar hareket yumuşatma — interpolasyon + sınırlı dead-reckoning (Faz 08).
 *
 * AGENTS.md §7: "Avatar hareketini tahmin/interpolasyon ile yumuşat;
 * authoritative state gateway/OpenSim kaynaklı olsun." Bu modül tam bunu
 * yapar: SUNUCU kaynaklı transform örneklerini tutar, ekran ise
 * `sampleAt(now)` ile ARADA kalan zaman için lerp edilmiş konum okur.
 *
 * Zaman modeli (görsel gecikme ~120 ms):
 * - renderT = now - delayMs; s1→s2 arasında interpolasyon.
 * - renderT s2'yi aşarsa KISA dead-reckoning (hızla doğrusal dışaima) uygulanır;
 *   `maxExtrapolationMs` ile sınırlıdır (250 ms) — uzun kopuşta taklit
 *   pozisyon birikmez (authoritative olay gelince düzelir).
 * - Out-of-order örnek (eskims) yoksayılır; tampon avatar başına son N örnek.
 *
 * Bu modül network/React'ten habersizdir; tamamen test edilebilir saf mantık.
 */

import type {
  AvatarTransformPayload,
  AvatarUpsertPayload,
  EventEnvelope,
  Quaternion,
  Vector3,
} from '@opensim-client/contracts';

/** Tek authoritative örnekleme (sunucu olayının istemci alım zamanıyla damgalı). */
export interface TransformSample {
  /** İstemci alım zamanı (ms epoch) — sunucu saati DEĞİL (skew önlenir). */
  readonly tMs: number;
  readonly position: Vector3;
  readonly rotation: Quaternion;
}

export interface InterpolatedSample {
  readonly position: Vector3;
  readonly rotation: Quaternion;
  readonly source: 'authoritative' | 'interpolated' | 'extrapolated';
}

export interface InterpolationOptions {
  /** Görsel gecikme (ms): jank'e karşı iki örnek arasında okuma payı. */
  readonly delayMs?: number;
  /** Dead-reckoning üst sınırı (ms) — bunun ötesi pozisyon dondurulur. */
  readonly maxExtrapolationMs?: number;
}

/** Avatar başına tutulan örnek üst sınırı (yeni 2 örnek + geçmiş). */
const MAX_SAMPLES_PER_AVATAR = 3;

const DEFAULT_DELAY_MS = 120;
const DEFAULT_MAX_EXTRAPOLATION_MS = 250;

export class AvatarInterpolationBuffer {
  private readonly samples: Map<string, TransformSample[]> = new Map();
  private readonly delayMs: number;
  private readonly maxExtrapolationMs: number;
  private outOfOrderIgnored = 0;

  constructor(options: InterpolationOptions = {}) {
    this.delayMs = options.delayMs ?? DEFAULT_DELAY_MS;
    this.maxExtrapolationMs = options.maxExtrapolationMs ?? DEFAULT_MAX_EXTRAPOLATION_MS;
  }

  /** Authoritative örnek ekler; eski zaman damgalı örnekler yoksayılır. */
  push(avatarId: string, sample: TransformSample): void {
    const list = this.samples.get(avatarId);
    if (list === undefined) {
      this.samples.set(avatarId, [sample]);
      return;
    }
    const last = list[list.length - 1];
    if (sample.tMs <= last.tMs) {
      // Out-of-order: daha yeni bir örneklemden sonra gelen eski olay.
      this.outOfOrderIgnored += 1;
      return;
    }
    list.push(sample);
    if (list.length > MAX_SAMPLES_PER_AVATAR) {
      list.splice(0, list.length - MAX_SAMPLES_PER_AVATAR);
    }
  }

  /**
   * Verilen andaki GÖRÜNTÜLENMEYE uygun konum. Authoritative örnekleme yoksa
   * null döner (sahte pozisyon üretilmez — AGENTS.md §9 mock kuralı).
   */
  sampleAt(avatarId: string, nowMs: number): InterpolatedSample | null {
    const list = this.samples.get(avatarId);
    if (list === undefined || list.length === 0) {
      return null;
    }
    const s2 = list[list.length - 1];
    const renderT = nowMs - this.delayMs;

    if (renderT <= s2.tMs) {
      if (list.length === 1 || renderT <= list[0].tMs) {
        // Tek örnek veya gecikme penceresinin öncesinde: olduğu gibi göster.
        return { position: s2.position, rotation: s2.rotation, source: 'authoritative' };
      }
      const s1 = list[list.length - 2];
      const span = s2.tMs - s1.tMs;
      if (span <= 0) {
        return { position: s2.position, rotation: s2.rotation, source: 'authoritative' };
      }
      const alpha = (renderT - s1.tMs) / span;
      return {
        position: lerpPosition(s1.position, s2.position, alpha),
        rotation: slerpShortest(s1.rotation, s2.rotation, alpha),
        source: 'interpolated',
      };
    }

    // renderT s2'yi aştı: kısa dead-reckoning (hız = son iki örnekten).
    const overdue = renderT - s2.tMs;
    const bounded = Math.min(overdue, this.maxExtrapolationMs);
    const s1 = list.length >= 2 ? list[list.length - 2] : null;
    const span = s1 !== null ? s2.tMs - s1.tMs : 0;
    if (s1 === null || span <= 0 || bounded <= 0) {
      return { position: s2.position, rotation: s2.rotation, source: 'authoritative' };
    }
    const velocity = {
      x: (s2.position.x - s1.position.x) / span,
      y: (s2.position.y - s1.position.y) / span,
      z: (s2.position.z - s1.position.z) / span,
    };
    return {
      position: {
        x: s2.position.x + velocity.x * bounded,
        y: s2.position.y + velocity.y * bounded,
        z: s2.position.z + velocity.z * bounded,
      },
      rotation: s2.rotation,
      source: 'extrapolated',
    };
  }

  /** WS zarfından örnek besleme (avatar.upsert/transform); diğer türler no-op. */
  pushFromEvent(event: EventEnvelope, receivedMs: number): void {
    if (event.type === 'world.avatar.upsert') {
      const payload = event.payload as AvatarUpsertPayload;
      if (isVector3(payload.position) && isQuaternion(payload.rotation)) {
        this.push(payload.avatarId, {
          tMs: receivedMs,
          position: payload.position,
          rotation: payload.rotation,
        });
      }
      return;
    }
    if (event.type === 'world.avatar.transform') {
      const payload = event.payload as AvatarTransformPayload;
      if (isVector3(payload.position) && isQuaternion(payload.rotation)) {
        this.push(payload.avatarId, {
          tMs: receivedMs,
          position: payload.position,
          rotation: payload.rotation,
        });
      }
      return;
    }
    if (event.type === 'world.avatar.remove') {
      const payload = event.payload as { avatarId: string };
      this.removeAvatar(payload.avatarId);
    }
  }

  /** Avatar görünürlükten çıktı: tamponu temizle (bellek + eski örnek sızıntısı yok). */
  removeAvatar(avatarId: string): void {
    this.samples.delete(avatarId);
  }

  /** Tanımlı avatar kimlikleri (görüntüleme/istatistik için). */
  trackedAvatars(): readonly string[] {
    return [...this.samples.keys()];
  }

  /** Red sayacı (teşhis): out-of-order yoksayılan örnekler. */
  get outOfOrderCount(): number {
    return this.outOfOrderIgnored;
  }

  /** Bağlantı kapanışı/ekran çıkışı: tümünü temizle. */
  reset(): void {
    this.samples.clear();
    this.outOfOrderIgnored = 0;
  }
}

function lerpPosition(a: Vector3, b: Vector3, alpha: number): Vector3 {
  return {
    x: a.x + (b.x - a.x) * alpha,
    y: a.y + (b.y - a.y) * alpha,
    z: a.z + (b.z - a.z) * alpha,
  };
}

/**
 * Kısa yol slerp: birim quaternionlar arasında en kısa dönüş yayı. Küçük açı
 * için nlerp'e denk; sözleşmede dönüş değerleri düz taşıma (Faz 04) olduğundan
 * normalize edilmiş varsayım server tarifindedir — yine de güvenli normalize.
 */
function slerpShortest(a: Quaternion, b: Quaternion, alpha: number): Quaternion {
  let dot = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
  let bx = b.x;
  let by = b.y;
  let bz = b.z;
  let bw = b.w;
  if (dot < 0) {
    // Kısa yol: ters yönlü quaternion b'yi çevir.
    bx = -bx;
    by = -by;
    bz = -bz;
    bw = -bw;
    dot = -dot;
  }
  if (dot > 0.9995) {
    // Açı çok küçük: nlerp yeterli (sayısal kararlılık).
    return normalize({
      x: a.x + (bx - a.x) * alpha,
      y: a.y + (by - a.y) * alpha,
      z: a.z + (bz - a.z) * alpha,
      w: a.w + (bw - a.w) * alpha,
    });
  }
  const theta0 = Math.acos(Math.min(1, dot));
  const theta = theta0 * alpha;
  const sinTheta0 = Math.sin(theta0);
  if (sinTheta0 === 0) {
    return { ...a };
  }
  const s0 = Math.sin(theta0 - theta) / sinTheta0;
  const s1 = Math.sin(theta) / sinTheta0;
  return normalize({
    x: a.x * s0 + bx * s1,
    y: a.y * s0 + by * s1,
    z: a.z * s0 + bz * s1,
    w: a.w * s0 + bw * s1,
  });
}

function normalize(q: Quaternion): Quaternion {
  const len = Math.sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
  if (len === 0 || !Number.isFinite(len)) {
    return { x: 0, y: 0, z: 0, w: 1 }; // kimlik dönüşü — bozuk girdi çökertmez
  }
  return { x: q.x / len, y: q.y / len, z: q.z / len, w: q.w / len };
}

function isVector3(value: unknown): value is Vector3 {
  const v = value as Partial<Vector3> | null;
  return (
    v !== null &&
    typeof v === 'object' &&
    typeof v.x === 'number' &&
    Number.isFinite(v.x) &&
    typeof v.y === 'number' &&
    Number.isFinite(v.y) &&
    typeof v.z === 'number' &&
    Number.isFinite(v.z)
  );
}

function isQuaternion(value: unknown): value is Quaternion {
  const q = value as Partial<Quaternion> | null;
  return (
    q !== null &&
    typeof q === 'object' &&
    typeof q.x === 'number' &&
    Number.isFinite(q.x) &&
    typeof q.y === 'number' &&
    Number.isFinite(q.y) &&
    typeof q.z === 'number' &&
    Number.isFinite(q.z) &&
    typeof q.w === 'number' &&
    Number.isFinite(q.w)
  );
}

/** Uygulama genelinde tek örnek (connection-store besler; ekran okur). */
export const avatarInterpolationBuffer = new AvatarInterpolationBuffer();
