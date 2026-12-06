import { act, render, userEvent, waitFor } from '@testing-library/react-native';
import type { EventEnvelope } from '@opensim-client/contracts';

import ChatScreen from '@/app/chat';
import { worldConnection } from '@/services/ws/world-connection';
import { useChatStore } from '@/state/chat-store';
import { useConnectionStore } from '@/state/connection-store';
import { strings } from '@/strings';

/**
 * Sohbet ekranı (Faz 09): listeleme + chat.send gönderimi.
 * worldConnection.sendCommand casuslanır (protokol test edilmez; ekran düzeyi).
 * Girdi: userEvent (kontrollü TextInput için RTL v14 deseni).
 */
describe('ChatScreen (Faz 09)', () => {
  const setActive = (active: boolean) => {
    useConnectionStore.setState({
      status: active ? 'connected' : 'disconnected',
      sessionStatus: active ? 'Active' : null,
      sessionId: active ? 'ses-1' : null,
    });
  };

  afterEach(() => {
    jest.restoreAllMocks();
    useChatStore.getState().reset();
    setActive(false);
  });

  it('boş durum: chat-empty etiketli mesaj görünür', async () => {
    const { getByTestId } = await render(<ChatScreen />);
    expect(getByTestId('chat-empty')).toBeTruthy();
  });

  it('aktif oturumda mesaj yazıp gönder: chat.send komutu yollanır', async () => {
    setActive(true);
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<ChatScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.type(getByTestId('chat-input'), 'merhaba dünya');
    await user.press(getByTestId('chat-send'));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('chat.send', {
        message: 'merhaba dünya',
        chatType: 'Normal',
      });
    });
  });

  it('aktif oturum yokken gönderim çalışmaz (sahte başarı yok)', async () => {
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<ChatScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.type(getByTestId('chat-input'), 'merhaba');
    await user.press(getByTestId('chat-send'));

    expect(sendSpy).not.toHaveBeenCalled();
    expect(getByTestId('chat-unavailable')).toBeTruthy();
  });

  it('Fısıltı/Bağırma seçimi chatType\u2019ı değiştirir', async () => {
    setActive(true);
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<ChatScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.press(getByTestId('chat-type-shout'));
    await user.type(getByTestId('chat-input'), 'selam');
    await user.press(getByTestId('chat-send'));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('chat.send', { message: 'selam', chatType: 'Shout' });
    });
  });

  it('store\u2019daki mesajlar listede görünür (gönderen + mesaj)', async () => {
    const { getByText } = await render(<ChatScreen />);
    act(() => {
      useChatStore.getState().applyEvent({
        eventId: 'e-1',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 'ses-1',
        type: 'chat.message',
        payload: {
          from: 'Dost Bir',
          fromAgentId: '8f8c1d2e-1111-4222-8333-444455556666',
          sourceType: 'Agent',
          chatType: 'Normal',
          audibleLevel: 'Fully',
          message: 'görüntülenen mesaj',
          position: { x: 1, y: 2, z: 3 },
        },
      } as unknown as EventEnvelope);
    });

    await waitFor(() => {
      expect(getByText('görüntülenen mesaj')).toBeTruthy();
    });
    expect(getByText(strings.chat.title)).toBeTruthy();
  });
});
