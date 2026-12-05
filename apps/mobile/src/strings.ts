/**
 * Türkçe uygulama metinleri (AGENTS.md §8: "Türkçe ilk dil; tüm metinler i18n
 * anahtarlarıyla tanımlansın").
 *
 * Faz 01'de anahtar → Türkçe değer sözlüğü yeterlidir; tam i18n kütüphanesi
 * (dil değiştirme, çoğul kurallar) ilerleyen fazlarda gerekirse bu modülün
 * arkasına eklenir — ekranlar yalnızca anahtarları kullanır.
 */
export const strings = {
  app: {
    name: 'OpenSim Dünyası',
    tagline: 'Mobil sanal dünya istemcisi — geliştirme sürümü',
  },
  nav: {
    login: 'Giriş',
    settings: 'Ayarlar',
    home: 'Ana Ekran',
  },
  home: {
    title: 'OpenSim Dünyası',
    subtitle: 'Sosyal 3D dünya istemcisi — erken iskelet (Faz 01)',
    connectionTitle: 'Bağlantı',
    apiBaseUrlLabel: 'API adresi',
    wsUrlLabel: 'WebSocket adresi',
    notConfigured: 'Yapılandırılmadı (.env dosyasına bakın)',
    statusTitle: 'Durum',
    statusPlaceholder: 'Gateway bağlantısı Faz 05’te eklenecek',
    goToLogin: 'Giriş ekranına git',
  },
  login: {
    title: 'Giriş',
    placeholder: 'Giriş akışı Faz 05’te uygulanacak. Bu ekran gezinme iskeletinin parçasıdır.',
    back: 'Geri dön',
  },
  settings: {
    title: 'Ayarlar',
    placeholder: 'Ayarlar ekranı ilerleyen fazlarda doldurulacak.',
    back: 'Geri dön',
  },
} as const;

/** Basit anahtar erişimi; tip güvenliği için yalnız bilinen anahtarlara izin verir. */
export type StringRoot = typeof strings;

export function t(): StringRoot {
  return strings;
}
