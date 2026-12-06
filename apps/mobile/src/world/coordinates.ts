/**
 * OpenSimulator → dünya (renderer) koordinat dönüşümü (prompts/07 Görev 9).
 *
 * OpenSim region uzayı: metre cinsinden, X doğu, Y kuzey, Z yukarı; sol-taraklı
 * kabul edilen (X×Y doğuya/kuzeye bakan gözlemcide sağ el X×Y=Z'yi YUKARI
 * vermeyen) ama aslında kartesyen bir sistem. Renderer çerçevesi (three.js
 * uzlaştırması): sağ-taraklı, Y yukarı.
 *
 * Konum eşlemesi: (x, y, z)_os → (x, z, -y)_dünya — X ekseni etrafında -90°
 * KAR (proper rotation, det=+1). Tam bir kar olduğu için yön (chirality)
 * korunur: DÖNÜŞLER de aynı kar ile taşınır (quat' = qX(-90°) ⊗ quat).
 * Ayna (det=-1) KULLANILMAZ — ayna quat'ı geçersiz rotasyon üretir.
 *
 * Tüm dönüşler saf fonksiyonlardır ve testlerle vektör düzeyinde doğrulanır
 * ( PHASE-07 koordinat testleri: doğu/kuzey/yukarı vektörleri + 90° yaw).
 */

import type { Quaternion, Vector3 } from '@opensim-client/contracts';

/** qX(-90°): X ekseni etrafında -90° karının quat'ı (birim norm). */
const AXIS_X_MINUS_90: Quaternion = { x: -Math.SQRT1_2, y: 0, z: 0, w: Math.SQRT1_2 };

/** OpenSim bölge yerel konumu → dünya konumu. */
export function openSimPositionToWorld(p: Vector3): Vector3 {
  return { x: p.x, y: p.z, z: -p.y };
}

/** Dünya konumu → OpenSim bölge yerel konumu (ters dönüşüm). */
export function worldPositionToOpenSim(v: Vector3): Vector3 {
  return { x: v.x, y: -v.z, z: v.y };
}

/** Quat'ın tersi (birim quat): (x,y,z,w)⁻¹ = (-x,-y,-z,w). */
function invertQuaternion(q: Quaternion): Quaternion {
  return { x: -q.x, y: -q.y, z: -q.z, w: q.w };
}

/**
 * OpenSim dönüşü → dünya dönüşü.
 *
 * Temel değişimi (basis change) KONJUGASYON ister: q' = R ⊗ q ⊗ R⁻¹.
 * (Yalnız R ⊗ q değil — o, dönüşü koordinat dönüşümünden SONRA uygular;
 * temel değişiminde döndürme ekseni de çerçevesiyle taşınır.)
 * R = qX(-90°): OS +Z (yukarı) → dünya +Y; OS +X (doğu) → dünya +X.
 */
export function openSimRotationToWorld(q: Quaternion): Quaternion {
  const r = AXIS_X_MINUS_90;
  return multiplyQuaternions(r, multiplyQuaternions(q, invertQuaternion(r)));
}

/** Dünya dönüşü → OpenSim dönüşü (ters konjugasyon: R⁻¹ ⊗ q' ⊗ R). */
export function worldRotationToOpenSim(q: Quaternion): Quaternion {
  const rInv: Quaternion = { x: Math.SQRT1_2, y: 0, z: 0, w: Math.SQRT1_2 };
  return multiplyQuaternions(rInv, multiplyQuaternions(q, invertQuaternion(rInv)));
}

/**
 * Quat uygulamasıyla bir yönü döndürür (v' = q ⊗ v ⊗ q*).
 * Testlerde fiziksel doğrulama için kullanılır (Görev 9 testi).
 */
export function rotateVectorByQuaternion(v: Vector3, q: Quaternion): Vector3 {
  // Compact formula (t = 2*cross(q.xyz, v); v' = v + w*t + cross(q.xyz, t)).
  const qx = q.x;
  const qy = q.y;
  const qz = q.z;
  const qw = q.w;
  const tx = 2 * (qy * v.z - qz * v.y);
  const ty = 2 * (qz * v.x - qx * v.z);
  const tz = 2 * (qx * v.y - qy * v.x);
  return {
    x: v.x + qw * tx + (qy * tz - qz * ty),
    y: v.y + qw * ty + (qz * tx - qx * tz),
    z: v.z + qw * tz + (qx * ty - qy * tx),
  };
}

/** Hamilton çarpımı: a ⊗ b (birim quat'lar). */
export function multiplyQuaternions(a: Quaternion, b: Quaternion): Quaternion {
  return {
    x: a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
    y: a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
    z: a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
    w: a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z,
  };
}

/**
 * Bir quat'ın gövde-yaw'ını Y-up çerçevede hesaplar (radyan):
 * heading = atan2(2(xz + wy), 1 - 2(y² + z²)).
 * Minimap/konpas gösterimi için (OS yaw, dünya-Y heading'ine conjugation ile taşınır).
 */
export function yawRadians(q: Quaternion): number {
  return Math.atan2(2 * (q.x * q.z + q.w * q.y), 1 - 2 * (q.y * q.y + q.z * q.z));
}
