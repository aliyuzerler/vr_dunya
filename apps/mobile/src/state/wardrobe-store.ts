/**
 * Dolap store'u — ZUSTAND (Faz 10 — prompts/10 §6).
 *
 * ÖNEMLİ (dürüstlük kuralı — AGENTS.md §9): Bu store UYGULAMA TARAFINDAN
 * YÖNETİLEN GLB kıyafet kombinlerini tutar; OpenSimulator envanteriyle
 * EŞLEŞMEZ. Ekran bunu açıkça etiketler ("OpenSim envanteriyle eşleşmez").
 * Tam avatar appearance/wearables akışı (baked textures, visual parameters)
 * ayrı fazdır — PHASE-10.md §5 uyumluluk matrisine bakın.
 */

import { create } from 'zustand';

/** Tek uygulama-yönetimli kombin kaydı. */
export interface WardrobeOutfit {
  readonly id: string;
  readonly name: string;
  /** GLB kaynağı (Faz 08 asset hattı ya da kullanıcı-yönetimli URL). */
  readonly glbUrl: string;
  readonly addedAt: string;
}

export interface WardrobeStoreState {
  outfits: WardrobeOutfit[];
  /** Son bildirim (ekran gösterir; hata/sahte başarı mesajı içermez). */
  lastNotice: string | null;
  addOutfit(name: string, glbUrl: string): string;
  removeOutfit(id: string): void;
  clearNotice(): void;
  reset(): void;
}

const UUID_PATTERN =
  /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;

function newOutfitId(): string {
  let id = '';
  const hex = '0123456789abcdef';
  for (let i = 0; i < 36; i += 1) {
    if (i === 8 || i === 13 || i === 18 || i === 23) {
      id += '-';
    } else {
      id += hex[Math.floor(Math.random() * 16)];
    }
  }
  return id;
}

export function isValidOutfitName(name: string): boolean {
  return name.trim().length > 0 && name.trim().length <= 64;
}

export function isValidOutfitUrl(url: string): boolean {
  const trimmed = url.trim();
  return trimmed.startsWith('https://') && trimmed.length <= 2048;
}

export function createWardrobeStore() {
  return create<WardrobeStoreState>()((set, get) => ({
    outfits: [],
    lastNotice: null,

    addOutfit(name, glbUrl) {
      if (!isValidOutfitName(name) || !isValidOutfitUrl(glbUrl)) {
        set({ lastNotice: null });
        return '';
      }

      // Aynı isimde kombin varsa eklenmez (açık bildirim; sessiz çoğaltma yok).
      const trimmedName = name.trim();
      if (get().outfits.some((outfit) => outfit.name === trimmedName)) {
        set({ lastNotice: 'duplicate' });
        return '';
      }

      const outfit: WardrobeOutfit = {
        id: newOutfitId(),
        name: trimmedName,
        glbUrl: glbUrl.trim(),
        addedAt: new Date().toISOString(),
      };
      set((state) => ({ outfits: [...state.outfits, outfit], lastNotice: 'added' }));
      return outfit.id;
    },

    removeOutfit(id) {
      if (typeof id !== 'string' || !UUID_PATTERN.test(id)) {
        return; // bozuk kimlik sessizce yoksayılır (çökertmez)
      }
      set((state) => ({ outfits: state.outfits.filter((outfit) => outfit.id !== id) }));
    },

    clearNotice() {
      set({ lastNotice: null });
    },

    reset() {
      set({ outfits: [], lastNotice: null });
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useWardrobeStore = createWardrobeStore();
