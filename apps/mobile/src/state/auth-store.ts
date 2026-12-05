/**
 * Kimlik doğrulama state'i — ZUSTAND (client state; AGENTS.md §3 "tek state
 * çözümü" kararı D4). Sunucu state'i React Query'de yaşar (use-sessions).
 *
 * - Erişim anahtarı yalnızca (a) SecureStore kalıcısında, (b) bellekte bu
 *   store'da tutulur; asla log'a, analytics'e, plain AsyncStorage'a yazılmaz.
 * - Giriş uç noktası gateway'in YALNIZCA Development'ta açık olan
 *   /dev/login'idir (açık etiket: login ekranındaki bilgilendirme).
 */

import { create } from 'zustand';

import { logger } from '@/lib/logger';
import {
  GatewayApiError,
  GatewayOfflineError,
  type GatewayApiClient,
} from '@/services/api/gateway-client';
import type { TokenStorage } from '@/services/auth/token-storage';
import { defaultServices } from '@/services';

export type AuthStatus =
  'unknown' | 'restoring' | 'loggedOut' | 'loggingIn' | 'loggedIn' | 'loginFailed';

/** Kullanıcıya gösterilebilen hata sınıfı. */
export type LoginErrorKind = 'offline' | 'invalidCredentials' | 'unexpected';

interface AuthState {
  status: AuthStatus;
  /** Bellekteki erişim anahtarı (kalıcı kopyası SecureStore'da). */
  accessToken: string | null;
  loginError: LoginErrorKind | null;
  restore(): Promise<void>;
  login(username: string, password: string): Promise<boolean>;
  logout(): Promise<void>;
}

export interface AuthStoreDeps {
  api: Pick<GatewayApiClient, 'devLogin'>;
  tokens: TokenStorage;
}

function classifyLoginError(error: unknown): LoginErrorKind {
  if (error instanceof GatewayOfflineError) {
    return 'offline';
  }
  if (error instanceof GatewayApiError && error.status === 401) {
    return 'invalidCredentials';
  }
  return 'unexpected';
}

export function createAuthStore(deps: AuthStoreDeps = defaultServices) {
  return create<AuthState>()((set, get) => ({
    status: 'unknown',
    accessToken: null,
    loginError: null,

    async restore() {
      if (get().status !== 'unknown') {
        return;
      }
      set({ status: 'restoring' });
      try {
        const tokens = await deps.tokens.load();
        if (tokens !== null && tokens.accessToken.length > 0) {
          set({ status: 'loggedIn', accessToken: tokens.accessToken });
        } else {
          set({ status: 'loggedOut' });
        }
      } catch (error) {
        // Kalıcı okuma başarısızsa kullanıcı temiz giriş akışına düşer;
        // anahtar DEĞERİ loglanmaz.
        logger.warn('auth', 'kalıcı oturum geri yüklenemedi', { error: String(error) });
        set({ status: 'loggedOut' });
      }
    },

    async login(username, password) {
      set({ status: 'loggingIn', loginError: null });
      try {
        const result = await deps.api.devLogin(username, password);
        await deps.tokens.save({ accessToken: result.accessToken });
        set({ status: 'loggedIn', accessToken: result.accessToken });
        return true;
      } catch (error) {
        const kind = classifyLoginError(error);
        logger.warn('auth', 'giriş başarısız', { kind, error: String(error) });
        set({ status: 'loginFailed', accessToken: null, loginError: kind });
        return false;
      }
    },

    async logout() {
      try {
        await deps.tokens.clear();
      } catch (error) {
        logger.warn('auth', 'kalıcı oturum temizlenemedi', { error: String(error) });
      }
      set({ status: 'loggedOut', accessToken: null, loginError: null });
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useAuthStore = createAuthStore();
