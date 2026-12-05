import { Link, Stack } from 'expo-router';
import { StyleSheet } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { MaxContentWidth, Spacing } from '@/constants/theme';
import { strings } from '@/strings';

/**
 * Ayarlar ekranı iskeleti — gezinme akışının parçası (Faz 01).
 * docs/05_UI_UX.md 'Settings / account / privacy' ekranı ilerleyen fazlarda
 * doldurulur.
 */
export default function SettingsScreen() {
  return (
    <ThemedView style={styles.container}>
      <Stack.Screen options={{ title: strings.nav.settings }} />
      <SafeAreaView style={styles.safeArea}>
        <ThemedText type="subtitle" style={styles.title}>
          {strings.settings.title}
        </ThemedText>
        <ThemedText themeColor="textSecondary">{strings.settings.placeholder}</ThemedText>
        <Link href="/" style={styles.link}>
          <ThemedText type="linkPrimary">{strings.settings.back}</ThemedText>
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
