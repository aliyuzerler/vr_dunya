/**
 * Bağlantı state'i — ZUSTAND (realtime/client state). Sunucu state'i
 * (oturum listesi vb.) React Query'de yaşar; bu store yalnız canlı WS
 * bağlantısının taşıma durumu ve olaylardan türetilen yerel durumu taşır
 * (prompts/05 Görev 5: "API state ve realtime state'i ayır").
 */

import type {
  EventEnvelope,
  RegionJoinedPayload,
  SessionStatePayload,
  SystemNotificationPayload,
} from '@opensim-client/contracts';
import { create } from 'zustand';

import type { WorldConnectionStatus } from '@/services/ws/world-socket';
import { useChatStore } from '@/state/chat-store';
import { useFriendsStore } from '@/state/friends-store';
import { applyInventoryEvent, useInventoryStore } from '@/state/inventory-store';
import { applyInteractionEvent, useInteractionStore } from '@/state/interaction-store';
import { applyTeleportEvent, useTeleportStore } from '@/state/teleport-store';
import { useWorldStore } from '@/state/world-store';
import { avatarInterpolationBuffer } from '@/world/avatar-interpolation';

export interface ConnectionStoreState {
  /** Taşıma durumu (ConnectionStatusBadge bu ekseni gösterir). */
  status: WorldConnectionStatus;
  /** İlk session.state olayından itibaren gateway app oturum kimliği. */
  sessionId: string | null;
  /** Gateway oturum durum makinesi (AwaitingGrid/Active/...). */
  sessionStatus: SessionStatePayload['status'] | null;
  /** session.state payload'undan: KENDİ OpenSim agent UUID'miz (Faz 08). */
  selfAgentId: string | null;
  /** world.region.joined ile gelen bölge adı. */
  regionName: string | null;
  /** Son olayın yerel alım zamanı (ms epoch). */
  lastEventAt: number | null;
  /** system.* bildirimlerinin kullanıcıya gösterilebilir mesajı. */
  lastNotice: string | null;
  setStatus(status: WorldConnectionStatus): void;
  applyEvent(event: EventEnvelope): void;
  reset(): void;
}

const SYSTEM_EVENT_TYPES = new Set(['system.info', 'system.warning', 'system.error']);

export function createConnectionStore() {
  return create<ConnectionStoreState>()((set, get) => ({
    status: 'disconnected',
    sessionId: null,
    sessionStatus: null,
    selfAgentId: null,
    regionName: null,
    lastEventAt: null,
    lastNotice: null,

    setStatus(status) {
      set({ status });
    },

    applyEvent(event) {
      const receivedMs = Date.now();
      set({ lastEventAt: receivedMs });
      // Hareket yumuşatma: avatar transform'ları interpolasyon tamponuna beslenir
      // (authoritative örnekler; ekran sampleAt ile aradaki zamanı okur — Faz 08).
      avatarInterpolationBuffer.pushFromEvent(event, receivedMs);
      // Dünya olayları (region/object/avatar) world-store'a dağıtılır
      // (prompts/07 Görev 5: gateway event'lerinden sahne durumu).
      useWorldStore.getState().applyEvent(event);
      // Sohbet + arkadaşlık olayları kendi store'larına dağıtılır (Faz 09).
      useChatStore.getState().applyEvent(event);
      useFriendsStore.getState().applyEvent(event);
      // Envanter değişim sinyali: ilgili klasör bayatlanır → ekran yeniden çeker (Faz 10).
      applyInventoryEvent(event, useInventoryStore.getState());
      // Etkileşim izleri/diyalog (Faz 11): self animasyon onayı + command.rejected.
      applyInteractionEvent(event, useInteractionStore.getState(), get().selfAgentId);
      // Teleport faz makinesi (Faz 12): teleport.state → perde/hata kartı.
      applyTeleportEvent(event, useTeleportStore.getState());
      switch (event.type) {
        case 'session.state': {
          const payload = event.payload as SessionStatePayload;
          const incomingSessionId = event.sessionId ?? null;
          // Faz 12 — resume ayrımı: sessionId DEĞİŞTİYSE yeni login'dir → eski
          // oturumun dünya/sohbet/arkadaşlık/envanter/etkileşim durumu GEÇERSİZ
          // (eski region entity'leri yeni scene'e KARIŞMAZ — görev §4). Aynı
          // sessionId (resume) → state KORUNUR; kullanıcı kaldığı yerden devam eder.
          if (
            incomingSessionId !== null &&
            get().sessionId !== null &&
            incomingSessionId !== get().sessionId
          ) {
            useWorldStore.getState().reset();
            useChatStore.getState().reset();
            useFriendsStore.getState().reset();
            useInventoryStore.getState().reset();
            useInteractionStore.getState().reset();
            useTeleportStore.getState().reset();
            avatarInterpolationBuffer.reset();
          }
          set((state) => ({
            sessionStatus: payload.status,
            sessionId: incomingSessionId ?? state.sessionId,
            selfAgentId: payload.agentId ?? null,
          }));
          break;
        }
        case 'world.region.joined': {
          const payload = event.payload as RegionJoinedPayload;
          set((state) => ({
            regionName: payload.name,
            sessionId: event.sessionId ?? state.sessionId,
          }));
          break;
        }
        default: {
          if (SYSTEM_EVENT_TYPES.has(event.type)) {
            const payload = event.payload as Partial<SystemNotificationPayload>;
            if (typeof payload.message === 'string') {
              set({ lastNotice: payload.message });
            }
          }
          break;
        }
      }
    },

    reset() {
      set({
        status: 'disconnected',
        sessionId: null,
        sessionStatus: null,
        selfAgentId: null,
        regionName: null,
        lastEventAt: null,
        lastNotice: null,
      });
      useWorldStore.getState().reset();
      useChatStore.getState().reset();
      useFriendsStore.getState().reset();
      useInventoryStore.getState().reset();
      useInteractionStore.getState().reset();
      useTeleportStore.getState().reset();
      avatarInterpolationBuffer.reset();
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useConnectionStore = createConnectionStore();
