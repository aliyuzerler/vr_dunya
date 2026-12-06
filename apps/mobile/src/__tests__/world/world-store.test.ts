import type { ObjectUpsertPayload } from '@opensim-client/contracts';

import { createWorldStore } from '@/state/world-store';
import {
  DEFAULT_LOD_THRESHOLDS,
  MAX_ENTITIES,
  coalesceUpserts,
  cullByDistance,
  evictOverLimit,
  selectLod,
} from '@/world/visibility';

let seq = 0;

/** Deterministik upsert payload üretici. */
function upsert(overrides: Partial<ObjectUpsertPayload> = {}): ObjectUpsertPayload {
  seq += 1;
  return {
    objectId: `00000000-0000-0000-0000-${String(seq).padStart(12, '0')}`,
    localId: seq,
    pcode: 'Prim',
    position: { x: (seq % 200) + 0.5, y: (seq % 150) + 0.5, z: 25 },
    rotation: { x: 0, y: 0, z: 0, w: 1 },
    scale: { x: 1, y: 1, z: 1 },
    parentId: 0,
    text: null,
    shape: 'Box',
    ...overrides,
  };
}

describe('world-store (Görev 5)', () => {
  it('region.joined → region bilgisi doldurulur, eski varlıklar silinir', () => {
    const store = createWorldStore();
    const p1 = upsert();
    store.getState().applyObjectUpsert(p1);
    expect(Object.keys(store.getState().entities)).toHaveLength(1);

    store.getState().applyRegionJoined({
      name: 'Test Region',
      handle: '1099511628021',
      sizeX: 256,
      sizeY: 256,
    });
    const state = store.getState();
    expect(state.region?.name).toBe('Test Region');
    expect(state.region?.sizeZ).toBeNull();
    expect(state.region?.spawn).toBeNull();
    expect(Object.keys(state.entities)).toHaveLength(0);
  });

  it('upsert → entity alanları doğru doldurulur (Görev 1)', () => {
    const store = createWorldStore();
    const p = upsert({ shape: 'Cylinder', text: 'Lambader' });
    store.getState().applyObjectUpsert(p, 1000);
    const entity = store.getState().entities[p.objectId];
    expect(entity).toBeDefined();
    expect(entity?.shape).toBe('Cylinder');
    expect(entity?.localId).toBe(p.localId);
    expect(entity?.text).toBe('Lambader');
    expect(entity?.updatedAtMs).toBe(1000);
    expect(entity?.kind).toBe('object');
    expect(entity?.origin).toBe('opensim');
  });

  it('özdeş içerik duplicate sayılır ve entity değişmez', () => {
    const store = createWorldStore();
    const p = upsert();
    store.getState().applyObjectUpsert(p, 1000);
    store.getState().applyObjectUpsert(p, 2000); // aynı içerik, farklı zaman
    const state = store.getState();
    expect(state.stats.duplicatesIgnored).toBe(1);
    expect(state.stats.objectUpserts).toBe(2);
    expect(state.entities[p.objectId]?.updatedAtMs).toBe(1000);
  });

  it('aynı nesne için eski (out-of-order) upsert yoksayılır', () => {
    const store = createWorldStore();
    const p = upsert();
    store.getState().applyObjectUpsert(p, 5000);
    // Daha ESKİ zamanlı, farklı konumlu upsert (olay sırası karışmış).
    store.getState().applyObjectUpsert({ ...p, position: { x: 999, y: 999, z: 999 } }, 1000);
    const state = store.getState();
    expect(state.stats.outOfOrderIgnored).toBe(1);
    expect(state.entities[p.objectId]?.position.x).toBe(p.position.x);
  });

  it('remove → entity silinir; bilinmeyen remove sayaç şişirmez', () => {
    const store = createWorldStore();
    const p = upsert();
    store.getState().applyObjectUpsert(p);
    store.getState().applyObjectRemove({ objectId: p.objectId, localId: p.localId });
    expect(store.getState().entities[p.objectId]).toBeUndefined();
    expect(store.getState().stats.objectRemoves).toBe(1);
    store.getState().applyObjectRemove({ objectId: p.objectId, localId: p.localId });
    expect(store.getState().stats.objectRemoves).toBe(1);
  });

  it('avatar upsert/transform/remove akışı', () => {
    const store = createWorldStore();
    const avatarId = 'aaaaaaaa-0000-0000-0000-000000000001';
    store.getState().applyAvatarUpsert(
      {
        avatarId,
        localId: 7,
        name: 'Ayşe Kaya',
        position: { x: 1, y: 2, z: 25 },
        rotation: { x: 0, y: 0, z: 0, w: 1 },
      },
      100,
    );
    expect(store.getState().entities[avatarId]?.kind).toBe('avatar');
    store.getState().applyAvatarTransform(
      {
        avatarId,
        localId: 7,
        position: { x: 2, y: 3, z: 25 },
        rotation: { x: 0, y: 0, z: 0, w: 1 },
      },
      200,
    );
    expect(store.getState().entities[avatarId]?.position.x).toBe(2);
    store.getState().applyAvatarRemove({ avatarId, localId: 7 });
    expect(store.getState().entities[avatarId]).toBeUndefined();
  });

  it('upsert görülmeden gelen transform yoksayılır (kırık sıra)', () => {
    const store = createWorldStore();
    store.getState().applyAvatarTransform({
      avatarId: 'aaaaaaaa-0000-0000-0000-000000000002',
      localId: 9,
      position: { x: 1, y: 1, z: 25 },
      rotation: { x: 0, y: 0, z: 0, w: 1 },
    });
    expect(Object.keys(store.getState().entities)).toHaveLength(0);
  });
});

describe('visibility politikaları (Görev 7)', () => {
  it('mesafe culling: yarıçap içindekiler görünür', () => {
    const store = createWorldStore();
    const near = upsert({ position: { x: 10, y: 10, z: 0 } });
    const far = upsert({ position: { x: 500, y: 500, z: 0 } });
    store.getState().applyObjectUpsert(near);
    store.getState().applyObjectUpsert(far);
    const entities = Object.values(store.getState().entities);
    const visible = cullByDistance(entities, { x: 0, y: 0, z: 0 }, 100);
    expect(visible.has(near.objectId)).toBe(true);
    expect(visible.has(far.objectId)).toBe(false);
  });

  it('LOD: yakın high, orta medium, uzak low', () => {
    expect(selectLod(5)).toBe('high');
    expect(selectLod(30, DEFAULT_LOD_THRESHOLDS)).toBe('medium');
    expect(selectLod(100)).toBe('low');
  });

  it('coalesce: aynı nesnenin ardışık upsertleri son hâle iner', () => {
    const a = upsert();
    const b = upsert();
    const batch = [a, { ...a, position: { x: 55, y: 55, z: 25 } }, b];
    const coalesced = coalesceUpserts(batch);
    expect(coalesced).toHaveLength(2);
    const aCoalesced = coalesced.find((u) => u.objectId === a.objectId);
    expect(aCoalesced?.position.x).toBe(55);
  });

  it('evict: avatarlar korunur, en eski nesneler düşer', () => {
    const entities = Array.from({ length: 12 }, (_, i) => ({
      id: `e-${String(i)}`,
      localId: i,
      regionHandle: null,
      kind: i === 0 ? ('avatar' as const) : ('object' as const),
      position: { x: 0, y: 0, z: 0 },
      rotation: { x: 0, y: 0, z: 0, w: 1 },
      scale: { x: 1, y: 1, z: 1 },
      mesh: { type: 'placeholder-box' as const, size: { x: 1, y: 1, z: 1 } },
      pcode: 'Prim' as const,
      shape: 'Box' as const,
      parentIdLocal: 0,
      text: null,
      animated: false,
      origin: 'opensim' as const,
      updatedAtMs: i,
    }));
    const { kept, evictedIds } = evictOverLimit(entities, 8);
    expect(kept).toHaveLength(8);
    expect(kept.some((e) => e.id === 'e-0')).toBe(true); // avatar korundu
    expect(evictedIds).not.toContain('e-0');
  });

  it('üst sınır tanımı 2000 (bellek tavanı politika sabiti)', () => {
    expect(MAX_ENTITIES).toBe(2000);
  });
});

describe('benchmark: 100/500/1000 obje (prompts/07 testleri)', () => {
  it('store upsert + cull + coalesce toplam süre makul (< 2 sn)', () => {
    const targets = [100, 500, 1000];
    for (const count of targets) {
      const store = createWorldStore();
      const payloads = Array.from({ length: count }, () => upsert());
      const t0 = Date.now();
      for (const p of payloads) {
        store.getState().applyObjectUpsert(p);
      }
      const entities = Object.values(store.getState().entities);
      cullByDistance(entities, { x: 0, y: 0, z: 0 }, 120);
      coalesceUpserts(payloads);
      const elapsedMs = Date.now() - t0;
      console.log(`benchmark,${String(count)},ms=${String(elapsedMs)}`);
      expect(elapsedMs).toBeLessThan(2000);
      expect(entities).toHaveLength(count);
    }
  });
});
