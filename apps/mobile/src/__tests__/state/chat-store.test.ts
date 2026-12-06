import type { EventEnvelope } from '@opensim-client/contracts';

import { CHAT_MAX_ENTRIES, createChatStore, useChatStore } from '@/state/chat-store';

/** Sözleşme zarfı üretici (test verisi — chat-message şeması alanlarıyla). */
function chatEnvelope(
  eventId: string,
  overrides: Partial<{
    from: string;
    fromAgentId: string | null;
    sourceType: 'Agent' | 'Object' | 'System';
    chatType: string;
    message: string;
  }> = {},
): EventEnvelope {
  return {
    eventId,
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 'ses-1',
    type: 'chat.message',
    payload: {
      from: overrides.from ?? 'Dost Bir',
      fromAgentId: overrides.fromAgentId ?? '8f8c1d2e-1111-4222-8333-444455556666',
      sourceType: overrides.sourceType ?? 'Agent',
      chatType: overrides.chatType ?? 'Normal',
      audibleLevel: 'Fully',
      message: overrides.message ?? 'merhaba dünya',
      position: { x: 128, y: 128, z: 21 },
    },
  } as EventEnvelope;
}

describe('chat store (Faz 09)', () => {
  it('chat.message: sıralı liste ekler (seq artar)', () => {
    const store = createChatStore();
    store.getState().applyEvent(chatEnvelope('e-1', { message: 'bir' }));
    store.getState().applyEvent(chatEnvelope('e-2', { message: 'iki' }));

    const entries = store.getState().entries;
    expect(entries.map((entry) => entry.message)).toEqual(['bir', 'iki']);
    expect(entries[1].seq).toBeGreaterThan(entries[0].seq);
  });

  it('aynı eventId tekrar: dedup (sayaç artar, liste değişmez)', () => {
    const store = createChatStore();
    store.getState().applyEvent(chatEnvelope('e-1', { message: 'bir' }));
    store.getState().applyEvent(chatEnvelope('e-1', { message: 'bir' }));

    expect(store.getState().entries).toHaveLength(1);
    expect(store.getState().duplicatesIgnored).toBe(1);
  });

  it('üst sınır: en eski mesaj tahliye edilir (sayaç tutulur)', () => {
    const store = createChatStore();
    for (let i = 0; i < CHAT_MAX_ENTRIES + 3; i++) {
      store.getState().applyEvent(chatEnvelope(`e-${i}`, { message: `m${i}` }));
    }

    const state = store.getState();
    expect(state.entries).toHaveLength(CHAT_MAX_ENTRIES);
    expect(state.entries[0].message).toBe('m3'); // ilk üçü düştü
    expect(state.evicted).toBe(3);
  });

  it('bozuk payload: çökertmez, eklemesiz yoksayar', () => {
    const store = createChatStore();
    store.getState().applyEvent({
      eventId: 'e-bad',
      occurredAt: '2026-12-06T12:00:00Z',
      schemaVersion: 1,
      sessionId: 'ses-1',
      type: 'chat.message',
      payload: { from: '', message: '' }, // sözleşme dışı (boş alanlar)
    } as unknown as EventEnvelope);
    store.getState().applyEvent({
      eventId: 'e-bad2',
      occurredAt: '2026-12-06T12:00:00Z',
      schemaVersion: 1,
      sessionId: 'ses-1',
      type: 'chat.message',
      payload: null,
    } as unknown as EventEnvelope);

    expect(store.getState().entries).toHaveLength(0);
  });

  it('bilinmeyen chatType: yoksayılır (sözleşme enum dışı)', () => {
    const store = createChatStore();
    store.getState().applyEvent(chatEnvelope('e-odd', { chatType: 'Alien' }));
    expect(store.getState().entries).toHaveLength(0);
  });

  it('chat.message dışı olaylar yoksayılır', () => {
    const store = createChatStore();
    store.getState().applyEvent({
      eventId: 'e-world',
      occurredAt: '2026-12-06T12:00:00Z',
      schemaVersion: 1,
      sessionId: 'ses-1',
      type: 'world.region.joined',
      payload: { name: 'B', handle: '1', sizeX: 256, sizeY: 256 },
    } as unknown as EventEnvelope);
    expect(store.getState().entries).toHaveLength(0);
  });

  it('reset: liste, dedup kümesi ve sayaçlar sıfırlanır; tekrar alım işlenir', () => {
    const store = createChatStore();
    store.getState().applyEvent(chatEnvelope('e-1'));
    store.getState().reset();

    expect(store.getState().entries).toHaveLength(0);
    expect(store.getState().duplicatesIgnored).toBe(0);

    // reset sonrası aynı eventId yeniden işlenebilir (dedup kümesi temizlendi)
    store.getState().applyEvent(chatEnvelope('e-1'));
    expect(store.getState().entries).toHaveLength(1);
  });

  it('tekil örnek: connection-store reset ile birlikte sıfırlanır', () => {
    useChatStore.getState().applyEvent(chatEnvelope('e-x'));
    expect(useChatStore.getState().entries).toHaveLength(1);
    useChatStore.getState().reset();
    expect(useChatStore.getState().entries).toHaveLength(0);
  });
});
