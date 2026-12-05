import { Link } from 'expo-router';
import { StyleSheet } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { MaxContentWidth, Spacing } from '@/constants/theme';
import { loadAppEnv } from '@/env';
import { strings } from '@/strings';

/**
 * Ana ekran — uygulama kabuğunun merkezi.
 * Faz 01 kapsam: yapılandırma bilgisi + gezinme iskeleti. Gateway canlı
 * bağlantı durumu Faz 05'te (React Native temel) eklenecek.
 */
export default function HomeScreen() {
  const appEnv = loadAppEnv();

  return (
    <ThemedView style={styles.container}>
      <SafeAreaView style={styles.safeArea}>
        <ThemedText type="title" style={styles.title}>
          {strings.home.title}
        </ThemedText>
        <ThemedText themeColor="textSecondary" style={styles.subtitle}>
          {strings.home.subtitle}
        </ThemedText>

        <ThemedView type="backgroundElement" style={styles.card}>
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.home.connectionTitle}
          </ThemedText>
          <Row
            label={strings.home.apiBaseUrlLabel}
            value={appEnv.apiConfigured ? appEnv.apiBaseUrl : strings.home.notConfigured}
          />
          <Row
            label={strings.home.wsUrlLabel}
            value={appEnv.wsConfigured ? appEnv.wsUrl : strings.home.notConfigured}
          />
        </ThemedView>

        <ThemedView type="backgroundElement" style={styles.card}>
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.home.statusTitle}
          </ThemedText>
          <ThemedText type="small" themeColor="textSecondary">
            {strings.home.statusPlaceholder}
          </ThemedText>
        </ThemedView>

        <Link href="/login" style={styles.link}>
          <ThemedText type="linkPrimary">{strings.home.goToLogin}</ThemedText>
        </Link>
      </SafeAreaView>
    </ThemedView>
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
    marginBottom: Spacing.one,
  },
  subtitle: {
    marginBottom: Spacing.four,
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
  link: {
    marginTop: Spacing.three,
  },
});
