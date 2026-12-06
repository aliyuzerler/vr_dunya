/**
 * Sahne farkı hesabı — saf fonksiyon (renderer'dan bağımsız).
 *
 * IWorldRenderer.applyScene bu çıktıyı uygular: yalnızca değişen varlıklar
 * renderer'a iletilir (ekle/güncelle/kaldır) — her karede tüm sahne yeniden
 * kurulmaz (AGENTS.md §7: update coalescing / ağ event'leri render döngüsüne
 * doğrudan bağlanmaz).
 */

import type { WorldEntity, WorldNodeId, WorldScene } from '@/world/world-entity';

export interface WorldSceneDiff {
  readonly added: readonly WorldEntity[];
  readonly updated: readonly WorldEntity[];
  readonly removedIds: readonly WorldNodeId[];
}

function entityKeyedMap(scene: WorldScene): Map<WorldNodeId, WorldEntity> {
  const map = new Map<WorldNodeId, WorldEntity>();
  for (const entity of scene.entities) {
    map.set(entity.id, entity);
  }
  return map;
}

/** İki varlık örneğinin görsel alanları arasında fark var mı? */
export function entityChanged(a: WorldEntity, b: WorldEntity): boolean {
  const pos =
    a.position.x !== b.position.x || a.position.y !== b.position.y || a.position.z !== b.position.z;
  const rot =
    a.rotation.x !== b.rotation.x ||
    a.rotation.y !== b.rotation.y ||
    a.rotation.z !== b.rotation.z ||
    a.rotation.w !== b.rotation.w;
  const scale = a.scale.x !== b.scale.x || a.scale.y !== b.scale.y || a.scale.z !== b.scale.z;
  return (
    pos ||
    rot ||
    scale ||
    a.kind !== b.kind ||
    a.text !== b.text ||
    a.animated !== b.animated ||
    a.origin !== b.origin ||
    a.mesh.type !== b.mesh.type ||
    a.shape !== b.shape ||
    a.pcode !== b.pcode ||
    a.parentIdLocal !== b.parentIdLocal ||
    a.localId !== b.localId
  );
}

export function diffWorldScene(prev: WorldScene | null, next: WorldScene): WorldSceneDiff {
  const nextMap = entityKeyedMap(next);
  const added: WorldEntity[] = [];
  const updated: WorldEntity[] = [];

  if (prev === null) {
    for (const entity of next.entities) {
      added.push(entity);
    }
    return { added, updated, removedIds: [] };
  }

  const prevMap = entityKeyedMap(prev);
  for (const [id, entity] of nextMap) {
    const prevEntity = prevMap.get(id);
    if (prevEntity === undefined) {
      added.push(entity);
    } else if (entityChanged(prevEntity, entity)) {
      updated.push(entity);
    }
  }

  const removedIds: WorldNodeId[] = [];
  for (const id of prevMap.keys()) {
    if (!nextMap.has(id)) {
      removedIds.push(id);
    }
  }
  return { added, updated, removedIds };
}
