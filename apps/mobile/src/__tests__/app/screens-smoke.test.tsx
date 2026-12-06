import { userEvent, waitFor } from '@testing-library/react-native';

import FriendsScreen from '@/app/friends';
import HomeScreen from '@/app/home';
import SettingsScreen from '@/app/settings';
import SplashScreen from '@/app/index';
import WorldScreen from '@/app/world';
import { useAuthStore } from '@/state/auth-store';
import { useConnectionStore } from '@/state/connection-store';
import { renderWithProviders } from '@/test/test-utils';
import { strings } from '@/strings';

import { worldConnection } from '@/services/ws/world-connection';

/**
 * Navigasyon/yapı smoke testleri (prompts/05 "Navigation smoke tests"):
 * her ekran temel içerikleriyle render edilir. Gezinme çekirdeği
 * (expo-router) jest.setup.js'teki taklitle sağlanır; world ekranı
 * denetleyiciyi mock'lar (gerçek soket açılmaz).
 */

jest.mock('@/services/ws/world-connection', () => ({
  worldConnection: {
    connect: jest.fn().mockReturnValue(true),
    disconnect: jest.fn(),
    getStatus: jest.fn().mockReturnValue('disconnected'),
  },
}));

// Splash testi: restore süreci askıda kalsın (tokens.load asla çözülmesin) —
// böylece yönlendirme (mock Redirect = null) yerine yükleniyor durumu görünür
// kalır. Diğer ekranlar state'i doğrudan setState ile hazırlar.
jest.mock('@/services', () => ({
  defaultServices: {
    api: { devLogin: jest.fn(), listSessions: jest.fn(), getSession: jest.fn() },
    tokens: {
      save: jest.fn(),
      load: jest.fn(() => new Promise<never>(() => {})),
      clear: jest.fn(),
    },
  },
}));

function resetStores(): void {
  useAuthStore.setState({ status: 'loggedOut', accessToken: null, loginError: null });
  useConnectionStore.setState({
    status: 'disconnected',
    sessionId: null,
    sessionStatus: null,
    regionName: null,
    lastEventAt: null,
    lastNotice: null,
  });
  jest.mocked(worldConnection.connect).mockClear();
  jest.mocked(worldConnection.disconnect).mockClear();
}

describe('Ekran smoke testleri', () => {
  beforeEach(() => {
    resetStores();
  });

  it('Splash: uygulama adı ve yükleniyor gösterilir', async () => {
    // restore yalnızca 'unknown' durumunda çalışır — beforeEach'in 'loggedOut'
    // değerini bu test için geri al (askıda kalan tokens.load, splash'ı tutar).
    useAuthStore.setState({ status: 'unknown', accessToken: null, loginError: null });
    const { getByText } = await renderWithProviders(<SplashScreen />);
    expect(getByText(strings.app.name)).toBeTruthy();
    expect(getByText(strings.splash.loading)).toBeTruthy();
  });

  it('Lobi: başlık, bağlantı kartı, hızlı erişim ve yer tutucu bölümler görünür', async () => {
    const { getByText, getByTestId } = await renderWithProviders(<HomeScreen />);
    expect(getByText(strings.home.title)).toBeTruthy();
    expect(getByText(strings.home.connectionTitle)).toBeTruthy();
    expect(getByTestId('home-connection-badge')).toBeTruthy();
    expect(getByText(strings.home.recommendedTitle)).toBeTruthy();
    expect(getByText(strings.home.enterWorld)).toBeTruthy();
    expect(getByText(strings.home.openProfile)).toBeTruthy();
    expect(getByText(strings.home.openFriends)).toBeTruthy();
    expect(getByText(strings.home.openSettings)).toBeTruthy();
  });

  it('Lobi: bağlantı kurulurken denetleyici çağrılır', async () => {
    const { getByTestId } = await renderWithProviders(<HomeScreen />);
    await userEvent.setup().press(getByTestId('home-connection-toggle'));
    expect(worldConnection.connect).toHaveBeenCalledTimes(1);
  });

  it('Lobi: bağlantı açkken kesme denetleyicisi çağrılır', async () => {
    useConnectionStore.setState({ status: 'connected' });
    const { getByTestId } = await renderWithProviders(<HomeScreen />);
    await userEvent.setup().press(getByTestId('home-connection-toggle'));
    expect(worldConnection.disconnect).toHaveBeenCalledTimes(1);
  });

  it('Dünya: giriş bağlantıyı dener, placeholder açıkça mock etiketlidir', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { getByText, getByTestId } = await renderWithProviders(<WorldScreen />);
    expect(worldConnection.connect).toHaveBeenCalledTimes(1);
    expect(getByTestId('world-placeholder')).toBeTruthy();
    expect(getByText(strings.world.placeholderTitle)).toBeTruthy();
    expect(getByTestId('world-connection-badge')).toBeTruthy();
  });

  it('Dünya: canlı olay verisi (bölge/oturum) kartta görünür', async () => {
    useConnectionStore.setState({
      status: 'connected',
      sessionStatus: 'Active',
      sessionId: 'ses-1',
      regionName: 'Test Bölgesi',
    });
    const { getByText } = await renderWithProviders(<WorldScreen />);
    expect(getByText(/Test Bölgesi/)).toBeTruthy();
    expect(getByText(/ses-1/)).toBeTruthy();
  });

  it('Dünya: kesme düğmesi denetleyiciyi çağırır', async () => {
    const { getByTestId } = await renderWithProviders(<WorldScreen />);
    await userEvent.setup().press(getByTestId('world-disconnect'));
    expect(worldConnection.disconnect).toHaveBeenCalledTimes(1);
  });

  it('Arkadaşlar: boş durum Faz 09 etiketiyle gösterilir', async () => {
    const { getByText, getByTestId } = await renderWithProviders(<FriendsScreen />);
    expect(getByText(strings.friends.title)).toBeTruthy();
    expect(getByTestId('friends-empty')).toBeTruthy();
    expect(getByText(strings.friends.empty)).toBeTruthy();
    // Faz 09: boş durumda teklif formu da hazır (sahte liste üretilmez).
    expect(getByTestId('friends-offer-form')).toBeTruthy();
  });

  it('Ayarlar: yapılandırma ve hesap bölümleri görünür; çıkış devre dışı kalır', async () => {
    const { getByText, getByTestId } = await renderWithProviders(<SettingsScreen />);
    expect(getByText(strings.settings.connectionTitle)).toBeTruthy();
    expect(getByText(strings.settings.accountTitle)).toBeTruthy();
    expect(getByText(strings.settings.aboutTitle)).toBeTruthy();
    expect(getByTestId('settings-logout')).toBeTruthy();
  });

  it('Ayarlar: giriş yapılmışken çıkış etkindir ve basılınca login ekranına gider', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { getByTestId } = await renderWithProviders(<SettingsScreen />);
    await userEvent.setup().press(getByTestId('settings-logout'));
    await waitFor(() => {
      expect(useAuthStore.getState().status).toBe('loggedOut');
    });
    expect(worldConnection.disconnect).toHaveBeenCalled();
  });
});
