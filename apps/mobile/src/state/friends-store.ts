/**
 * Arkadaşlar store'u — ZUSTAND (realtime/client state; Faz 09).
 *
 * friends.* olaylarını (docs/contracts/WEBSOCKET.md — GERÇEK: LibreMetaverse
 * Friends yöneticisi) görüntüleme modeline çevirir:
 * - friends.snapshot → liste tam görüntüsüyle değiştirilir
 * - friends.online / friends.offline → çevrim durumu güncellenir
 * - friends.offer → bekleyen teklif kuyruğu (kabul/red UI'sı)
 * - friends.response → bildirim + kabulde listeye ekleme
 * - friends.removed → listeden + bekleyen tekliflerden düşürme
 *
 * Korumalar: bozuk payload çökertmez, UUID şeması sözleşmede güvenceli,
 * teklifler imSessionId bazlı dedup (AGENTS.md §5).
 */

import type { EventEnvelope } from '@opensim-client/contracts';
import { create } from 'zustand';

/** Tek arkadaş kaydı (görüntüleme modeli). */
export interface FriendEntryState {
  readonly friendId: string;
  readonly name: string | null;
  readonly online: boolean;
}

/** Bekleyen gelen arkadaşlık teklifi. */
export interface FriendOfferState {
  readonly friendId: string;
  readonly name: string | null;
  readonly imSessionId: string;
  readonly message: string | null;
}

export interface FriendsStoreState {
  /** friendId → kayıt; sırasız (ekran sıralamayı seçer: online önce, ada göre). */
  friends: Record<string, FriendEntryState>;
  /** Gelen, henüz yanıtlanmamış teklifler. */
  offers: FriendOfferState[];
  /** friends.response bildirimi (ekran gösterir). */
  lastNotice: string | null;
  applyEvent(event: EventEnvelope): void;
  /** Komut gönderildikten sonra iyimser kaldırma (yanıt olaylarıyla uyumludur). */
  removeOffer(imSessionId: string): void;
  reset(): void;
}

const UUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;

function isUuid(value: unknown): value is string {
  return typeof value === 'string' && UUID_PATTERN.test(value);
}

function safeName(value: unknown): string | null {
  return typeof value === 'string' && value.trim().length > 0 ? value : null;
}

interface PayloadShape {
  friendId?: unknown;
  agentId?: unknown;
  name?: unknown;
  online?: unknown;
  imSessionId?: unknown;
  message?: unknown;
  accepted?: unknown;
  friends?: unknown;
}

export function createFriendsStore() {
  return create<FriendsStoreState>()((set) => ({
    friends: {},
    offers: [],
    lastNotice: null,

    applyEvent(event) {
      if (!event.type.startsWith('friends.')) {
        return;
      }

      const payload = (event.payload ?? null) as PayloadShape | null;
      if (payload === null || typeof payload !== 'object') {
        return;
      }

      switch (event.type) {
        case 'friends.snapshot': {
          const list = payload.friends;
          if (!Array.isArray(list)) {
            return;
          }

          const friends: Record<string, FriendEntryState> = {};
          for (const raw of list) {
            const item = raw as PayloadShape | null;
            if (item !== null && typeof item === 'object' && isUuid(item.friendId)) {
              friends[item.friendId] = {
                friendId: item.friendId,
                name: safeName(item.name),
                online: item.online === true,
              };
            }
          }
          set({ friends });
          return;
        }

        case 'friends.online':
        case 'friends.offline': {
          if (!isUuid(payload.friendId)) {
            return;
          }
          const online = event.type === 'friends.online';
          set((state) => {
            const existing = state.friends[payload.friendId as string];
            const entry: FriendEntryState = {
              friendId: payload.friendId as string,
              name: safeName(payload.name) ?? existing?.name ?? null,
              online,
            };
            return { friends: { ...state.friends, [entry.friendId]: entry } };
          });
          return;
        }

        case 'friends.offer': {
          if (!isUuid(payload.friendId) || !isUuid(payload.imSessionId)) {
            return;
          }
          set((state) => ({
            // Aynı IM oturumundan tekrar teklif dedup; farklı oturum yeni kayıt.
            offers: [
              ...state.offers.filter((offer) => offer.imSessionId !== payload.imSessionId),
              {
                friendId: payload.friendId as string,
                name: safeName(payload.name),
                imSessionId: payload.imSessionId as string,
                message: typeof payload.message === 'string' ? payload.message : null,
              },
            ],
          }));
          return;
        }

        case 'friends.response': {
          if (!isUuid(payload.friendId)) {
            return;
          }
          const name = safeName(payload.name);
          const accepted = payload.accepted === true;
          set((state) => ({
            lastNotice: `${name ?? 'Karşı taraf'} ${accepted ? 'arkadaşlık teklifini kabul etti' : 'arkadaşlık teklifini reddetti'}.`,
            friends: accepted
              ? {
                  ...state.friends,
                  [payload.friendId as string]: state.friends[payload.friendId as string] ?? {
                    friendId: payload.friendId as string,
                    name,
                    online: true,
                  },
                }
              : state.friends,
          }));
          return;
        }

        case 'friends.removed': {
          if (!isUuid(payload.friendId)) {
            return;
          }
          set((state) => {
            const friends = { ...state.friends };
            delete friends[payload.friendId as string];
            return {
              friends,
              offers: state.offers.filter((offer) => offer.friendId !== payload.friendId),
            };
          });
          return;
        }

        default:
          return; // bilinmeyen friends.* olayı yoksayılır
      }
    },

    removeOffer(imSessionId) {
      set((state) => ({
        offers: state.offers.filter((offer) => offer.imSessionId !== imSessionId),
      }));
    },

    reset() {
      set({ friends: {}, offers: [], lastNotice: null });
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useFriendsStore = createFriendsStore();
