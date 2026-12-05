import { Redirect } from 'expo-router';
import { useEffect, useState } from 'react';
import { StyleSheet } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';

/**
 * Splash ekranı (docs/05_UI_UX.md 'Splash'): kalıcı oturum geri yüklenir,
 * sonuç ekana göre yönlendirme yapılır — giriş yapılmışsa lobi, yoksa giriş
 * ekranı. Yönlendirme öncesi uygulama kimliği + yükleniyor göstergesi var.
 */
export default function SplashScreen() {
  const restore = useAuthStore((state) => state.restore);
  const status = useAuthStore((state) => state.status);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    let cancelled = false;
    void (async () => {
      await restore();
      if (!cancelled) {
        setReady(true);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [restore]);

  if (ready) {
    return <Redirect href={status === 'loggedIn' ? '/home' : '/login'} />;
  }

  return (
    <ScreenContainer>
      <ThemedView style={styles.center}>
        <ThemedText type="title" style={styles.title}>
          {strings.app.name}
        </ThemedText>
        <ThemedText themeColor="textSecondary" style={styles.tagline}>
          {strings.app.tagline}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary" style={styles.loading}>
          {strings.splash.loading}
        </ThemedText>
      </ThemedView>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  center: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
  },
  title: {
    textAlign: 'center',
  },
  tagline: {
    textAlign: 'center',
  },
  loading: {
    marginTop: Spacing.four,
  },
});
