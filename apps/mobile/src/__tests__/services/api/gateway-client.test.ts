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
});
