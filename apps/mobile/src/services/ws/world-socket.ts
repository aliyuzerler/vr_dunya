/**
 * Gateway WebSocket istemcisi (prompts/05 Görev 6 — bağlantı durumu).
 *
 * Görevler:
 * - Taşıma durumu makinesi: disconnected → connecting → connected;
 *   kopuşta reconnecting (üstel geri çekilme, üst sınır çatısı), deneme
 *   bittiğinde failed. Kullanıcı kapatması → disconnected (tekrar bağlanılmaz).
 * - Kalp atışı: bağlantı boşta kalma zaman aşımını (gateway 900 sn) önlemek
 *   için `heartbeat` komutu (docs/contracts/WEBSOCKET.md — allowlist üyesi).
 *   sessionId bilinmeden komut GÖNDERİLMEZ (SESSION_MISMATCH önlenir).
 * - Olay çözümleme: EventEnvelope doğrulanır; bozuk/bilinmeyen mesaj
 *   çökertmez — loglanır ve yok sayılır (AGENTS.md §5).
 *
 * Bağımlılıklar enjekte edilebilir: socketFactory (test sahteleri), logger.
 * Kimlik doğrulama: WS handshake'de Authorization: Bearer başlığı
 * (WEBSOCKET.md "Bağlantı"); tarayıcı değiliz, özel başlık desteklenir.
 */

import {
  SCHEMA_VERSION,
  type CommandEnvelope,
  type CommandPayload,
  type EventEnvelope,
  type WorldCommandType,
} from '@opensim-client/contracts';
import * as Crypto from 'expo-crypto';

import { PrivacySafeLogger, logger as defaultLogger } from '@/lib/logger';

/** Taşıma durumu — ConnectionStatusBadge bu eksenin değerlerini gösterir. */
export type WorldConnectionStatus =
  'disconnected' | 'connecting' | 'connected' | 'reconnecting' | 'failed';

/** React Native WebSocket'i kısıtlı arayüze indirger (test edilebilirlik). */
export interface SocketLike {
  send(data: string): void;
  close(code?: number, reason?: string): void;
  onopen: (() => void) | null;
  onmessage: ((event: { data: unknown }) => void) | null;
  onclose: ((event: { code?: number; reason?: string }) => void) | null;
  onerror: ((event: unknown) => void) | null;
}

export type SocketFactory = (url: string, headers: Record<string, string>) => SocketLike;

/**
 * Üretim socket fabrikası — RN WebSocket üçüncü argümanda özel başlık alır
 * (react-native Libraries/WebSocket/WebSocket.js). DOM lib tiplemesi RN'e özgü
 * üçüncü argümanı bilmediğinden tipli cast kullanılır.
 */
type RnWebSocketConstructor = new (
  url: string,
  protocols?: string | string[] | null,
  options?: { headers?: Record<string, string> },
) => WebSocket;

export const reactNativeSocketFactory: SocketFactory = (url, headers) =>
  new (WebSocket as unknown as RnWebSocketConstructor)(url, undefined, {
    headers,
  }) as unknown as SocketLike;

export interface WorldSocketOptions {
  readonly url: string;
  readonly token: string;
  readonly socketFactory?: SocketFactory;
  /**
   * Faz 12 — resume: her açılış/yeniden deneme anında çağrılır; geçerli bir
   * sessionId döndürürse sorguyla taşınır (gateway grace içinde aynı grid
   * oturumunu korur). Null → yeni login (sorgusuz).
   */
  readonly resumeSessionIdSupplier?: () => string | null;
  readonly heartbeatIntervalMs?: number;
  readonly reconnectBaseDelayMs?: number;
  readonly reconnectMaxDelayMs?: number;
  readonly reconnectMaxAttempts?: number;
  readonly logger?: PrivacySafeLogger;
}

export interface WorldSocketCallbacks {
  onStatusChange(status: WorldConnectionStatus): void;
  onEvent(event: EventEnvelope): void;
}

const DEFAULT_HEARTBEAT_INTERVAL_MS = 30_000;
const DEFAULT_RECONNECT_BASE_DELAY_MS = 1_000;
const DEFAULT_RECONNECT_MAX_DELAY_MS = 30_000;
const DEFAULT_RECONNECT_MAX_ATTEMPTS = 6;

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** EventEnvelope minimum doğrulaması (bozuk sunucu mesajı çökertmez). */
function parseEventEnvelope(raw: unknown): EventEnvelope | null {
  if (!isRecord(raw)) {
    return null;
  }
  const { eventId, type, schemaVersion, sessionId, occurredAt, payload } = raw;
  if (
    typeof eventId !== 'string' ||
    typeof type !== 'string' ||
    typeof schemaVersion !== 'number' ||
    !isRecord(payload)
  ) {
    return null;
  }
  return {
    eventId,
    occurredAt: typeof occurredAt === 'string' ? occurredAt : '',
    schemaVersion: schemaVersion as 1,
    sessionId: typeof sessionId === 'string' ? sessionId : null,
    type,
    payload: payload as Record<string, unknown>,
  };
}

export class WorldSocket {
  private readonly socketFactory: SocketFactory;
  private readonly heartbeatIntervalMs: number;
  private readonly reconnectBaseDelayMs: number;
  private readonly reconnectMaxDelayMs: number;
  private readonly reconnectMaxAttempts: number;
  private readonly log: PrivacySafeLogger;
  private readonly callbacks: WorldSocketCallbacks;

  private socket: SocketLike | null = null;
  private status: WorldConnectionStatus = 'disconnected';
  private sessionId: string | null = null;
  private closedByUser = false;
  private reconnectAttempts = 0;
  private heartbeatTimer: ReturnType<typeof setInterval> | null = null;
  private reconnectTimer: ReturnType<typeof setTimeout> | null = null;

  constructor(
    private readonly options: WorldSocketOptions,
    callbacks: WorldSocketCallbacks,
  ) {
    this.socketFactory = options.socketFactory ?? reactNativeSocketFactory;
    this.heartbeatIntervalMs = options.heartbeatIntervalMs ?? DEFAULT_HEARTBEAT_INTERVAL_MS;
    this.reconnectBaseDelayMs = options.reconnectBaseDelayMs ?? DEFAULT_RECONNECT_BASE_DELAY_MS;
    this.reconnectMaxDelayMs = options.reconnectMaxDelayMs ?? DEFAULT_RECONNECT_MAX_DELAY_MS;
    this.reconnectMaxAttempts = options.reconnectMaxAttempts ?? DEFAULT_RECONNECT_MAX_ATTEMPTS;
    this.log = options.logger ?? defaultLogger;
    this.callbacks = callbacks;
  }

  getStatus(): WorldConnectionStatus {
    return this.status;
  }

  getSessionId(): string | null {
    return this.sessionId;
  }

  /** İlk bağlantıyı açar (connecting). Zaten açık/yeniden bağlanıyorsa no-op. */
  connect(): void {
    if (
      this.status === 'connecting' ||
      this.status === 'connected' ||
      this.status === 'reconnecting'
    ) {
      return;
    }
    this.closedByUser = false;
    this.openSocket('connecting');
  }

  /** Kullanıcı isteğiyle kapatır: yeniden bağlanma planlanmaz. */
  close(): void {
    this.closedByUser = true;
    this.stopTimers();
    if (this.socket !== null) {
      const socket = this.socket;
      this.socket = null;
      socket.close(1000, 'client-close');
    }
    this.setStatus('disconnected');
  }

  /**
   * Komut zarfı gönderir (heartbeat Faz 05'te; diğer allowlist komutları
   * ilerleyen fazlarda). Bağlantı açık ve sessionId biliniyordur.
   */
  /**
   * Komutu gönderir ve zarfa yazılan commandId'yi döndürür (Faz 11: etkileşim
   * komutları pending izlemesinde command.rejected eşleştirmesi için bunu ister;
   * hareket HUD'ı gibi yüksek frekanslı çağıranlar yok sayar). Gönderilemediyse
   * null — sahte başarı üretilmez.
   */
  sendCommand(type: WorldCommandType, payload: CommandPayload): string | null {
    if (this.socket === null || this.status !== 'connected' || this.sessionId === null) {
      this.log.warn('ws', 'komut gönderilemedi (bağlantı/oturum hazır değil)', { type });
      return null;
    }
    const commandId = Crypto.randomUUID();
    const envelope: CommandEnvelope = {
      commandId,
      type,
      schemaVersion: SCHEMA_VERSION,
      sessionId: this.sessionId,
      sentAt: new Date().toISOString(),
      payload,
    };
    this.socket.send(JSON.stringify(envelope));
    return commandId;
  }

  private openSocket(nextStatus: 'connecting' | 'reconnecting'): void {
    this.setStatus(nextStatus);
    // Faz 12 — resume sorgusu: yeniden deneme anındaki güncel sessionId (varsa).
    let url = this.options.url;
    if (this.options.resumeSessionIdSupplier) {
      const resumeSessionId = this.options.resumeSessionIdSupplier();
      if (resumeSessionId !== null && /^[0-9a-fA-F-]{36}$/.test(resumeSessionId)) {
        const separator = url.includes('?') ? '&' : '?';
        url = `${url}${separator}sessionId=${encodeURIComponent(resumeSessionId)}`;
      }
    }
    const socket = this.socketFactory(url, {
      Authorization: `Bearer ${this.options.token}`,
    });
    this.socket = socket;
    socket.onopen = () => this.handleOpen();
    socket.onmessage = (event) => this.handleMessage(event.data);
    socket.onclose = (event) => this.handleClose(event);
    socket.onerror = () => {
      // RN'de onerror sonrasında onclose gelir; durum geçişi orada yapılır.
      this.log.debug('ws', 'socket hata bildirdi');
    };
  }

  private handleOpen(): void {
    this.reconnectAttempts = 0;
    this.setStatus('connected');
    this.startHeartbeat();
  }

  private handleMessage(raw: unknown): void {
    if (typeof raw !== 'string') {
      this.log.warn('ws', 'metin olmayan WS mesajı yok sayıldı');
      return;
    }
    let parsed: unknown;
    try {
      parsed = JSON.parse(raw);
    } catch {
      this.log.warn('ws', 'JSON olmayan WS mesajı yok sayıldı');
      return;
    }
    const envelope = parseEventEnvelope(parsed);
    if (envelope === null) {
      this.log.warn('ws', 'zarf doğrulaması başarısız; mesaj yok sayıldı', { type: 'unknown' });
      return;
    }
    if (envelope.sessionId !== null) {
      this.sessionId = envelope.sessionId;
    }
    this.callbacks.onEvent(envelope);
  }

  private handleClose(event: { code?: number; reason?: string }): void {
    this.stopHeartbeat();
    this.socket = null;
    if (this.closedByUser) {
      this.setStatus('disconnected');
      return;
    }
    this.log.info('ws', 'bağlantı kapandı; yeniden bağlanacak', {
      code: event.code ?? null,
      reason: event.reason ?? null,
    });
    this.scheduleReconnect();
  }

  private scheduleReconnect(): void {
    if (this.reconnectAttempts >= this.reconnectMaxAttempts) {
      this.setStatus('failed');
      return;
    }
    const exponent = Math.min(this.reconnectAttempts, 16);
    const delay = Math.min(this.reconnectBaseDelayMs * 2 ** exponent, this.reconnectMaxDelayMs);
    this.reconnectAttempts += 1;
    this.setStatus('reconnecting');
    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      if (!this.closedByUser) {
        this.openSocket('reconnecting');
      }
    }, delay);
  }

  private startHeartbeat(): void {
    this.stopHeartbeat();
    this.heartbeatTimer = setInterval(() => {
      // sessionId ancak ilk session.state olayından sonra bilinir; bilinmiyorsa
      // komut gönderilmez (SESSION_MISMATCH riski).
      if (this.status === 'connected' && this.sessionId !== null) {
        this.sendCommand('heartbeat', {});
      }
    }, this.heartbeatIntervalMs);
  }

  private stopHeartbeat(): void {
    if (this.heartbeatTimer !== null) {
      clearInterval(this.heartbeatTimer);
      this.heartbeatTimer = null;
    }
  }

  private stopTimers(): void {
    this.stopHeartbeat();
    if (this.reconnectTimer !== null) {
      clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }
  }

  private setStatus(status: WorldConnectionStatus): void {
    if (this.status === status) {
      return;
    }
    this.status = status;
    this.callbacks.onStatusChange(status);
  }
}
