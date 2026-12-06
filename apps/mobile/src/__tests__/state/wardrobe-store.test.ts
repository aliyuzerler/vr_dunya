import {
  createWardrobeStore,
  isValidOutfitName,
  isValidOutfitUrl,
  useWardrobeStore,
} from '@/state/wardrobe-store';

/**
 * Dolap store testleri (Faz 10 — prompts/10 §6): uygulama-yönetimli GLB
 * kombinleri; OpenSim envanteriyle eşleşmez (etiket store + ekran disclaimers).
 */
describe('wardrobe store (Faz 10)', () => {
  it('geçerli kombin eklenir: id üretilir, notice=added', () => {
    const store = createWardrobeStore();
    const id = store.getState().addOutfit('Gündüz kıyafeti', 'https://cdn.example.com/outfit1.glb');

    expect(id).toMatch(/^[0-9a-f-]{36}$/);
    expect(store.getState().outfits).toHaveLength(1);
    expect(store.getState().outfits[0].name).toBe('Gündüz kıyafeti');
    expect(store.getState().outfits[0].glbUrl).toBe('https://cdn.example.com/outfit1.glb');
    expect(store.getState().lastNotice).toBe('added');
  });

  it('aynı isimde ikinci kombin eklenmez (açık duplicate bildirimi)', () => {
    const store = createWardrobeStore();
    store.getState().addOutfit('Kombin A', 'https://cdn.example.com/a.glb');
    const before = store.getState().outfits.length;
    const secondId = store.getState().addOutfit('Kombin A', 'https://cdn.example.com/b.glb');

    expect(secondId).toBe('');
    expect(store.getState().outfits).toHaveLength(before);
    expect(store.getState().lastNotice).toBe('duplicate');
  });

  it('geçersiz ad/URL eklenmez (sessiz red + notice temiz)', () => {
    const store = createWardrobeStore();

    expect(store.getState().addOutfit('', 'https://cdn.example.com/x.glb')).toBe('');
    expect(store.getState().addOutfit('x'.repeat(65), 'https://cdn.example.com/x.glb')).toBe('');
    expect(store.getState().addOutfit('Kombin', 'http://insecure.example.com/x.glb')).toBe('');
    expect(store.getState().addOutfit('Kombin', 'not-a-url')).toBe('');

    expect(store.getState().outfits).toHaveLength(0);
    expect(store.getState().lastNotice).toBeNull();
  });

  it('removeOutfit: geçerli UUID düşürülür; bozuk kimlik yoksayılır', () => {
    const store = createWardrobeStore();
    const id = store.getState().addOutfit('Kombin B', 'https://cdn.example.com/b.glb');
    expect(store.getState().outfits).toHaveLength(1);

    store.getState().removeOutfit('bozuk-id');
    expect(store.getState().outfits).toHaveLength(1);

    store.getState().removeOutfit(id);
    expect(store.getState().outfits).toHaveLength(0);
  });

  it('doğrulayıcılar: ad 1-64, URL https-only', () => {
    expect(isValidOutfitName('  kıyafet ')).toBe(true);
    expect(isValidOutfitName('   ')).toBe(false);
    expect(isValidOutfitName('x'.repeat(65))).toBe(false);
    expect(isValidOutfitUrl('https://a.b/c.glb')).toBe(true);
    expect(isValidOutfitUrl('http://a.b/c.glb')).toBe(false);
    expect(isValidOutfitUrl('')).toBe(false);
  });

  it('clearNotice + reset (tekil örnek)', () => {
    useWardrobeStore.getState().addOutfit('Kombin C', 'https://cdn.example.com/c.glb');
    expect(useWardrobeStore.getState().lastNotice).toBe('added');
    useWardrobeStore.getState().clearNotice();
    expect(useWardrobeStore.getState().lastNotice).toBeNull();

    useWardrobeStore.getState().reset();
    expect(useWardrobeStore.getState().outfits).toHaveLength(0);
  });
});
