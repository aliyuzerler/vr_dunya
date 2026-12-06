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
  inventory: {
    title: 'Envanter',
    rootName: 'Ana Klasör',
    unavailable: 'Envanter için bağlı ve aktif oturum gerekir.',
    emptyTitle: 'Klasör henüz yüklenmedi.',
    emptyBody: 'Aktif oturumda klasör içeriği burada görünür.',
    staleHint: 'Envanter değişti; ekranı yeniden açınca güncel içerik yüklenir.',
    loadMore: 'Daha fazla',
    childCount: (n: number) => `${n} öğe`,
    childCountUnknown: 'öğe sayısı bilinmiyor',
    typeUnknown: '(tür bilinmiyor)',
    assetNote:
      'Öğe varlıklarının (doku/model) indirilmesi sonraki fazlarda; "assetFetchable" bilgilendirmedir.',
    perms: {
      copy: 'kopyalanabilir',
      modify: 'değiştirilebilir',
      transfer: 'devredilebilir',
    },
    errors: {
      auth: 'Envanter için giriş gerekir.',
      offline: 'Gateway erişilemiyor (ağ/timeout).',
      folderNotFound: 'Klasör bilinmiyor: üst klasörünü açıp tekrar girin.',
      notActive: 'Oturumun canlı grid bağlantısı yok; envanter okunamaz.',
      unavailable: 'Grid envanter servisi yanıt vermedi; kısa süre sonra tekrar deneyin.',
      unknown: 'Beklenmeyen hata.',
    },
  },
  wardrobe: {
    title: 'Dolap (önizleme)',
    disclaimer:
      'Bu dolap UYGULAMA-TARAFINDAN YÖNETİLEN GLB kombinleridir; OpenSimulator envanteriyle EŞLEŞMEZ. Tam avatar görünümü (wearables/baked textures) ayrı fazdır.',
    emptyTitle: 'Kombin listeniz boş.',
    emptyBody: 'Aşağıya isim ve GLB adresi girerek yerel kombin ekleyebilirsiniz.',
    addTitle: 'Kombin ekle',
    nameLabel: 'Kombin adı',
    urlLabel: 'GLB adresi (https://…)',
    add: 'Ekle',
    remove: 'Kaldır',
    invalidName: '1-64 karakter bir ad girin.',
    invalidUrl: 'https:// ile başlayan bir GLB adresi girin.',
    notices: {
      added: 'Kombin eklendi (yerel; OpenSim envanterine gönderilmez).',
      duplicate: 'Bu isimde bir kombin zaten var.',
    },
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
