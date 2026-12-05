import { Link, Stack } from 'expo-router';
import { StyleSheet } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { MaxContentWidth, Spacing } from '@/constants/theme';
import { strings } from '@/strings';

/**
 * Giriş ekranı iskeleti — gezinme akışının kanıtı (Faz 01).
 * Gerçek hesap/hesap bağlama akışı Faz 05'te uygulanır (docs/05_UI_UX.md
 * 'Giriş / hesap bağlama').
 */
export default function LoginScreen() {
  return (
    <ThemedView style={styles.container}>
      <Stack.Screen options={{ title: strings.nav.login }} />
      <SafeAreaView style={styles.safeArea}>
        <ThemedText type="subtitle" style={styles.title}>
          {strings.login.title}
        </ThemedText>
        <ThemedText themeColor="textSecondary">{strings.login.placeholder}</ThemedText>
        <Link href="/" style={styles.link}>
          <ThemedText type="linkPrimary">{strings.login.back}</ThemedText>
        </Link>
      </SafeAreaView>
    </ThemedView>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
  },
  safeArea: {
    flex: 1,
    maxWidth: MaxContentWidth,
    alignSelf: 'center',
    width: '100%',
    paddingHorizontal: Spacing.four,
    paddingVertical: Spacing.four,
  },
  title: {
    marginBottom: Spacing.two,
  },
  link: {
    marginTop: Spacing.three,
  },
});
