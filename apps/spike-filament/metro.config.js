/**
 * Spike Metro yapılandırması — expo varsayılanı + 'glb' asset uzantısı
 * (react-native-filament kurulum gereksinimi, RENDERER_SPIKE_PLAN.md §1).
 */
const { getDefaultConfig } = require('expo/metro-config');

const config = getDefaultConfig(__dirname);
config.resolver.assetExts = [...config.resolver.assetExts, 'glb'];
module.exports = config;
