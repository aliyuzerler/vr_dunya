import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { useState, type PropsWithChildren } from 'react';

/**
 * Uygulama sağlayıcıları — kök yerleşimde bir kez kurulur.
 *
 * - SafeAreaProvider: SafeAreaView'in çalışması için gerekli bağlam.
 * - QueryClientProvider: sunucu state'i (REST sorguları) React Query'de
 *   yaşar; realtime/client state Zustand'da ayrıdır (prompts/05 Görev 5).
 */
export function AppProviders({ children }: PropsWithChildren) {
  // useState başlatıcısı: her render'da yeni istemci üretilmez.
  const [queryClient] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            // Mobil offline UX: sessiz yeniden deneme yok — hata/offline state'i
            // UI'da açıkça gösterilir.
            retry: 0,
            staleTime: 15_000,
          },
        },
      }),
  );
  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
    </SafeAreaProvider>
  );
}
