/**
 * Envanter store'u — ZUSTAND (Faz 10).
 *
 * Veri kaynağı: REST snapshot (GET .../inventory/folders — docs/contracts/API.md)
 * + WS `inventory.changed` sinyali (gerçek: ItemReceived/FolderUpdated) → ilgili
 * klasör "bayat" işaretlenir ve ekran yeniden çeker. Sahte klasör/öğe üretilmez;
 * hata durumları (FOLDER_NOT_FOUND / INVENTORY_NOT_ACTIVE / INVENTORY_UNAVAILABLE /
 * offline) açık etiketlidir (AGENTS.md §9).
 *
 * Lazy load: klasör içeriği gezinilen anda istenir (bir sayfa); "Daha fazla" ile
 * sonraki sayfa AYNI klasör önbelleğine eklenir (Faz 10 §3 pagination).
 */

import type { EventEnvelope } from '@opensim-client/contracts';
import { create } from 'zustand';

import { useAuthStore } from '@/state/auth-store';
import type { InventoryEntry } from '@/services/api/gateway-client';
import { GatewayApiError, GatewayOfflineError } from '@/services/api/gateway-client';
import { defaultServices } from '@/services';

/** Klasör önbelleği: yüklenen sayfalar birleştirilir (lazy load). */
export interface InventoryFolderState {
  readonly folderId: string | null; // null = kök
  readonly folderName: string;
  readonly entries: readonly InventoryEntry[];
  readonly totalEntries: number;
  readonly hasMore: boolean;
  readonly lastPage: number;
  readonly stale: boolean; // inventory.changed sinyali geldi; yeniden çekilmeli
}

export interface InventoryBreadcrumb {
  readonly folderId: string | null;
  readonly name: string;
}

export interface InventoryStoreState {
  /** folderId → klasör durumu (kök null anahtarlı). */
  folders: Record<string, InventoryFolderState>;
  /** Aktif gezinme yolu (ekran breadcrumb çizer). */
  path: readonly InventoryBreadcrumb[];
  loading: boolean;
  error: string | null;
  /** Bir klasör yükleniyorsa anahtarı (duplicate istek koruması; null = bekleyen yok). */
  activeFolderId: string | null;
  loadFolder(sessionId: string, folderId?: string, page?: number): Promise<void>;
  loadMore(sessionId: string): Promise<void>;
  enterFolder(sessionId: string, folderId: string, name: string): Promise<void>;
  navigateBack(sessionId: string, targetFolderId: string | null): Promise<void>;
  /** WS sinyali: etkilenen klasör bayatlanır (folderId null → tümü). */
  markStale(folderId: string | null): void;
  clearError(): void;
  reset(): void;
}

const rootKey: string = '(root)';

function keyFor(folderId: string | null): string {
  return folderId ?? rootKey;
}

export function createInventoryStore() {
  return create<InventoryStoreState>()((set, get) => ({
    folders: {},
    path: [],
    loading: false,
    error: null,
    activeFolderId: null,

    async loadFolder(sessionId, folderId, page = 1) {
      const key = keyFor(folderId ?? null);
      if (get().loading && get().activeFolderId === key) {
        return; // aynı klasör için çift istek yok
      }

      const accessToken = useAuthStore.getState().accessToken;
      if (accessToken === null) {
        set({ error: 'auth' });
        return;
      }

      set({ loading: true, error: null, activeFolderId: key });
      try {
        const result = await defaultServices.api.getInventoryFolder(accessToken, sessionId, {
          folderId,
          page,
        });

        set((state) => {
          const existing = state.folders[key];
          const mergedEntries =
            existing && page > 1 ? [...existing.entries, ...result.entries] : result.entries;
          return {
            folders: {
              ...state.folders,
              [key]: {
                folderId: result.folder.folderId,
                folderName: result.folder.name,
                entries: mergedEntries,
                totalEntries: result.totalEntries,
                hasMore: result.hasMore,
                lastPage: result.page,
                stale: false,
              },
            },
            loading: false,
            activeFolderId: null,
          };
        });
      } catch (error) {
        set({
          loading: false,
          activeFolderId: null,
          error:
            error instanceof GatewayOfflineError
              ? 'offline'
              : error instanceof GatewayApiError
                ? error.code
                : 'unknown',
        });
      }
    },

    async loadMore(sessionId) {
      const state = get();
      const current = state.path.at(-1) ?? { folderId: null, name: '' };
      const folder = state.folders[keyFor(current.folderId)];
      if (!folder || !folder.hasMore) {
        return;
      }
      await get().loadFolder(sessionId, current.folderId ?? undefined, folder.lastPage + 1);
    },

    async enterFolder(sessionId, folderId, name) {
      set((state) => ({
        path: [...state.path, { folderId, name }],
      }));
      await get().loadFolder(sessionId, folderId);
    },

    async navigateBack(sessionId, targetFolderId) {
      set((state) => {
        const path = [...state.path];
        while (path.length > 0 && path.at(-1)!.folderId !== targetFolderId) {
          path.pop();
        }
        return { path };
      });
      await get().loadFolder(sessionId, targetFolderId ?? undefined);
    },

    markStale(folderId) {
      set((state) => {
        if (folderId === null) {
          // Tüm klasörler bayat (cache tam düşüşü — adapter InvalidateSession).
          const folders: Record<string, InventoryFolderState> = {};
          for (const [key, value] of Object.entries(state.folders)) {
            folders[key] = { ...value, stale: true };
          }
          return { folders };
        }
        const key = keyFor(folderId);
        const existing = state.folders[key];
        if (!existing) {
          return {};
        }
        return { folders: { ...state.folders, [key]: { ...existing, stale: true } } };
      });
    },

    clearError() {
      set({ error: null });
    },

    reset() {
      set({ folders: {}, path: [], loading: false, error: null, activeFolderId: 'none' });
    },
  }));
}

/** WS olay sinyali uygulayıcı (connection-store dağıtımından çağrılır). */
export function applyInventoryEvent(
  event: EventEnvelope,
  store: { markStale(folderId: string | null): void },
): void {
  if (event.type !== 'inventory.changed') {
    return;
  }
  const payload = event.payload as { folderId?: string | null } | null;
  if (payload === null || typeof payload !== 'object') {
    return;
  }
  store.markStale(payload.folderId ?? null);
}

/** Uygulama genelinde tek örnek. */
export const useInventoryStore = createInventoryStore();
