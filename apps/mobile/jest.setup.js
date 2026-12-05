/**
 * Jest kurulum dosyası — test çerçevesi yüklendikten sonra her testten önce
 * çalışır (jest.config.js setupFilesAfterEnv).
 *
 * 1) expo-router taklidi: RNTL ortamında gezinme sağlayıcısı yoktur;
 *    Link/Redirect/router sınırları sağlanır. Gerçek yönlendirme davranışı
 *    doğrudan cihaz smoke testi + ilerideki E2E fazı ile doğrulanır.
 * 2) react-native-safe-area-context taklidi: RNCSafeAreaProvider native
 *    görünümü yeni test-renderer altında çocukları render etmez; sağlayıcı ve
 *    SafeAreaView saf View geçişiyle ikame edilir (insets: 0).
 */
jest.mock('expo-router', () => {
  const React = require('react');
  const { Text } = require('react-native');

  const router = {
    push: jest.fn(),
    replace: jest.fn(),
    back: jest.fn(),
  };

  return {
    Link: ({ children, onPress, testID }) =>
      React.createElement(Text, { testID, onPress, accessibilityRole: 'link' }, children),
    Redirect: () => null,
    router,
    useRouter: () => router,
    useLocalSearchParams: () => ({}),
    Stack: { Screen: () => null },
  };
});

jest.mock('react-native-safe-area-context', () => {
  const React = require('react');
  const { View } = require('react-native');

  const passthrough = ({ children }) => React.createElement(View, null, children);

  return {
    SafeAreaProvider: passthrough,
    SafeAreaView: passthrough,
    useSafeAreaInsets: () => ({ top: 0, bottom: 0, left: 0, right: 0 }),
    initialWindowMetrics: null,
  };
});
