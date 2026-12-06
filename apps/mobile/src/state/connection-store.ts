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
import { useWorldStore } from '@/state/world-store';

export interface ConnectionStoreState {
  /** Taşıma durumu (ConnectionStatusBadge bu ekseni gösterir). */
  status: WorldConnectionStatus;
  /** İlk session.state olayından itibaren gateway app oturum kimliği. */
  sessionId: string | null;
  /** Gateway oturum durum makinesi (AwaitingGrid/Active/...). */
  sessionStatus: SessionStatePayload['status'] | null;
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
  return create<ConnectionStoreState>()((set) => ({
    status: 'disconnected',
    sessionId: null,
    sessionStatus: null,
    regionName: null,
    lastEventAt: null,
    lastNotice: null,

    setStatus(status) {
      set({ status });
    },

    applyEvent(event) {
      set({ lastEventAt: Date.now() });
      // Dünya olayları (region/object/avatar) world-store'a dağıtılır
      // (prompts/07 Görev 5: gateway event'lerinden sahne durumu).
      useWorldStore.getState().applyEvent(event);
      switch (event.type) {
        case 'session.state': {
          const payload = event.payload as SessionStatePayload;
          set((state) => ({
            sessionStatus: payload.status,
            sessionId: event.sessionId ?? state.sessionId,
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
        regionName: null,
        lastEventAt: null,
        lastNotice: null,
      });
      useWorldStore.getState().reset();
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useConnectionStore = createConnectionStore();
