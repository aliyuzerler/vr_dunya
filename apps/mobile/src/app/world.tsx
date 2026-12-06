import { Link, Stack } from 'expo-router';
import { useEffect } from 'react';
import { StyleSheet, View } from 'react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { InteractionPanel } from '@/components/world/interaction-panel';
import { TeleportPanel } from '@/components/world/teleport-panel';
import { MovementHud } from '@/components/world/movement-hud';
import { RegionMinimap } from '@/components/world/region-minimap';
import { Spacing } from '@/constants/theme';
import { worldConnection } from '@/services/ws/world-connection';
import { useConnectionStore } from '@/state/connection-store';
import { useWorldStore } from '@/state/world-store';
import { strings } from '@/strings';
import { useDisplayEntities } from '@/world/use-display-entities';
import type { MovementTickCommand } from '@/world/movement-controller';

/**
 * Dünya ekranı (docs/05_UI_UX.md 'Dünya/region yükleme' + '3D world view').
 *
 * Faz 07 durumu (prompts/07): canlı region + nesne verisi 2D minimap ve
 * istatistiklerle gösterilir (renderer'sız görünürlük). 3D sahne alanı
 * hâlâ AÇIKÇA ETİKETLENMİŞ yer tutucudur — renderer kararı Faz 06 spike
 * ölçümüyle kapanacak (PHASE-06.md §5), IWorldRenderer portu hazır.
 *
 * Bağlantı politikası: ekrana girişte bağlanma denenir; bağlantı ekrandan
 * çıkışta kesilmez (lobideki bağlantı kartından yönetilir).
 */
export default function WorldScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const sessionId = useConnectionStore((state) => state.sessionId);
  const selfAgentId = useConnectionStore((state) => state.selfAgentId);
  const regionName = useConnectionStore((state) => state.regionName);
  const lastNotice = useConnectionStore((state) => state.lastNotice);

  const region = useWorldStore((state) => state.region);
  const entities = useWorldStore((state) => state.entities);
  const stats = useWorldStore((state) => state.stats);

  // Görsel yumuşatma: avatar pozisyonları interpolasyon tamponundan okunur
  // (authoritative store alanı DEĞİŞMEZ — AGENTS.md §7). İstatistikler
  // authoritative entity listesinden hesaplanır.
  const displayEntities = useDisplayEntities(entities);
  const entityList = Object.values(entities);
  const avatarList = entityList.filter((e) => e.kind === 'avatar');
  const objectCount = entityList.filter((e) => e.kind === 'object').length;
  const avatarCount = avatarList.length;
  const sessionActive = status === 'connected' && sessionStatus === 'Active';

  const handleMovementCommand = (command: MovementTickCommand): void => {
    worldConnection.sendCommand(
      command.kind === 'move' ? 'avatar.move' : 'avatar.look',
      command.payload,
    );
  };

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
        {region !== null ? (
          <Row
            label={strings.world.regionSizeLabel}
            value={`${String(region.sizeX)} × ${String(region.sizeY)} m`}
          />
        ) : null}
        <Row label={strings.world.objectCountLabel} value={String(objectCount)} />
        <Row label={strings.world.avatarCountLabel} value={String(avatarCount)} />
        <Row
          label={strings.world.eventStatsLabel}
          value={`upsert ${String(stats.objectUpserts)}, dup ${String(stats.duplicatesIgnored)}, eski ${String(stats.outOfOrderIgnored)}, kaldırma ${String(stats.objectRemoves)}, tahliye ${String(stats.evicted)}`}
        />
      </ThemedView>

      {region !== null ? (
        <ThemedView type="backgroundElement" style={styles.card} testID="world-region-map">
          <ThemedText type="smallBold" style={styles.cardTitle}>
            {strings.world.minimapTitle}
          </ThemedText>
          <RegionMinimap
            sizeX={region.sizeX}
            sizeY={region.sizeY}
            entities={displayEntities}
            selfAvatarId={selfAgentId}
          />
        </ThemedView>
      ) : null}

      {sessionActive ? (
        <MovementHud onCommand={handleMovementCommand} />
      ) : (
        <ThemedView
          type="backgroundElement"
          style={styles.card}
          testID="world-movement-unavailable"
        >
          <ThemedText type="small" themeColor="textSecondary">
            {strings.world.movement.unavailable}
          </ThemedText>
        </ThemedView>
      )}

      {sessionActive ? (
        <InteractionPanel sessionActive={sessionActive} selfAgentId={selfAgentId} />
      ) : (
        <InteractionPanel sessionActive={false} selfAgentId={selfAgentId} />
      )}

      <TeleportPanel sessionActive={sessionActive} />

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
        <Link href="/chat" testID="world-open-chat">
          <ThemedText type="linkPrimary">{strings.chat.title}</ThemedText>
        </Link>
        <Link href="/store" testID="world-open-store">
          <ThemedText type="smallBold">{strings.store.title}</ThemedText>
        </Link>
        <Link href="/wallet" testID="world-open-wallet">
          <ThemedText type="smallBold">{strings.store.walletTitle}</ThemedText>
        </Link>
        <Link href="/inventory" testID="world-open-inventory">
          <ThemedText type="linkPrimary">{strings.inventory.title}</ThemedText>
        </Link>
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
