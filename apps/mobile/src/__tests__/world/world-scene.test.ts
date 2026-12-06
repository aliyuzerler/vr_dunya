import type { ObjectUpsertPayload, Vector3 } from '@opensim-client/contracts';
import {
  openSimPositionToWorld,
  openSimRotationToWorld,
  rotateVectorByQuaternion,
  worldPositionToOpenSim,
  worldRotationToOpenSim,
  yawRadians,
} from '@/world/coordinates';
import { entityDisplayName, mapObjectShape } from '@/world/shape-mapping';

/** Konum payload'u üretici (sözleşme şemasıyla uyumlu). */
function payload(overrides: Partial<ObjectUpsertPayload> = {}): ObjectUpsertPayload {
  return {
    objectId: '00000000-0000-0000-0000-000000000001',
    localId: 42,
    pcode: 'Prim',
    position: { x: 10, y: 20, z: 1 },
    rotation: { x: 0, y: 0, z: 0, w: 1 },
    scale: { x: 1, y: 1, z: 1 },
    parentId: 0,
    text: null,
    shape: 'Box',
    ...overrides,
  };
}

const SQRT1_2 = Math.SQRT1_2;

describe('coordinates (Görev 9)', () => {
  it('doğu/kuzey/yukarı eksenleri renderer eksenlerine doğru taşınır', () => {
    // OS +X doğu → dünya +X; OS +Y kuzey → dünya -Z; OS +Z yukarı → dünya +Y.
    expect(openSimPositionToWorld({ x: 5, y: 0, z: 0 })).toEqual({ x: 5, y: 0, z: -0 });
    const north = openSimPositionToWorld({ x: 0, y: 1, z: 0 });
    expect(north.x).toBeCloseTo(0);
    expect(north.y).toBeCloseTo(0);
    expect(north.z).toBeCloseTo(-1);
    const up = openSimPositionToWorld({ x: 0, y: 0, z: 2 });
    expect(up.x).toBeCloseTo(0);
    expect(up.y).toBeCloseTo(2);
    expect(up.z).toBeCloseTo(0);
  });

  it('konum dönüşümü gidiş-dönüş birebir', () => {
    const p: Vector3 = { x: 128.5, y: 64.25, z: 22.5 };
    const back = worldPositionToOpenSim(openSimPositionToWorld(p));
    expect(back.x).toBeCloseTo(p.x);
    expect(back.y).toBeCloseTo(p.y);
    expect(back.z).toBeCloseTo(p.z);
  });

  it('OS +Z etrafında 90° yaw, dünyada +Y etrafında döner (yön korunur)', () => {
    // OS 90° yaw quat (Z ekseni): doğu vektörü → kuzeye döner.
    const qOs = { x: 0, y: 0, z: SQRT1_2, w: SQRT1_2 };
    const qWorld = openSimRotationToWorld(qOs);
    const eastWorld: Vector3 = { x: 1, y: 0, z: 0 };
    const rotated = rotateVectorByQuaternion(eastWorld, qWorld);
    // Doğu (dünya +X) → kuzey (dünya -Z) olmalı.
    expect(rotated.x).toBeCloseTo(0);
    expect(rotated.y).toBeCloseTo(0);
    expect(rotated.z).toBeCloseTo(-1);
  });

  it('OS yaw 90° dünyada +90° headingdir (yukarı ekseni OS Z→dünya Y)', () => {
    const qOs = { x: 0, y: 0, z: SQRT1_2, w: SQRT1_2 };
    const qWorld = openSimRotationToWorld(qOs);
    expect(yawRadians(qWorld)).toBeCloseTo(Math.PI / 2);
  });

  it('dönüş dönüşümü gidiş-dönüş birebir', () => {
    const q: { x: number; y: number; z: number; w: number } = {
      x: 0.1,
      y: 0.2,
      z: 0.3,
      w: 0.9,
    };
    const back = worldRotationToOpenSim(openSimRotationToWorld(q));
    expect(back.x).toBeCloseTo(q.x);
    expect(back.y).toBeCloseTo(q.y);
    expect(back.z).toBeCloseTo(q.z);
    expect(back.w).toBeCloseTo(q.w);
  });

  it('kimlik dönüşü kimlik kalır (temel değişimi konjugasyonu)', () => {
    const qWorld = openSimRotationToWorld({ x: 0, y: 0, z: 0, w: 1 });
    expect(qWorld.x).toBeCloseTo(0);
    expect(qWorld.y).toBeCloseTo(0);
    expect(qWorld.z).toBeCloseTo(0);
    expect(qWorld.w).toBeCloseTo(1);
    // Dünya-yukarı vektörü kimlik dönüşünde değişmez (nesne ayakta durur).
    const up = rotateVectorByQuaternion({ x: 0, y: 1, z: 0 }, qWorld);
    expect(up.x).toBeCloseTo(0);
    expect(up.y).toBeCloseTo(1);
    expect(up.z).toBeCloseTo(0);
  });
});

describe('shape-mapping (Görev 4+6)', () => {
  it('desteklenen şekiller (Box/Sphere/Cylinder) placeholder kaynak eşlenir', () => {
    for (const shape of ['Box', 'Sphere', 'Cylinder'] as const) {
      const mapped = mapObjectShape(payload({ shape }));
      expect(mapped.fallback).toBe(false);
      expect(mapped.debugLabel).toBeNull();
      expect(mapped.shapeName).toBe(shape);
      expect(mapped.source.type).toBe('placeholder-box');
    }
  });

  it('sculpt fallback + görünür debug label', () => {
    const mapped = mapObjectShape(payload({ shape: 'Sculpt' }));
    expect(mapped.fallback).toBe(true);
    expect(mapped.shapeName).toBe('Sculpt');
    expect(mapped.debugLabel).toContain('sculpt');
  });

  it('shape yoksa prim fallback (bilgi sızıntısı yok, çökme yok)', () => {
    const mapped = mapObjectShape(payload({ shape: null }));
    expect(mapped.fallback).toBe(true);
    expect(mapped.shapeName).toBe('Fallback');
    expect(mapped.debugLabel).toContain('eşlenemedi');
  });

  it('ağaç/bitki pcode fallback etiketi alır', () => {
    const mapped = mapObjectShape(payload({ pcode: 'NewTree', shape: null }));
    expect(mapped.fallback).toBe(true);
    expect(mapped.debugLabel).toContain('NewTree');
  });

  it('gösterim adı: metin + fallback etiketi birleşir', () => {
    const name = entityDisplayName('Prim', 'Fallback', 'Sandalye', true);
    expect(name).toContain('Sandalye');
    expect(name).toContain('eşlenemedi');
  });
});
