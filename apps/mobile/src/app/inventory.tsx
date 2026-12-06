import { Stack } from 'expo-router';
import { useEffect } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { useConnectionStore } from '@/state/connection-store';
import { useInventoryStore } from '@/state/inventory-store';
import { strings } from '@/strings';

/**
 * Envanter ekranı (Faz 10 — docs/05_UI_UX.md 'HUD: envanter').
 *
 * Veri: REST snapshot (klasör başına sayfalı, lazy load) + WS inventory.changed
 * sinyaliyle bayatlama → yeniden çekme. Klasörler tıklanınca içine girilir
 * (breadcrumb), öğeler tür + izin rozetleriyle listelenir. Sahte veri yok:
 * hata kodları (offline/auth/FOLDER_NOT_FOUND/INVENTORY_NOT_ACTIVE/
 * INVENTORY_UNAVAILABLE) açık etiketlidir. Asset indirme bu fazda YOKTUR —
 * assetFetchable yalnız bilgilendirmedir (ekran bunu belirtir).
 */
export default function InventoryScreen() {
  const status = useConnectionStore((state) => state.status);
  const sessionStatus = useConnectionStore((state) => state.sessionStatus);
  const sessionId = useConnectionStore((state) => state.sessionId);
  const folders = useInventoryStore((state) => state.folders);
  const path = useInventoryStore((state) => state.path);
  const loading = useInventoryStore((state) => state.loading);
  const error = useInventoryStore((state) => state.error);

  const current = path.at(-1) ?? { folderId: null, name: strings.inventory.rootName };
  const currentKey = current.folderId ?? '(root)';
  const folder = folders[currentKey];

  useEffect(() => {
    if (sessionId !== null && sessionStatus === 'Active') {
      useInventoryStore.getState().loadFolder(sessionId, current.folderId ?? undefined);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sessionId, sessionStatus]);

  const sessionActive = status === 'connected' && sessionStatus === 'Active';

  const renderError = (code: string | null) => {
    if (code === null) {
      return null;
    }
    const messages: Record<string, string> = {
      auth: strings.inventory.errors.auth,
      offline: strings.inventory.errors.offline,
      FOLDER_NOT_FOUND: strings.inventory.errors.folderNotFound,
      INVENTORY_NOT_ACTIVE: strings.inventory.errors.notActive,
      INVENTORY_UNAVAILABLE: strings.inventory.errors.unavailable,
    };
    return (
      <ThemedText
        type="small"
        themeColor="textSecondary"
        style={styles.errorText}
        testID="inventory-error"
      >
        {messages[code] ?? strings.inventory.errors.unknown}
      </ThemedText>
    );
  };

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.inventory.title }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.inventory.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card}>
        <ConnectionStatusBadge status={status} testID="inventory-connection-badge" />
        {!sessionActive ? (
          <ThemedText type="small" themeColor="textSecondary" testID="inventory-unavailable">
            {strings.inventory.unavailable}
          </ThemedText>
        ) : null}
        {renderError(error)}
        {folder?.stale ? (
          <ThemedText type="small" themeColor="textSecondary" testID="inventory-stale-hint">
            {strings.inventory.staleHint}
          </ThemedText>
        ) : null}
      </ThemedView>

      {path.length > 0 ? (
        <View style={styles.breadcrumb} testID="inventory-breadcrumb">
          <Pressable
            accessibilityRole="button"
            onPress={() =>
              sessionId !== null && useInventoryStore.getState().navigateBack(sessionId, null)
            }
            testID="inventory-crumb-root"
          >
            <ThemedText type="small">{strings.inventory.rootName}</ThemedText>
          </Pressable>
          {path.map((crumb) => (
            <Pressable
              key={crumb.folderId ?? '(root)'}
              accessibilityRole="button"
              onPress={() =>
                sessionId !== null && crumb.folderId !== null
                  ? useInventoryStore.getState().navigateBack(sessionId, crumb.folderId)
                  : undefined
              }
            >
              <ThemedText type="small"> / {crumb.name}</ThemedText>
            </Pressable>
          ))}
        </View>
      ) : null}

      {folder === undefined && !loading ? (
        <ThemedView type="backgroundElement" style={styles.empty} testID="inventory-empty">
          <ThemedText type="smallBold">{strings.inventory.emptyTitle}</ThemedText>
          <ThemedText type="small" themeColor="textSecondary">
            {strings.inventory.emptyBody}
          </ThemedText>
        </ThemedView>
      ) : null}

      {folder !== undefined ? (
        <ThemedView type="backgroundElement" style={styles.listCard} testID="inventory-list">
          <ThemedText type="small" themeColor="textSecondary">
            {folder.folderName} · {folder.entries.length}/{folder.totalEntries}
          </ThemedText>
          {folder.entries.map((entry) =>
            entry.kind === 'Folder' ? (
              <FolderRow
                key={entry.id}
                entryId={entry.id}
                name={entry.name}
                childCount={entry.descendentCount}
                onEnter={(id) =>
                  sessionId !== null &&
                  useInventoryStore.getState().enterFolder(sessionId, id, entry.name)
                }
              />
            ) : (
              <ItemRow key={entry.id} entry={entry} />
            ),
          )}
          {folder.hasMore ? (
            <Pressable
              accessibilityRole="button"
              disabled={!sessionActive || loading}
              onPress={() => sessionId !== null && useInventoryStore.getState().loadMore(sessionId)}
              style={styles.moreChip}
              testID="inventory-load-more"
            >
              <ThemedText type="smallBold">{strings.inventory.loadMore}</ThemedText>
            </Pressable>
          ) : null}
        </ThemedView>
      ) : null}

      <ThemedText type="small" themeColor="textSecondary" style={styles.note}>
        {strings.inventory.assetNote}
      </ThemedText>
    </ScreenContainer>
  );
}

function FolderRow({
  entryId,
  name,
  childCount,
  onEnter,
}: {
  readonly entryId: string;
  readonly name: string;
  readonly childCount: number | null;
  readonly onEnter: (folderId: string) => void;
}) {
  return (
    <Pressable
      accessibilityRole="button"
      onPress={() => onEnter(entryId)}
      style={styles.row}
      testID={`inventory-folder-${entryId.slice(0, 8)}`}
    >
      <View style={styles.rowMain}>
        <ThemedText type="smallBold">📁 {name}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {childCount !== null
            ? strings.inventory.childCount(childCount)
            : strings.inventory.childCountUnknown}
        </ThemedText>
      </View>
    </Pressable>
  );
}

function ItemRow({
  entry,
}: {
  readonly entry: {
    id: string;
    name: string;
    inventoryType: string | null;
    permissions: { canCopy: boolean; canModify: boolean; canTransfer: boolean } | null;
  };
}) {
  const perms = entry.permissions;
  const permBadges: string[] = [];
  if (perms?.canCopy) {
    permBadges.push(strings.inventory.perms.copy);
  }
  if (perms?.canModify) {
    permBadges.push(strings.inventory.perms.modify);
  }
  if (perms?.canTransfer) {
    permBadges.push(strings.inventory.perms.transfer);
  }
  return (
    <View style={styles.row} testID={`inventory-item-${entry.id.slice(0, 8)}`}>
      <View style={styles.rowMain}>
        <ThemedText type="smallBold">{entry.name}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary">
          {entry.inventoryType ?? strings.inventory.typeUnknown}
          {permBadges.length > 0 ? ` · ${permBadges.join(' · ')}` : ''}
        </ThemedText>
      </View>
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
  breadcrumb: {
    flexDirection: 'row',
    flexWrap: 'wrap',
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
    paddingVertical: Spacing.one,
  },
  rowMain: {
    flex: 1,
    gap: 2,
  },
  empty: {
    borderRadius: 12,
    padding: Spacing.four,
    minHeight: 130,
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
    marginBottom: Spacing.three,
  },
  moreChip: {
    borderRadius: 10,
    backgroundColor: '#212225',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.one,
    marginTop: Spacing.one,
    alignSelf: 'flex-start',
  },
  errorText: {
    marginTop: Spacing.one,
  },
  note: {
    marginBottom: Spacing.three,
  },
});
