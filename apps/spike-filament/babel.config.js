/**
 * babel-preset-expo + react-native-worklets-core Babel eklentisi
 * (processNestedWorklets — filament'in zorunlu kurulum adımı,
 * RENDERER_SPIKE_PLAN.md §1 "Kurulum yükü").
 */
module.exports = function (api) {
  api.cache(true);
  return {
    presets: ['babel-preset-expo'],
    plugins: ['react-native-worklets-core/plugin'],
  };
};
