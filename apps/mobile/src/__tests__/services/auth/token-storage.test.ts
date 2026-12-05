import * as SecureStore from 'expo-secure-store';

import {
  MemoryTokenStorage,
  SecureStoreTokenStorage,
  type AuthTokens,
} from '@/services/auth/token-storage';

/**
 * expo-secure-store, jest-expo tarafından zaten taklit edilir; burada açık
 * jest.mock ile çağrıları doğrulanabilir hâle getiriyoruz. Amaç:
 * - Değerin TEK anahtar altında, JSON olarak, Keystore/Keychain API'siyle
 *   yazılması (AsyncStorage'da düz metin YOK — prompts/05 Görev 4).
 * - Bozuk/eksik kayıtların sessizce "giriş yok" sayılması.
 */

jest.mock('expo-secure-store', () => ({
  setItemAsync: jest.fn(),
  getItemAsync: jest.fn(),
  deleteItemAsync: jest.fn(),
}));

const tokens: AuthTokens = { accessToken: 'jwt-test-degeri' };

describe('MemoryTokenStorage', () => {
  it('save/load gidiş-dönüşü yapar', async () => {
    const storage = new MemoryTokenStorage();
    await storage.save(tokens);
    expect(await storage.load()).toEqual(tokens);
  });

  it('clear sonrası null döner', async () => {
    const storage = new MemoryTokenStorage();
    await storage.save(tokens);
    await storage.clear();
    expect(await storage.load()).toBeNull();
  });

  it('başlangıçta boştur', async () => {
    expect(await new MemoryTokenStorage().load()).toBeNull();
  });
});

describe('SecureStoreTokenStorage', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('save: değeri tek anahtar altına JSON olarak Keystore/Keychain API ile yazar', async () => {
    const storage = new SecureStoreTokenStorage();
    await storage.save(tokens);
    expect(SecureStore.setItemAsync).toHaveBeenCalledTimes(1);
    const [key, value] = (SecureStore.setItemAsync as jest.Mock).mock.calls[0] as [string, string];
    expect(key).toBe('opensim.auth.tokens.v1');
    expect(JSON.parse(value)).toEqual(tokens);
  });

  it('load: kayıtlı JSON değeri ayrıştırır', async () => {
    (SecureStore.getItemAsync as jest.Mock).mockResolvedValueOnce(JSON.stringify(tokens));
    expect(await new SecureStoreTokenStorage().load()).toEqual(tokens);
  });

  it('load: kayıt yoksa null döner', async () => {
    (SecureStore.getItemAsync as jest.Mock).mockResolvedValueOnce(null);
    expect(await new SecureStoreTokenStorage().load()).toBeNull();
  });

  it('load: bozuk JSON sessizce null döner', async () => {
    (SecureStore.getItemAsync as jest.Mock).mockResolvedValueOnce('{bozuk');
    expect(await new SecureStoreTokenStorage().load()).toBeNull();
  });

  it('load: accessToken içermeyen kayıt null döner', async () => {
    (SecureStore.getItemAsync as jest.Mock).mockResolvedValueOnce(JSON.stringify({}));
    expect(await new SecureStoreTokenStorage().load()).toBeNull();
  });

  it('clear: aynı anahtarı siler', async () => {
    await new SecureStoreTokenStorage().clear();
    expect(SecureStore.deleteItemAsync).toHaveBeenCalledWith('opensim.auth.tokens.v1');
  });
});
