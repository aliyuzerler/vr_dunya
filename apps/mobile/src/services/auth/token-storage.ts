/**
 * Erişim anahtarı depolama (prompts/05 Görev 4).
 *
 * AGENTS.md §2.4 + prompts/05: OpenSim grid parolası/token/capability gibi
 * bilgiler AsyncStorage'a DÜZ METİN konmaz — bu yüzden tek kalıcı uygulama
 * `expo-secure-store` (Android Keystore / iOS Keychain) üzerindedir.
 *
 * Arayüzden program yapılır: testler ve araçlar `MemoryTokenStorage` ile
 * çalışır; jest-expo'nun expo-secure-store taklidi sayesinde gerçek uygulama
 * da birim testte güvenle kullanılabilir.
 *
 * Kalıcı kural: anahtar DEĞERİ hiçbir koşulda loglanmaz (bkz. lib/logger).
 */

import * as SecureStore from 'expo-secure-store';

export interface AuthTokens {
  /** Gateway erişim anahtarı (JWT). Yalnızca Authorization başlığında kullanılır. */
  readonly accessToken: string;
}

export interface TokenStorage {
  save(tokens: AuthTokens): Promise<void>;
  load(): Promise<AuthTokens | null>;
  clear(): Promise<void>;
}

const STORAGE_KEY = 'opensim.auth.tokens.v1';

/** Üretim uygulaması: Android Keystore / iOS Keychain. */
export class SecureStoreTokenStorage implements TokenStorage {
  async save(tokens: AuthTokens): Promise<void> {
    await SecureStore.setItemAsync(STORAGE_KEY, JSON.stringify(tokens));
  }

  async load(): Promise<AuthTokens | null> {
    const raw = await SecureStore.getItemAsync(STORAGE_KEY);
    if (raw === null || raw.length === 0) {
      return null;
    }
    try {
      const parsed = JSON.parse(raw) as Partial<AuthTokens>;
      if (typeof parsed.accessToken !== 'string' || parsed.accessToken.length === 0) {
        return null;
      }
      return { accessToken: parsed.accessToken };
    } catch {
      // Bozuk kayıt: sessizce yok sayılır, kullanıcı yeniden giriş yapar.
      return null;
    }
  }

  async clear(): Promise<void> {
    await SecureStore.deleteItemAsync(STORAGE_KEY);
  }
}

/** Bellek-içi uygulama: testler ve geliştirme araçları için. Kalıcılık YOKTUR. */
export class MemoryTokenStorage implements TokenStorage {
  private tokens: AuthTokens | null = null;

  async save(tokens: AuthTokens): Promise<void> {
    this.tokens = tokens;
  }

  async load(): Promise<AuthTokens | null> {
    return this.tokens;
  }

  async clear(): Promise<void> {
    this.tokens = null;
  }
}
