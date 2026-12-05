/**
 * Metro yapılandırması — Expo CNG + monorepo.
 *
 * `@opensim-client/contracts` bir file: bağımlılığıdır (npm symlink'i) ve
 * gerçek yolu apps/mobile dışındadır (../../packages/contracts). Metro
 * symlink'leri izler; proje kökü dışındaki izlenen klasörün watchFolders'a
 * açıkça eklenmesi gerekir.
 */
const { getDefaultConfig } = require('expo/metro-config');
const path = require('path');

const config = getDefaultConfig(__dirname);

config.watchFolders = [
  ...(config.watchFolders ?? []),
  path.resolve(__dirname, '../../packages/contracts'),
];

module.exports = config;
