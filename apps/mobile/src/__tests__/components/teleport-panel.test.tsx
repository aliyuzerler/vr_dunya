import { cleanup, render, userEvent } from '@testing-library/react-native';

import { TeleportPanel } from '@/components/world/teleport-panel';
import { worldConnection } from '@/services/ws/world-connection';
import { useTeleportStore } from '@/state/teleport-store';
import type { EventEnvelope } from '@opensim-client/contracts';

/**
 * Teleport UI testleri (Faz 12 — prompts/12 Görev 7): form → komut + pending
 * perdesi; Failed hata kartı (errorCode ayrımı) → retry; perde yalnız gerçek
 * teleport.state ile açılır/kapanır (sahte varış yok). sendCommand casuplanır.
 */

const COMMAND_ID = 'aabbccdd-1111-4222-8333-777788889900';

function teleportEvent(phase: string, payload: Record<string, unknown> = {}): EventEnvelope {
  return {
    eventId: `e-${phase}`,
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 's-1',
    type: 'teleport.state',
    payload: { phase, ...payload },
  } as unknown as EventEnvelope;
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  useTeleportStore.getState().reset();
});

describe('TeleportPanel (Faz 12)', () => {
  it('form: region girilip gönderilince teleport.request yollanır + perde açılır', async () => {
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);
    const { getByTestId, queryByTestId } = await render(<TeleportPanel sessionActive />);

    expect(queryByTestId('teleport-curtain')).toBeNull(); // istek öncesi perde yok

    await userEvent.setup({ delay: 0 }).type(getByTestId('teleport-region-input'), 'KomsuBolge');
    await userEvent.setup({ delay: 0 }).press(getByTestId('teleport-send'));

    expect(spy).toHaveBeenCalledWith('teleport.request', { region: 'KomsuBolge' });
    expect(getByTestId('teleport-curtain')).toBeTruthy(); // pending perdesi (istek sonrası)
  });

  it('boş region gönderilmez', async () => {
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);
    const { getByTestId } = await render(<TeleportPanel sessionActive />);

    await userEvent.setup({ delay: 0 }).press(getByTestId('teleport-send'));

    expect(spy).not.toHaveBeenCalled();
  });

  it('pasif oturumda form dürüst uyarı gösterir', async () => {
    const { getByTestId } = await render(<TeleportPanel sessionActive={false} />);

    expect(getByTestId('teleport-unavailable')).toBeTruthy();
  });

  it('Failed: hata kartı errorCode metniyle gelir; retry son isteği yeniden yollar', async () => {
    const spy = jest.spyOn(worldConnection, 'sendCommand').mockReturnValue(COMMAND_ID);
    useTeleportStore.getState().markRequested({ region: 'DoluRegion' });
    useTeleportStore
      .getState()
      .applyEvent(teleportEvent('Failed', { message: 'full', errorCode: 'DESTINATION_FULL' }));

    const { getByTestId, queryByTestId } = await render(<TeleportPanel sessionActive />);

    expect(queryByTestId('teleport-curtain')).toBeNull(); // perde kapandı
    expect(getByTestId('teleport-error-card')).toBeTruthy();
    expect(getByTestId('teleport-error-text').props.children).toContain('DESTINATION_FULL');

    await userEvent.setup({ delay: 0 }).press(getByTestId('teleport-retry'));

    expect(spy).toHaveBeenCalledWith('teleport.request', { region: 'DoluRegion' });
    expect(getByTestId('teleport-curtain')).toBeTruthy(); // yeniden beklemede
  });

  it('Finished: perde kapalı kalır, hata kartı yok', async () => {
    useTeleportStore.getState().markRequested({ region: 'KomsuBolge' });
    useTeleportStore.getState().applyEvent(teleportEvent('Finished'));

    const { getByTestId, queryByTestId } = await render(<TeleportPanel sessionActive />);

    expect(queryByTestId('teleport-curtain')).toBeNull();
    expect(queryByTestId('teleport-error-card')).toBeNull();
    expect(getByTestId('teleport-panel')).toBeTruthy(); // form geri döndü
  });
});
