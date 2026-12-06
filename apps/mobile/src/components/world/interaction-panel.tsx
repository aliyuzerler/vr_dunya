import { Pressable, StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { worldConnection } from '@/services/ws/world-connection';
import { useInteractionStore } from '@/state/interaction-store';
import { useWorldStore } from '@/state/world-store';
import type { WorldEntity } from '@/world/world-entity';
import { strings } from '@/strings';

/**
 * Etkileşim paneli (Faz 11 — prompts/11): yakındaki nesneler + gesture'lar +
 * script diyalog kartı.
 *
 * Seçim (görev §2): 3D raycast YERİNE yakındaki nesneler listesi — nihai 3D
 * raycast renderer fazına kalır (PHASE-06 §5 runbook; burada dürüst alternatif:
 * self pozisyonundan mesafe sıralı liste). Nesne kimliği localId → object.touch;
 * objectId → avatar.sit (gerçek kimlikler; sahte hedef yok).
 *
 * Optimistic UI (görev §3): komut gönderildiğinde "beklemede" izi yazılır; onay
 * YALNIZ world.avatar.animation gerçeğiyle gelir; reddedilirse command.rejected
 * ile geri alınır. Sunucu onayı gelmeden "başarılı" gösterilmez.
 *
 * Güvenlik (görev §6-7): diyalog mesajı DÜZ METİN (bağlantıya dönüştürülmez);
 * butonlar yalnız sunucudan gelenler; komutlar allowlist + rate limitlidir
 * (gateway tarafında — docs/contracts/WEBSOCKET.md).
 */

/** Self pozisyonu çevresinde nesne arama yarıçapı (metre). */
const NEARBY_RADIUS_METERS = 10;

/** Listede gösterilen azami nesne sayısı. */
const NEARBY_MAX_OBJECTS = 6;

function distanceMeters(
  a: { x: number; y: number; z: number },
  b: { x: number; y: number; z: number },
): number {
  const dx = a.x - b.x;
  const dy = a.y - b.y;
  const dz = a.z - b.z;
  return Math.sqrt(dx * dx + dy * dy + dz * dz);
}

export function InteractionPanel({
  sessionActive,
  selfAgentId,
}: {
  readonly sessionActive: boolean;
  readonly selfAgentId: string | null;
}) {
  const entities = useWorldStore((state) => state.entities);
  const commands = useInteractionStore((state) => state.commands);
  const selfAnimations = useInteractionStore((state) => state.selfAnimations);
  const activeDialog = useInteractionStore((state) => state.activeDialog);

  const track = (commandId: string | null, label: string): void => {
    useInteractionStore.getState().trackCommand(commandId, label);
  };

  const sendTracked = (
    type: Parameters<typeof worldConnection.sendCommand>[0],
    payload: Record<string, unknown>,
    label: string,
  ): void => {
    const commandId = worldConnection.sendCommand(type, payload);
    track(commandId, label);
  };

  // Self entity (konum kaynağı) + yakındaki nesneler (mesafe sıralı; konum
  // bilinmiyorsa mesafe null — sıralama yapılmadan ilk N nesne listelenir).
  const selfEntity =
    selfAgentId !== null ? (entities[selfAgentId] as WorldEntity | undefined) : undefined;
  const objectEntities = Object.values(entities).filter((e) => e.kind === 'object');
  const nearby: { entity: WorldEntity; distance: number | null }[] = selfEntity
    ? objectEntities
        .map((entity) => ({
          entity,
          distance: distanceMeters(entity.position, selfEntity.position),
        }))
        .filter((item) => (item.distance ?? 0) <= NEARBY_RADIUS_METERS)
        .sort((a, b) => (a.distance ?? 0) - (b.distance ?? 0))
        .slice(0, NEARBY_MAX_OBJECTS)
    : objectEntities.slice(0, NEARBY_MAX_OBJECTS).map((entity) => ({ entity, distance: null }));

  // Son gesture komutlarının durumu (etiket bazlı; onay/red rozetleri).
  const trackedList = Object.values(commands)
    .sort((a, b) => (a.sentAt < b.sentAt ? 1 : -1))
    .slice(0, 3);

  if (!sessionActive) {
    return (
      <ThemedView type="backgroundElement" style={styles.card} testID="interaction-unavailable">
        <ThemedText type="smallBold">{strings.interaction.title}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.interaction.unavailable}
        </ThemedText>
      </ThemedView>
    );
  }

  return (
    <>
      <ThemedView type="backgroundElement" style={styles.card} testID="interaction-panel">
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.interaction.title}
        </ThemedText>

        <ThemedText type="small" themeColor="textSecondary">
          {strings.interaction.nearbyTitle}
        </ThemedText>
        {selfEntity === undefined ? (
          <ThemedText type="small" themeColor="textSecondary" testID="interaction-position-waiting">
            {strings.interaction.positionWaiting}
          </ThemedText>
        ) : nearby.length === 0 ? (
          <ThemedText type="small" themeColor="textSecondary" testID="interaction-no-objects">
            {strings.interaction.noObjects}
          </ThemedText>
        ) : (
          <View testID="interaction-object-list">
            {nearby.map(({ entity, distance }) => (
              <View
                key={entity.id}
                style={styles.objectRow}
                testID={`interaction-object-${entity.localId}`}
              >
                <View style={styles.objectMain}>
                  <ThemedText type="small">
                    {strings.interaction.objectLabel(entity.localId)}
                    {entity.text !== null && entity.text.length > 0 ? ` · ${entity.text}` : ''}
                  </ThemedText>
                  <ThemedText type="small" themeColor="textSecondary">
                    {distance !== null
                      ? strings.interaction.distance(distance)
                      : strings.interaction.distanceUnknown}
                  </ThemedText>
                </View>
                <View style={styles.objectActions}>
                  <ActionButton
                    label={strings.interaction.touch}
                    testID={`interaction-touch-${entity.localId}`}
                    onPress={() =>
                      sendTracked(
                        'object.touch',
                        { objectLocalId: entity.localId },
                        strings.interaction.touchLabel(entity.localId),
                      )
                    }
                  />
                  <ActionButton
                    label={strings.interaction.sitObject}
                    testID={`interaction-sit-${entity.localId}`}
                    onPress={() =>
                      sendTracked(
                        'avatar.sit',
                        { objectId: entity.id },
                        strings.interaction.sitLabel(entity.localId),
                      )
                    }
                  />
                </View>
              </View>
            ))}
          </View>
        )}

        <ThemedText type="small" themeColor="textSecondary" style={styles.sectionGap}>
          {strings.interaction.gestureTitle}
        </ThemedText>
        <View style={styles.gestureRow} testID="interaction-gestures">
          <ActionButton
            label={strings.interaction.sitGround}
            testID="interaction-sit-ground"
            onPress={() => sendTracked('avatar.sit', {}, strings.interaction.sitGroundLabel)}
          />
          <ActionButton
            label={strings.interaction.stand}
            testID="interaction-stand"
            onPress={() => sendTracked('avatar.stand', {}, strings.interaction.standLabel)}
          />
          <ActionButton
            label={strings.interaction.wave}
            testID="interaction-wave"
            onPress={() => sendTracked('avatar.animation.start', { animation: 'wave' }, 'wave')}
          />
          <ActionButton
            label={strings.interaction.dance}
            testID="interaction-dance"
            onPress={() => sendTracked('avatar.animation.start', { animation: 'dance' }, 'dance')}
          />
          <ActionButton
            label={strings.interaction.stopAnimation}
            testID="interaction-stop-animations"
            onPress={() => {
              for (const animation of selfAnimations.slice(0, 4)) {
                // Dur: bilinen her animasyon için stop (yalnız katalog adları anlamlı;
                // UUID etiketli stop, ad bilinmediğinden gönderilmez).
                if (animation === 'wave' || animation === 'dance') {
                  sendTracked('avatar.animation.stop', { animation }, `stop:${animation}`);
                }
              }
            }}
          />
        </View>

        {trackedList.length > 0 ? (
          <View style={styles.sectionGap} testID="interaction-status-list">
            {trackedList.map((item) => (
              <ThemedText key={item.commandId} type="small" themeColor="textSecondary">
                {item.label} ·{' '}
                {item.status === 'pending'
                  ? strings.interaction.status.pending
                  : item.status === 'confirmed'
                    ? strings.interaction.status.confirmed
                    : strings.interaction.status.rejected(item.rejectionCode ?? 'UNKNOWN')}
              </ThemedText>
            ))}
          </View>
        ) : null}

        {selfAnimations.length > 0 ? (
          <ThemedText
            type="small"
            themeColor="textSecondary"
            testID="interaction-active-animations"
          >
            {strings.interaction.activeAnimations(selfAnimations.join(', '))}
          </ThemedText>
        ) : null}
      </ThemedView>

      {activeDialog !== null ? (
        <ThemedView type="backgroundSelected" style={styles.card} testID="interaction-dialog">
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.interaction.dialogTitle}
            {activeDialog.objectName.length > 0 ? ` · ${activeDialog.objectName}` : ''}
          </ThemedText>
          <ThemedText type="small" testID="interaction-dialog-message">
            {activeDialog.message}
          </ThemedText>
          <ThemedText type="small" themeColor="textSecondary">
            {strings.interaction.dialogPlain}
          </ThemedText>
          <View style={styles.gestureRow}>
            {activeDialog.buttons.map((label, index) => (
              <ActionButton
                key={`${label}-${String(index)}`}
                label={label}
                testID={`interaction-dialog-button-${String(index)}`}
                onPress={() => {
                  const commandId = worldConnection.sendCommand('dialog.reply', {
                    channel: activeDialog.channel,
                    buttonIndex: index,
                    buttonLabel: label,
                    objectId: activeDialog.objectId,
                  });
                  track(commandId, strings.interaction.dialogReplyLabel(label));
                  useInteractionStore.getState().dismissDialog();
                }}
              />
            ))}
          </View>
          <ActionButton
            label={strings.interaction.dialogClose}
            testID="interaction-dialog-close"
            onPress={() => useInteractionStore.getState().dismissDialog()}
          />
        </ThemedView>
      ) : null}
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
  sectionGap: {
    marginTop: Spacing.two,
  },
  objectRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: Spacing.two,
    paddingVertical: Spacing.one,
  },
  objectMain: {
    flex: 1,
  },
  objectActions: {
    flexDirection: 'row',
    gap: Spacing.one,
  },
  gestureRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: Spacing.two,
    marginTop: Spacing.one,
  },
  chip: {
    borderRadius: 10,
    backgroundColor: '#212225',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.one,
  },
});
