import { AvatarInterpolationBuffer } from '@/world/avatar-interpolation';

/**
 * Avatar hareket yumuşatma (Faz 08) — interpolasyon + sınırlı dead-reckoning.
 * AGENTS.md §7: authoritative state gateway/OpenSim kaynaklı; bu katman yalnız
 * görüntüleme zamanında iki authoritative örnek ARASINI okur.
 */

const P0 = { x: 10, y: 20, z: 30 };
const Q = { x: 0, y: 0, z: 0, w: 1 };

function sampleAt(tMs: number, position: { x: number; y: number; z: number }) {
  return { tMs, position, rotation: Q };
}

describe('AvatarInterpolationBuffer', () => {
  it('örnek yokken null döner (sahte pozisyon üretilmez)', () => {
    const buffer = new AvatarInterpolationBuffer();
    expect(buffer.sampleAt('a-1', 1000)).toBeNull();
  });

  it('tek örnek: authoritative döner (interpolasyon için ikinci örnek gerekir)', () => {
    const buffer = new AvatarInterpolationBuffer();
    buffer.push('a-1', sampleAt(1000, P0));
    const result = buffer.sampleAt('a-1', 1200);
    expect(result).toEqual({ position: P0, rotation: Q, source: 'authoritative' });
  });

  it('gecikme penceresinde iki örnek arasında lerp edilir', () => {
    const buffer = new AvatarInterpolationBuffer({ delayMs: 120 });
    // Örnekler: t=1000 (x=10), t=2000 (x=20) → hız 0.01 m/ms.
    buffer.push('a-1', sampleAt(1000, { x: 10, y: 20, z: 30 }));
    buffer.push('a-1', sampleAt(2000, { x: 20, y: 20, z: 30 }));

    // now=1620 → renderT = 1500 → tam orta nokta.
    const result = buffer.sampleAt('a-1', 1620);
    expect(result!.source).toBe('interpolated');
    expect(result!.position.x).toBeCloseTo(15, 6);
    expect(result!.position.y).toBe(20);
    expect(result!.position.z).toBe(30);
  });

  it('renderT s2 aşımında dead-reckoning uygulanır ama üst sınırla kırpılır', () => {
    const buffer = new AvatarInterpolationBuffer({
      delayMs: 0,
      maxExtrapolationMs: 250,
    });
    buffer.push('a-1', sampleAt(1000, { x: 10, y: 20, z: 30 }));
    buffer.push('a-1', sampleAt(2000, { x: 20, y: 20, z: 30 })); // hız 0.01 m/ms

    // now=2500 → overdue=500 ms ama sınır 250 ms → x = 20 + 0.01*250 = 22.5.
    const result = buffer.sampleAt('a-1', 2500);
    expect(result!.source).toBe('extrapolated');
    expect(result!.position.x).toBeCloseTo(22.5, 6);
  });

  it('out-of-order örnek yoksayılır (sayaç artar)', () => {
    const buffer = new AvatarInterpolationBuffer();
    buffer.push('a-1', sampleAt(2000, { x: 20, y: 0, z: 0 }));
    buffer.push('a-1', sampleAt(1000, { x: 10, y: 0, z: 0 })); // eski örnek
    expect(buffer.outOfOrderCount).toBe(1);
    // Yalnız t=2000 örneği var: authoritative.
    expect(buffer.sampleAt('a-1', 2500)!.source).toBe('authoritative');
  });

  it('avatar başına örnek üst sınırı aşımında en eskiler atılır', () => {
    const buffer = new AvatarInterpolationBuffer();
    buffer.push('a-1', sampleAt(100, { x: 1, y: 0, z: 0 }));
    buffer.push('a-1', sampleAt(200, { x: 2, y: 0, z: 0 }));
    buffer.push('a-1', sampleAt(300, { x: 3, y: 0, z: 0 }));
    buffer.push('a-1', sampleAt(400, { x: 4, y: 0, z: 0 }));
    // Son iki örnek (300, 400) yaşamalı; 400'ün renderT'si 300 öncesi değil:
    // now=500 → renderT=380 → 300..400 arasında lerp.
    const result = buffer.sampleAt('a-1', 500);
    expect(result!.source).toBe('interpolated');
    expect(result!.position.x).toBeCloseTo(3.8, 6);
  });

  it('pushFromEvent: avatar.upsert ve transform besler, remove temizler', () => {
    const buffer = new AvatarInterpolationBuffer();
    const base = {
      eventId: 'e-1',
      occurredAt: '2026-12-06T00:00:00Z',
      schemaVersion: 1 as const,
      sessionId: 'ses-1',
    };
    buffer.pushFromEvent(
      {
        ...base,
        eventId: 'e-1',
        type: 'world.avatar.upsert',
        payload: { avatarId: 'a-1', localId: 7, name: null, position: P0, rotation: Q },
      } as Parameters<AvatarInterpolationBuffer['pushFromEvent']>[0],
      1000,
    );
    buffer.pushFromEvent(
      {
        ...base,
        eventId: 'e-2',
        type: 'world.avatar.transform',
        payload: { avatarId: 'a-1', localId: 7, position: { x: 11, y: 20, z: 30 }, rotation: Q },
      } as Parameters<AvatarInterpolationBuffer['pushFromEvent']>[0],
      1500,
    );
    expect(buffer.trackedAvatars()).toEqual(['a-1']);
    expect(buffer.sampleAt('a-1', 1500 + 80)!.source).toBe('interpolated');

    buffer.pushFromEvent(
      {
        ...base,
        eventId: 'e-3',
        type: 'world.avatar.remove',
        payload: { avatarId: 'a-1', localId: 7 },
      } as Parameters<AvatarInterpolationBuffer['pushFromEvent']>[0],
      2000,
    );
    expect(buffer.trackedAvatars()).toEqual([]);
    expect(buffer.sampleAt('a-1', 2100)).toBeNull();
  });

  it('pushFromEvent: bozuk/eksik konum payload\u2019ı çökertmez', () => {
    const buffer = new AvatarInterpolationBuffer();
    buffer.pushFromEvent(
      {
        eventId: 'e-bad',
        occurredAt: '2026-12-06T00:00:00Z',
        schemaVersion: 1,
        sessionId: 'ses-1',
        type: 'world.avatar.transform',
        payload: { avatarId: 'a-1', localId: 7, position: { x: 1, y: 2 } /* z yok */, rotation: Q },
      } as unknown as Parameters<AvatarInterpolationBuffer['pushFromEvent']>[0],
      1000,
    );
    expect(buffer.trackedAvatars()).toEqual([]);
    expect(buffer.sampleAt('a-1', 1100)).toBeNull();
  });

  it('reset: tüm avatarlar temizlenir', () => {
    const buffer = new AvatarInterpolationBuffer();
    buffer.push('a-1', sampleAt(1000, P0));
    buffer.push('a-2', sampleAt(1000, P0));
    buffer.reset();
    expect(buffer.trackedAvatars()).toEqual([]);
    expect(buffer.outOfOrderCount).toBe(0);
  });
});
