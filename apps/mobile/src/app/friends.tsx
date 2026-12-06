import { Stack } from 'expo-router';
import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { worldConnection } from '@/services/ws/world-connection';
import { useConnectionStore } from '@/state/connection-store';
import {
  useFriendsStore,
  type FriendEntryState,
  type FriendOfferState,
} from '@/state/friends-store';
import { strings } from '@/strings';

/**
 * Arkadaşlar ekranı (Faz 09 — docs/05_UI_UX.md 'Friends list').
 *
 * Veri kaynağı: friends.* WS olayları → friends-store (GERÇEK: LibreMetaverse
 * Friends). Akışlar: liste + çevrim durumu (snapshot/online/offline), gelen
 * teklife kabul/red (friends.accept/friends.decline), teklif gönderme
 * (friends.offer), arkadaşlık bitirme (friends.remove).
 * Sahte arkadaş listesi ÜRETİLMEZ: bağlantı yoksa boş durum açık etiketlidir
 * (AGENTS.md §9 mock kuralı).
 */

const UUID_PATTERN =
  /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;

export default function FriendsScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const friends = useFriendsStore((state) => state.friends);
  const offers = useFriendsStore((state) => state.offers);
  const lastNotice = useFriendsStore((state) => state.lastNotice);

  const [agentIdDraft, setAgentIdDraft] = useState('');
  const [messageDraft, setMessageDraft] = useState('');
  const sessionActive = status === 'connected' && sessionStatus === 'Active';

  useEffect(() => {
    worldConnection.connect();
  }, []);

  const entries = Object.values(friends).sort((a, b) => {
    // Sıralama: çevrimiçiler önce, sonra ada göre (isim yoksa kimlik).
    if (a.online !== b.online) {
      return a.online ? -1 : 1;
    }
    const an = a.name ?? a.friendId;
    const bn = b.name ?? b.friendId;
    return an.localeCompare(bn, 'tr');
  });

  const isValidAgentId = UUID_PATTERN.test(agentIdDraft.trim());

  const sendOffer = () => {
    if (!sessionActive || !isValidAgentId) {
      return;
    }
    worldConnection.sendCommand('friends.offer', {
      agentId: agentIdDraft.trim().toLowerCase(),
      ...(messageDraft.trim().length > 0 ? { message: messageDraft.trim() } : {}),
    });
    setAgentIdDraft('');
    setMessageDraft('');
  };

  const respond = (offer: FriendOfferState, type: 'friends.accept' | 'friends.decline') => {
    worldConnection.sendCommand(type, { friendId: offer.friendId, imSessionId: offer.imSessionId });
    useFriendsStore.getState().removeOffer(offer.imSessionId);
  };

  const removeFriend = (friendId: string) => {
    worldConnection.sendCommand('friends.remove', { friendId });
  };

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.friends, headerShown: false }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.friends.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ConnectionStatusBadge status={status} testID="friends-connection-badge" />
        {lastNotice !== null ? (
          <ThemedText type="small" themeColor="textSecondary" testID="friends-notice">
            {lastNotice}
          </ThemedText>
        ) : null}
      </ThemedView>

      {entries.length === 0 ? (
        <ThemedView type="backgroundElement" style={styles.empty} testID="friends-empty">
          <ThemedText type="smallBold" style={styles.emptyTitle}>
            {strings.friends.empty}
          </ThemedText>
        </ThemedView>
      ) : (
        <ThemedView type="backgroundElement" style={styles.listCard} testID="friends-list">
          {entries.map((entry) => (
            <FriendRow key={entry.friendId} entry={entry} onRemove={removeFriend} />
          ))}
        </ThemedView>
      )}

      {offers.length > 0 ? (
        <ThemedView type="backgroundElement" style={styles.card} testID="friends-offers">
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.friends.offersTitle}
          </ThemedText>
          {offers.map((offer) => (
            <View key={offer.imSessionId} style={styles.offerRow}>
              <ThemedText type="small">
                {offer.name ?? offer.friendId}
                {offer.message !== null ? ` — ${offer.message}` : ''}
              </ThemedText>
              <View style={styles.offerButtons}>
                <Pressable
                  accessibilityRole="button"
                  onPress={() => respond(offer, 'friends.accept')}
                  style={[styles.chip, styles.acceptChip]}
                  testID={`friends-accept-${offer.imSessionId.slice(0, 8)}`}
                >
                  <ThemedText type="smallBold" style={styles.acceptText}>
                    {strings.friends.accept}
                  </ThemedText>
                </Pressable>
                <Pressable
                  accessibilityRole="button"
                  onPress={() => respond(offer, 'friends.decline')}
                  style={styles.chip}
                  testID={`friends-decline-${offer.imSessionId.slice(0, 8)}`}
                >
                  <ThemedText type="smallBold">{strings.friends.decline}</ThemedText>
                </Pressable>
              </View>
            </View>
          ))}
        </ThemedView>
      ) : null}

      <ThemedView type="backgroundElement" style={styles.card} testID="friends-offer-form">
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.friends.offerTitle}
        </ThemedText>
        <TextInput
          style={styles.input}
          value={agentIdDraft}
          onChangeText={setAgentIdDraft}
          placeholder={strings.friends.agentIdLabel}
          placeholderTextColor="#9CA3AF"
          autoCapitalize="none"
          autoCorrect={false}
          editable={sessionActive}
          testID="friends-agent-id-input"
        />
        <TextInput
          style={styles.input}
          value={messageDraft}
          onChangeText={setMessageDraft}
          placeholder={strings.friends.messageLabel}
          placeholderTextColor="#9CA3AF"
          editable={sessionActive}
          testID="friends-message-input"
        />
        {!isValidAgentId && agentIdDraft.length > 0 ? (
          <ThemedText type="small" themeColor="textSecondary" testID="friends-invalid-agent-id">
            {strings.friends.invalidAgentId}
          </ThemedText>
        ) : null}
        <Pressable
          accessibilityRole="button"
          disabled={!sessionActive || !isValidAgentId}
          onPress={sendOffer}
          style={[styles.chip, sessionActive && isValidAgentId ? styles.acceptChip : null]}
          testID="friends-send-offer"
        >
          <ThemedText
            type="smallBold"
            style={sessionActive && isValidAgentId ? styles.acceptText : undefined}
          >
            {strings.friends.sendOffer}
          </ThemedText>
        </Pressable>
      </ThemedView>
    </ScreenContainer>
  );
}

function FriendRow({
  entry,
  onRemove,
}: {
  readonly entry: FriendEntryState;
  readonly onRemove: (friendId: string) => void;
}) {
  return (
    <View style={styles.row} testID={`friend-row-${entry.friendId.slice(0, 8)}`}>
      <View style={styles.rowMain}>
        <ThemedText type="smallBold">{entry.name ?? strings.friends.unknownName}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {entry.online ? strings.friends.onlineLabel : strings.friends.offlineLabel}
        </ThemedText>
      </View>
      <Pressable
        accessibilityRole="button"
        onPress={() => onRemove(entry.friendId)}
        style={styles.chip}
        testID={`friend-remove-${entry.friendId.slice(0, 8)}`}
      >
        <ThemedText type="small">{strings.friends.removeFriend}</ThemedText>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.two,
  },
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  cardTitle: {
    marginBottom: Spacing.two,
  },
  listCard: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingVertical: Spacing.one,
    gap: Spacing.two,
  },
  rowMain: {
    flex: 1,
    gap: 2,
  },
  offerRow: {
    paddingVertical: Spacing.one,
    gap: Spacing.half,
  },
  offerButtons: {
    flexDirection: 'row',
    gap: Spacing.two,
    flexWrap: 'wrap',
  },
  chip: {
    borderRadius: 10,
    paddingHorizontal: Spacing.two + Spacing.one,
    paddingVertical: Spacing.one,
    backgroundColor: '#212225',
    alignSelf: 'flex-start',
  },
  acceptChip: {
    backgroundColor: '#38BDF8',
  },
  acceptText: {
    color: '#04283A',
  },
  input: {
    borderRadius: 10,
    borderWidth: 1,
    borderColor: '#38BDF8',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
    marginBottom: Spacing.two,
    color: '#FFFFFF',
    fontSize: 14,
    minHeight: 44,
  },
  empty: {
    borderRadius: 12,
    padding: Spacing.four,
    minHeight: 140,
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
    marginBottom: Spacing.three,
  },
  emptyTitle: {
    textAlign: 'center',
  },
});
