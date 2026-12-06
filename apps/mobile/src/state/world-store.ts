/**
 * Dünya sahne store'u — ZUSTAND (realtime/client state; prompts/07 Görev 5).
 *
 * Sorumluluklar:
 * - world.region.joined → region başlığı (Görev 2)
 * - world.object.upsert/remove → entity upsert/kaldırma; duplicate (özdeş
 *   içerik) ve out-of-order (eskims) koruması + üst sınır tahliyesi
 * - world.avatar.upsert/transform/remove → avatar varlıkları
 *
 * Bu store renderer'dan bağımsızdır; IWorldRenderer.applyScene diffWorldScene
 * üzerinden beslenir (Faz 08). Ekranlar doğrudan seçici abonelikle okur
 * (minimap/istatistik — renderer'sız görünürlük).
 */

import type {
  AvatarRemovePayload,
  AvatarTransformPayload,
  AvatarUpsertPayload,
  EventEnvelope,
  ObjectRemovePayload,
  ObjectUpsertPayload,
  RegionJoinedPayload,
} from '@opensim-client/contracts';
import { create } from 'zustand';

import { mapObjectShape } from '@/world/shape-mapping';
import type { WorldEntity, WorldRegionInfo } from '@/world/world-entity';
import { MAX_ENTITIES, evictOverLimit } from '@/world/visibility';

export interface WorldStoreStats {
  /** Toplam işlenen object.upsert sayısı. */
  objectUpserts: number;
  /** Özdeş içerik nedeniyle yoksayılan duplicate upsert. */
  duplicatesIgnored: number;
  /** Daha yeni bir upsert görülmüşken gelen eski (out-of-order) upsert. */
  outOfOrderIgnored: number;
  /** İşlenen object.remove sayısı. */
  objectRemoves: number;
  /** Üst sınır nedeniyle tahliye edilen varlık sayısı. */
  evicted: number;
}

export interface WorldStoreState {
  region: WorldRegionInfo | null;
  /** entityId → entity (sırasız; minimap/render seçiciler sıralar). */
  entities: Record<string, WorldEntity>;
  stats: WorldStoreStats;

  applyRegionJoined(payload: RegionJoinedPayload): void;
  applyObjectUpsert(payload: ObjectUpsertPayload, nowMs?: number): void;
  applyObjectRemove(payload: ObjectRemovePayload): void;
  applyAvatarUpsert(payload: AvatarUpsertPayload, nowMs?: number): void;
  applyAvatarTransform(payload: AvatarTransformPayload, nowMs?: number): void;
  applyAvatarRemove(payload: AvatarRemovePayload): void;
  /** WS zarfından dağıtım için ortak giriş (connection-store ile aynı desen). */
  applyEvent(event: EventEnvelope): void;
  reset(): void;
}

/** Testler için varsayılanı sarmalayan sabit (aynı üst sınır politikası). */
export const WORLD_MAX_ENTITIES = MAX_ENTITIES;

function emptyStats(): WorldStoreStats {
  return {
    objectUpserts: 0,
    duplicatesIgnored: 0,
    outOfOrderIgnored: 0,
    objectRemoves: 0,
    evicted: 0,
  };
}

/**
 * Mevcut entity, upsert payload'unun görüntülenebilir içeriğiyle özdeş mi?
 * (duplicate saptaması) Zaman damgası karşılaştırmaya girmez.
 */
function entityMatchesObjectPayload(entity: WorldEntity, payload: ObjectUpsertPayload): boolean {
  return (
    entity.localId === payload.localId &&
    entity.pcode === payload.pcode &&
    entity.parentIdLocal === payload.parentId &&
    entity.position.x === payload.position.x &&
    entity.position.y === payload.position.y &&
    entity.position.z === payload.position.z &&
    entity.rotation.x === payload.rotation.x &&
    entity.rotation.y === payload.rotation.y &&
    entity.rotation.z === payload.rotation.z &&
    entity.rotation.w === payload.rotation.w &&
    entity.scale.x === payload.scale.x &&
    entity.scale.y === payload.scale.y &&
    entity.scale.z === payload.scale.z &&
    entity.text === (payload.text ?? null) &&
    entity.shape === (payload.shape ?? 'Fallback')
  );
}

/** Payload → entity (Görev 1: renderer-bağımsız model + Görev 4/6 eşleme). */
function objectUpsertToEntity(payload: ObjectUpsertPayload, nowMs: number): WorldEntity {
  const mapped = mapObjectShape(payload);
  return {
    id: payload.objectId,
    localId: payload.localId,
    regionHandle: null,
    kind: 'object',
    position: payload.position,
    rotation: payload.rotation,
    scale: payload.scale,
    mesh: mapped.source,
    pcode: payload.pcode,
    shape: mapped.shapeName,
    parentIdLocal: payload.parentId,
    text: payload.text ?? null,
    animated: false,
    origin: 'opensim',
    updatedAtMs: nowMs,
  };
}

export function createWorldStore() {
  // Son bilinen region epoch'u (Faz 12): modül başına tekil sayaçla yetinilmez —
  // store factory başına tutulur (test izolasyonu). Başlangıç -1: ilk
  // region.joined her zaman reset üretir (epoch 0 dahil).
  let regionEpoch = -1;

  return create<WorldStoreState>()((set, get) => ({
    region: null,
    entities: {},
    stats: emptyStats(),

    applyRegionJoined(payload) {
      const region: WorldRegionInfo = {
        name: payload.name,
        handle: payload.handle,
        sizeX: payload.sizeX,
        sizeY: payload.sizeY,
        sizeZ: payload.sizeZ ?? null,
        spawn: null, // sözleşmede spawn alanı yok (Faz 12 teleport) — bilinmiyor
      };
      // Faz 12 — region epoch (kuşak) ayrımı: epoch DEĞİŞTİYSE yeni region (login/
      // teleport/crossing sonrası) → eski region varlıkları geçersizdir, temizlenir.
      // Aynı epoch yeniden gelirse (resume sonrası tekrar yayın, yinelenen olay)
      // reset YAPILMAZ — sahne korunur (görev §4: eski/yeni karışması yok).
      const epoch = typeof payload.epoch === 'number' && payload.epoch >= 0 ? payload.epoch : 0;
      if (epoch === regionEpoch) {
        set({ region });
        return;
      }
      regionEpoch = epoch;
      set({ region, entities: {}, stats: emptyStats() });
    },

    applyObjectUpsert(payload, nowMs = Date.now()) {
      set((state) => {
        const stats: WorldStoreStats = {
          ...state.stats,
          objectUpserts: state.stats.objectUpserts + 1,
        };
        const existing = state.entities[payload.objectId];

        if (existing !== undefined && existing.kind === 'object') {
          if (entityMatchesObjectPayload(existing, payload)) {
            // Özdeş içerik: duplicate (aynı görüntülenebilir durum) → yoksay.
            return {
              stats: { ...stats, duplicatesIgnored: state.stats.duplicatesIgnored + 1 },
            };
          }
          if (payload.localId === existing.localId && nowMs < existing.updatedAtMs) {
            // Aynı nesne için daha YENİ bir upsert işlenmişken gelen eski olay.
            return {
              stats: { ...stats, outOfOrderIgnored: state.stats.outOfOrderIgnored + 1 },
            };
          }
        }

        const entity = objectUpsertToEntity(payload, nowMs);
        const entities = { ...state.entities, [entity.id]: entity };
        const eviction = evictOverLimit(Object.values(entities));
        if (eviction.evictedIds.length > 0) {
          for (const id of eviction.evictedIds) {
            delete entities[id];
          }
          stats.evicted += eviction.evictedIds.length;
        }
        return { entities, stats };
      });
    },

    applyObjectRemove(payload) {
      set((state) => {
        if (state.entities[payload.objectId] === undefined) {
          // Bilinmeyen remove (zaten yok) — stats sayacı şişmez.
          return {};
        }
        const entities = { ...state.entities };
        delete entities[payload.objectId];
        return {
          entities,
          stats: { ...state.stats, objectRemoves: state.stats.objectRemoves + 1 },
        };
      });
    },

    applyAvatarUpsert(payload, nowMs = Date.now()) {
      set((state) => {
        const entity: WorldEntity = {
          id: payload.avatarId,
          localId: payload.localId,
          regionHandle: null,
          kind: 'avatar',
          position: payload.position,
          rotation: payload.rotation,
          scale: { x: 1, y: 1, z: 1 },
          mesh: { type: 'placeholder-box', size: { x: 0.6, y: 1.8, z: 0.6 } },
          pcode: 'Avatar',
          shape: 'Fallback',
          parentIdLocal: 0,
          text: payload.name ?? null,
          animated: false,
          origin: 'opensim',
          updatedAtMs: nowMs,
        };
        return { entities: { ...state.entities, [entity.id]: entity } };
      });
    },

    applyAvatarTransform(payload, nowMs = Date.now()) {
      set((state) => {
        const existing = state.entities[payload.avatarId];
        if (existing === undefined) {
          // Upsert görülmeden transform geldi (olay sırası kopmuş) — yoksay;
          // upsert tam içerikli ilk olaydır (Faz 04 davranışı).
          return {};
        }
        const entity: WorldEntity = {
          ...existing,
          position: payload.position,
          rotation: payload.rotation,
          updatedAtMs: nowMs,
        };
        return { entities: { ...state.entities, [entity.id]: entity } };
      });
    },

    applyAvatarRemove(payload) {
      set((state) => {
        if (state.entities[payload.avatarId] === undefined) {
          return {};
        }
        const entities = { ...state.entities };
        delete entities[payload.avatarId];
        return { entities };
      });
    },

    applyEvent(event) {
      const store = get();
      switch (event.type) {
        case 'world.region.joined':
          store.applyRegionJoined(event.payload as RegionJoinedPayload);
          break;
        case 'world.object.upsert':
          store.applyObjectUpsert(event.payload as ObjectUpsertPayload);
          break;
        case 'world.object.remove':
          store.applyObjectRemove(event.payload as ObjectRemovePayload);
          break;
        case 'world.avatar.upsert':
          store.applyAvatarUpsert(event.payload as AvatarUpsertPayload);
          break;
        case 'world.avatar.transform':
          store.applyAvatarTransform(event.payload as AvatarTransformPayload);
          break;
        case 'world.avatar.remove':
          store.applyAvatarRemove(event.payload as AvatarRemovePayload);
          break;
        default:
          break;
      }
    },

    reset() {
      regionEpoch = -1; // Faz 12: yeni bağlantıda epoch takibi sıfırlanır
      set({ region: null, entities: {}, stats: emptyStats() });
    },
  }));
}

/** Uygulama genelinde tek örnek. */
export const useWorldStore = createWorldStore();
