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
  privacy: {
    title: 'Gizlilik ve Güvenlik',
    settingsSection: 'Gizlilik Ayarları',
    dmPermission: 'Kimler mesaj gönderebilsin',
    dmOptions: { Everyone: 'Herkes', Friends: 'Sadece arkadaşlar', None: 'Kimse' },
    showOnline: 'Çevrimiçi durumum görünsün',
    friendVisibility: 'Arkadaş listem görünsün',
    friendOptions: { Everyone: 'Herkes', Friends: 'Sadece arkadaşlar', Private: 'Gizli' },
    showLocation: 'Bulunduğum bölge görünsün',
    saved: 'Ayarlar kaydedildi.',
    blockedSection: 'Engellenen Kullanıcılar',
    blockedEmpty: 'Engellenen kullanıcı yok.',
    blockLabel: 'Kullanıcı kimliğiyle engelle',
    blockPlaceholder: 'AppUserId (GUID)',
    blockButton: 'Engelle',
    unblock: 'Kaldır',
    reportSection: 'Şikâyet Gönder',
    reportTargetUser: 'Kullanıcı kimliği',
    reportTargetPlaceholder: 'AppUserId (GUID)',
    reportReason: 'Gerekçe',
    reasons: {
      Harassment: 'Taciz',
      Hate: 'Nefret söylemi',
      Spam: 'Spam',
      InappropriateContent: 'Uygunsuz içerik',
      Cheating: 'Hile',
      PrivacyViolation: 'Gizlilik ihlali',
      Other: 'Diğer',
    },
    reportDescription: 'Açıklama (isteğe bağlı)',
    reportButton: 'Şikâyeti Gönder',
    reportSent: 'Şikâyet alındı; durumu Güvenlik bölümünden izlenebilir.',
    reportsSection: 'Şikâyetlerim',
    reportsEmpty: 'Henüz şikâyet yok.',
    statusLabels: {
      Open: 'Açık',
      UnderReview: 'Inceleniyor',
      Actioned: 'Yaptırım uygulandı',
      Dismissed: 'Reddedildi',
      Resolved: 'Sonuçlandı',
      Appealed: 'Itiraz edildi',
    },
    exportSection: 'Verilerim',
    exportButton: 'Verilerimi indir (JSON)',
    deleteSection: 'Hesabım',
    deleteButton: 'Hesabımı Sil (7 gün bekleme)',
    deleteConfirmTitle: 'Hesabını silmek istiyor musun?',
    deleteConfirmMessage:
      'Talep 7 gün sonra uygulanır; bu sürede vazgeçebilirsin. Ekonomi kayıtları yasal saklama nedeniyle kalır.',
    deleteCancel: 'Vazgeç',
    deleteRequested: 'Silme talebi alındı (7 gün sonra uygulanır).',
    deleteError: (code: string) => {
      switch (code) {
        case 'DELETION_ALREADY_SCHEDULED':
          return 'Silme talebin zaten bekliyor.';
        default:
          return `İstek başarısız (${code}).`;
      }
    },
    authRequired: 'Gizlilik ayarları için giriş gerekli.',
    offline: 'Ayarlara şu anda ulaşılamıyor.',
    loading: 'Yükleniyor…',
  },
  store: {
    title: 'Mağaza',
    walletTitle: 'Cüzdan',
    balanceLabel: 'Bakiye',
    balanceValue: (amount: number) => `${amount} APP`,
    kindLabels: {
      AvatarCosmetic: 'Kozmetik',
      Accessory: 'Aksesuar',
      AnimationEntitlement: 'Animasyon',
      RoomDecoration: 'Dekorasyon',
    },
    buy: 'Satın Al',
    owned: 'Sahipsin',
    ownedBadge: 'Sahip',
    empty: 'Katalog şu an boş.',
    topupButton: 'SANDBOX kredi yükle (500)',
    topupNote: 'Sandbox kredi — gerçek ödeme değildir (yalnız geliştirme).',
    purchaseFailed: (code: string) => {
      switch (code) {
        case 'INSUFFICIENT_FUNDS':
          return 'Bakiye yetersiz (INSUFFICIENT_FUNDS).';
        case 'PRODUCT_NOT_FOUND':
          return 'Ürün bulunamadı.';
        case 'CONCURRENCY_CONFLICT':
          return 'Eşzamanlı işlem çakışması; tekrar dene.';
        case 'PROVIDER_UNAVAILABLE':
          return 'Kredi yükleme bu ortamda kapalı.';
        default:
          return `Satın alma başarısız (${code}).`;
      }
    },
    loading: 'Katalog yükleniyor…',
    authRequired: 'Mağaza için giriş gerekli.',
    offline: 'Mağazaya şu anda ulaşılamıyor.',
    unknownError: 'Beklenmeyen bir hata oluştu.',
    txTitle: 'İşlem Geçmişi',
    txEmpty: 'Henüz işlem yok.',
    txKindLabels: {
      Topup: 'Kredi Yükleme',
      Purchase: 'Satın Alma',
      Refund: 'İade',
      Adjustment: 'Düzeltme',
    },
    txAmount: (kind: string, amount: number) =>
      kind === 'Purchase' ? `-${amount} APP` : `+${amount} APP`,
    openWallet: 'Cüzdanı Aç',
    openStore: 'Mağazaya Dön',
  },
  teleport: {
    panelTitle: 'Işınlanma',
    regionLabel: 'Hedef region',
    regionPlaceholder: 'Region adı',
    positionHint: 'Konum opsiyonel (x/y/z boşsa region varsayılanı)',
    send: 'Işınlan',
    curtainTitle: 'Işınlanıyor…',
    curtainTarget: (region: string) => `Hedef: ${region}`,
    curtainBody: 'Teleport tamamlanana kadar dünya yüklenecek; kısa bir perde göreceksin.',
    failedTitle: 'Işınlanma başarısız',
    cancelledTitle: 'Işınlanma iptal edildi',
    arrivedTitle: 'Varıldı',
    retry: 'Yeniden dene',
    backToLobby: 'Lobiye dön',
    dismiss: 'Tamam',
    errorText: (code: string) => {
      switch (code) {
        case 'DESTINATION_FULL':
          return 'Hedef region dolu (DESTINATION_FULL).';
        case 'ACCESS_DENIED':
          return 'Hedef regiona erişimin yok (ACCESS_DENIED).';
        case 'DESTINATION_NOT_FOUND':
          return 'Hedef region bulunamadı (DESTINATION_NOT_FOUND).';
        case 'TELEPORT_TIMEOUT':
          return 'Işınlanma zaman aşımına uğradı (TELEPORT_TIMEOUT).';
        case 'TELEPORT_UNSUPPORTED':
          return 'Bu ışınlanma türü desteklenmiyor (TELEPORT_UNSUPPORTED).';
        case 'GRID_UNAVAILABLE':
          return 'Grid şu anda erişilemiyor (GRID_UNAVAILABLE).';
        default:
          return 'Işınlanma gerçekleştirilemedi (TELEPORT_FAILED).';
      }
    },
  },
  interaction: {
    title: 'Etkileşim',
    unavailable: 'Etkileşim için bağlı ve aktif oturum gerekir.',
    nearbyTitle: 'Yakındaki nesneler (3D raycast yerine mesafe listesi):',
    positionWaiting: 'Self konumu bekleniyor (avatar güncellemesi henüz gelmedi).',
    noObjects: 'Yakında etkileşilebilir nesne yok.',
    objectLabel: (localId: number) => `Nesne #${String(localId)}`,
    distance: (meters: number) => `≈${meters.toFixed(1)} m`,
    distanceUnknown: 'mesafe bilinmiyor',
    gestureTitle: 'Gesture’lar:',
    touch: 'Dokun',
    sitObject: 'Otur',
    sitGround: 'Yere Otur',
    stand: 'Ayağa Kalk',
    wave: 'Elle Salla',
    dance: 'Dans Et',
    stopAnimation: 'Animasyonu Bitir',
    touchLabel: (localId: number) => `touch:${String(localId)}`,
    sitLabel: (localId: number) => `sit:${String(localId)}`,
    sitGroundLabel: 'sit:ground',
    standLabel: 'stand',
    activeAnimations: (names: string) => `Etkin animasyonlar: ${names}`,
    status: {
      pending: 'beklemede',
      confirmed: 'onaylandı',
      rejected: (code: string) => `reddedildi (${code})`,
    },
    dialogTitle: 'Nesne diyalogu',
    dialogPlain: 'Mesaj düz metindir; bağlantılara dönüştürülmez.',
    dialogClose: 'Yoksay',
    dialogReplyLabel: (label: string) => `dialog:${label}`,
    securityNote:
      'LSL/OSSL script mobilde çalışmaz; yalnız sunucunun gönderdiği butonlar yanıtlanabilir.',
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
