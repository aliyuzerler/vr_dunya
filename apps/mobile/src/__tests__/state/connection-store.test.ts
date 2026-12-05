import type { EventEnvelope } from '@opensim-client/contracts';

import { createConnectionStore } from '@/state/connection-store';

/** Sözleşme zarfı üretici (test verisi — şema alanları gerçek biçimde). */
function envelope(type: string, sessionId: string | null, payload: unknown): EventEnvelope {
  return {
    eventId: 'e-' + type,
    occurredAt: '2026-12-05T00:00:00Z',
    schemaVersion: 1,
    sessionId,
    type: type as EventEnvelope['type'],
    payload: payload as Record<string, unknown>,
  };
}

describe('createConnectionStore', () => {
  it('session.state: oturum durumu ve sessionId güncellenir', () => {
    const store = createConnectionStore();
    store
      .getState()
      .applyEvent(envelope('session.state', 'ses-1', { status: 'Active', reconnectState: 'None' }));

    expect(store.getState().sessionStatus).toBe('Active');
    expect(store.getState().sessionId).toBe('ses-1');
    expect(store.getState().lastEventAt).not.toBeNull();
  });

  it('world.region.joined: bölge adı güncellenir', () => {
    const store = createConnectionStore();
    store.getState().applyEvent(
      envelope('world.region.joined', 'ses-1', {
        name: 'OpenSim Bölgesi',
        handle: '1',
        sizeX: 256,
        sizeY: 256,
      }),
    );

    expect(store.getState().regionName).toBe('OpenSim Bölgesi');
  });

  it('system.warning: gösterilebilir bildirim mesajı saklanır', () => {
    const store = createConnectionStore();
    store.getState().applyEvent(
      envelope('system.warning', null, {
        level: 'warning',
        code: 'GRID_DISCONNECTED',
        message: 'Grid bağlantısı koptu',
      }),
    );

    expect(store.getState().lastNotice).toBe('Grid bağlantısı koptu');
  });

  it('diğer olaylar yalnız lastEventAt günceller', () => {
    const store = createConnectionStore();
    store.getState().applyEvent(
      envelope('world.avatar.upsert', 'ses-1', {
        avatarId: 'a-1',
        localId: 1,
        position: { x: 0, y: 0, z: 0 },
        rotation: { x: 0, y: 0, z: 0, w: 1 },
      }),
    );

    expect(store.getState().lastEventAt).not.toBeNull();
    expect(store.getState().sessionStatus).toBeNull();
    expect(store.getState().regionName).toBeNull();
  });

  it('setStatus taşıma durumunu değiştirir', () => {
    const store = createConnectionStore();
    store.getState().setStatus('connecting');
    expect(store.getState().status).toBe('connecting');
  });

  it('reset tüm alanları sıfırlar', () => {
    const store = createConnectionStore();
    store
      .getState()
      .applyEvent(envelope('session.state', 'ses-1', { status: 'Active', reconnectState: 'None' }));
    store.getState().applyEvent(
      envelope('world.region.joined', 'ses-1', {
        name: 'Bölge',
        handle: '1',
        sizeX: 256,
        sizeY: 256,
      }),
    );

    store.getState().reset();

    expect(store.getState().status).toBe('disconnected');
    expect(store.getState().sessionId).toBeNull();
    expect(store.getState().sessionStatus).toBeNull();
    expect(store.getState().regionName).toBeNull();
    expect(store.getState().lastEventAt).toBeNull();
    expect(store.getState().lastNotice).toBeNull();
  });
});
