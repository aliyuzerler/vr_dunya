/**
 * Gateway REST API istemcisi (prompts/05 Görev 4).
 *
 * - Yalnızca bu katman HTTP bilir; ekranlar ve bileşenler API ayrıntısı görmez
 *   (AGENTS.md §4: "UI bileşenleri API ... ayrıntılarını doğrudan bilmesin").
 * - Hatalar sözleşmeli: REST hata gövdesi `packages/contracts` ErrorEnvelope
 *   şeklindedir (schemaVersion/code/message/correlationId/occurredAt).
 *   Ağ/timeout hataları `GatewayOfflineError` ile ayrıştırılır (offline state).
 * - Güvenlik: erişim anahtarı yalnızca Authorization başlığına girer; hiçbir
 *   log satırına yazılmaz (bkz. lib/logger — son savunma katmanı).
 */

import type {
  AccountExportView,
  BlockedUserEntry,
  DeletionRequestView,
  EntitlementEntry,
  ErrorEnvelope,
  ModerationReportSummary,
  ModerationReasonCode,
  ModerationTargetType,
  PrivacySettingsView,
  PurchaseResult,
  SandboxTopupResult,
  SessionStatePayload,
  StoreCatalogView,
  WalletView,
} from '@opensim-client/contracts';

import { loadAppEnv } from '@/env';
import { logger } from '@/lib/logger';

/** Gateway AppSessionDto'nun REST JSON biçimi (services/gateway .../AppSessionDto.cs). */
export interface AppSessionSummary {
  readonly id: string;
  readonly openSimGridId: string;
  readonly status: SessionStatePayload['status'];
  readonly reconnectState: SessionStatePayload['reconnectState'];
  readonly createdAt: string;
  readonly lastActivityAt: string | null;
  readonly closedAt: string | null;
}

/** Öğe izin özeti (sahip bakış açısı — Faz 10 REST DTO, API.md). */
export interface InventoryPermissionsSummary {
  readonly canCopy: boolean;
  readonly canModify: boolean;
  readonly canTransfer: boolean;
}

/** Envanter girişi: klasör ya da öğe (kind discriminator). */
export interface InventoryEntry {
  readonly id: string;
  readonly kind: 'Folder' | 'Item';
  readonly name: string;
  readonly parentId: string | null;
  readonly ownerId: string;
  readonly assetId: string | null;
  readonly assetType: string | null;
  readonly inventoryType: string | null;
  readonly descendentCount: number | null;
  readonly permissions: InventoryPermissionsSummary | null;
  /** Öğe sahibi oturum agent'ı + asset kimliği var (bilgilendirici; indirme sonraki fazlarda). */
  readonly assetFetchable: boolean;
}

/** Envanter klasör özeti (REST yanıtı içinde). */
export interface InventoryFolderView {
  readonly folderId: string;
  readonly name: string;
  readonly parentId: string | null;
  readonly descendentCount: number | null;
  readonly ownedBySession: boolean;
}

/** Sayfalı klasör görüntüsü (GET .../inventory/folders yanıtı). */
export interface InventoryFolderPage {
  readonly folder: InventoryFolderView;
  readonly agentId: string;
  readonly page: number;
  readonly pageSize: number;
  readonly totalEntries: number;
  readonly hasMore: boolean;
  readonly entries: readonly InventoryEntry[];
}

/** Ağ katmanı hatası: gateway'e ulaşılamadı / timeout. UI offline state için kullanır. */
export class GatewayOfflineError extends Error {
  constructor(cause?: unknown) {
    super('Gateway erişilemiyor (ağ/timeout).', { cause });
    this.name = 'GatewayOfflineError';
  }
}

/** Sözleşmeli REST hatası (ErrorEnvelope). */
export class GatewayApiError extends Error {
  constructor(
    /** Örn. 'INVALID_CREDENTIALS', 'SESSION_NOT_FOUND'. */
    readonly code: string,
    /** HTTP durum kodu. */
    readonly status: number,
    message: string,
    /** Gateway X-Correlation-ID değeri (destek/teşhis için). */
    readonly correlationId: string | null,
  ) {
    super(message);
    this.name = 'GatewayApiError';
  }
}

export type FetchLike = (input: string, init?: RequestInit) => Promise<Response>;

const DEFAULT_TIMEOUT_MS = 10_000;

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** Gövdeyi ErrorEnvelope olarak ayrıştırmaya çalışır (başarısızsa null). */
function parseErrorEnvelope(raw: unknown): ErrorEnvelope | null {
  if (!isRecord(raw)) {
    return null;
  }
  const { code, message, correlationId } = raw;
  if (typeof code !== 'string' || typeof message !== 'string') {
    return null;
  }
  return {
    schemaVersion: 1,
    code,
    message,
    correlationId: typeof correlationId === 'string' ? correlationId : '',
    occurredAt: typeof raw.occurredAt === 'string' ? raw.occurredAt : new Date(0).toISOString(),
    details: null,
  };
}

export class GatewayApiClient {
  constructor(
    private readonly baseUrl: string,
    private readonly fetchImpl: FetchLike = (input, init) => globalThis.fetch(input, init),
    private readonly timeoutMs: number = DEFAULT_TIMEOUT_MS,
  ) {}

  /** EXPO_PUBLIC_API_BASE_URL'den istemci üretir (.env / env.ts). */
  static fromEnv(): GatewayApiClient {
    return new GatewayApiClient(loadAppEnv().apiBaseUrl);
  }

  /**
   * Geliştirme kimlik doğrulaması: POST /dev/login.
   * DİKKAT: Bu uç gateway'de YALNIZCA Development ortamında eşlenir; üretimde
   * 404 döner (services/gateway DevAuthEndpoints). Mobil taraf bunu "açıkça
   * etiketlenmiş test/geliştirme auth'u" olarak kullanır (login ekranı bilgilendirme
   * metni + docs/phase-reports/PHASE-05.md).
   */
  async devLogin(
    username: string,
    password: string,
  ): Promise<{ accessToken: string; tokenType: string }> {
    const body = await this.request<{ accessToken?: unknown; tokenType?: unknown }>(
      'POST',
      '/dev/login',
      {
        body: { username, password },
      },
    );
    if (typeof body.accessToken !== 'string' || body.accessToken.length === 0) {
      throw new GatewayApiError(
        'INVALID_RESPONSE',
        200,
        'Gateway yanıtı eksik accessToken içeriyor.',
        null,
      );
    }
    return {
      accessToken: body.accessToken,
      tokenType: typeof body.tokenType === 'string' ? body.tokenType : 'Bearer',
    };
  }

  /** Oturum listesi: GET /api/v1/sessions (Bearer zorunlu). */
  async listSessions(accessToken: string): Promise<AppSessionSummary[]> {
    const body = await this.request<{ items?: unknown }>('GET', '/api/v1/sessions', {
      token: accessToken,
    });
    if (!Array.isArray(body.items)) {
      throw new GatewayApiError(
        'INVALID_RESPONSE',
        200,
        'Oturum listesi beklenen biçimde değil.',
        null,
      );
    }
    return body.items as AppSessionSummary[];
  }

  /** Tek oturum: GET /api/v1/sessions/{id}. Başkasının oturumu 404 döner. */
  async getSession(accessToken: string, sessionId: string): Promise<AppSessionSummary> {
    return this.request<AppSessionSummary>(
      'GET',
      `/api/v1/sessions/${encodeURIComponent(sessionId)}`,
      {
        token: accessToken,
      },
    );
  }

  /**
   * Envanter klasör sayfası (Faz 10 — GET /api/v1/sessions/{id}/inventory/folders[/{folderId}]).
   * folderId verilmezse kök klasör döner; page/pageSize servis tarafında kelepçelenir.
   * Öğe asset indirme bu fazda YOKTUR — assetFetchable bilgilendirmedir.
   */
  async getInventoryFolder(
    accessToken: string,
    sessionId: string,
    options: { folderId?: string; page?: number; pageSize?: number } = {},
  ): Promise<InventoryFolderPage> {
    const suffix = options.folderId ? `/${encodeURIComponent(options.folderId)}` : '';
    const params: string[] = [];
    if (options.page !== undefined) {
      params.push(`page=${options.page}`);
    }
    if (options.pageSize !== undefined) {
      params.push(`pageSize=${options.pageSize}`);
    }
    const query = params.length > 0 ? `?${params.join('&')}` : '';
    return this.request<InventoryFolderPage>(
      'GET',
      `/api/v1/sessions/${encodeURIComponent(sessionId)}/inventory/folders${suffix}${query}`,
      { token: accessToken },
    );
  }

  /**
   * Cüzdan görünümü (Faz 13 — GET /api/v1/wallet): bakiye + işlem geçmişi.
   * Bakiye yazımı için istemcide UÇ YOKTUR (kabul: istemci bakiye artıramaz);
   * tek kredi kaynağı sandbox topup'tır (üretimde kapalı).
   */
  async getWallet(accessToken: string, page = 1, pageSize = 20): Promise<WalletView> {
    return this.request<WalletView>('GET', `/api/v1/wallet?page=${page}&pageSize=${pageSize}`, {
      token: accessToken,
    });
  }

  /**
   * SANDBOX kredi yükleme (POST /api/v1/wallet/sandbox-topup) — GERÇEK ÖDEME
   * DEĞİLDİR: yalnız Development'ta açıktır (üretimde 409 PROVIDER_UNAVAILABLE).
   * İdempotent: aynı anahtarla yinelenen istek aynı işlemi döndürür.
   */
  async sandboxTopup(
    accessToken: string,
    amount: number,
    idempotencyKey: string,
  ): Promise<SandboxTopupResult> {
    return this.request<SandboxTopupResult>('POST', '/api/v1/wallet/sandbox-topup', {
      token: accessToken,
      body: { amount, idempotencyKey },
    });
  }

  /** Katalog (GET /api/v1/store/catalog): fiyat + sahiplik sunucudan. */
  async getCatalog(accessToken: string): Promise<StoreCatalogView> {
    return this.request<StoreCatalogView>('GET', '/api/v1/store/catalog', { token: accessToken });
  }

  /** Sahip olunan ürünler (GET /api/v1/store/entitlements). */
  async getEntitlements(accessToken: string): Promise<{ items: EntitlementEntry[] }> {
    return this.request<{ items: EntitlementEntry[] }>('GET', '/api/v1/store/entitlements', {
      token: accessToken,
    });
  }

  /**
   * Satın alma (POST /api/v1/store/purchase): yalnız sku + idempotencyKey —
   * FİYAT GÖNDERİLMEZ (sunucudan çözülür; istemciden fiyat katı reddedilir).
   */
  async purchase(
    accessToken: string,
    sku: string,
    idempotencyKey: string,
  ): Promise<PurchaseResult> {
    return this.request<PurchaseResult>('POST', '/api/v1/store/purchase', {
      token: accessToken,
      body: { sku, idempotencyKey },
    });
  }

  /**
   * Şikâyet raporu (Faz 14 — POST /api/v1/moderation/reports): hedef kullanıcı/
   * nesne/sohbet mesajı; gerekçe katalogdandır, açıklama serbest metin.
   */
  async reportTarget(
    accessToken: string,
    targetType: ModerationTargetType,
    targetReference: string | null,
    targetAppUserId: string | null,
    reasonCode: ModerationReasonCode,
    description: string,
  ): Promise<{ caseId: string; status: string }> {
    return this.request<{ caseId: string; status: string }>('POST', '/api/v1/moderation/reports', {
      token: accessToken,
      body: { targetType, targetReference, targetAppUserId, reasonCode, description },
    });
  }

  /** Kendi raporlarım + durumları (şeffaflık). */
  async getMyReports(accessToken: string): Promise<{ items: ModerationReportSummary[] }> {
    return this.request<{ items: ModerationReportSummary[] }>('GET', '/api/v1/moderation/reports', {
      token: accessToken,
    });
  }

  /** Engelle (block): chat görünürlüğü + arkadaşlık teklifi + DM kesilir. */
  async blockUser(accessToken: string, appUserId: string): Promise<{ blocked: string[] }> {
    return this.request<{ blocked: string[] }>('POST', '/api/v1/moderation/blocks', {
      token: accessToken,
      body: { appUserId },
    });
  }

  /** Engeli kaldır. */
  async unblockUser(accessToken: string, appUserId: string): Promise<{ blocked: string[] }> {
    return this.request<{ blocked: string[] }>('DELETE', `/api/v1/moderation/blocks/${appUserId}`, {
      token: accessToken,
    });
  }

  /** Engellenenler listesi. */
  async getBlocks(accessToken: string): Promise<{ items: BlockedUserEntry[] }> {
    return this.request<{ items: BlockedUserEntry[] }>('GET', '/api/v1/moderation/blocks', {
      token: accessToken,
    });
  }

  /** Gizlilik ayarları (DM izni / online durum / arkadaş görünürlüğü / konum). */
  async getPrivacySettings(accessToken: string): Promise<PrivacySettingsView> {
    return this.request<PrivacySettingsView>('GET', '/api/v1/privacy/settings', {
      token: accessToken,
    });
  }

  async updatePrivacySettings(
    accessToken: string,
    settings: Omit<PrivacySettingsView, 'updatedAt'>,
  ): Promise<PrivacySettingsView> {
    return this.request<PrivacySettingsView>('PUT', '/api/v1/privacy/settings', {
      token: accessToken,
      body: settings,
    });
  }

  /** Verilerimi indir (KVKK/GDPR taşınabilirlik — JSON görünümü). */
  async exportAccount(accessToken: string): Promise<AccountExportView> {
    return this.request<AccountExportView>('GET', '/api/v1/account/export', { token: accessToken });
  }

  /** Hesap silme talebi (7 gün bekleme süresiyle; vazgeçilebilir). */
  async requestAccountDeletion(accessToken: string): Promise<DeletionRequestView> {
    return this.request<DeletionRequestView>('POST', '/api/v1/account/deletion-request', {
      token: accessToken,
    });
  }

  /** Silme talebini vazgeç. */
  async cancelAccountDeletion(accessToken: string): Promise<{ status: string }> {
    return this.request<{ status: string }>('DELETE', '/api/v1/account/deletion-request', {
      token: accessToken,
    });
  }

  private async request<TResponseBody>(
    method: 'GET' | 'POST' | 'PUT' | 'DELETE',
    path: string,
    options: { token?: string; body?: unknown } = {},
  ): Promise<TResponseBody> {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), this.timeoutMs);
    let response: Response;
    try {
      response = await this.fetchImpl(`${this.baseUrl}${path}`, {
        method,
        headers: {
          ...(options.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
          ...(options.token !== undefined ? { Authorization: `Bearer ${options.token}` } : {}),
        },
        body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
        signal: controller.signal,
      });
    } catch (error) {
      // Timeout ve ağ hataları istemcide offline olarak yorumlanır; sunucuya
      // ulaşılamadı. İstek gövdesi (kimlik bilgileri) loglanmaz.
      if (error instanceof GatewayApiError) {
        throw error;
      }
      logger.warn('api', 'istek başarısız (ağ/timeout)', { method, path });
      throw new GatewayOfflineError(error);
    } finally {
      clearTimeout(timeout);
    }

    if (!response.ok) {
      let envelope: ErrorEnvelope | null = null;
      try {
        envelope = parseErrorEnvelope(await response.json());
      } catch {
        envelope = null;
      }
      if (envelope) {
        throw new GatewayApiError(
          envelope.code,
          response.status,
          envelope.message,
          envelope.correlationId,
        );
      }
      throw new GatewayApiError('HTTP_ERROR', response.status, `HTTP ${response.status}`, null);
    }

    if (response.status === 204) {
      return undefined as TResponseBody;
    }
    try {
      return (await response.json()) as TResponseBody;
    } catch {
      throw new GatewayApiError('INVALID_RESPONSE', response.status, 'Yanıt JSON değil.', null);
    }
  }
}
