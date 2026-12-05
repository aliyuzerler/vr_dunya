import { Stack } from 'expo-router';
import { StyleSheet } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { strings } from '@/strings';

/**
 * Arkadaşlar ekranı (docs/05_UI_UX.md 'Friends list'): Faz 05'te bilinçli
 * boş state — arkadaşlık akışları Faz 09'da geliyor. Sahte arkadaş listesi
 * ÜRETİLMEZ; boş durum açıkça etiketlenir (AGENTS.md §9 mock kuralı).
 */
export default function FriendsScreen() {
  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.friends, headerShown: false }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.friends.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.empty} testID="friends-empty">
        <ThemedText type="smallBold" style={styles.emptyTitle}>
          {strings.friends.empty}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.friends.comingSoon}
        </ThemedText>
      </ThemedView>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.three,
  },
  empty: {
    borderRadius: 12,
    padding: Spacing.four,
    minHeight: 160,
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
  },
  emptyTitle: {
    textAlign: 'center',
  },
});
