import { DarkTheme, DefaultTheme, Stack, ThemeProvider } from 'expo-router';

import { ErrorBoundary } from '@/components/error-boundary';
import { useColorScheme } from '@/hooks/use-color-scheme';
import { strings } from '@/strings';

import { AppProviders } from './providers';

/**
 * Kök yerleşim — Expo Router yığını (TECH_STACK_DECISION.md D3).
 *
 * Yapı (Faz 05): sağlayıcılar (safe area + React Query) → kök ErrorBoundary →
 * Stack (splash/giriş/lobi/dünya/profil/arkadaşlar/ayarlar). splash ve form
 * ekranlarında başlık çubuğu gizlidir (kendi başlıkları vardır).
 */
export default function RootLayout() {
  const colorScheme = useColorScheme();

  return (
    <ThemeProvider value={colorScheme === 'dark' ? DarkTheme : DefaultTheme}>
      <AppProviders>
        <ErrorBoundary>
          <Stack>
            <Stack.Screen name="index" options={{ headerShown: false }} />
            <Stack.Screen name="login" options={{ headerShown: false }} />
            <Stack.Screen name="home" options={{ headerShown: false }} />
            <Stack.Screen name="world" options={{ title: strings.nav.world }} />
            <Stack.Screen name="chat" options={{ title: strings.chat.title }} />
            <Stack.Screen name="inventory" options={{ title: strings.inventory.title }} />
            <Stack.Screen name="wardrobe" options={{ title: strings.wardrobe.title }} />
            <Stack.Screen name="profile" options={{ headerShown: false }} />
            <Stack.Screen name="friends" options={{ headerShown: false }} />
            <Stack.Screen name="settings" options={{ headerShown: false }} />
          </Stack>
        </ErrorBoundary>
      </AppProviders>
    </ThemeProvider>
  );
}
