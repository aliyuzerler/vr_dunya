import { userEvent, waitFor } from '@testing-library/react-native';

import ProfileScreen from '@/app/profile';
import { GatewayOfflineError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';
import { renderWithProviders } from '@/test/test-utils';
import { strings } from '@/strings';

import { defaultServices } from '@/services';

/**
 * Profil ekranı — sunucu state'i (React Query) durumları:
 * loading / offline / hata / boş / veri dolu.
 */

jest.mock('@/services', () => ({
  defaultServices: {
    api: {
      listSessions: jest.fn(),
      getSession: jest.fn(),
    },
  },
}));

const listSessions = defaultServices.api.listSessions as jest.Mock;

const SAMPLE_SESSION = {
  id: '5b5d7d7f-0000-4000-8000-000000000001',
  openSimGridId: 'default',
  status: 'Closed',
  reconnectState: 'Aborted',
  createdAt: '2026-12-05T00:00:00Z',
  lastActivityAt: null,
  closedAt: null,
};

function loginForTest(): void {
  useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok-test', loginError: null });
}

describe('ProfileScreen', () => {
  beforeEach(() => {
    listSessions.mockReset();
    useAuthStore.setState({ status: 'loggedOut', accessToken: null, loginError: null });
  });

  it('yükleniyor durumunu gösterir', async () => {
    loginForTest();
    listSessions.mockReturnValue(new Promise(() => {}));

    const { getByTestId, getByText } = await renderWithProviders(<ProfileScreen />);

    expect(getByTestId('profile-loading')).toBeTruthy();
    expect(getByText(strings.profile.loading)).toBeTruthy();
  });

  it('offline hatada offline başlığı ve tekrar dene düğmesi gösterilir', async () => {
    loginForTest();
    listSessions.mockRejectedValue(new GatewayOfflineError());

    const { findByTestId, getByText, getByTestId } = await renderWithProviders(<ProfileScreen />);

    expect(await findByTestId('profile-error')).toBeTruthy();
    expect(getByText(strings.profile.offlineTitle)).toBeTruthy();
    expect(getByTestId('profile-retry')).toBeTruthy();
  });

  it('API hatasında genel hata başlığı gösterilir', async () => {
    loginForTest();
    listSessions.mockRejectedValue(new Error('sunucu hatası'));

    const { findByTestId, getByText } = await renderWithProviders(<ProfileScreen />);

    expect(await findByTestId('profile-error')).toBeTruthy();
    expect(getByText(strings.profile.errorTitle)).toBeTruthy();
  });

  it('boş listede empty state gösterilir', async () => {
    loginForTest();
    listSessions.mockResolvedValue([]);

    const { findByTestId, getByText } = await renderWithProviders(<ProfileScreen />);

    expect(await findByTestId('profile-empty')).toBeTruthy();
    expect(getByText(strings.profile.empty)).toBeTruthy();
  });

  it('oturum listesinde durum etiketi gösterilir', async () => {
    loginForTest();
    listSessions.mockResolvedValue([SAMPLE_SESSION]);

    const { findByTestId, getByText } = await renderWithProviders(<ProfileScreen />);

    expect(await findByTestId('profile-session-list')).toBeTruthy();
    // 'Closed' → 'Kapandı' (i18n eşlemesi)
    expect(getByText(strings.sessionStatus.Closed)).toBeTruthy();
  });

  it('tekrar dene düğmesi yeniden fetch tetikler', async () => {
    loginForTest();
    listSessions.mockRejectedValueOnce(new GatewayOfflineError());

    const { findByTestId } = await renderWithProviders(<ProfileScreen />);
    const retryButton = await findByTestId('profile-retry');

    listSessions.mockResolvedValue([]);
    await userEvent.setup().press(retryButton);

    await waitFor(() => {
      expect(listSessions).toHaveBeenCalledTimes(2);
    });
  });
});
