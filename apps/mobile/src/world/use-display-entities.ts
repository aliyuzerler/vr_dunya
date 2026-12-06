/**
 * Görüntüleme varlıkları hook'u (Faz 08) — authoritative dünya store'u ile
 * interpolasyon tamponunu birleştirir.
 *
 * Kural (AGENTS.md §7): authoritative state ASLA üzerine yazılmaz; yalnızca
 * avatar pozisyonu görsel yumuşatma için `sampleAt(now)` ile okunur. Örnek
 * yoksa veya gecikme penceresi içinde authoritative noktaya denk geldiyse
 * entity aynen döner (sahte pozisyon üretilmez).
 *
 * Saflik: `Date.now()` yalnız effect/interval içinde okunur (React derleyicisi
 * render sırasında saatsiz erişimi reddeder); hesap `computeDisplayEntities`
 * saf fonksiyonuna taşınmıştır — testler bu fonksiyonu doğrudan koşar.
 */

import { useEffect, useState } from 'react';

import type { WorldEntity } from '@/world/world-entity';
import { avatarInterpolationBuffer } from '@/world/avatar-interpolation';

/**
 * Saf görüntüleme hesabı: avatar pozisyonlarını interpolasyon tamponundan
 * okuyarak görüntüleme kopyası üretir (authoritative entity alanları yazılmaz).
 */
export function computeDisplayEntities(
  entities: Record<string, WorldEntity>,
  nowMs: number,
): WorldEntity[] {
  return Object.values(entities).map((entity) => {
    if (entity.kind !== 'avatar') {
      return entity;
    }
    const sample = avatarInterpolationBuffer.sampleAt(entity.id, nowMs);
    if (sample === null || sample.source === 'authoritative') {
      return entity;
    }
    return {
      ...entity,
      position: sample.position,
      rotation: sample.rotation,
    };
  });
}

export function useDisplayEntities(
  entities: Record<string, WorldEntity>,
  intervalMs = 100,
): WorldEntity[] {
  // İlk görüntü: authoritative liste (interpolasyon ilk tikte devreye girer).
  const [display, setDisplay] = useState<WorldEntity[]>(() => Object.values(entities));

  useEffect(() => {
    const refresh = () => {
      setDisplay(computeDisplayEntities(entities, Date.now()));
    };
    refresh();
    const timer = setInterval(refresh, intervalMs);
    return () => {
      clearInterval(timer);
    };
  }, [entities, intervalMs]);

  return display;
}
