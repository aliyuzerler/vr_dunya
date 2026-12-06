import type { EventEnvelope } from '@opensim-client/contracts';

import { createInteractionStore } from '@/state/interaction-store';

/**
 * Etkileşim store testleri (Faz 11 — prompts/11 §3/§6): pending izleme
 * (optimistic UI — onay SADECE gerçek world.avatar.animation olayıyla),
 * command.rejected geri alma, script diyalog kuyruğu, bozuk payload koruması.
 */

const SELF_AGENT_ID = '1d5f67b7-63e8-488f-9b06-3301e244345e';
const OTHER_AGENT_ID = '2d5f67b7-63e8-488f-9b06-3301e244345e';
const COMMAND_ID = 'aabbccdd-1111-4222-8333-777788889900';
const COMMAND_ID_2 = 'aabbccdd-1111-4222-8333-777788889901';
const OBJECT_ID = '9a9d2e3f-1111-4222-8333-555566667777';

function event(
  type: string,
  payload: Record<string, unknown>,
  eventId = `e-${type}-${Math.random()}`,
): EventEnvelope {
  return {
    eventId,
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 's-1',
    type,
    payload,
  } as unknown as EventEnvelope;
}

describe('interaction store (Faz 11)', () => {
  it('trackCommand: pending iz yazılır; sahte commandId izlenmez', () => {
    const store = createInteractionStore();
    store.getState().trackCommand(COMMAND_ID, 'wave');
    store.getState().trackCommand(null, 'dance');
    store.getState().trackCommand('bozuk-id', 'dance');

    expect(store.getState().commands[COMMAND_ID]?.status).toBe('pending');
    expect(Object.keys(store.getState().commands)).toHaveLength(1);
  });

  it('world.avatar.animation (self): pending animation ONAYLANIR + selfAnimations güncellenir', () => {
    const store = createInteractionStore();
    store.getState().trackCommand(COMMAND_ID, 'wave');

    store.getState().applyEvent(
      event('world.avatar.animation', {
        avatarId: SELF_AGENT_ID,
        animations: ['wave', '8f8c1d2e-1111-4222-8333-444455556666'],
      }),
      SELF_AGENT_ID,
    );

    // Onay GERÇEK grid delta'sıyla geldi — sahte başarı yok (görev §3).
    expect(store.getState().commands[COMMAND_ID]?.status).toBe('confirmed');
    expect(store.getState().selfAnimations).toEqual([
      'wave',
      '8f8c1d2e-1111-4222-8333-444455556666',
    ]);
  });

  it('world.avatar.animation (başkası): yoksayılır — self değil', () => {
    const store = createInteractionStore();
    store.getState().trackCommand(COMMAND_ID, 'wave');

    store
      .getState()
      .applyEvent(
        event('world.avatar.animation', { avatarId: OTHER_AGENT_ID, animations: ['wave'] }),
        SELF_AGENT_ID,
      );

    expect(store.getState().commands[COMMAND_ID]?.status).toBe('pending');
    expect(store.getState().selfAnimations).toHaveLength(0);
  });

  it('command.rejected: pending iz REDDEDİLDİ olarak geri alınır (optimistic geri alma)', () => {
    const store = createInteractionStore();
    store.getState().trackCommand(COMMAND_ID, 'dance');
    store.getState().trackCommand(COMMAND_ID_2, 'wave');

    store
      .getState()
      .applyEvent(
        event('command.rejected', { commandId: COMMAND_ID, code: 'RATE_LIMITED' }),
        SELF_AGENT_ID,
      );

    expect(store.getState().commands[COMMAND_ID]?.status).toBe('rejected');
    expect(store.getState().commands[COMMAND_ID]?.rejectionCode).toBe('RATE_LIMITED');
    // Diğer iz etkilenmez.
    expect(store.getState().commands[COMMAND_ID_2]?.status).toBe('pending');
  });

  it('world.object.dialog: aktif diyalog yazılır; butonlar yalnız sunucudan', () => {
    const store = createInteractionStore();

    store.getState().applyEvent(
      event('world.object.dialog', {
        channel: -1234567,
        message: 'Ödeme onayı?',
        objectName: 'Terminal',
        objectId: OBJECT_ID,
        buttons: ['Evet', 'İptal'],
      }),
      SELF_AGENT_ID,
    );

    const dialog = store.getState().activeDialog;
    expect(dialog?.channel).toBe(-1234567);
    expect(dialog?.message).toBe('Ödeme onayı?');
    expect(dialog?.buttons).toEqual(['Evet', 'İptal']);
    expect(dialog?.objectId).toBe(OBJECT_ID);

    store.getState().dismissDialog();
    expect(store.getState().activeDialog).toBeNull();
  });

  it('bozuk diyalog payload çökertmez: hatalı objectId yoksayılır', () => {
    const store = createInteractionStore();

    store.getState().applyEvent(
      event('world.object.dialog', {
        channel: 0,
        message: 'm',
        objectName: 'o',
        objectId: 'not-a-uuid',
        buttons: ['x'],
      }),
      SELF_AGENT_ID,
    );

    expect(store.getState().activeDialog).toBeNull();
  });

  it('bozuk animation payload yoksayılır (dizi değil)', () => {
    const store = createInteractionStore();

    store
      .getState()
      .applyEvent(
        event('world.avatar.animation', { avatarId: SELF_AGENT_ID, animations: 'wave' }),
        SELF_AGENT_ID,
      );

    expect(store.getState().selfAnimations).toHaveLength(0);
  });

  it('applyInteractionEvent yalnız ilgili olay türlerini iletir', () => {
    const seen: unknown[] = [];
    const fake = { applyEvent: (e: EventEnvelope) => seen.push(e.type) } as unknown as {
      applyEvent(event: EventEnvelope, selfAgentId: string | null): void;
    };

    const { applyInteractionEvent } = jest.requireActual(
      '@/state/interaction-store',
    ) as typeof import('@/state/interaction-store');
    applyInteractionEvent(event('chat.message', { message: 'm' }), fake, null);
    applyInteractionEvent(
      event('world.avatar.animation', { avatarId: SELF_AGENT_ID, animations: ['wave'] }),
      fake,
      SELF_AGENT_ID,
    );

    expect(seen).toEqual(['world.avatar.animation']);
  });

  it('reset: izler, diyalog ve animasyonlar temizlenir', () => {
    const store = createInteractionStore();
    store.getState().trackCommand(COMMAND_ID, 'wave');
    store.getState().applyEvent(
      event('world.object.dialog', {
        channel: 0,
        message: 'm',
        objectName: 'o',
        objectId: OBJECT_ID,
        buttons: ['x'],
      }),
      SELF_AGENT_ID,
    );

    store.getState().reset();

    expect(store.getState().commands).toEqual({});
    expect(store.getState().activeDialog).toBeNull();
    expect(store.getState().selfAnimations).toHaveLength(0);
  });
});
