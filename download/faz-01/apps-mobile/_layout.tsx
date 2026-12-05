import { DarkTheme, DefaultTheme, Slot, ThemeProvider } from 'expo-router';

import { useColorScheme } from '@/hooks/use-color-scheme';

/**
 * Kök yerleşim — Expo Router yığını (TECH_STACK_DECISION.md D3).
 * Uygulama kabuğu: splash/loading, giriş, ayarlar ve (ilerleyen fazlarda) dünya
 * ekranları aynı yığında yaşar. Sekme yapısına Faz 05'te ihtiyaç olursa geçilir.
 */
export default function RootLayout() {
  const colorScheme = useColorScheme();

  return (
    <ThemeProvider value={colorScheme === 'dark' ? DarkTheme : DefaultTheme}>
      <Slot />
    </ThemeProvider>
  );
}
