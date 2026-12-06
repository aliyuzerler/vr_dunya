import { Link, Stack } from 'expo-router';
import { StyleSheet, View } from 'react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { worldConnection } from '@/services/ws/world-connection';
import { useConnectionStore } from '@/state/connection-store';
import { strings } from '@/strings';

/**
 * Ana lobi (docs/05_UI_UX.md 'Ana lobi'): dünya bağlantı kartı, dünyaya giriş,
 * hızlı erişim bağlantıları ve ilerleyen fazlarda dolacak sosyal bölümlerin
 * açıkça etiketlenmiş yer tutucuları.
 */
export default function HomeScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const regionName = useConnectionStore((state) => state.regionName);

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.home, headerShown: false }} />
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
        <ConnectionStatusBadge status={status} testID="home-connection-badge" />
        <Row label={strings.home.sessionLabel} value={sessionStatusToText(sessionStatus)} />
        <Row label={strings.home.regionLabel} value={regionName ?? strings.home.regionUnknown} />
        <View style={styles.actions}>
          <ActionLink
            label={
              status === 'disconnected' || status === 'failed'
                ? strings.home.connect
                : strings.home.disconnect
            }
            onPress={() => {
              if (status === 'disconnected' || status === 'failed') {
                worldConnection.connect();
              } else {
                worldConnection.disconnect();
              }
            }}
            testID="home-connection-toggle"
          />
          <Link href="/world" testID="home-enter-world">
            <ThemedText type="linkPrimary">{strings.home.enterWorld}</ThemedText>
          </Link>
        </View>
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.home.recommendedTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.home.recommendedBody}
        </ThemedText>
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.home.quickLinksTitle}
        </ThemedText>
        <View style={styles.actions}>
          <Link href="/profile">
            <ThemedText type="linkPrimary">{strings.home.openProfile}</ThemedText>
          </Link>
          <Link href="/friends">
            <ThemedText type="linkPrimary">{strings.home.openFriends}</ThemedText>
          </Link>
          <Link href="/inventory">
            <ThemedText type="linkPrimary">{strings.inventory.title}</ThemedText>
          </Link>
          <Link href="/wardrobe">
            <ThemedText type="linkPrimary">{strings.wardrobe.title}</ThemedText>
          </Link>
          <Link href="/settings">
            <ThemedText type="linkPrimary">{strings.home.openSettings}</ThemedText>
          </Link>
        </View>
      </ThemedView>
    </ScreenContainer>
  );
}

function sessionStatusToText(status: string | null): string {
  if (status === null) {
    return '—';
  }
  return strings.sessionStatus[status as keyof typeof strings.sessionStatus] ?? status;
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <ThemedText type="small" themeColor="textSecondary" style={styles.row}>
      {label}: {value}
    </ThemedText>
  );
}

function ActionLink({
  label,
  onPress,
  testID,
}: {
  label: string;
  onPress: () => void;
  testID?: string;
}) {
  return (
    <ThemedText type="linkPrimary" onPress={onPress} suppressHighlighting testID={testID}>
      {label}
    </ThemedText>
  );
}

const styles = StyleSheet.create({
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
    marginBottom: Spacing.two,
  },
  row: {
    marginVertical: Spacing.half,
  },
  actions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: Spacing.four,
    marginTop: Spacing.two,
  },
});
