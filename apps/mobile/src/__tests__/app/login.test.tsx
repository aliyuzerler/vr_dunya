import { userEvent, waitFor } from '@testing-library/react-native';
import { router } from 'expo-router';

import LoginScreen from '@/app/login';
import { GatewayApiError, GatewayOfflineError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';
import { renderWithProviders } from '@/test/test-utils';
import { strings } from '@/strings';

import { defaultServices } from '@/services';

/**
 * Giriş ekranı: form doğrulama UI'ı + gerçek akış (sahte servisler) +
 * offline/hatalı kimlik durumları + geliştirme auth etiketi.
 *
 * Tekil auth store'u gerçek sınıfı kullanır; servisleri '@/services'
 * modülü mock'uyla ikame edilir (DI kökü).
 */

jest.mock('@/services', () => {
  const storage = new Map<string, string>();
  return {
    defaultServices: {
      api: {
        devLogin: jest.fn(),
      },
      tokens: {
        save: jest.fn(async (tokens: { accessToken: string }) => {
          storage.set('tokens', JSON.stringify(tokens));
        }),
        load: jest.fn(async () => {
          const raw = storage.get('tokens');
          return raw === undefined ? null : (JSON.parse(raw) as { accessToken: string });
        }),
        clear: jest.fn(async () => {
          storage.delete('tokens');
        }),
      },
    },
  };
});

const devLogin = defaultServices.api.devLogin as jest.Mock;

function resetAuthState(): void {
  useAuthStore.setState({ status: 'loggedOut', accessToken: null, loginError: null });
}

describe('LoginScreen', () => {
  beforeEach(() => {
    resetAuthState();
    devLogin.mockReset();
    jest.mocked(router.replace).mockClear();
    jest.mocked(router.push).mockClear();
  });

  it('geliştirme auth bildirimi görünür durumdadır', async () => {
    const { getByText } = await renderWithProviders(<LoginScreen />);
    expect(getByText(strings.login.devAuthNotice)).toBeTruthy();
  });

  it('boş formla gönderimde alan hataları gösterilir, istek atılmaz', async () => {
    const { getByTestId, getByText } = await renderWithProviders(<LoginScreen />);

    await userEvent.setup().press(getByTestId('login-submit'));

    expect(getByTestId('login-username-error')).toBeTruthy();
    expect(getByText(strings.login.errors.username.required)).toBeTruthy();
    expect(getByTestId('login-password-error')).toBeTruthy();
    expect(devLogin).not.toHaveBeenCalled();
  });

  it('çok kısa parolada tooShort hatası gösterilir', async () => {
    const user = userEvent.setup({ delay: 0 });
    const { getByTestId, getByText } = await renderWithProviders(<LoginScreen />);

    await user.type(getByTestId('login-username-input'), 'ayse');
    await user.type(getByTestId('login-password-input'), '123');
    await user.press(getByTestId('login-submit'));

    expect(getByText(strings.login.errors.password.tooShort)).toBeTruthy();
    expect(devLogin).not.toHaveBeenCalled();
  });

  it('geçerli girişte token saklanır ve lobiye yönlendirilir', async () => {
    const user = userEvent.setup({ delay: 0 });
    devLogin.mockResolvedValue({ accessToken: 'tok-1', tokenType: 'Bearer' });
    const { getByTestId } = await renderWithProviders(<LoginScreen />);

    await user.type(getByTestId('login-username-input'), 'ayse');
    await user.type(getByTestId('login-password-input'), 'parola123');
    await user.press(getByTestId('login-submit'));

    await waitFor(() => {
      expect(useAuthStore.getState().status).toBe('loggedIn');
    });
    expect(devLogin).toHaveBeenCalledWith('ayse', 'parola123');
    expect(router.replace).toHaveBeenCalledWith('/home');
  });

  it('offline hatada kullanıcıya offline mesajı gösterilir', async () => {
    const user = userEvent.setup({ delay: 0 });
    devLogin.mockRejectedValue(new GatewayOfflineError());
    const { getByTestId, getByText } = await renderWithProviders(<LoginScreen />);

    await user.type(getByTestId('login-username-input'), 'ayse');
    await user.type(getByTestId('login-password-input'), 'parola123');
    await user.press(getByTestId('login-submit'));

    await waitFor(() => {
      expect(useAuthStore.getState().status).toBe('loginFailed');
    });
    expect(getByTestId('login-error-banner')).toBeTruthy();
    expect(getByText(strings.login.loginError.offline)).toBeTruthy();
    expect(router.replace).not.toHaveBeenCalled();
  });

  it('hatalı kimlikte invalidCredentials mesajı gösterilir', async () => {
    const user = userEvent.setup({ delay: 0 });
    devLogin.mockRejectedValue(
      new GatewayApiError(
        'INVALID_CREDENTIALS',
        401,
        'Kullanıcı adı veya parola hatalı.',
        'corr-1',
      ),
    );
    const { getByTestId, getByText } = await renderWithProviders(<LoginScreen />);

    await user.type(getByTestId('login-username-input'), 'ayse');
    await user.type(getByTestId('login-password-input'), 'yanlis');
    await user.press(getByTestId('login-submit'));

    await waitFor(() => {
      expect(getByTestId('login-error-banner')).toBeTruthy();
    });
    expect(getByText(strings.login.loginError.invalidCredentials)).toBeTruthy();
  });
});
