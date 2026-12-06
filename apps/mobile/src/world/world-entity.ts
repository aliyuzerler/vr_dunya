/**
 * Renderer-bağımsız dünya entity modeli (prompts/07 Görev 1 — Faz 06 temeli
 * üzerine genişletildi: localId, regionHandle, pcode/shape, parentId,
 * kaynak zaman damgası).
 *
 * Tek kural: bu model HİÇBİR renderer API'sini bilmez (three.js yok,
 * filament yok — AGENTS.md §2.5). Geometri tipleri sözleşmelerden gelir
 * (@opensim-client/contracts Vector3/Quaternion) — kopya tip yoktur.
 */

import type { Quaternion, Vector3 } from '@opensim-client/contracts';

import type { WorldShapeSource } from '@/world/shape-mapping';

/** Varlık kimliği: gateway'in UUID'ye çevirdiği (Faz 04 localId→UUID izlemesi). */
export type WorldNodeId = string;

export type WorldEntityKind = 'avatar' | 'object' | 'terrain';

/** Sözleşmedeki PCode adları (ObjectUpsertPayload['pcode'] ile aynı küme). */
export type WorldPcode =
  'None' | 'Prim' | 'Avatar' | 'Grass' | 'NewTree' | 'ParticleSystem' | 'Tree';

export interface WorldEntity {
  readonly id: WorldNodeId;
  /** OpenSim localId (kill/parent eşleştirmesi için; avatarlar dahil). */
  readonly localId: number;
  /** Bulunduğu region'ın 64-bit handle'ı (string; çoklu-region Faz 12). */
  readonly regionHandle: string | null;
  readonly kind: WorldEntityKind;
  readonly position: Vector3;
  readonly rotation: Quaternion;
  readonly scale: Vector3;
  /** Görsel kaynak: renderer-eşlenebilir şekil, GLB varlığı veya fallback. */
  readonly mesh: WorldShapeSource;
  /** Sözleşmeden gelen pcode (fallback/kural kararları için). */
  readonly pcode: WorldPcode;
  /** Gateway'in eşlediği şekil; desteklenmeyenler 'Fallback' (Görev 4/6). */
  readonly shape: 'Box' | 'Sphere' | 'Cylinder' | 'Sculpt' | 'Fallback';
  /** Üst nesnenin localId'si (linkset; 0 = kök). */
  readonly parentIdLocal: number;
  /** Nesne üstü metin (debug label kaynağı; Görev 6). */
  readonly text: string | null;
  /** GLB animasyonunun oynatılıp oynatılmayacağı. */
  readonly animated: boolean;
  /** Kaynak: gerçek grid akışı mı, yerel efekt mi (etiket zorunlu — mock karışmasın). */
  readonly origin: 'opensim' | 'local';
  /** Olayın istemcide alınma zamanı (ms epoch) — source timestamp. */
  readonly updatedAtMs: number;
}

/** Renderer-bağımsız kamera durumu (orbit hedefi + FOV). */
export interface WorldCamera {
  readonly position: Vector3;
  readonly target: Vector3;
  /** Dikey görüş alanı (derece). */
  readonly fovYDegrees: number;
}

/** Region başlığı — world.region.joined'tan (Görev 2). */
export interface WorldRegionInfo {
  readonly name: string;
  readonly handle: string;
  readonly sizeX: number;
  readonly sizeY: number;
  readonly sizeZ: number | null;
  /** Spawn noktası: sözleşme payload'ında yok (Faz 12 teleport'ta gelir) — bilinmiyorsa null. */
  readonly spawn: Vector3 | null;
}

/** Renderer'a deklaratif beslenen sahne durumu. */
export interface WorldScene {
  readonly entities: readonly WorldEntity[];
  readonly camera: WorldCamera;
}
