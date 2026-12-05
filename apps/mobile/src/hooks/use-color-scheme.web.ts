import { useEffect, useState } from 'react';
import { useColorScheme as useRNColorScheme } from 'react-native';

/**
 * To support static rendering, this value needs to be re-calculated on the client side for web
 */
export function useColorScheme() {
  const [hasHydrated, setHasHydrated] = useState(false);

  // Expo şablonunun resmi web hydration deseni: statik render sonrası istemci
  // tarafında tekrar hesaplanmalıdır. Kural (react-hooks/set-state-in-effect)
  // bu tek seferlik hydration için kasıtlı olarak devre dışı bırakıldı.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setHasHydrated(true);
  }, []);

  const colorScheme = useRNColorScheme();

  if (hasHydrated) {
    return colorScheme;
  }

  return 'light';
}
