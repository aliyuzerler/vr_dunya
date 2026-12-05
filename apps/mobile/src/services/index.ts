/**
 * Uygulama servisleri — varsayılan örnekler (kompozisyon kökü).
 *
 * Ekranlar servis örneklerini buradan dolaylı kullanır (auth store, query
 * hook'ları); testler kendi sahte servisleriyle fabrikaları besler. Bu sayede
 * UI bileşenleri API ayrıntısı bilmez (AGENTS.md §4).
 */

import { GatewayApiClient } from '@/services/api/gateway-client';
import { SecureStoreTokenStorage, type TokenStorage } from '@/services/auth/token-storage';

export interface AppServices {
  /** Gateway REST istemcisi. */
  readonly api: GatewayApiClient;
  /** Erişim anahtarı depolaması (üretim: SecureStore). */
  readonly tokens: TokenStorage;
}

export const defaultServices: AppServices = {
  api: GatewayApiClient.fromEnv(),
  tokens: new SecureStoreTokenStorage(),
};
