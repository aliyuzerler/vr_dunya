/**
 * Sözleşme payload'u → renderer-eşlenebilir şekil kaynak eşlemesi
 * (prompts/07 Görev 4 + Görev 6 fallback).
 *
 * Desteklenen alt küme (Faz 06'da MeshFoundry ile birebir kanıtlanan
 * kombinasyonlar): Box, Sphere, Cylinder. Faz 07 renderer'i bunları ölçekli
 * primitive olarak çizer; GLB hattı (per-prim mesh, dokular) Faz 08.
 *
 * Eşlenemeyen her şey → 'Fallback': renderer'ı çökertmeyen placeholder
 * geometri + debug label (Görev 6: "Unsupported shape/sculpt/material için
 * fallback geometri ve görünür debug label").
 */

import type { ObjectUpsertPayload, Vector3 } from '@opensim-client/contracts';

import type { WorldPcode } from '@/world/world-entity';

export type WorldShapeSource =
  | { readonly type: 'placeholder-box'; readonly size: Vector3 }
  | { readonly type: 'glb'; readonly assetKey: string };

export interface MappedShape {
  readonly source: WorldShapeSource;
  /** true = desteklenmeyen tür (debug label gösterilir; Görev 6). */
  readonly fallback: boolean;
  /** Debug label içeriği (fallback varsa boş değildir). */
  readonly debugLabel: string | null;
  /** Entity.shape alanına giden ad. */
  readonly shapeName: 'Box' | 'Sphere' | 'Cylinder' | 'Sculpt' | 'Fallback';
}

const SUPPORTED = new Set(['Box', 'Sphere', 'Cylinder']);

/** Object upsert payload'unu şekil kaynağına eşler. */
export function mapObjectShape(payload: ObjectUpsertPayload): MappedShape {
  const shape = payload.shape ?? null;
  const isPrim = payload.pcode === 'Prim';

  if (isPrim && shape !== null && SUPPORTED.has(shape)) {
    return {
      source: { type: 'placeholder-box', size: payload.scale },
      fallback: false,
      debugLabel: null,
      shapeName: shape,
    };
  }

  if (isPrim && shape === 'Sculpt') {
    return {
      source: { type: 'placeholder-box', size: payload.scale },
      fallback: true,
      debugLabel: 'sculpt — desteklenmiyor (Faz 08)',
      shapeName: 'Sculpt',
    };
  }

  // PCode temelli fallback'ler (Prim olmayan bilinen türler dahil).
  const pcodeLabel = pcodeFallbackLabel(payload.pcode);
  return {
    source: { type: 'placeholder-box', size: payload.scale },
    fallback: true,
    debugLabel: pcodeLabel,
    shapeName: 'Fallback',
  };
}

function pcodeFallbackLabel(pcode: WorldPcode): string | null {
  switch (pcode) {
    case 'Grass':
    case 'Tree':
    case 'NewTree':
      return `${pcode} — bitki fallback (GLB hattı Faz 08)`;
    case 'ParticleSystem':
      return 'particle system — desteklenmiyor';
    case 'None':
      return 'bilineyen olmayan prim (PCode None)';
    case 'Prim':
      return 'prim şekli eşlenemedi (profile/path desteklenmiyor)';
    default:
      return null;
  }
}

/**
 * Entity gösterim adı: nesne metni varsa o (kırpılmış), yoksa şekil/pcode.
 * Debug label'lar (fallback) ekran ve log için kullanılır (Görev 6).
 */
export function entityDisplayName(
  pcode: WorldPcode,
  shapeName: MappedShape['shapeName'],
  text: string | null,
  fallback: boolean,
): string {
  if (fallback) {
    const label = pcodeFallbackLabel(pcode) ?? `${pcode} (fallback)`;
    return text !== null && text.trim().length > 0 ? `${text} [${label}]` : label;
  }
  return text ?? `${shapeName} prim`;
}
