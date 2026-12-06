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
    world: 'Dünya',
    profile: 'Profil',
    friends: 'Arkadaşlar',
  },
  splash: {
    loading: 'Yükleniyor…',
  },
  home: {
    title: 'OpenSim Dünyası',
    subtitle: 'Sosyal 3D dünya istemcisi — erken iskelet (Faz 05)',
    connectionTitle: 'Dünya bağlantısı',
    connect: 'Bağlan',
    disconnect: 'Bağlantıyı kes',
    enterWorld: 'Dünyaya gir',
    sessionLabel: 'Oturum durumu',
    regionLabel: 'Bölge',
    regionUnknown: 'Bilinmiyor',
    recommendedTitle: 'Önerilen mekânlar',
    recommendedBody: 'Mekân önerileri, etkinlikler ve sosyal akış ilerleyen fazlarda geliyor.',
    quickLinksTitle: 'Hızlı erişim',
    openProfile: 'Profili aç',
    openFriends: 'Arkadaşları aç',
    openSettings: 'Ayarları aç',
  },
  login: {
    title: 'Giriş',
    usernameLabel: 'Kullanıcı adı',
    passwordLabel: 'Parola',
    submit: 'Giriş yap',
    submitting: 'Giriş yapılıyor…',
    devAuthNotice:
      'Bu ekran gateway’in yalnızca geliştirme (Development) ortamında açık olan /dev/login ucunu kullanır — geliştirme amaçlı kimlik doğrulamasıdır.',
    back: 'Geri dön',
    errors: {
      username: {
        required: 'Kullanıcı adı zorunludur.',
        tooShort: 'Kullanıcı adı en az 3 karakter olmalıdır.',
        tooLong: 'Kullanıcı adı en fazla 64 karakter olabilir.',
      },
      password: {
        required: 'Parola zorunludur.',
        tooShort: 'Parola en az 6 karakter olmalıdır.',
        tooLong: 'Parola en fazla 1024 karakter olabilir.',
      },
    },
    loginError: {
      offline: 'Gateway’e ulaşılamıyor. Ağ bağlantını ve sunucu adresini kontrol et.',
      invalidCredentials: 'Kullanıcı adı veya parola hatalı.',
      unexpected: 'Giriş sırasında beklenmedik bir hata oluştu. Tekrar dene.',
    },
  },
  connection: {
    disconnected: 'Bağlantı kapalı',
    connecting: 'Bağlanıyor…',
    connected: 'Bağlantı açık',
    reconnecting: 'Yeniden bağlanıyor…',
    failed: 'Bağlantı kurulamadı',
    sessionStatus: 'Oturum',
  },
  sessionStatus: {
    AwaitingGrid: 'Grid bekleniyor',
    ConnectingGrid: 'Grid’e bağlanıyor',
    Active: 'Aktif',
    Closed: 'Kapandı',
    Failed: 'Başarısız',
  },
  world: {
    title: 'Dünya',
    placeholderTitle: '3D dünya — yer tutucu (mock)',
    placeholderBody:
      'Burada Faz 08 sonrası gerçek 3D sahne görünecek (renderer kararı Faz 06 spike’ında hazırlandı; cihaz ölçümü bekleniyor). Şu an canlı region verisi 2D minimap ve istatistiklerle gösterilir.',
    sessionLabel: 'Oturum',
    regionLabel: 'Bölge',
    regionUnknown: 'Bilinmiyor',
    noticeTitle: 'Sunucu bildirimi',
    backToLobby: 'Lobiye dön',
    regionSizeLabel: 'Boyut',
    objectCountLabel: 'Nesne',
    avatarCountLabel: 'Avatar',
    eventStatsLabel: 'Olay sayacı',
    minimapTitle: 'Region haritası (2D, kuşbakışı)',
    minimapEmpty: 'Nesne yok — grid sahnesi boş veya bağlı değil',
    minimapNorth: 'K',
    minimapEast: 'D',
    selfMarkerLabel: 'sen',
    movement: {
      title: 'Hareket',
      hint: 'Yön düğmelerini basılı tutun; Koş/Uç aç-kapa çalışır.',
      forward: 'İleri',
      backward: 'Geri',
      left: 'Sol',
      right: 'Sağ',
      up: 'Yukarı',
      down: 'Aşağı',
      run: 'Koş',
      fly: 'Uç',
      unavailable: 'Hareket için bağlı ve aktif oturum gerekir.',
    },
  },
  profile: {
    title: 'Profil',
    sessionsTitle: 'Gateway oturumları',
    loading: 'Oturumlar yükleniyor…',
    offlineTitle: 'Gateway’e ulaşılamıyor',
    errorTitle: 'Oturumlar yüklenemedi',
    retry: 'Tekrar dene',
    empty: 'Henüz oturum yok.',
    emptyHint: 'Dünya ekranından bağlandığında gateway oturumu burada listelenir.',
    profileTitle: 'Avatar profili',
    profileBody: 'Avatar görünümü ve detayları ilerleyen fazlarda burada olacak.',
  },
  friends: {
    title: 'Arkadaşlar',
    empty: 'Bağlandığında arkadaş listen burada görünür.',
    offersTitle: 'Gelen teklifler',
    accept: 'Kabul et',
    decline: 'Reddet',
    offerTitle: 'Arkadaş ekle',
    agentIdLabel: 'Avatar UUID',
    messageLabel: 'Mesaj (opsiyonel)',
    sendOffer: 'Teklif gönder',
    invalidAgentId: 'Geçerli bir avatar UUID girin.',
    onlineLabel: 'çevrimiçi',
    offlineLabel: 'çevrimdışı',
    unknownName: '(isim bekleniyor)',
    removeFriend: 'Arkadaşlığı bitir',
    offerSent: 'Teklif gönderildi.',
  },
  chat: {
    title: 'Sohbet',
    empty: 'Henüz mesaj yok. Aktif oturumda bölge sohbeti burada görünür.',
    placeholder: 'Mesaj yaz…',
    send: 'Gönder',
    unavailable: 'Sohbet için bağlı ve aktif oturum gerekir.',
    backToWorld: '← Dünya ekranına dön',
    types: {
      normal: 'Normal',
      whisper: 'Fısıltı',
      shout: 'Bağırma',
    },
  },
  settings: {
    title: 'Ayarlar',
    connectionTitle: 'Bağlantı bilgileri',
    apiBaseUrlLabel: 'API adresi',
    wsUrlLabel: 'WebSocket adresi',
    notConfigured: 'Yapılandırılmadı (.env dosyasına bakın)',
    accountTitle: 'Hesap',
    loggedIn: 'Giriş yapılmış',
    loggedOut: 'Giriş yapılmamış',
    logout: 'Oturumu kapat',
    aboutTitle: 'Hakkında',
    aboutBody:
      'OpenSimulator uyumlu, Club Cooee benzeri sosyal sanal dünya istemcisi — geliştirme sürümü.',
    back: 'Geri dön',
  },
  errorBoundary: {
    title: 'Bir şeyler ters gitti',
    body: 'Beklenmedik bir hata oluştu. Tekrar deneyebilirsin.',
    retry: 'Tekrar dene',
  },
} as const;

/** Basit anahtar erişimi; tip güvenliği için yalnız bilinen anahtarlara izin verir. */
export type StringRoot = typeof strings;

export function t(): StringRoot {
  return strings;
}
