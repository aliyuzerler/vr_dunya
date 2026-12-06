/**
 * Etkileşim store'u — ZUSTAND (Faz 11 — prompts/11).
 *
 * GÖNDERİM BU STORE'DA DEĞİLDİR (chat-store deseni): ekran worldConnection.sendCommand
 * ile yollar ve dönen commandId'yi trackCommand ile buraya kaydeder. Bu store:
 *   1. Pending izleme (optimistic UI — görev §3): gönderilen komut "pending";
 *      onay SADECE gerçek olayla gelir (world.avatar.animation'da animasyonun
 *      görünmesi) — sunucu yanıtı gelmeden başarılı GÖSTERİLMEZ; reddedilirse
 *      command.rejected ile geri alınır.
 *   2. Script diyalog kuyruğu (görev §6): world.object.dialog aktif diyalog;
 *      butonlar yalnız sunucudan gelir (istemci buton uydurmaz).
 *   3. Self animasyon durumu: son bilinen animasyon adları (gesture çubuğu).
 *
 * Koramalar (AGENTS.md §5/§6): bozuk payload çökertmez; komut türü/etiketi
 * üst sınırlı; reset bağlantı kapanışında.
 */

import type { EventEnvelope } from '@opensim-client/contracts';
import { create } from 'zustand';

/** Pending etkileşim komutu izi (optimistic UI; sahte başarı yok). */
export interface InteractionCommandStatus {
  readonly commandId: string;
  /** Görsel etiket (örn. animasyon adı) — onay olayında eşleştirilir. */
  readonly label: string;
  readonly status: 'pending' | 'confirmed' | 'rejected';
  readonly rejectionCode: string | null;
  readonly sentAt: string;
}

/** Aktif script diyalogu (world.object.dialog). */
export interface ActiveDialog {
  readonly eventId: string;
  readonly channel: number;
  readonly message: string;
  readonly objectName: string;
  readonly objectId: string;
  readonly buttons: readonly string[];
  readonly receivedAt: string;
}

export interface InteractionStoreState {
  /** commandId → iz (tamamlandıktan sonra da kısa süre kalır: UI geri bildirimi). */
  commands: Record<string, InteractionCommandStatus>;
  /** Yalnız son N iz tutulur (bellek üst sınırı). */
  activeDialog: ActiveDialog | null;
  /** Self'in son bildirilen animasyonları (katalog adı ya da UUID metni). */
  selfAnimations: readonly string[];
  trackCommand(commandId: string | null, label: string): void;
  applyEvent(event: EventEnvelope, selfAgentId: string | null): void;
  dismissDialog(): void;
  reset(): void;
}

/** Komut izi üst sınırı: eski izler düşer (bellek sızıntısı yok). */
export const INTERACTION_MAX_TRACKED = 40;

/** Animasyon izi üst sınırı. */
export const INTERACTION_MAX_ANIMATIONS = 32;

/** Diyalog mesajı gösterim üst sınırı (şemayla aynı: 1024). */
export const INTERACTION_MAX_DIALOG_MESSAGE = 1024;

function isValidCommandId(value: string): boolean {
  return /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/.test(
    value,
  );
}

function sanitizeButtons(raw: unknown): string[] {
  if (!Array.isArray(raw)) {
    return [];
  }
  return raw
    .filter(
      (label): label is string =>
        typeof label === 'string' && label.length > 0 && label.length <= 64,
    )
    .slice(0, 12);
}

export function createInteractionStore() {
  return create<InteractionStoreState>()((set) => ({
    commands: {},
    activeDialog: null,
    selfAnimations: [],

    trackCommand(commandId, label) {
      if (commandId === null || !isValidCommandId(commandId)) {
        return; // gönderilmemiş komut izlenmez (sahte iz yok)
      }
      if (label.length > 64) {
        return; // etiket üst sınırı (şema ile aynı)
      }

      set((state) => {
        const commands = { ...state.commands };
        commands[commandId] = {
          commandId,
          label,
          status: 'pending',
          rejectionCode: null,
          sentAt: new Date().toISOString(),
        };
        // Üst sınır: en eski izleri düşür.
        const ids = Object.keys(commands);
        if (ids.length > INTERACTION_MAX_TRACKED) {
          for (const id of ids.slice(0, ids.length - INTERACTION_MAX_TRACKED)) {
            delete commands[id];
          }
        }
        return { commands };
      });
    },

    applyEvent(event, selfAgentId) {
      switch (event.type) {
        case 'world.avatar.animation': {
          const payload = event.payload as { avatarId?: unknown; animations?: unknown } | null;
          if (payload === null || typeof payload !== 'object') {
            return;
          }
          if (typeof payload.avatarId !== 'string' || payload.avatarId !== selfAgentId) {
            return; // yalnız self avatarın animasyonları (diğer avatarlar: matris notu)
          }
          if (!Array.isArray(payload.animations)) {
            return;
          }
          const animations = payload.animations
            .filter(
              (name): name is string =>
                typeof name === 'string' && name.length > 0 && name.length <= 64,
            )
            .slice(0, INTERACTION_MAX_ANIMATIONS);

          set((state) => {
            // Pending animation komutları GERÇEK olayla onaylanır (görev §3:
            // sunucu onayı olmadan başarılı gösterilmez; onay = grid delta'sı).
            const commands = { ...state.commands };
            for (const key of Object.keys(commands)) {
              const tracked = commands[key];
              if (tracked.status === 'pending' && animations.includes(tracked.label)) {
                commands[key] = { ...tracked, status: 'confirmed' };
              }
            }
            return { commands, selfAnimations: animations };
          });
          return;
        }
        case 'world.object.dialog': {
          const payload = event.payload as {
            channel?: unknown;
            message?: unknown;
            objectName?: unknown;
            objectId?: unknown;
            buttons?: unknown;
          } | null;
          if (payload === null || typeof payload !== 'object') {
            return;
          }
          if (typeof payload.channel !== 'number' || typeof payload.message !== 'string') {
            return;
          }
          if (typeof payload.objectId !== 'string' || !isValidCommandId(payload.objectId)) {
            return; // objectId UUID olmalı
          }

          const buttons = sanitizeButtons(payload.buttons);
          set({
            activeDialog: {
              eventId: event.eventId,
              channel: payload.channel,
              message: payload.message.slice(0, INTERACTION_MAX_DIALOG_MESSAGE),
              objectName:
                typeof payload.objectName === 'string' ? payload.objectName.slice(0, 128) : '',
              objectId: payload.objectId,
              buttons,
              receivedAt: new Date().toISOString(),
            },
          });
          return;
        }
        case 'command.rejected': {
          const payload = event.payload as { commandId?: unknown; code?: unknown } | null;
          if (payload === null || typeof payload !== 'object') {
            return;
          }
          if (typeof payload.commandId !== 'string' || !isValidCommandId(payload.commandId)) {
            return;
          }
          set((state) => {
            const tracked = state.commands[payload.commandId as string];
            if (tracked === undefined) {
              return {};
            }
            return {
              commands: {
                ...state.commands,
                [payload.commandId as string]: {
                  ...tracked,
                  status: 'rejected',
                  rejectionCode: typeof payload.code === 'string' ? payload.code : 'UNKNOWN',
                },
              },
            };
          });
          return;
        }
        default:
          return;
      }
    },

    dismissDialog() {
      set({ activeDialog: null });
    },

    reset() {
      set({ commands: {}, activeDialog: null, selfAnimations: [] });
    },
  }));
}

/** WS olay sinyali uygulayıcı (connection-store dağıtımından çağrılır). */
export function applyInteractionEvent(
  event: EventEnvelope,
  store: Pick<InteractionStoreState, 'applyEvent'>,
  selfAgentId: string | null,
): void {
  if (
    event.type !== 'world.avatar.animation' &&
    event.type !== 'world.object.dialog' &&
    event.type !== 'command.rejected'
  ) {
    return;
  }
  store.applyEvent(event, selfAgentId);
}

/** Uygulama genelinde tek örnek. */
export const useInteractionStore = createInteractionStore();
