import { Link, Stack } from 'expo-router';
import { useEffect, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, TextInput, View } from 'react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { worldConnection } from '@/services/ws/world-connection';
import { useChatStore, type ChatEntry } from '@/state/chat-store';
import { useConnectionStore } from '@/state/connection-store';
import { strings } from '@/strings';

/**
 * Sohbet ekranı (Faz 09 — docs/05_UI_UX.md 'HUD sade: sohbet').
 *
 * chat.message olayları chat-store'dan okunur; gönderim allowlist komutu
 * chat.send ile (Normal/Whisper/Shout) yapılır — rate limit gateway'de
 * (20/dk) + bu ekran anında ikinci kez gönderimi engeller (boş mesaj yok).
 * Yalnız Active oturumda gönderim açıktır; sahte başarı üretilmez.
 */
export default function ChatScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const entries = useChatStore((state) => state.entries);

  const [draft, setDraft] = useState('');
  const [chatType, setChatType] = useState<'Normal' | 'Whisper' | 'Shout'>('Normal');
  const sessionActive = status === 'connected' && sessionStatus === 'Active';

  useEffect(() => {
    worldConnection.connect();
  }, []);

  const canSend = sessionActive && draft.trim().length > 0;

  const send = () => {
    const message = draft.trim();
    if (!sessionActive || message.length === 0) {
      return;
    }
    worldConnection.sendCommand('chat.send', { message, chatType });
    setDraft('');
  };

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.chat.title }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.chat.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ConnectionStatusBadge status={status} testID="chat-connection-badge" />
      </ThemedView>

      <ThemedView type="backgroundElement" style={styles.listCard}>
        {entries.length === 0 ? (
          <ThemedText type="small" themeColor="textSecondary" testID="chat-empty">
            {strings.chat.empty}
          </ThemedText>
        ) : (
          <ScrollView testID="chat-list">
            {entries.map((entry) => (
              <ChatRow key={entry.eventId} entry={entry} />
            ))}
          </ScrollView>
        )}
      </ThemedView>

      {!sessionActive ? (
        <ThemedText
          type="small"
          themeColor="textSecondary"
          style={styles.hint}
          testID="chat-unavailable"
        >
          {strings.chat.unavailable}
        </ThemedText>
      ) : null}

      <View style={styles.typeRow} testID="chat-type-picker">
        {(['Normal', 'Whisper', 'Shout'] as const).map((type) => (
          <Pressable
            key={type}
            accessibilityRole="button"
            disabled={!sessionActive}
            onPress={() => setChatType(type)}
            style={[styles.typeChip, chatType === type ? styles.typeChipActive : null]}
            testID={`chat-type-${type.toLowerCase()}`}
          >
            <ThemedText
              type="smallBold"
              style={chatType === type ? styles.typeTextActive : undefined}
            >
              {strings.chat.types[type.toLowerCase() as 'normal' | 'whisper' | 'shout']}
            </ThemedText>
          </Pressable>
        ))}
      </View>

      <View style={styles.inputRow}>
        <TextInput
          style={styles.input}
          value={draft}
          onChangeText={setDraft}
          placeholder={strings.chat.placeholder}
          placeholderTextColor="#9CA3AF"
          editable={sessionActive}
          multiline
          testID="chat-input"
        />
        <Pressable
          accessibilityRole="button"
          disabled={!canSend}
          onPress={send}
          style={[styles.sendButton, canSend ? styles.sendButtonActive : null]}
          testID="chat-send"
        >
          <ThemedText type="smallBold" style={canSend ? styles.sendTextActive : undefined}>
            {strings.chat.send}
          </ThemedText>
        </Pressable>
      </View>

      <Link href="/world" style={styles.backLink}>
        <ThemedText type="small">{strings.chat.backToWorld}</ThemedText>
      </Link>
    </ScreenContainer>
  );
}

function ChatRow({ entry }: { readonly entry: ChatEntry }) {
  const isDim = entry.sourceType !== 'Agent';
  const typeSuffix =
    entry.chatType === 'Whisper' || entry.chatType === 'Shout'
      ? ` · ${strings.chat.types[entry.chatType.toLowerCase() as 'whisper' | 'shout']}`
      : '';
  return (
    <View style={styles.row} testID={`chat-entry-${entry.seq}`}>
      <ThemedText type="smallBold" style={isDim ? styles.dim : undefined}>
        {entry.from}
        {typeSuffix}
      </ThemedText>
      <ThemedText type="small" style={isDim ? styles.dim : undefined}>
        {entry.message}
      </ThemedText>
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
  listCard: {
    borderRadius: 12,
    padding: Spacing.three,
    minHeight: 220,
    maxHeight: 320,
    marginBottom: Spacing.three,
  },
  row: {
    paddingVertical: Spacing.half,
  },
  dim: {
    opacity: 0.7,
  },
  hint: {
    marginBottom: Spacing.two,
  },
  typeRow: {
    flexDirection: 'row',
    gap: Spacing.two,
    marginBottom: Spacing.two,
    flexWrap: 'wrap',
  },
  typeChip: {
    borderRadius: 10,
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.one,
    backgroundColor: '#212225',
  },
  typeChipActive: {
    backgroundColor: '#38BDF8',
  },
  typeTextActive: {
    color: '#04283A',
  },
  inputRow: {
    flexDirection: 'row',
    gap: Spacing.two,
    alignItems: 'flex-end',
  },
  input: {
    flex: 1,
    borderRadius: 10,
    borderWidth: 1,
    borderColor: '#38BDF8',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
    color: '#FFFFFF',
    fontSize: 14,
    minHeight: 44,
    maxHeight: 96,
  },
  sendButton: {
    borderRadius: 10,
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two + Spacing.one,
    backgroundColor: '#212225',
    minWidth: 88,
    alignItems: 'center',
  },
  sendButtonActive: {
    backgroundColor: '#38BDF8',
  },
  sendTextActive: {
    color: '#04283A',
  },
  backLink: {
    marginTop: Spacing.three,
  },
});
