import { Stack } from 'expo-router';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { useSessions } from '@/hooks/use-sessions';
import type { AppSessionSummary } from '@/services/api/gateway-client';
import { strings } from '@/strings';

/**
 * Profil ekranı (docs/05_UI_UX.md 'Avatar profile'): sunucu state'i örneği —
 * gateway oturum listesi React Query ile çekilir; loading/offline/error/empty
 * state'leri sözleşmeli biçimde gösterilir (prompts/05 Görev 5-7). Avatar
 * profili bölümü ilerleyen fazların açıkça etiketlenmiş yer tutucusudur.
 */
export default function ProfileScreen() {
  const query = useSessions();

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.profile, headerShown: false }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.profile.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.profile.profileTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.profile.profileBody}
        </ThemedText>
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.profile.sessionsTitle}
        </ThemedText>

        {query.isPending ? (
          <View style={styles.centerRow} testID="profile-loading">
            <ActivityIndicator />
            <ThemedText type="small" themeColor="textSecondary" style={styles.loadingText}>
              {strings.profile.loading}
            </ThemedText>
          </View>
        ) : query.isError ? (
          <View testID="profile-error">
            <ThemedText type="small" style={styles.errorText}>
              {isOfflineError(query.error)
                ? strings.profile.offlineTitle
                : strings.profile.errorTitle}
            </ThemedText>
            <ThemedText type="small" themeColor="textSecondary">
              {query.error instanceof Error ? query.error.message : ''}
            </ThemedText>
            <Pressable
              accessibilityRole="button"
              onPress={() => {
                void query.refetch();
              }}
              style={styles.retryButton}
              testID="profile-retry"
            >
              <ThemedText type="smallBold">{strings.profile.retry}</ThemedText>
            </Pressable>
          </View>
        ) : query.data.length === 0 ? (
          <View testID="profile-empty">
            <ThemedText type="small">{strings.profile.empty}</ThemedText>
            <ThemedText type="small" themeColor="textSecondary">
              {strings.profile.emptyHint}
            </ThemedText>
          </View>
        ) : (
          <View testID="profile-session-list" style={styles.list}>
            {query.data.map((session) => (
              <SessionRow key={session.id} session={session} />
            ))}
          </View>
        )}
      </ThemedView>
    </ScreenContainer>
  );
}

function isOfflineError(error: unknown): boolean {
  return error instanceof Error && error.name === 'GatewayOfflineError';
}

function SessionRow({ session }: { session: AppSessionSummary }) {
  return (
    <View style={styles.sessionRow}>
      <ThemedText type="small" style={styles.sessionTitle}>
        {sessionStatusText(session.status)}
      </ThemedText>
      <ThemedText type="small" themeColor="textSecondary">
        {formatTimestamp(session.createdAt)}
      </ThemedText>
    </View>
  );
}

function sessionStatusText(status: string): string {
  return strings.sessionStatus[status as keyof typeof strings.sessionStatus] ?? status;
}

function formatTimestamp(iso: string): string {
  try {
    return new Date(iso).toLocaleString('tr-TR');
  } catch {
    return iso;
  }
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
    marginBottom: Spacing.two,
  },
  centerRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: Spacing.two,
  },
  loadingText: {
    flexShrink: 1,
  },
  errorText: {
    color: '#EF4444',
    marginBottom: Spacing.one,
  },
  retryButton: {
    borderRadius: 12,
    borderWidth: 1,
    borderColor: '#3c87f7',
    paddingVertical: Spacing.two,
    paddingHorizontal: Spacing.three,
    alignSelf: 'flex-start',
    marginTop: Spacing.two,
  },
  list: {
    gap: Spacing.two,
  },
  sessionRow: {
    borderRadius: 8,
    padding: Spacing.two,
    backgroundColor: 'rgba(128,128,128,0.12)',
    gap: Spacing.one,
  },
  sessionTitle: {
    fontWeight: '700',
  },
});
