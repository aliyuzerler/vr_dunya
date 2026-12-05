import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react-native';
import type { ReactElement } from 'react';
import { SafeAreaProvider } from 'react-native-safe-area-context';

/**
 * Bileşim testi yardımcıları: SafeAreaProvider + taze QueryClient
 * (retry: 0 — offline/hata state'leri anında görünsün).
 * Not: RNTL v14'te render async'tir (React 19 act semantiği).
 */
export async function renderWithProviders(ui: ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: 0 } },
  });
  return render(
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>{ui}</QueryClientProvider>
    </SafeAreaProvider>,
  );
}
