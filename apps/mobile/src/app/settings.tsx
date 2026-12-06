import { Link, router, Stack } from 'expo-router';
import { Pressable, StyleSheet } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { loadAppEnv } from '@/env';
import { worldConnection } from '@/services/ws/world-connection';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';

/**
 * Ayarlar ekranı (docs/05_UI_UX.md 'Settings / account / privacy'):
 * bağlantı yapılandırması, hesap durumu + oturum kapatma (token SecureStore'dan
 * da silinir, WS bağlantısı kesilir) ve hakkında bölümü.
 */
export default function SettingsScreen() {
  const appEnv = loadAppEnv();
  const authStatus = useAuthStore((state) => state.status);
  const logout = useAuthStore((state) => state.logout);

  const handleLogout = async (): Promise<void> => {
    worldConnection.disconnect();
    await logout();
    router.replace('/login');
  };

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.settings, headerShown: false }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.settings.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.settings.connectionTitle}
        </ThemedText>
        <Row
          label={strings.settings.apiBaseUrlLabel}
          value={appEnv.apiConfigured ? appEnv.apiBaseUrl : strings.settings.notConfigured}
        />
        <Row
          label={strings.settings.wsUrlLabel}
          value={appEnv.wsConfigured ? appEnv.wsUrl : strings.settings.notConfigured}
        />
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.settings.accountTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary" style={styles.row}>
          {authStatus === 'loggedIn' ? strings.settings.loggedIn : strings.settings.loggedOut}
        </ThemedText>
        <Pressable
          accessibilityRole="button"
          disabled={authStatus !== 'loggedIn'}
          onPress={() => {
            void handleLogout();
          }}
          style={[styles.button, authStatus !== 'loggedIn' ? styles.buttonDisabled : null]}
          testID="settings-logout"
        >
          <ThemedText type="smallBold">{strings.settings.logout}</ThemedText>
        </Pressable>
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.settings.aboutTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.settings.aboutBody}
        </ThemedText>
      </ThemedView>

      <Link href="/privacy" style={styles.link} testID="settings-open-privacy">
        <ThemedText type="linkPrimary">{strings.privacy.title}</ThemedText>
      </Link>

      <Link href="/home" style={styles.link}>
        <ThemedText type="linkPrimary">{strings.settings.back}</ThemedText>
      </Link>
    </ScreenContainer>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <ThemedText type="small" themeColor="textSecondary" style={styles.row}>
      {label}: {value}
    </ThemedText>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.three,
  },
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  cardTitle: {
    marginBottom: Spacing.one,
  },
  row: {
    marginVertical: Spacing.half,
  },
  button: {
    borderRadius: 12,
    borderWidth: 1,
    borderColor: '#EF4444',
    paddingVertical: Spacing.two,
    paddingHorizontal: Spacing.three,
    alignSelf: 'flex-start',
    marginTop: Spacing.two,
  },
  buttonDisabled: {
    opacity: 0.5,
  },
  link: {
    marginTop: Spacing.two,
  },
});
