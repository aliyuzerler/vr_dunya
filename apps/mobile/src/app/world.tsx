import { Link, Stack } from 'expo-router';
import { useEffect } from 'react';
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
 * Dünya ekranı (docs/05_UI_UX.md 'Dünya/region yükleme' + '3D world view').
 *
 * Faz 05 kuralı (prompts/05 "UI beklentisi"): 3D renderer henüz yok; sahne
 * alanı AÇIKÇA ETİKETLENMİŞ yer tutucudur. Bağlantı kartındaki veriler
 * canlı WS olay akışından gelir (mock DEĞİL): session.state, region.joined.
 *
 * Bağlantı politikası: ekrana girişte bağlanma denenir; bağlantı ekrandan
 * çıkışta kesilmez (lobideki bağlantı kartından yönetilir).
 */
export default function WorldScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const sessionId = useConnectionStore((state) => state.sessionId);
  const regionName = useConnectionStore((state) => state.regionName);
  const lastNotice = useConnectionStore((state) => state.lastNotice);

  useEffect(() => {
    worldConnection.connect();
  }, []);

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.world }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.world.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ConnectionStatusBadge status={status} testID="world-connection-badge" />
        <Row label={strings.connection.sessionStatus} value={sessionStatus ?? '—'} />
        <Row label={strings.world.sessionLabel} value={sessionId ?? '—'} />
        <Row label={strings.world.regionLabel} value={regionName ?? strings.world.regionUnknown} />
      </ThemedView>

      {lastNotice !== null ? (
        <ThemedView type="backgroundSelected" style={styles.card} testID="world-notice">
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.world.noticeTitle}
          </ThemedText>
          <ThemedText type="small">{lastNotice}</ThemedText>
        </ThemedView>
      ) : null}

      <ThemedView type="backgroundElement" style={styles.placeholder} testID="world-placeholder">
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.world.placeholderTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.world.placeholderBody}
        </ThemedText>
      </ThemedView>

      <View style={styles.actions}>
        <ThemedText
          type="linkPrimary"
          onPress={() => {
            worldConnection.disconnect();
          }}
          suppressHighlighting
          testID="world-disconnect"
        >
          {strings.home.disconnect}
        </ThemedText>
        <Link href="/home">
          <ThemedText type="linkPrimary">{strings.world.backToLobby}</ThemedText>
        </Link>
      </View>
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
  placeholder: {
    borderRadius: 12,
    borderStyle: 'dashed',
    borderWidth: 2,
    borderColor: '#9CA3AF',
    padding: Spacing.four,
    marginBottom: Spacing.three,
    minHeight: 200,
  },
  actions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: Spacing.four,
  },
});
