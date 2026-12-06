import type { WorldEntity, WorldScene } from '@/world/world-entity';
import { diffWorldScene, entityChanged } from '@/world/scene-diff';

/** Test varlığı üretici — renderer'dan bağımsız model (Görev 1, Faz 07). */
function entity(overrides: Partial<WorldEntity> = {}): WorldEntity {
  return {
    id: 'a-1',
    localId: 1,
    regionHandle: null,
    kind: 'avatar',
    position: { x: 1, y: 2, z: 3 },
    rotation: { x: 0, y: 0, z: 0, w: 1 },
    scale: { x: 1, y: 1, z: 1 },
    mesh: { type: 'placeholder-box', size: { x: 1, y: 1, z: 1 } },
    pcode: 'Avatar',
    shape: 'Fallback',
    parentIdLocal: 0,
    text: null,
    animated: false,
    origin: 'opensim',
    updatedAtMs: 1000,
    ...overrides,
  };
}

function scene(entities: WorldEntity[]): WorldScene {
  return {
    entities,
    camera: { position: { x: 0, y: 10, z: 20 }, target: { x: 0, y: 1, z: 0 }, fovYDegrees: 60 },
  };
}

describe('diffWorldScene', () => {
  it('önceki sahne yoksa tüm varlıklar eklenen sayılır', () => {
    const e1 = entity({ id: 'e-1' });
    const e2 = entity({ id: 'e-2' });
    const diff = diffWorldScene(null, scene([e1, e2]));
    expect(diff.added).toHaveLength(2);
    expect(diff.updated).toHaveLength(0);
    expect(diff.removedIds).toHaveLength(0);
  });

  it('aynı varlıklarda değişiklik yok', () => {
    const diff = diffWorldScene(scene([entity()]), scene([entity()]));
    expect(diff.added).toHaveLength(0);
    expect(diff.updated).toHaveLength(0);
    expect(diff.removedIds).toHaveLength(0);
  });

  it('kalkan varlık removedIds içinde döner', () => {
    const diff = diffWorldScene(scene([entity({ id: 'gone' })]), scene([]));
    expect(diff.removedIds).toEqual(['gone']);
    expect(diff.added).toHaveLength(0);
  });

  it('yeni varlık eklenen, taşınan güncellenen sayılır', () => {
    const moved = entity({ position: { x: 9, y: 9, z: 9 } });
    const added = entity({ id: 'new-1' });
    const diff = diffWorldScene(scene([entity()]), scene([moved, added]));
    expect(diff.added.map((e) => e.id)).toEqual(['new-1']);
    expect(diff.updated.map((e) => e.id)).toEqual(['a-1']);
    expect(diff.removedIds).toHaveLength(0);
  });

  it('karışık değişim: ekle + güncelle + kaldır birlikte', () => {
    const kept = entity({ id: 'keep' });
    const moved = entity({ id: 'move', rotation: { x: 0, y: 0.5, z: 0, w: 0.87 } });
    const diff = diffWorldScene(
      scene([kept, entity({ id: 'del' })]),
      scene([kept, moved, entity({ id: 'add' })]),
    );
    expect(diff.added.map((e) => e.id)).toEqual(['move', 'add']);
    expect(diff.updated).toHaveLength(0);
    expect(diff.removedIds).toEqual(['del']);
  });

  it('mesh türü değişimi entityChanged true döner', () => {
    const a = entity();
    const b = entity({ mesh: { type: 'glb', assetKey: 'box' } });
    expect(entityChanged(a, b)).toBe(true);
    const diff = diffWorldScene(scene([a]), scene([b]));
    expect(diff.updated.map((e) => e.id)).toEqual(['a-1']);
  });
});

describe('entityChanged', () => {
  it('yalnız ad değişimi fark sayılır', () => {
    expect(entityChanged(entity({ text: null }), entity({ text: 'Ayşe' }))).toBe(true);
  });

  it('origin etiketi değişimi fark sayılır (mock karışması önlenir)', () => {
    expect(entityChanged(entity(), entity({ origin: 'local' }))).toBe(true);
  });

  it('aynı içerikte false döner', () => {
    expect(entityChanged(entity(), entity())).toBe(false);
  });
});
