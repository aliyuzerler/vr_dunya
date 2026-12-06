import type { EventEnvelope } from '@opensim-client/contracts';

import { useWorldStore } from '@/state/world-store';
import { createConnectionStore } from '@/state/connection-store';
import { avatarInterpolationBuffer } from '@/world/avatar-interpolation';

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

  it('Faz 12 — session.state sessionId DEĞİŞTİYSE yeni logindir: dünya state temizlenir', () => {
    useWorldStore.getState().reset(); // tekil store: önceki testlerin entities'inden arındır
    const store = createConnectionStore();
    store
      .getState()
      .applyEvent(envelope('session.state', 'ses-1', { status: 'Active', reconnectState: 'None' }));
    // Tekil world-store'a bir entity koy (applyEvent dağıtımıyla)
    store.getState().applyEvent(
      envelope('world.object.upsert', 'ses-1', {
        objectId: 'c7a9e1f2-3333-4444-8555-666677778888',
        localId: 777,
        pcode: 'Prim',
        position: { x: 1, y: 2, z: 3 },
        rotation: { x: 0, y: 0, z: 0, w: 1 },
        scale: { x: 1, y: 1, z: 1 },
        parentId: 0,
      }),
    );
    expect(Object.keys(useWorldStore.getState().entities)).toHaveLength(1);

    // AYNI sessionId (resume): reset YOK — sahne korunur (prompts/12 Görev 5).
    store
      .getState()
      .applyEvent(envelope('session.state', 'ses-1', { status: 'Active', reconnectState: 'None' }));
    expect(Object.keys(useWorldStore.getState().entities)).toHaveLength(1);

    // FARKLI sessionId (yeni login): eski region entity'leri KARIŞMAZ (görev §4).
    store
      .getState()
      .applyEvent(envelope('session.state', 'ses-2', { status: 'Active', reconnectState: 'None' }));
    expect(Object.keys(useWorldStore.getState().entities)).toHaveLength(0);
    useWorldStore.getState().reset();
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
    expect(store.getState().selfAgentId).toBeNull();
    expect(store.getState().regionName).toBeNull();
    expect(store.getState().lastEventAt).toBeNull();
    expect(store.getState().lastNotice).toBeNull();
  });

  it('session.state agentId: selfAgentId set edilir (Faz 08 self-avatar işareti)', () => {
    const store = createConnectionStore();
    const agentId = '33333333-3333-4333-8333-333333333333';
    store.getState().applyEvent(
      envelope('session.state', 'ses-1', {
        status: 'Active',
        reconnectState: 'None',
        agentId,
      }),
    );
    expect(store.getState().selfAgentId).toBe(agentId);
  });

  it('session.state agentId yok/null: selfAgentId null kalır', () => {
    const store = createConnectionStore();
    store
      .getState()
      .applyEvent(
        envelope('session.state', 'ses-1', { status: 'AwaitingGrid', reconnectState: 'Pending' }),
      );
    expect(store.getState().selfAgentId).toBeNull();
  });

  it('avatar transform: interpolasyon tamponu beslenir (Faz 08 yumuşatma kaynağı)', async () => {
    const store = createConnectionStore();
    const position = { x: 1, y: 2, z: 3 };
    const rotation = { x: 0, y: 0, z: 0, w: 1 };
    store.getState().applyEvent(
      envelope('world.avatar.upsert', 'ses-1', {
        avatarId: 'a-1',
        localId: 1,
        name: 'Test',
        position,
        rotation,
      }),
    );
    // İki olay farklı alım zaman damgası taşısın diye kısa bekleme
    // (aynı ms içinde gelen transform out-of-order sayılır — doğru davranış).
    await new Promise((resolve) => setTimeout(resolve, 5));
    store.getState().applyEvent(
      envelope('world.avatar.transform', 'ses-1', {
        avatarId: 'a-1',
        localId: 1,
        position: { x: 5, y: 2, z: 3 },
        rotation,
      }),
    );

    // Gecikme penceresi ötesi: dead-reckoning bölgesi (hız x=1→5'den).
    const now = Date.now() + 500;
    expect(avatarInterpolationBuffer.trackedAvatars()).toContain('a-1');
    const sample = avatarInterpolationBuffer.sampleAt('a-1', now);
    expect(sample).not.toBeNull();
    expect(sample!.position.x).toBeGreaterThanOrEqual(5);

    // remove → tampon temizlenir.
    store
      .getState()
      .applyEvent(envelope('world.avatar.remove', 'ses-1', { avatarId: 'a-1', localId: 1 }));
    expect(avatarInterpolationBuffer.trackedAvatars()).not.toContain('a-1');
  });

  it('reset interpolasyon tamponunu da temizler', () => {
    const store = createConnectionStore();
    store.getState().applyEvent(
      envelope('world.avatar.upsert', 'ses-1', {
        avatarId: 'a-1',
        localId: 1,
        name: null,
        position: { x: 0, y: 0, z: 0 },
        rotation: { x: 0, y: 0, z: 0, w: 1 },
      }),
    );
    expect(avatarInterpolationBuffer.trackedAvatars()).toContain('a-1');
    store.getState().reset();
    expect(avatarInterpolationBuffer.trackedAvatars()).toEqual([]);
  });
});
