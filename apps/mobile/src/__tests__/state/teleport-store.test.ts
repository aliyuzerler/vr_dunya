import type { EventEnvelope, ObjectUpsertPayload } from '@opensim-client/contracts';

import { createTeleportStore } from '@/state/teleport-store';
import { createWorldStore } from '@/state/world-store';

/**
 * Faz 12 store testleri: teleport faz makinesi (teleport.state → UI durumu,
 * hata kodu ayrımı, retry isteği hatırlama) ve region epoch temizliği
 * (aynı epoch reset atlar; farklı epoch eski region entity'lerini temizler).
 */

const OBJECT_ID = 'c7a9e1f2-3333-4444-8555-666677778888';

function teleportEvent(phase: string, payload: Record<string, unknown> = {}): EventEnvelope {
  return {
    eventId: `e-${phase}-${Math.random()}`,
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 's-1',
    type: 'teleport.state',
    payload: { phase, ...payload },
  } as unknown as EventEnvelope;
}

function regionJoinedEvent(epoch: number, name = 'TestDunya'): EventEnvelope {
  return {
    eventId: `e-region-${epoch}-${Math.random()}`,
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 's-1',
    type: 'world.region.joined',
    payload: { name, handle: '123', sizeX: 256, sizeY: 256, epoch },
  } as unknown as EventEnvelope;
}

describe('teleport store (Faz 12)', () => {
  it('Requested → pending fazı; son istek hatırlanır (retry)', () => {
    const store = createTeleportStore();
    store.getState().markRequested({ region: 'KomsuBolge', x: 128 });

    expect(store.getState().phase).toBe('requested');
    expect(store.getState().lastRequest).toEqual({ region: 'KomsuBolge', x: 128 });

    store.getState().applyEvent(teleportEvent('Requested'));
    expect(store.getState().phase).toBe('requested');
  });

  it('Progress → Finished geçişi; Finished fazı perdeyi kapatır', () => {
    const store = createTeleportStore();
    store.getState().markRequested({ region: 'KomsuBolge' });

    store.getState().applyEvent(teleportEvent('Progress'));
    expect(store.getState().phase).toBe('progress');

    store.getState().applyEvent(teleportEvent('Finished'));
    expect(store.getState().phase).toBe('finished');
    expect(store.getState().finishedRegionAtMs).not.toBeNull();
  });

  it('Failed + errorCode ayrımı taşınır (görev §6)', () => {
    const store = createTeleportStore();

    store.getState().applyEvent(
      teleportEvent('Failed', {
        message: 'The destination region is full',
        errorCode: 'DESTINATION_FULL',
      }),
    );

    expect(store.getState().phase).toBe('failed');
    expect(store.getState().errorCode).toBe('DESTINATION_FULL');
    expect(store.getState().message).toBe('The destination region is full');
  });

  it('Bilinmeyen hata kodu null kalır — istemci kod uydurmaz', () => {
    const store = createTeleportStore();

    store.getState().applyEvent(teleportEvent('Failed', { errorCode: 'MYSTERY' }));

    expect(store.getState().errorCode).toBeNull();
  });

  it('Cancelled fazı ve bozuk payload koruması', () => {
    const store = createTeleportStore();

    store.getState().applyEvent(teleportEvent('Cancelled'));
    expect(store.getState().phase).toBe('cancelled');

    const before = store.getState().phase;
    const broken = {
      eventId: 'e-broken',
      occurredAt: '',
      schemaVersion: 1,
      sessionId: null,
      type: 'teleport.state',
      payload: { phase: 'Yok' },
    } as unknown as EventEnvelope;
    store.getState().applyEvent(broken);
    expect(store.getState().phase).toBe(before); // bozuk faz yok sayılır
  });

  it('reset temizler', () => {
    const store = createTeleportStore();
    store.getState().markRequested({ region: 'X' });
    store.getState().applyEvent(teleportEvent('Failed', { errorCode: 'TELEPORT_TIMEOUT' }));

    store.getState().reset();

    expect(store.getState().phase).toBe('idle');
    expect(store.getState().lastRequest).toBeNull();
    expect(store.getState().errorCode).toBeNull();
  });
});

describe('world store region epoch (Faz 12)', () => {
  function seedObject(store: ReturnType<typeof createWorldStore>): void {
    store.getState().applyObjectUpsert({
      objectId: OBJECT_ID,
      localId: 777,
      pcode: 'Prim',
      position: { x: 1, y: 2, z: 3 },
      rotation: { x: 0, y: 0, z: 0, w: 1 },
      scale: { x: 1, y: 1, z: 1 },
      parentId: 0,
    } as unknown as ObjectUpsertPayload);
  }

  it('farklı epoch: eski region entity’leri temizlenir', () => {
    const store = createWorldStore();
    store.getState().applyEvent(regionJoinedEvent(1, 'EskiRegion'));
    seedObject(store);
    expect(Object.keys(store.getState().entities)).toHaveLength(1);

    store.getState().applyEvent(regionJoinedEvent(2, 'YeniRegion'));

    expect(Object.keys(store.getState().entities)).toHaveLength(0); // karışma yok (görev §4)
    expect(store.getState().region?.name).toBe('YeniRegion');
  });

  it('aynı epoch (resume sonrası tekrar): reset YOK — sahne korunur', () => {
    const store = createWorldStore();
    store.getState().applyEvent(regionJoinedEvent(1, 'TestDunya'));
    seedObject(store);
    expect(Object.keys(store.getState().entities)).toHaveLength(1);

    store.getState().applyEvent(regionJoinedEvent(1, 'TestDunya'));

    expect(Object.keys(store.getState().entities)).toHaveLength(1); // entity korunur
    expect(store.getState().region?.name).toBe('TestDunya');
  });

  it('epoch alanı yok (eski olay): 0 kabul edilir; sonraki 0 tekrarı reset üretmez', () => {
    const store = createWorldStore();
    const legacy = {
      eventId: 'e-legacy',
      occurredAt: '',
      schemaVersion: 1,
      sessionId: null,
      type: 'world.region.joined',
      payload: { name: 'TestDunya', handle: '123', sizeX: 256, sizeY: 256 },
    } as unknown as EventEnvelope;

    // Legacy (epoch yok → 0): ilk gelen olay her reset üretir (-1 → 0).
    store.getState().applyEvent(legacy);
    seedObject(store);

    // YENİDEN 0 gelirse (resume sonrası tekrar): aynı epoch → reset YOK, sahne korunur.
    store.getState().applyEvent(regionJoinedEvent(0, 'TestDunya'));
    expect(Object.keys(store.getState().entities)).toHaveLength(1);

    // 1 gelirse (yeni region): farklı epoch → reset ÜRETİR.
    store.getState().applyEvent(regionJoinedEvent(1, 'YeniRegion'));
    expect(Object.keys(store.getState().entities)).toHaveLength(0);
  });
});
