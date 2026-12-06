/**
 * Dünya bağlantısı denetleyicisi — WorldSocket yaşam döngüsünü state
 * katmanına bağlar. Ekranlar yalnızca bu denetleyicinin connect/disconnect
 * komutlarını ve Zustand store'unu görür; WS ayrıntısı burada kalır
 * (AGENTS.md §4: UI bileşenleri protokol bilmez).
 *
 * Yeniden bağlanma politikası v1: her bağlanma YENİ oturumdur
 * (docs/contracts/WEBSOCKET.md — resume yok).
 */

import { loadAppEnv } from '@/env';
import { logger } from '@/lib/logger';
import { useAuthStore } from '@/state/auth-store';
import { useConnectionStore } from '@/state/connection-store';
import { WorldSocket, type WorldConnectionStatus } from '@/services/ws/world-socket';
import type { CommandPayload, WorldCommandType } from '@opensim-client/contracts';

export class WorldConnectionController {
  private socket: WorldSocket | null = null;

  /**
   * Bağlı WS üzerinden allowlist komutu gönderir (Faz 08: avatar.move/look
   * HUD hattı). Bağlantı/oturum hazır değilken sessizce yoksayılır —
   * WorldSocket zaten günlükler; sahte başarı üretilmez. Gönderilirse zarfın
   * commandId'si döner (Faz 11 pending izleme; gönderilemediyse null).
   */
  sendCommand(type: WorldCommandType, payload: CommandPayload): string | null {
    return this.socket?.sendCommand(type, payload) ?? null;
  }

  /**
   * Giriş yapılmışsa WS bağlantısını açar/bırakır. Zaten bağlanılıyorsa
   * no-op'tur (true). Giriş yapılmamışsa bağlanmaz (false) — sahte
   * "bağlandı" durumu üretilmez.
   */
  connect(): boolean {
    const auth = useAuthStore.getState();
    if (auth.status !== 'loggedIn' || auth.accessToken === null) {
      logger.warn('ws', 'giriş yok; dünya bağlantısı kurulmadı');
      return false;
    }
    if (this.socket !== null) {
      const status = this.socket.getStatus();
      if (status === 'connecting' || status === 'connected' || status === 'reconnecting') {
        return true;
      }
    }
    const { wsUrl } = loadAppEnv();
    // Faz 12 — resume: her açılış/yeniden deneme anında güncel sessionId sorguyla
    // taşınır (world-socket supplier'ı çağırır). Gateway grace içinde AYNI grid
    // oturumunu korur (logout yok; world state korunur); sessionId yoksa veya
    // bağlantı kullanıcı isteğiyle kapatıldıysa (store reset → sessionId null)
    // sorgusuz → yeni login (güvenli re-login).
    this.socket = new WorldSocket(
      {
        url: wsUrl,
        token: auth.accessToken,
        resumeSessionIdSupplier: () => useConnectionStore.getState().sessionId,
      },
      {
        onStatusChange: (status) => {
          useConnectionStore.getState().setStatus(status);
        },
        onEvent: (event) => {
          useConnectionStore.getState().applyEvent(event);
        },
      },
    );
    this.socket.connect();
    return true;
  }

  /** Kullanıcı isteğiyle bağlantıyı kapatır ve yerel bağlantı state'ini sıfırlar. */
  disconnect(): void {
    this.socket?.close();
    this.socket = null;
    useConnectionStore.getState().reset();
  }

  getStatus(): WorldConnectionStatus {
    return this.socket?.getStatus() ?? 'disconnected';
  }
}

/** Uygulama genelinde tek örnek. */
export const worldConnection = new WorldConnectionController();
