/**
 * Sohbet store'u — ZUSTAND (realtime/client state; Faz 09).
 *
 * chat.message olaylarını (docs/contracts/WEBSOCKET.md — GERÇEK:
 * ChatFromSimulator) kullanıcıya gösterilebilir bir listeye çevirir.
 * Korumalar (AGENTS.md §5): eventId deduplication, üst sınır tahliyesi
 * (en eski düşer), bozuk payload çökertmez.
 *
 * Gönderim bu store'da DEĞİLDİR: ekran worldConnection.sendCommand ile
 * chat.send komutunu yollar (HUD/movement-controller deseninin aynısı —
 * AGENTS.md §4: UI protokol bilmez, store ağdan habersizdir).
 */

import type { ChatMessagePayload, EventEnvelope } from '@opensim-client/contracts';
import { create } from 'zustand';

/** Tek sohbet girişi (görüntüleme modeli; eventId özgünlük anahtarıdır). */
export interface ChatEntry {
  readonly eventId: string;
  readonly from: string;
  readonly fromAgentId: string | null;
  readonly sourceType: 'Agent' | 'Object' | 'System';
  readonly chatType: string;
  readonly message: string;
  /** İstemci alım sırası (display sıralaması; aynı eventId zaten dedup). */
  readonly seq: number;
}

export interface ChatStoreState {
  /** Alım sırasına göre; en yeni sonda. */
  entries: ChatEntry[];
  /** Dedup nedeniyle yoksayılan tekrar sayısı (teşhis). */
  duplicatesIgnored: number;
  /** Üst sınır nedeniyle tahliye edilen en eski girişler. */
  evicted: number;
  applyEvent(event: EventEnvelope): void;
  reset(): void;
}

/** Liste üst sınırı: eski mesajlar tahliye edilir (bellek sızıntısı yok). */
export const CHAT_MAX_ENTRIES = 100;

/** Bozuk payload reddi için kabul edilebilir chatType kümesi (sözleşme enum'u). */
const KNOWN_CHAT_TYPES = new Set([
  'Whisper',
  'Normal',
  'Shout',
  'OwnerSay',
  'RegionSay',
  'StartTyping',
  'StopTyping',
  'Debug',
]);

export function createChatStore() {
  let seq = 0;
  let seenEventIds: Set<string> = new Set();

  return create<ChatStoreState>()((set) => ({
    entries: [],
    duplicatesIgnored: 0,
    evicted: 0,

    applyEvent(event) {
      if (event.type !== 'chat.message') {
        return;
      }

      // Dedup: aynı eventId tekrar işlenmez (WS yeniden bağlanma/tekrar yayın).
      if (seenEventIds.has(event.eventId)) {
        set((state) => ({ duplicatesIgnored: state.duplicatesIgnored + 1 }));
        return;
      }

      const payload = event.payload as Partial<ChatMessagePayload> | null;
      if (
        payload === null ||
        typeof payload !== 'object' ||
        typeof payload.message !== 'string' ||
        payload.message.length === 0 ||
        typeof payload.from !== 'string' ||
        payload.from.length === 0 ||
        (payload.chatType !== undefined && !KNOWN_CHAT_TYPES.has(payload.chatType)) ||
        (payload.sourceType !== undefined &&
          payload.sourceType !== 'Agent' &&
          payload.sourceType !== 'Object' &&
          payload.sourceType !== 'System')
      ) {
        return; // bozuk payload yoksayılır (çökertmez)
      }

      seq += 1;
      seenEventIds.add(event.eventId);
      const entry: ChatEntry = {
        eventId: event.eventId,
        from: payload.from,
        fromAgentId: payload.fromAgentId ?? null,
        sourceType: payload.sourceType ?? 'System',
        chatType: payload.chatType ?? 'Normal',
        message: payload.message,
        seq,
      };

      set((state) => {
        const entries = [...state.entries, entry];
        let evicted = state.evicted;
        while (entries.length > CHAT_MAX_ENTRIES) {
          entries.shift();
          evicted += 1;
          seenEventIds.delete(entries[0]?.eventId ?? '');
        }
        return { entries, evicted };
      });
    },

    reset() {
      seq = 0;
      seenEventIds = new Set();
      set({ entries: [], duplicatesIgnored: 0, evicted: 0 });
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useChatStore = createChatStore();
