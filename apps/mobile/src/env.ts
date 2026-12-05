/**
 * Uygulama ortam değişkenleri — tip güvenli erişim.
 *
 * Expo, derleme anında EXPO_PUBLIC_ önekli değişkenleri bundle'a gömer
 * (https://docs.expo.dev/guides/environment-variables/). Değerler buradaki
 * doğrulamadan geçer; tanımsız değerlerde yerel geliştirme varsayılanı
 * kullanılır ve uyarı olarak işaretlenir.
 *
 * Gerçek .env dosyaları repoya girmez (bkz. .env.example).
 */

export interface AppEnv {
  /** Gateway REST API kök adresi (ör. https://gateway.example.com). */
  readonly apiBaseUrl: string;
  /** Gateway WebSocket adresi (ör. wss://gateway.example.com/ws). */
  readonly wsUrl: string;
  /** Değerler .env'de tanımlı mıydı (değilse varsayılan kullanıldı)? */
  readonly apiConfigured: boolean;
  readonly wsConfigured: boolean;
}

const DEFAULT_API_BASE_URL = 'http://localhost:5000';
const DEFAULT_WS_URL = 'ws://localhost:5000/ws';

function readEnv(
  raw: string | undefined,
  fallback: string,
): { value: string; configured: boolean } {
  // Not: process.env'e yalnız statik (sabit adla) erişilir — Expo derleme anında
  // değerleri bundle'a gömer; dinamik erişim (process.env[name]) yasak
  // (eslint: expo/no-dynamic-env-var).
  if (typeof raw !== 'string' || raw.trim().length === 0) {
    return { value: fallback, configured: false };
  }
  return { value: raw.trim(), configured: true };
}

function isValidHttpUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return url.protocol === 'https:' || url.protocol === 'http:';
  } catch {
    return false;
  }
}

function isValidWsUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return url.protocol === 'wss:' || url.protocol === 'ws:';
  } catch {
    return false;
  }
}

/** EXPO_PUBLIC_ değişkenlerinden doğrulanmış ortam nesnesi üretir. */
export function loadAppEnv(): AppEnv {
  // Statik erişim: Expo bu değerleri derleme anında bundle'a gömer.
  const api = readEnv(process.env.EXPO_PUBLIC_API_BASE_URL, DEFAULT_API_BASE_URL);
  const ws = readEnv(process.env.EXPO_PUBLIC_WS_URL, DEFAULT_WS_URL);

  if (api.configured && !isValidHttpUrl(api.value)) {
    console.warn(`[env] EXPO_PUBLIC_API_BASE_URL geçersiz, varsayılana dönülüyor: ${api.value}`);
    return {
      apiBaseUrl: DEFAULT_API_BASE_URL,
      wsUrl: ws.value,
      apiConfigured: false,
      wsConfigured: ws.configured,
    };
  }
  if (ws.configured && !isValidWsUrl(ws.value)) {
    console.warn(`[env] EXPO_PUBLIC_WS_URL geçersiz, varsayılana dönülüyor: ${ws.value}`);
    return {
      apiBaseUrl: api.value,
      wsUrl: DEFAULT_WS_URL,
      apiConfigured: api.configured,
      wsConfigured: false,
    };
  }
  return {
    apiBaseUrl: api.value,
    wsUrl: ws.value,
    apiConfigured: api.configured,
    wsConfigured: ws.configured,
  };
}
