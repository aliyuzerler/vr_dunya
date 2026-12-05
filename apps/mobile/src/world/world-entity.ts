/**
 * Renderer-bağımsız dünya entity modeli (prompts/06 Görev 5).
 *
 * Tek kural: bu model HİÇBİR renderer API'sini bilmez (three.js yok,
 * filament yok — AGENTS.md §2.5: "3D motor, WorldRenderer/renderer adapter
 * arkasında soyutlanır"). Geometri tipleri sözleşmelerden gelir
 * (@opensim-client/contracts Vector3/Quaternion) — kopya tip yoktur.
 */

import type { Quaternion, Vector3 } from '@opensim-client/contracts';

/** Varlık kimliği: gateway'in UUID'ye çevirdiği (Faz 04 localId→UUID izlemesi). */
export type WorldNodeId = string;

export type WorldEntityKind = 'avatar' | 'object' | 'terrain';

/** Varlığın görsel kaynağı — Faz 07'de gerçek asset hattıyla genişler. */
export type WorldMeshSource =
  | { readonly type: 'placeholder-box'; readonly size: Vector3 }
  | { readonly type: 'glb'; readonly assetKey: string };

export interface WorldEntity {
  readonly id: WorldNodeId;
  readonly kind: WorldEntityKind;
  readonly position: Vector3;
  readonly rotation: Quaternion;
  readonly scale: Vector3;
  readonly mesh: WorldMeshSource;
  /** Görünen ad (avatar adı, nesne adı) — bilinmiyorsa null. */
  readonly name: string | null;
  /** GLB animasyonunun oynatılıp oynatılmayacağı. */
  readonly animated: boolean;
  /** Kaynak: gerçek grid akışı mı, yerel efekt mi (etiket zorunlu — mock karışmasın). */
  readonly origin: 'opensim' | 'local';
}

/** Renderer-bağımsız kamera durumu (orbit hedefi + FOV). */
export interface WorldCamera {
  readonly position: Vector3;
  readonly target: Vector3;
  /** Dikey görüş alanı (derece). */
  readonly fovYDegrees: number;
}

/** Renderer'a deklaratif beslenen sahne durumu. */
export interface WorldScene {
  readonly entities: readonly WorldEntity[];
  readonly camera: WorldCamera;
}
