import { useState } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { router } from 'expo-router';
import { worldConnection } from '@/services/ws/world-connection';
import { useTeleportStore } from '@/state/teleport-store';
import { strings } from '@/strings';

/**
 * Teleport UI'si (Faz 12 — prompts/12 Görev 7): istek formu + loading curtain
 * + hata kartı + retry + lobiye dönüş.
 *
 * Faz makinesi (görev §2 — GERÇEK kaynak: Self.TeleportProgress → teleport.state):
 * requested/progress → tam ekran perde ("Işınlanıyor…" — sahte varış GÖSTERİLMEZ;
 * Finished yalnız sunucu olayıyla kapanır); failed → hata kartı (errorCode
 * ayrımı görev §6); cancelled → bilgi; finished → perde kapanır.
 * Retry (görev §7): son istek yeniden gönderilir (rate limit gateway'de 6/dk).
 */

/** Hata koduna göre sözleşmeli metin (görev §6 ayrımı — istemci tahmin etmez). */
function describeError(code: string | null, message: string | null): string {
  const base =
    code !== null
      ? strings.teleport.errorText(code)
      : strings.teleport.errorText('TELEPORT_FAILED');
  return message !== null && message.length > 0 ? `${base} (${message})` : base;
}

export function TeleportPanel({ sessionActive }: { readonly sessionActive: boolean }) {
  const phase = useTeleportStore((state) => state.phase);
  const message = useTeleportStore((state) => state.message);
  const errorCode = useTeleportStore((state) => state.errorCode);
  const lastRequest = useTeleportStore((state) => state.lastRequest);

  const sendTeleport = (region: string): void => {
    const trimmed = region.trim();
    if (trimmed.length === 0) {
      return; // boş hedef gönderilmez (gateway zaten reddeder)
    }
    useTeleportStore.getState().markRequested({ region: trimmed });
    worldConnection.sendCommand('teleport.request', { region: trimmed });
  };

  const retry = (): void => {
    if (lastRequest === null) {
      return;
    }
    const request = lastRequest;
    useTeleportStore
      .getState()
      .markRequested({ region: request.region, x: request.x, y: request.y, z: request.z });
    worldConnection.sendCommand('teleport.request', {
      region: request.region,
      ...(request.x !== undefined ? { x: request.x } : {}),
      ...(request.y !== undefined ? { y: request.y } : {}),
      ...(request.z !== undefined ? { z: request.z } : {}),
    });
  };

  // ── Loading curtain (görev §7): requested/progress sırasında tam ekran perde ──
  if (phase === 'requested' || phase === 'progress') {
    const target = lastRequest?.region ?? '—';
    return (
      <ThemedView type="backgroundSelected" style={styles.curtain} testID="teleport-curtain">
        <ThemedText type="subtitle" style={styles.curtainTitle}>
          {phase === 'requested' ? strings.teleport.curtainTitle : strings.teleport.curtainTitle}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary" style={styles.curtainBody}>
          {strings.teleport.curtainTarget(target)}
        </ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.teleport.curtainBody}
        </ThemedText>
      </ThemedView>
    );
  }

  // ── Hata kartı: errorCode ayrımı + retry + lobiye dönüş (görev §6/§7) ──────
  if (phase === 'failed' || phase === 'cancelled') {
    return (
      <ThemedView type="backgroundElement" style={styles.card} testID="teleport-error-card">
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {phase === 'failed' ? strings.teleport.failedTitle : strings.teleport.cancelledTitle}
        </ThemedText>
        <ThemedText type="small" testID="teleport-error-text">
          {phase === 'failed'
            ? describeError(errorCode, message)
            : (message ?? strings.teleport.curtainBody)}
        </ThemedText>
        <View style={styles.buttonRow}>
          {phase === 'failed' ? (
            <ActionButton label={strings.teleport.retry} testID="teleport-retry" onPress={retry} />
          ) : null}
          <ActionButton
            label={strings.teleport.backToLobby}
            testID="teleport-back-to-lobby"
            onPress={() => {
              useTeleportStore.getState().reset();
              router.replace('/');
            }}
          />
          <ActionButton
            label={strings.teleport.dismiss}
            testID="teleport-dismiss"
            onPress={() => useTeleportStore.getState().reset()}
          />
        </View>
      </ThemedView>
    );
  }

  // ── İstek formu (idle/finished): hedef region + gönder ─────────────────────
  return (
    <ThemedView type="backgroundElement" style={styles.card} testID="teleport-panel">
      <ThemedText type="smallBold" style={styles.cardTitle}>
        {strings.teleport.panelTitle}
      </ThemedText>
      {!sessionActive ? (
        <ThemedText type="small" themeColor="textSecondary" testID="teleport-unavailable">
          {strings.interaction.unavailable}
        </ThemedText>
      ) : (
        <>
          <View style={styles.formRow}>
            <RegionInput onSend={sendTeleport} />
          </View>
          <ThemedText type="small" themeColor="textSecondary">
            {strings.teleport.positionHint}
          </ThemedText>
        </>
      )}
    </ThemedView>
  );
}

/** Basit region adı girişi + gönder düğmesi (state yerel — form karmaşıklığı yok). */
function RegionInput({ onSend }: { readonly onSend: (region: string) => void }) {
  const [value, setValue] = useState('');
  return (
    <>
      <TextInput
        value={value}
        onChangeText={setValue}
        placeholder={strings.teleport.regionPlaceholder}
        placeholderTextColor="#888"
        style={styles.input}
        testID="teleport-region-input"
        autoCapitalize="none"
        autoCorrect={false}
      />
      <ActionButton
        label={strings.teleport.send}
        testID="teleport-send"
        onPress={() => {
          onSend(value);
        }}
      />
    </>
  );
}

function ActionButton({
  label,
  onPress,
  testID,
}: {
  readonly label: string;
  readonly onPress: () => void;
  readonly testID: string;
}) {
  return (
    <Pressable accessibilityRole="button" onPress={onPress} style={styles.chip} testID={testID}>
      <ThemedText type="smallBold">{label}</ThemedText>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  cardTitle: {
    marginBottom: Spacing.two,
  },
  curtain: {
    borderRadius: 12,
    padding: Spacing.four,
    marginBottom: Spacing.three,
    alignItems: 'center',
    gap: Spacing.two,
  },
  curtainTitle: {
    textAlign: 'center',
  },
  curtainBody: {
    textAlign: 'center',
  },
  buttonRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: Spacing.two,
    marginTop: Spacing.two,
  },
  formRow: {
    flexDirection: 'row',
    gap: Spacing.two,
    alignItems: 'center',
    marginBottom: Spacing.two,
  },
  input: {
    flex: 1,
    borderRadius: 10,
    borderWidth: 1,
    borderColor: '#3A3D42',
    backgroundColor: '#17181B',
    color: '#FFFFFF',
    paddingHorizontal: Spacing.two,
    paddingVertical: Spacing.one,
  },
  chip: {
    borderRadius: 10,
    backgroundColor: '#212225',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
  },
});
