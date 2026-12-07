import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, waitFor } from '@testing-library/react-native';

import WalletScreen from '@/app/wallet';
import { GatewayApiClient } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';

/**
 * Cüzdan ekranı testleri (Faz 13): bakiye + işlem geçmişi render; boş/hata
 * durumları dürüst etiketli. Bakiye yazım ucu YOKTUR (kabul kriteri: istemci
 * doğrudan bakiye artıramaz) — yalnız okuma.
 */

async function renderScreen() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return await render(
    <QueryClientProvider client={queryClient}>
      <WalletScreen />
    </QueryClientProvider>,
  );
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  useAuthStore.setState({ status: 'loggedOut', accessToken: null });
});

describe('Cüzdan ekranı (Faz 13)', () => {
  it('giriş yoksa dürüst uyarı', async () => {
    useAuthStore.setState({ status: 'loggedOut', accessToken: null });

    const screen = await renderScreen();

    expect(screen.getByTestId('wallet-auth-required')).toBeTruthy();
  });

  it('bakiye + işlem geçmişi render olur', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue({
      getWallet: jest.fn().mockResolvedValue({
        walletId: 'w-1',
        balance: 760,
        currency: 'APP',
        transactions: {
          items: [
            {
              reference: 'tx-1',
              kind: 'Topup' as const,
              amount: 1000,
              createdAt: '2026-12-06T12:00:00Z',
              orderId: null,
            },
            {
              reference: 'tx-2',
              kind: 'Purchase' as const,
              amount: 240,
              createdAt: '2026-12-06T12:01:00Z',
              orderId: 'o-1',
            },
          ],
          page: 1,
          pageSize: 20,
        },
      }),
    } as never);

    const screen = await renderScreen();

    // Bakiye İÇERİĞİNİ bekle (testID her durumda var; react-query çözümlemesi
    // tamamlanmadan '…' görünür — timing'e dayanıklı assert).
    await waitFor(() => {
      expect(screen.getByTestId('wallet-balance').props.children).toContain('760');
    });
    expect(screen.getByTestId('wallet-tx-amount-tx-1').props.children).toContain('+1000');
    expect(screen.getByTestId('wallet-tx-amount-tx-2').props.children).toContain('-240');
  });

  it('işlem yoksa boş durum etiketi', async () => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: 'tok' });
    jest.spyOn(GatewayApiClient, 'fromEnv').mockReturnValue({
      getWallet: jest.fn().mockResolvedValue({
        walletId: 'w-2',
        balance: 0,
        currency: 'APP',
        transactions: { items: [], page: 1, pageSize: 20 },
      }),
    } as never);

    const screen = await renderScreen();

    await waitFor(() => {
      expect(screen.getByTestId('wallet-empty')).toBeTruthy();
    });
  });
});
