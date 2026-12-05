/**
 * Jest yapılandırması — jest-expo preset (Expo SDK 58) + RNTL.
 *
 * transformIgnorePatterns: jest-expo'nun izin listesi (RN/Expo paketleri
 * babel ile derlenir) + monorepo'daki file: bağımlılık
 * `@opensim-client/contracts` (TS kaynak — sözleşme tipleri tek kaynaktan
 * import edilir, kopyalanmaz).
 */
module.exports = {
  preset: 'jest-expo',
  roots: ['<rootDir>/src'],
  setupFilesAfterEnv: ['./jest.setup.js'],
  moduleNameMapper: {
    '\\.css$': '<rootDir>/src/test/css-stub.js',
  },
  transformIgnorePatterns: [
    '/node_modules/(?!(@opensim-client|jest-expo|expo|react-native|@react-native|@react-native-community|@expo|@expo-google-fonts|react-navigation|@react-navigation|@sentry/react-native|native-base|standard-navigation))',
    '/node_modules/react-native-reanimated/plugin/',
    '/node_modules/@react-native/babel-preset/',
  ],
};
