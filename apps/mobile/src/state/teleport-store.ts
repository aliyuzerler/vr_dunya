/**
 * Teleport store'u — ZUSTAND (Faz 12 — prompts/12 Görev 2/3/6).
 *
 * teleport.state olaylarını (GERÇEK: Self.TeleportProgress) faz makinesine
 * çevirir: idle → pending (Requested) → progress → finished | failed | cancelled.
 * Gönderim bu store'da DEĞİLDİR (chat-store deseni): ekran worldConnection.
 * sendCommand ile teleport.request yollar ve son isteği hatırlar (retry, görev §7).
 *
 * Görev §6 hata ayrımı: gateway errorCode kataloğu (DESTINATION_FULL/
 * ACCESS_DENIED/DESTINATION_NOT_FOUND/TELEPORT_TIMEOUT/TELEPORT_UNSUPPORTED/
 * GRID_UNAVAILABLE/TELEPORT_FAILED) olduğu gibi taşınır — istemci tahmin etmez.
 *
 * Korumalar: bozuk payload çökertmez; faz geçişleri yalnız ileri yönde kabul
 * edilmez — sunucu gerçeği her halükârda yansır (authoritative).
 */

import type { EventEnvelope, TeleportStatePayload } from '@opensim-client/contracts';
import { create } from 'zustand';

/** Teleport faz makinesi durumu (görev §2). */
export type TeleportPhase = 'idle' | 'requested' | 'progress' | 'finished' | 'failed' | 'cancelled';

/** İzinli hata kodları (sözleşme enum'u — gateway kataloğu). */
const TELEPORT_ERROR_CODES = new Set([
  'DESTINATION_FULL',
  'ACCESS_DENIED',
  'DESTINATION_NOT_FOUND',
  'TELEPORT_TIMEOUT',
  'TELEPORT_UNSUPPORTED',
  'GRID_UNAVAILABLE',
  'TELEPORT_FAILED',
]);

/** Son teleport isteği (retry için — görev §7). */
export interface LastTeleportRequest {
  readonly region: string;
  readonly x?: number;
  readonly y?: number;
  readonly z?: number;
}

export interface TeleportStoreState {
  phase: TeleportPhase;
  /** Fazla birlikte gelen grid mesajı (görüntüleme; ≤512). */
  message: string | null;
  /** Yalnız failed fazında: sözleşmeli hata kodu. */
  errorCode: string | null;
  /** Retry için son istek (başarılı teleport sonrası temizlenmez — tekrar gitme serbest). */
  lastRequest: LastTeleportRequest | null;
  /** Sunucudan son Finished bildirimi (perde kapanışı + doğrulama). */
  finishedRegionAtMs: number | null;
  markRequested(request: LastTeleportRequest): void;
  applyEvent(event: EventEnvelope): void;
  reset(): void;
}

function parsePhase(raw: unknown): TeleportPhase | null {
  switch (raw) {
    case 'Requested':
      return 'requested';
    case 'Progress':
      return 'progress';
    case 'Finished':
      return 'finished';
    case 'Failed':
      return 'failed';
    case 'Cancelled':
      return 'cancelled';
    default:
      return null;
  }
}

export function createTeleportStore() {
  return create<TeleportStoreState>()((set) => ({
    phase: 'idle',
    message: null,
    errorCode: null,
    lastRequest: null,
    finishedRegionAtMs: null,

    markRequested(request) {
      set({ phase: 'requested', message: null, errorCode: null, lastRequest: request });
    },

    applyEvent(event) {
      if (event.type !== 'teleport.state') {
        return;
      }

      const payload = event.payload as Partial<TeleportStatePayload> | null;
      if (payload === null || typeof payload !== 'object') {
        return;
      }

      const phase = parsePhase(payload.phase);
      if (phase === null) {
        return; // bozuk faz yoksayılır (çökertmez)
      }

      const message = typeof payload.message === 'string' ? payload.message.slice(0, 512) : null;
      const errorCode =
        payload.errorCode !== undefined &&
        payload.errorCode !== null &&
        typeof payload.errorCode === 'string' &&
        TELEPORT_ERROR_CODES.has(payload.errorCode)
          ? payload.errorCode
          : null;

      set({
        phase,
        message,
        errorCode,
        finishedRegionAtMs: phase === 'finished' ? Date.now() : null,
      });
    },

    reset() {
      set({
        phase: 'idle',
        message: null,
        errorCode: null,
        lastRequest: null,
        finishedRegionAtMs: null,
      });
    },
  }));
}

/** WS olay sinyali uygulayıcı (connection-store dağıtımından çağrılır). */
export function applyTeleportEvent(
  event: EventEnvelope,
  store: Pick<TeleportStoreState, 'applyEvent'>,
): void {
  if (event.type !== 'teleport.state') {
    return;
  }
  store.applyEvent(event);
}

/** Uygulama genelinde tek örnek. */
export const useTeleportStore = createTeleportStore();
