import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';

import PrivacyScreen from '@/app/privacy';
import { GatewayApiClient } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';

/**
 * Gizlilik ve Güvenlik ekranı testleri (Faz 14 — prompts/14 Görev 1, 4, 5):
 * ayar render + kaydetme, engelleme/çözme, şikâyet gönderme + durum listesi,
 * hesap silme talebi (onay akışı 7 gün bekleme mesajıyla dürüst).
 * Gateway client mock'lanır (sahte veri değil: sözleşmeli DTO biçimleri).
 */

const SETTINGS_VIEW = {
  allowDirectMessages: 'Friends' as const,
  showOnlineStatus: true,
  friendListVisibility: 'Friends' as const,
  showLocation: false,
  updatedAt: '2026-12-06T12:00:00Z',
};

function makeClientMock() {
  return {
    getPrivacySettings: jest.fn().mockResolvedValue(SETTINGS_VIEW),
    updatePrivacySettings: jest.fn().mockResolvedValue(SETTINGS_VIEW),
    getBlocks: jest.fn().mockResolvedValue({
      items: [
        { appUserId: '22222222-2222-4222-8222-222222222222', blockedAt: '2026-12-06T12:00:00Z' },
      ],
    }),
    blockUser: jest.fn().mockResolvedValue({ blocked: [] }),
    unblockUser: jest.fn().mockResolvedValue({ blocked: [] }),
    getMyReports: jest.fn().mockResolvedValue({
      items: [
        {
          caseId: 'c-1',
          status: 'Open' as const,
          targetType: 'User' as const,
          reasonCode: 'Spam' as const,
          createdAt: '2026-12-06T12:00:00Z',
          updatedAt: '2026-12-06T12:00:00Z',
        },
      ],
    }),
    reportTarget: jest.fn().mockResolvedValue({ caseId: 'c-2', status: 'Open' }),
    exportAccount: jest.fn().mockResolvedValue({
      appUserId: '11111111-1111-4111-8111-111111111111',
      privacy: null,
      blocks: [],
      mutes: [],
      reportsFiled: [],
      wallet: null,
      entitlements: [],
      activeBan: null,
    }),
    requestAccountDeletion: jest.fn().mockResolvedValue({
      requestId: 'd-1',
      status: 'Scheduled',
      gracePeriodEndsAt: '2026-12-13T12:00:00Z',
    }),
  };
}

async function renderScreen() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return await render(
    <QueryClientProvider client={queryClient}>
      <PrivacyScreen />
    </QueryClientProvider>,
  );
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  useAuthStore.setState({ status: 'loggedOut', accessToken: null });
});

describe('Gizlilik ve Güvenlik ekranı (Faz 14)', () => {
  it('giriş yoksa dürüst uyarı', async () => {
    useAuthStore.setState({ status: 'loggedOut', accessToken: null });

    const screen = await renderScreen();

    expect(screen.getByTestId('privacy-auth-required')).toBeTruthy();
  });

  it('ayarlar + engellenenler + şikâyet durumu render olur', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const client = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();

    await waitFor(() => {
      expect(screen.getByTestId('privacy-switch-online')).toBeTruthy();
    });
    expect(screen.getByTestId('privacy-unblock-22222222-2222-4222-8222-222222222222')).toBeTruthy();
  });

  it('Kaydet: mevcut ayarlarla PUT isteği atar', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const client = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('privacy-save')).toBeTruthy();
    });
    await user.press(screen.getByTestId('privacy-save'));

    await waitFor(() => {
      expect(client.updatePrivacySettings).toHaveBeenCalledTimes(1);
    });
    const [token, payload] = client.updatePrivacySettings.mock.calls[0];
    expect(token).toBe('tok');
    // Gövde updatedAt İÇERMEZ (yalnız dört ayar alanı — sözleşme).
    expect(payload).toEqual({
      allowDirectMessages: 'Friends',
      showOnlineStatus: true,
      friendListVisibility: 'Friends',
      showLocation: false,
    });
  });

  it('Engelle: kimlik alanı doluysa blockUser çağrılır', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const client = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('privacy-block-input')).toBeTruthy();
    });
    await user.type(
      screen.getByTestId('privacy-block-input'),
      '33333333-3333-4333-8333-333333333333',
    );
    await user.press(screen.getByTestId('privacy-block-button'));

    await waitFor(() => {
      expect(client.blockUser).toHaveBeenCalledWith('tok', '33333333-3333-4333-8333-333333333333');
    });
  });

  it('Şikâyet gönder: hedef + gerekçe ile reportTarget çağrılır', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const client = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('privacy-report-target')).toBeTruthy();
    });
    await user.type(
      screen.getByTestId('privacy-report-target'),
      '22222222-2222-4222-8222-222222222222',
    );
    await user.press(screen.getByTestId('privacy-report-button'));

    await waitFor(() => {
      expect(client.reportTarget).toHaveBeenCalledTimes(1);
    });
    const [token, targetType, , targetUser, reasonCode] = client.reportTarget.mock.calls[0];
    expect(token).toBe('tok');
    expect(targetType).toBe('User');
    expect(targetUser).toBe('22222222-2222-4222-8222-222222222222');
    expect(reasonCode).toBe('Harassment'); // varsayılan gerekçe
  });

  it('Hesap silme talebi: onay mesajı + requestAccountDeletion çağrısı', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const client = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('privacy-delete')).toBeTruthy();
    });
    await user.press(screen.getByTestId('privacy-delete'));

    await waitFor(() => {
      expect(client.requestAccountDeletion).toHaveBeenCalledWith('tok');
    });
    await waitFor(() => {
      expect(screen.getByTestId('privacy-notice').props.children.props.children).toContain('7 gün');
    });
  });
});
