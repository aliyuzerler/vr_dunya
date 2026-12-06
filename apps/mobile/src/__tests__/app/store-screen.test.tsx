import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';

import StoreScreen from '@/app/store';
import { GatewayApiClient, GatewayApiError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';

/**
 * Mağaza ekranı testleri (Faz 13 — prompts/13 Görev 4): katalog render,
 * satın alma akışı (client.purchase çağrısı + bakiye/katalog invalidate),
 * yetersiz bakiye hata kartı ve sandbox topup. Gateway client mock'lanır —
 * ağ yok (sahte veri üretimi değil: sözleşmeli DTO'lar gerçek biçimde).
 */

const CATALOG = {
  currency: 'APP' as const,
  products: [
    {
      sku: 'neon-jacket',
      kind: 'AvatarCosmetic' as const,
      name: 'Neon Ceket',
      description: 'Açıklama',
      price: 240,
      currency: 'APP' as const,
      owned: false,
    },
    {
      sku: 'starter-shades',
      kind: 'Accessory' as const,
      name: 'Başlangıç Gözlüğü',
      description: 'Açıklama',
      price: 40,
      currency: 'APP' as const,
      owned: true,
    },
  ],
};

function makeClientMock(): {
  client: {
    getWallet: jest.Mock;
    getCatalog: jest.Mock;
    purchase: jest.Mock;
    sandboxTopup: jest.Mock;
  };
} {
  return {
    client: {
      getWallet: jest.fn().mockResolvedValue({
        walletId: 'w-1',
        balance: 320,
        currency: 'APP',
        transactions: { items: [], page: 1, pageSize: 5 },
      }),
      getCatalog: jest.fn().mockResolvedValue(CATALOG),
      purchase: jest.fn().mockResolvedValue({
        orderId: 'o-1',
        sku: 'neon-jacket',
        price: 240,
        currency: 'APP',
        status: 'Completed',
        balance: 80,
      }),
      sandboxTopup: jest.fn().mockResolvedValue({
        reference: 'tx-1',
        amount: 500,
        balance: 500,
        currency: 'APP',
      }),
    },
  };
}

// RTL v14: render ASYNC (Faz 09 notu) — RenderResult await ile alınır.
async function renderScreen() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return await render(
    <QueryClientProvider client={queryClient}>
      <StoreScreen />
    </QueryClientProvider>,
  );
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  // Auth state'i sıfırla (logout ağ çağrısı YAPMAZ — yalnız yerel state).
  useAuthStore.setState({ status: 'loggedOut', accessToken: null });
});

describe('Mağaza ekranı (Faz 13)', () => {
  it('giriş yoksa dürüst uyarı gösterir', async () => {
    useAuthStore.setState({ status: 'loggedOut', accessToken: null });

    const screen = await renderScreen();

    expect(screen.getByTestId('store-auth-required')).toBeTruthy();
  });

  it('katalog + bakiye render olur; sahiplik rozeti doğru', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { client } = makeClientMock();
    const fromEnv = jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();

    await waitFor(() => {
      expect(screen.getByTestId('store-product-name-neon-jacket')).toBeTruthy();
    });
    expect(screen.getByTestId('store-balance').props.children).toContain('320');
    expect(screen.getByTestId('store-owned-starter-shades')).toBeTruthy();
    expect(screen.queryByTestId('store-buy-starter-shades')).toBeNull();
    expect(fromEnv).toHaveBeenCalled();
  });

  it('Satın Al düğmesi yalnız sku ile client.purchase çağırır', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { client } = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('store-buy-neon-jacket')).toBeTruthy();
    });
    await user.press(screen.getByTestId('store-buy-neon-jacket'));

    await waitFor(() => {
      expect(client.purchase).toHaveBeenCalledTimes(1);
    });
    const [token, sku] = client.purchase.mock.calls[0];
    expect(token).toBe('tok');
    expect(sku).toBe('neon-jacket');
  });

  it('satın alma reddi (INSUFFICIENT_FUNDS) hata kartı gösterir', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { client } = makeClientMock();
    client.purchase = jest
      .fn()
      .mockRejectedValue(new GatewayApiError('INSUFFICIENT_FUNDS', 409, 'yetersiz', null));
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('store-buy-neon-jacket')).toBeTruthy();
    });
    await user.press(screen.getByTestId('store-buy-neon-jacket'));

    await waitFor(() => {
      expect(screen.getByTestId('store-purchase-error')).toBeTruthy();
    });
    expect(screen.getByTestId('store-purchase-error').props.children.props.children).toContain(
      'INSUFFICIENT_FUNDS',
    );
  });

  it('sandbox topup düğmesi kredi yükler (etiketli test akışı)', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    const { client } = makeClientMock();
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue(client as never);

    const screen = await renderScreen();
    const user = userEvent.setup({ delay: 0 });

    await waitFor(() => {
      expect(screen.getByTestId('store-sandbox-topup')).toBeTruthy();
    });
    await user.press(screen.getByTestId('store-sandbox-topup'));

    await waitFor(() => {
      expect(client.sandboxTopup).toHaveBeenCalledTimes(1);
    });
    const [token, amount] = client.sandboxTopup.mock.calls[0];
    expect(token).toBe('tok');
    expect(amount).toBe(500);
  });
});
