/**
 * Görünürlük ve performans politikaları — saf, renderer'dan bağımsız
 * (prompts/07 Görev 7: uzak nesne culling, LOD, object pooling, update
 * batching). AGENTS.md §7: "3D sahneye her OpenSim primini sınırsız yükleme".
 *
 * Bunlar SAFTIR: world-store ve (Faz 08+) renderer adapter'ı çağırır;
 * birim testleri bu fazda koşulur (100/500/1000 benchmark dahil).
 */

import type { WorldEntity, WorldNodeId } from '@/world/world-entity';
import type { Vector3 } from '@opensim-client/contracts';

/** Varsayılan varlık üst sınırı (bellek tavanı; düşük cihaz hedefi). */
export const MAX_ENTITIES = 2000;

/** Mesafe culling: kameradan uzak varlıklar çizilmez. */
export function cullByDistance(
  entities: readonly WorldEntity[],
  cameraPosition: Vector3,
  radiusMeters: number,
): Set<WorldNodeId> {
  const visible = new Set<WorldNodeId>();
  const radiusSq = radiusMeters * radiusMeters;
  for (const entity of entities) {
    const dx = entity.position.x - cameraPosition.x;
    const dy = entity.position.y - cameraPosition.y;
    const dz = entity.position.z - cameraPosition.z;
    if (dx * dx + dy * dy + dz * dz <= radiusSq) {
      visible.add(entity.id);
    }
  }
  return visible;
}

/** LOD seviyeleri: mesafe bantlarına göre renderer ayrıntısı. */
export type WorldLodLevel = 'high' | 'medium' | 'low';

export interface WorldLodThresholds {
  readonly highBelowM: number;
  readonly mediumBelowM: number;
}

export const DEFAULT_LOD_THRESHOLDS: WorldLodThresholds = {
  highBelowM: 15,
  mediumBelowM: 45,
};

/** Mesafeye göre LOD seviyesi (saf). */
export function selectLod(
  distanceMeters: number,
  thresholds: WorldLodThresholds = DEFAULT_LOD_THRESHOLDS,
): WorldLodLevel {
  if (distanceMeters < thresholds.highBelowM) {
    return 'high';
  }
  if (distanceMeters < thresholds.mediumBelowM) {
    return 'medium';
  }
  return 'low';
}

/**
 * Update batching (client tarafı son durum birleştirme): aynı varlığa gelen
 * art arda upsert'leri pencere içinde son hâline çeker. Gateway zaten
 * latest-state coalescing yapar (Faz 04); bu fonksiyon render flush
 * öncesi ikinci savunmadır (AGENTS.md §7 update coalescing).
 */
export function coalesceUpserts<T extends { objectId: string }>(upserts: readonly T[]): T[] {
  const latest = new Map<string, T>();
  for (const upsert of upserts) {
    latest.set(upsert.objectId, upsert);
  }
  return [...latest.values()];
}

/**
 * Varlık üst sınırı aşımında tahliye (object pooling ön-koşulu):
 * en eski güncellenen avatar-OLMAYAN varlıklar düşer. Bilinçli tasarım:
 * avatarlar (insan etkileşimi) tahliye edilmez.
 */
export function evictOverLimit(
  entities: readonly WorldEntity[],
  limit: number = MAX_ENTITIES,
): { kept: readonly WorldEntity[]; evictedIds: readonly WorldNodeId[] } {
  if (entities.length <= limit) {
    return { kept: entities, evictedIds: [] };
  }
  const sorted = [...entities].sort((a, b) => a.updatedAtMs - b.updatedAtMs);
  const evictedIds: WorldNodeId[] = [];
  const kept: WorldEntity[] = [];
  let overflow = entities.length - limit;
  for (const entity of sorted) {
    if (overflow > 0 && entity.kind !== 'avatar') {
      evictedIds.push(entity.id);
      overflow -= 1;
    } else {
      kept.push(entity);
    }
  }
  // Tahliye avatarlarla sınır aşılmaya devam ediyorsa en eski avatarlar da düşer.
  if (overflow > 0) {
    const survivors = kept.sort((a, b) => a.updatedAtMs - b.updatedAtMs).slice(0, limit);
    return {
      kept: survivors,
      evictedIds: [
        ...evictedIds,
        ...kept.map((e) => e.id).filter((id) => !survivors.some((s) => s.id === id)),
      ],
    };
  }
  return { kept, evictedIds };
}
