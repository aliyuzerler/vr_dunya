import {
  GatewayApiClient,
  GatewayApiError,
  GatewayOfflineError,
  type FetchLike,
} from '@/services/api/gateway-client';

/**
 * REST istemci testleri: sahte fetch ile.
 * Kapsanan sözleşmeler: başarı, ErrorEnvelope'lı hata (401), hata zarfı
 * olmayan HTTP hatası, ağ hatası → offline, timeout → offline, Bearer başlığı.
 */

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

describe('GatewayApiClient', () => {
  afterEach(() => {
    jest.clearAllMocks();
    jest.useRealTimers();
  });

  describe('devLogin', () => {
    it('başarılı girişte accessToken döner', async () => {
      const fetchImpl = jest
        .fn()
        .mockResolvedValue(jsonResponse(200, { accessToken: 'tok-1', tokenType: 'Bearer' }));
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      const result = await client.devLogin('ayse', 'parola123');

      expect(result).toEqual({ accessToken: 'tok-1', tokenType: 'Bearer' });
      const [url, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(url).toBe('http://gateway.test/dev/login');
      expect(init.method).toBe('POST');
      expect(JSON.parse(init.body as string)).toEqual({ username: 'ayse', password: 'parola123' });
      // Kimlik bilgisi istek gövdesinde EXPOUBLIC loglara taşınmaz (test:
      // başlıkta Authorization olmamalı — girişte token yok).
      expect(init.headers).not.toHaveProperty('Authorization');
    });

    it('401 + ErrorEnvelope → GatewayApiError (code/status/correlationId)', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(401, {
          schemaVersion: 1,
          code: 'INVALID_CREDENTIALS',
          message: 'Kullanıcı adı veya parola hatalı.',
          correlationId: 'corr-1',
          occurredAt: '2026-12-05T00:00:00Z',
        }),
      );
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      const error = await client.devLogin('ayse', 'yanlis').catch((e: unknown) => e);
      expect(error).toBeInstanceOf(GatewayApiError);
      const apiError = error as GatewayApiError;
      expect(apiError.code).toBe('INVALID_CREDENTIALS');
      expect(apiError.status).toBe(401);
      expect(apiError.message).toBe('Kullanıcı adı veya parola hatalı.');
      expect(apiError.correlationId).toBe('corr-1');
    });

    it('zarf olmayan HTTP hatası → HTTP_ERROR kodlu GatewayApiError', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(new Response('sunucu hatası', { status: 500 }));
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      const error = (await client.devLogin('a', 'b').catch((e: unknown) => e)) as GatewayApiError;
      expect(error).toBeInstanceOf(GatewayApiError);
      expect(error.code).toBe('HTTP_ERROR');
      expect(error.status).toBe(500);
    });

    it('ağ hatası → GatewayOfflineError', async () => {
      const fetchImpl = jest.fn().mockRejectedValue(new TypeError('fetch failed'));
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      await expect(client.devLogin('ayse', 'parola123')).rejects.toBeInstanceOf(
        GatewayOfflineError,
      );
    });

    it('timeout → GatewayOfflineError (abort)', async () => {
      jest.useFakeTimers();
      const fetchImpl: FetchLike = (_url, init) =>
        new Promise((_resolve, reject) => {
          init?.signal?.addEventListener('abort', () =>
            reject(new DOMException('Aborted', 'AbortError')),
          );
        });
      const client = new GatewayApiClient('http://gateway.test', fetchImpl, 50);

      const pending = client.devLogin('ayse', 'parola123').catch((e: unknown) => e);
      jest.advanceTimersByTime(60);
      const error = (await pending) as Error;
      expect(error).toBeInstanceOf(GatewayOfflineError);
    });
  });

  describe('listSessions', () => {
    it('Bearer başlığıyla çağırır ve items döner', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(200, {
          items: [
            {
              id: '5b5d7d7f-0000-4000-8000-000000000001',
              openSimGridId: 'default',
              status: 'Closed',
              reconnectState: 'Aborted',
              createdAt: '2026-12-05T00:00:00Z',
              lastActivityAt: null,
              closedAt: null,
            },
          ],
          count: 1,
        }),
      );
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      const sessions = await client.listSessions('tok-1');

      expect(sessions).toHaveLength(1);
      expect(sessions[0]?.status).toBe('Closed');
      const [url, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(url).toBe('http://gateway.test/api/v1/sessions');
      expect((init.headers as Record<string, string>).Authorization).toBe('Bearer tok-1');
    });

    it('items olmayan yanıt → INVALID_RESPONSE', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(jsonResponse(200, { count: 0 }));
      const client = new GatewayApiClient('http://gateway.test', fetchImpl as unknown as FetchLike);

      const error = (await client.listSessions('t').catch((e: unknown) => e)) as GatewayApiError;
      expect(error).toBeInstanceOf(GatewayApiError);
      expect(error.code).toBe('INVALID_RESPONSE');
    });
  });
  // ── Faz 13: cüzdan + mağaza ─────────────────────────────────────────────

  describe('Faz 13 mağaza uçları', () => {
    it('getWallet: bakiye + işlem listesini döner', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(200, {
          walletId: 'w-1',
          balance: 320,
          currency: 'APP',
          transactions: { items: [], page: 1, pageSize: 20 },
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      const wallet = await client.getWallet('tok');

      expect(wallet.balance).toBe(320);
      const [url, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(url).toBe('http://g/api/v1/wallet?page=1&pageSize=20');
      expect((init.headers as Record<string, string>).Authorization).toBe('Bearer tok');
    });

    it('getCatalog: katalog + sahiplik işareti döner', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(200, {
          currency: 'APP',
          products: [
            {
              sku: 'neon-jacket',
              kind: 'AvatarCosmetic',
              name: 'Neon Ceket',
              description: 'Açıklama',
              price: 240,
              currency: 'APP',
              owned: true,
            },
          ],
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      const catalog = await client.getCatalog('tok');

      expect(catalog.products[0].owned).toBe(true);
      expect(catalog.products[0].price).toBe(240);
    });

    it('purchase gövdesinde FİYAT YOKTUR — yalnız sku + idempotencyKey (tampering önü)', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(200, {
          orderId: 'o-1',
          sku: 'neon-jacket',
          price: 240,
          currency: 'APP',
          status: 'Completed',
          balance: 80,
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      const result = await client.purchase('tok', 'neon-jacket', 'idem-1');

      expect(result.balance).toBe(80);
      const [, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      const body = JSON.parse(init.body as string) as Record<string, unknown>;
      expect(body).toEqual({ sku: 'neon-jacket', idempotencyKey: 'idem-1' });
      expect(body.price).toBeUndefined();
    });

    it('sandboxTopup: idempotency gövdesiyle POST atar (gerçek ödeme değildir)', async () => {
      const fetchImpl = jest
        .fn()
        .mockResolvedValue(
          jsonResponse(200, { reference: 'tx-1', amount: 500, balance: 500, currency: 'APP' }),
        );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      const result = await client.sandboxTopup('tok', 500, 'top-1');

      expect(result.balance).toBe(500);
      const [url, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(url).toBe('http://g/api/v1/wallet/sandbox-topup');
      expect(JSON.parse(init.body as string)).toEqual({ amount: 500, idempotencyKey: 'top-1' });
    });

    it('satın alma reddi: 409 INSUFFICIENT_FUNDS → GatewayApiError kodla taşınır', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(409, {
          schemaVersion: 1,
          code: 'INSUFFICIENT_FUNDS',
          message: 'yetersiz',
          correlationId: 'c-1',
          occurredAt: '2026-12-06T12:00:00Z',
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      await expect(client.purchase('tok', 'x', 'k')).rejects.toMatchObject({
        code: 'INSUFFICIENT_FUNDS',
        status: 409,
      });
    });
  });
  // ── Faz 14: moderasyon + gizlilik ──────────────────────────────────────

  describe('Faz 14 moderasyon/gizlilik uçları', () => {
    it('reportTarget: sözleşmeli gövdeyle POST atar', async () => {
      const fetchImpl = jest
        .fn()
        .mockResolvedValue(jsonResponse(200, { caseId: 'c-1', status: 'Open' }));
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      const result = await client.reportTarget(
        'tok',
        'User',
        'agent-uuid-1',
        null,
        'Harassment',
        'açıklama',
      );

      expect(result.caseId).toBe('c-1');
      const [url, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(url).toBe('http://g/api/v1/moderation/reports');
      expect(JSON.parse(init.body as string)).toEqual({
        targetType: 'User',
        targetReference: 'agent-uuid-1',
        targetAppUserId: null,
        reasonCode: 'Harassment',
        description: 'açıklama',
      });
    });

    it('blockUser/unblockUser: doğru yollarla çağırır', async () => {
      const fetchImpl = jest
        .fn()
        .mockResolvedValueOnce(jsonResponse(200, { blocked: ['u-2'] }))
        .mockResolvedValueOnce(jsonResponse(200, { blocked: [] }));
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      await client.blockUser('tok', 'u-2');
      await client.unblockUser('tok', 'u-2');

      const [blockUrl, blockInit] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(blockUrl).toBe('http://g/api/v1/moderation/blocks');
      expect(blockInit.method).toBe('POST');
      expect(JSON.parse(blockInit.body as string)).toEqual({ appUserId: 'u-2' });
      const [unblockUrl] = fetchImpl.mock.calls[1] as [string, RequestInit];
      expect(unblockUrl).toBe('http://g/api/v1/moderation/blocks/u-2');
    });

    it('updatePrivacySettings: dört ayar alanı PUT gövdesinde', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(200, {
          allowDirectMessages: 'None',
          showOnlineStatus: false,
          friendListVisibility: 'Private',
          showLocation: false,
          updatedAt: '2026-12-06T12:00:00Z',
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      await client.updatePrivacySettings('tok', {
        allowDirectMessages: 'None',
        showOnlineStatus: false,
        friendListVisibility: 'Private',
        showLocation: false,
      });

      const [, init] = fetchImpl.mock.calls[0] as [string, RequestInit];
      expect(init.method).toBe('PUT');
      expect(JSON.parse(init.body as string)).toEqual({
        allowDirectMessages: 'None',
        showOnlineStatus: false,
        friendListVisibility: 'Private',
        showLocation: false,
      });
    });

    it('requestAccountDeletion: 409 DELETION_ALREADY_SCHEDULED sözleşmeli taşınır', async () => {
      const fetchImpl = jest.fn().mockResolvedValue(
        jsonResponse(409, {
          schemaVersion: 1,
          code: 'DELETION_ALREADY_SCHEDULED',
          message: 'bekliyor',
          correlationId: 'c-2',
          occurredAt: '2026-12-06T12:00:00Z',
        }),
      );
      const client = new GatewayApiClient('http://g', fetchImpl as unknown as FetchLike);

      await expect(client.requestAccountDeletion('tok')).rejects.toMatchObject({
        code: 'DELETION_ALREADY_SCHEDULED',
        status: 409,
      });
    });
  });
});
