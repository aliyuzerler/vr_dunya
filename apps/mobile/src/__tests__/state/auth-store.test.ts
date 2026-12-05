import { GatewayApiError, GatewayOfflineError } from '@/services/api/gateway-client';
import { MemoryTokenStorage } from '@/services/auth/token-storage';
import { createAuthStore } from '@/state/auth-store';

/**
 * Auth store (client state) testleri — sahte api + bellek-içi token depolama
 * ile (tekil servis örneğine, yani defaultServices'e dokunulmaz).
 */

function makeDeps() {
  const tokens = new MemoryTokenStorage();
  const devLogin = jest.fn();
  return { api: { devLogin }, tokens, devLogin };
}

describe('createAuthStore', () => {
  it('başlangıç durumu unknown', () => {
    const store = createAuthStore(makeDeps());
    expect(store.getState().status).toBe('unknown');
  });

  describe('restore', () => {
    it('kayıtlı token varsa loggedIn olur ve token belleğe alınır', async () => {
      const deps = makeDeps();
      await deps.tokens.save({ accessToken: 'kayitli-token' });
      const store = createAuthStore(deps);

      await store.getState().restore();

      expect(store.getState().status).toBe('loggedIn');
      expect(store.getState().accessToken).toBe('kayitli-token');
    });

    it('kayıt yoksa loggedOut olur', async () => {
      const store = createAuthStore(makeDeps());
      await store.getState().restore();
      expect(store.getState().status).toBe('loggedOut');
    });

    it('depolama hatasında loggedOut olur (kilitlenmez)', async () => {
      const deps = makeDeps();
      deps.tokens.load = jest.fn().mockRejectedValue(new Error('keystore hatası'));
      const store = createAuthStore(deps);

      await store.getState().restore();

      expect(store.getState().status).toBe('loggedOut');
    });

    it('ikinci restore çağrısı no-op kalır (unknown dışında)', async () => {
      const deps = makeDeps();
      await deps.tokens.save({ accessToken: 'kayitli-token' });
      const store = createAuthStore(deps);
      await store.getState().restore();
      expect(store.getState().status).toBe('loggedIn');

      deps.tokens.clear();
      await store.getState().restore();
      // loggedIn durumunda yeniden restore çalışmaz
      expect(store.getState().status).toBe('loggedIn');
    });
  });

  describe('login', () => {
    it('başarıda token saklanır ve loggedIn olur', async () => {
      const deps = makeDeps();
      deps.devLogin.mockResolvedValue({ accessToken: 'yeni-token', tokenType: 'Bearer' });
      const store = createAuthStore(deps);

      const ok = await store.getState().login('ayse', 'parola123');

      expect(ok).toBe(true);
      expect(store.getState().status).toBe('loggedIn');
      expect(store.getState().accessToken).toBe('yeni-token');
      expect(deps.devLogin).toHaveBeenCalledWith('ayse', 'parola123');
      expect(await deps.tokens.load()).toEqual({ accessToken: 'yeni-token' });
    });

    it('ağ hatasında loginError=offline, token bellekte kalMAZ', async () => {
      const deps = makeDeps();
      deps.devLogin.mockRejectedValue(new GatewayOfflineError());
      const store = createAuthStore(deps);

      const ok = await store.getState().login('ayse', 'parola123');

      expect(ok).toBe(false);
      expect(store.getState().status).toBe('loginFailed');
      expect(store.getState().loginError).toBe('offline');
      expect(store.getState().accessToken).toBeNull();
    });

    it('401 hatalı kimlikte loginError=invalidCredentials', async () => {
      const deps = makeDeps();
      deps.devLogin.mockRejectedValue(
        new GatewayApiError('INVALID_CREDENTIALS', 401, 'hatalı', 'corr-1'),
      );
      const store = createAuthStore(deps);

      await store.getState().login('ayse', 'yanlis');

      expect(store.getState().loginError).toBe('invalidCredentials');
    });

    it('diğer hatalarda loginError=unexpected', async () => {
      const deps = makeDeps();
      deps.devLogin.mockRejectedValue(new Error('bomba'));
      const store = createAuthStore(deps);

      await store.getState().login('ayse', 'parola123');

      expect(store.getState().loginError).toBe('unexpected');
    });
  });

  describe('logout', () => {
    it('token depolamasını ve state temizler', async () => {
      const deps = makeDeps();
      deps.devLogin.mockResolvedValue({ accessToken: 't', tokenType: 'Bearer' });
      const store = createAuthStore(deps);
      await store.getState().login('ayse', 'parola123');

      await store.getState().logout();

      expect(deps.tokens.load()).resolves.toBeNull();
      expect(store.getState().status).toBe('loggedOut');
      expect(store.getState().accessToken).toBeNull();
    });
  });
});
