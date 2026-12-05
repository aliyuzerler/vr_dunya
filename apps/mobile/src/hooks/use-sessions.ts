import { useQuery } from '@tanstack/react-query';

import { defaultServices } from '@/services';
import { useAuthStore } from '@/state/auth-store';

/**
 * Sunucu state'i: gateway oturum listesi (React Query — AGENTS.md §3/D4).
 * Giriş yapılmamışsa sorgu etkin değildir (enabled).
 */
export function useSessions() {
  const accessToken = useAuthStore((state) => state.accessToken);
  return useQuery({
    queryKey: ['sessions', accessToken],
    queryFn: () => defaultServices.api.listSessions(accessToken as string),
    enabled: accessToken !== null,
  });
}
