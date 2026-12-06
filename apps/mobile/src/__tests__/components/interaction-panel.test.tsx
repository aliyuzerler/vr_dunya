import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';

import { InteractionPanel } from '@/components/world/interaction-panel';
import { worldConnection } from '@/services/ws/world-connection';
import { useInteractionStore } from '@/state/interaction-store';
import { useWorldStore } from '@/state/world-store';
import type {
  AvatarUpsertPayload,
  EventEnvelope,
  ObjectUpsertPayload,
} from '@opensim-client/contracts';

/**
 * Etkileşim paneli testleri (Faz 11): yakındaki nesne listesi (mesafe sıralı),
 * gesture gönderimi + pending izi, diyalog kartı + yanıt komutu, pasif oturumda
 * dürüst uyarı. sendCommand casuplanır (commandId döner); store durumu render
 * ÖNCESİ hazırlanır (React 19 + RTL v14 deseni — Faz 09 notu).
 */

const SELF_AGENT_ID = '1d5f67b7-63e8-488f-9b06-3301e244345e';
const COMMAND_ID = 'aabbccdd-1111-4222-8333-777788889900';
const OBJECT_ID = 'c7a9e1f2-3333-4444-8555-666677778888';

function seedSelfAndObjects(): void {
  const world = useWorldStore.getState();
  world.applyAvatarUpsert({
    avatarId: SELF_AGENT_ID,
    localId: 1,
    name: null,
    position: { x: 10, y: 20, z: 0 },
    rotation: { x: 0, y: 0, z: 0, w: 1 },
    velocity: null,
  } as unknown as AvatarUpsertPayload);
  world.applyObjectUpsert({
    objectId: OBJECT_ID,
    localId: 777,
    pcode: 'Prim',
    position: { x: 12, y: 20, z: 0 },
    rotation: { x: 0, y: 0, z: 0, w: 1 },
    scale: { x: 1, y: 1, z: 1 },
    parentId: 0,
  } as unknown as ObjectUpsertPayload);
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  useInteractionStore.getState().reset();
  useWorldStore.getState().reset();
});

describe('InteractionPanel (Faz 11)', () => {
  it('pasif oturumda dürüst uyarı gösterir, komut yollamaz', async () => {
    const spy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId, queryByTestId } = await render(
      <InteractionPanel sessionActive={false} selfAgentId={SELF_AGENT_ID} />,
    );

    expect(getByTestId('interaction-unavailable')).toBeTruthy();
    expect(spy).not.toHaveBeenCalled();
    expect(queryByTestId('interaction-panel')).toBeNull();
  });

  it('aktif oturumda yakındaki nesne satırı + Dokun/Otur düğmeleri görünür', async () => {
    seedSelfAndObjects();

    const { getByTestId } = await render(
      <InteractionPanel sessionActive selfAgentId={SELF_AGENT_ID} />,
    );

    const row = getByTestId('interaction-object-777');
    expect(row).toBeTruthy();
    expect(getByTestId('interaction-touch-777')).toBeTruthy();
    expect(getByTestId('interaction-sit-777')).toBeTruthy();
  });

  it('Dokun: object.touch komutu localId ile yollanır + pending izi yazılır', async () => {
    seedSelfAndObjects();
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);

    const { getByTestId } = await render(
      <InteractionPanel sessionActive selfAgentId={SELF_AGENT_ID} />,
    );
    await userEvent.setup({ delay: 0 }).press(getByTestId('interaction-touch-777'));

    expect(spy).toHaveBeenCalledWith('object.touch', { objectLocalId: 777 });
    expect(useInteractionStore.getState().commands[COMMAND_ID]?.status).toBe('pending');
  });

  it('Elle salla: avatar.animation.start wave ile yollanır', async () => {
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);

    const { getByTestId } = await render(
      <InteractionPanel sessionActive selfAgentId={SELF_AGENT_ID} />,
    );
    await userEvent.setup({ delay: 0 }).press(getByTestId('interaction-wave'));

    expect(spy).toHaveBeenCalledWith('avatar.animation.start', { animation: 'wave' });
  });

  it('diyalog kartı: sunucu butonuna basılınca dialog.reply yollanır + kart kapanır', async () => {
    useInteractionStore.getState().applyEvent(
      {
        eventId: 'e-1',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 's-1',
        type: 'world.object.dialog',
        payload: {
          channel: -1234567,
          message: 'Ödeme onayı?',
          objectName: 'Terminal',
          objectId: OBJECT_ID,
          buttons: ['Evet', 'İptal'],
        },
      } as unknown as EventEnvelope,
      SELF_AGENT_ID,
    );
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);

    const { getByTestId } = await render(
      <InteractionPanel sessionActive selfAgentId={SELF_AGENT_ID} />,
    );
    expect(getByTestId('interaction-dialog-message')).toBeTruthy();

    await userEvent.setup({ delay: 0 }).press(getByTestId('interaction-dialog-button-0'));

    expect(spy).toHaveBeenCalledWith('dialog.reply', {
      channel: -1234567,
      buttonIndex: 0,
      buttonLabel: 'Evet',
      objectId: OBJECT_ID,
    });
    await waitFor(() => {
      expect(useInteractionStore.getState().activeDialog).toBeNull();
    });
  });

  it('onay durumu: animation komutu gerçek olayla confirmed olduğunda rozet görünür', async () => {
    useInteractionStore.getState().trackCommand(COMMAND_ID, 'wave');
    useInteractionStore.getState().applyEvent(
      {
        eventId: 'e-2',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 's-1',
        type: 'world.avatar.animation',
        payload: { avatarId: SELF_AGENT_ID, animations: ['wave'] },
      } as unknown as EventEnvelope,
      SELF_AGENT_ID,
    );

    const { getByTestId } = await render(
      <InteractionPanel sessionActive selfAgentId={SELF_AGENT_ID} />,
    );

    expect(getByTestId('interaction-status-list')).toBeTruthy();
    expect(getByTestId('interaction-active-animations')).toBeTruthy();
  });
});
