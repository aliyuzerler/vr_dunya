/**
 * OpenSimClient sözleşmeleri — v1.
 *
 * Tek kaynak stratejisi (bkz. README.md): WebSocket olay/komut sözleşmelerinin
 * kaynağı bu paketteki JSON Schema dosyalarıdır (schemas/v1). Buradaki TypeScript
 * tipleri şemalarla birebir eşleşir; `npm test` şema-tutarlılığını ajv ile doğrular.
 * REST API sözleşmesinin kaynağı ise gateway'in .NET tarafından üretilen OpenAPI
 * dokümanıdır (Faz 02+); bu paket yalnızca REST tarafının ortak hata zarfını taşır.
 */

/** Sözleşme ana sürümü. Kırıcı değişiklikte v2 açılır, mevcut şema bozulmaz. */
export const SCHEMA_VERSION = 1 as const;

/** Zarfın zorunlu ortak alanları (docs/02_MIMARI.md 'Event sözleşmesi'). */
export interface EventEnvelopeBase {
  /** Olay başına benzersiz UUID v4 — istemci deduplication için. */
  readonly eventId: string;
  /** ISO 8601 UTC zaman damgası. */
  readonly occurredAt: string;
  /** Sözleşme ana sürümü. */
  readonly schemaVersion: typeof SCHEMA_VERSION;
  /** Gateway app oturum kimliği; oturum dışı olaylarda null. */
  readonly sessionId: string | null;
}

/** Gateway → mobil normalleştirilmiş olay zarfı. */
export interface EventEnvelope<TType extends string = string, TPayload = unknown>
  extends EventEnvelopeBase {
  /** Örn. 'session.state', 'world.avatar.transform', 'chat.message'. */
  readonly type: TType;
  /** Olay türüne özgü yük. */
  readonly payload: TPayload;
}

/** Mobil → gateway normalleştirilmiş komut zarfı (Faz 04'te genişletilir). */
export interface CommandEnvelope {
  readonly commandId: string;
  readonly command: string;
  readonly schemaVersion: typeof SCHEMA_VERSION;
  readonly payload: Record<string, unknown>;
}

/**
 * Ortak hata zarfı — REST hata yanıtları ve WS 'system.error' olaylarında
 * aynı şekli kullanır. Şema: schemas/v1/error.schema.json.
 */
export interface ErrorEnvelope {
  readonly schemaVersion: typeof SCHEMA_VERSION;
  /** Makine tarafından okunur kod. Örn. 'INTERNAL_ERROR'. */
  readonly code: string;
  /** Kullanıcıya gösterilebilir mesaj; hassas veri içermez. */
  readonly message: string;
  /** Gateway X-Correlation-ID değeri. */
  readonly correlationId: string;
  /** ISO 8601 UTC zaman damgası. */
  readonly occurredAt: string;
  /** İsteğe bağlı ek alanlar. */
  readonly details?: Record<string, unknown> | null;
}
