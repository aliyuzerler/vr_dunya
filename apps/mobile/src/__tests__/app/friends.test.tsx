import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';

import FriendsScreen from '@/app/friends';
import { worldConnection } from '@/services/ws/world-connection';
import { useConnectionStore } from '@/state/connection-store';
import { useFriendsStore } from '@/state/friends-store';
import { strings } from '@/strings';

/**
 * Arkadaşlar ekranı (Faz 09): canlı liste + teklif akışı.
 * worldConnection.sendCommand casuslanır; store durumu render ÖNCESİ hazırlanır
 * (React 19 + RTL v14: mount sonrası act-güncellemesi sonraki render'ı
 * kesintiye uğratabiliyor — pre-render hazırlık bu tuzağı ortadan kaldırır).
 */
describe('FriendsScreen (Faz 09)', () => {
  const FRIEND_ID = '8f8c1d2e-1111-4222-8333-444455556666';
  const FRIEND_ID_2 = '7b7c2e3f-2222-4222-8333-444455556666';
  const IM_SESSION = '9a9d2e3f-1111-4222-8333-555566667777';

  const setActive = (active: boolean) => {
    useConnectionStore.setState({
      status: active ? 'connected' : 'disconnected',
      sessionStatus: active ? 'Active' : null,
      sessionId: active ? 'ses-1' : null,
    });
  };

  /** Render öncesi store hazırlığı: bileşen henüz yok — React act gerekmez. */
  const applyEvent = (type: string, payload: Record<string, unknown>) => {
    useFriendsStore.getState().applyEvent({
      eventId: `ev-${type}-${Math.random().toString(36).slice(2)}`,
      occurredAt: '2026-12-06T12:00:00Z',
      schemaVersion: 1,
      sessionId: 'ses-1',
      type: type as never,
      payload,
    } as never);
  };

  afterEach(() => {
    cleanup();
    jest.restoreAllMocks();
    useFriendsStore.getState().reset();
    setActive(false);
  });

  it('arkadaş yokken boş durum açık etiketlidir (sahte liste yok)', async () => {
    const { getByTestId } = await render(<FriendsScreen />);
    expect(getByTestId('friends-empty')).toBeTruthy();
  });

  it('friends.snapshot: canlı liste (isim + çevrim durumu) görünür', async () => {
    applyEvent('friends.snapshot', {
      friends: [
        { friendId: FRIEND_ID, name: 'Dost Bir', online: true },
        { friendId: FRIEND_ID_2, name: 'Dost İki', online: false },
      ],
    });
    const { getByTestId, getByText } = await render(<FriendsScreen />);

    expect(getByTestId('friends-list')).toBeTruthy();
    expect(getByTestId(`friend-row-${FRIEND_ID.slice(0, 8)}`)).toBeTruthy();
    expect(getByText('Dost Bir')).toBeTruthy();
    expect(getByText(strings.friends.onlineLabel)).toBeTruthy();
    expect(getByText(strings.friends.offlineLabel)).toBeTruthy();
  });

  it('geçerli UUID ile teklif gönderilir; geçersizken gönderim kapalı', async () => {
    setActive(true);
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<FriendsScreen />);
    const user = userEvent.setup({ delay: 0 });

    // Geçersiz girdi: gönderilemez + ipucu görünür
    await user.type(getByTestId('friends-agent-id-input'), 'not-a-uuid');
    await user.press(getByTestId('friends-send-offer'));
    expect(sendSpy).not.toHaveBeenCalled();
    expect(getByTestId('friends-invalid-agent-id')).toBeTruthy();

    // Girdiyi temizle, geçerli UUID + mesaj yaz, gönder
    await user.clear(getByTestId('friends-agent-id-input'));
    await user.type(getByTestId('friends-agent-id-input'), FRIEND_ID_2);
    await user.type(getByTestId('friends-message-input'), 'arkadaş olalım');
    await user.press(getByTestId('friends-send-offer'));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('friends.offer', {
        agentId: FRIEND_ID_2,
        message: 'arkadaş olalım',
      });
    });
  });

  it('gelen teklif: Kabul et → friends.accept komutu + teklif kuyruktan düşer', async () => {
    setActive(true);
    applyEvent('friends.offer', {
      friendId: FRIEND_ID,
      name: 'Teklif Eden',
      imSessionId: IM_SESSION,
      message: null,
    });
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<FriendsScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.press(getByTestId(`friends-accept-${IM_SESSION.slice(0, 8)}`));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('friends.accept', {
        friendId: FRIEND_ID,
        imSessionId: IM_SESSION,
      });
    });
    expect(useFriendsStore.getState().offers).toHaveLength(0);
  });

  it('gelen teklif: Reddet → friends.decline komutu', async () => {
    setActive(true);
    applyEvent('friends.offer', {
      friendId: FRIEND_ID,
      name: 'Teklif Eden',
      imSessionId: IM_SESSION,
      message: null,
    });
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<FriendsScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.press(getByTestId(`friends-decline-${IM_SESSION.slice(0, 8)}`));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('friends.decline', {
        friendId: FRIEND_ID,
        imSessionId: IM_SESSION,
      });
    });
  });

  it('arkadaşlık bitir: friends.remove komutu', async () => {
    setActive(true);
    applyEvent('friends.snapshot', {
      friends: [{ friendId: FRIEND_ID, name: 'Dost Bir', online: false }],
    });
    const sendSpy = jest.spyOn(worldConnection, 'sendCommand');
    const { getByTestId } = await render(<FriendsScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.press(getByTestId(`friend-remove-${FRIEND_ID.slice(0, 8)}`));

    await waitFor(() => {
      expect(sendSpy).toHaveBeenCalledWith('friends.remove', { friendId: FRIEND_ID });
    });
  });
});
