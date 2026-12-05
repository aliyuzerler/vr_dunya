/**
 * IWorldRenderer portu (prompts/06 Görev 5) — 3D motor soyutlaması.
 *
 * Adaptörler (Faz 06 spike adayları: three.js/R3F + expo-gl, Filament) bu
 * portu uygular; ekranlar ve dünya mantığı renderer API'si GÖRMEZ
 * (AGENTS.md §2.5 + prompts/06 yasağı: "Renderer API'sini bütün ekranlara
 * sızdırma").
 *
 * `initialize`'ın view parametresi bilinçli `unknown`: GL bağlamı/native view
 * renderer'a özeldir; port tüketiciye o ayrıntıyı sızmaz.
 */

import type { WorldCamera, WorldNodeId, WorldScene } from '@/world/world-entity';

/** Ölçüm dökümü — renderer'dan bağımsız biçim (RENDERER_SPIKE_PLAN.md §4). */
export interface WorldRendererStats {
  /** 60 sn senaryo medyanı; ölçüm yoksa null (tahmin yazılmaz). */
  readonly fpsMedian: number | null;
  readonly frameTimeP50Ms: number | null;
  readonly frameTimeP95Ms: number | null;
  readonly entityCount: number;
  /** Renderer bildiriyorsa draw call sayısı; bilmiyorsa null. */
  readonly drawCalls: number | null;
  readonly lastFrameAtMs: number | null;
}

export interface IWorldRenderer {
  /** Renderer'ı hedef yüzeye/bağlama bağlar (view: renderer'a özgü). */
  initialize(view: unknown): Promise<void>;

  /** Deklaratif sahne eşitlemesi: diffWorldScene çıktısını uygular. */
  applyScene(scene: WorldScene): void;

  /** Ekran koordinatından varlık seçimi (raycast/picking). Bulamazsa null. */
  pick(screenX: number, screenY: number): Promise<WorldNodeId | null>;

  /** Kamera güncellemesi (yumuşatma/interpolasyon adapter içinde). */
  setCamera(camera: WorldCamera): void;

  /** Kaynaklarını bırakır (GL bağlamı, GPU buffer'ları). */
  dispose(): void;

  /** İsteğe bağlı ölçüm dökümü (ölçüm desteklemiyorsa null alanlı değer). */
  getStats?(): WorldRendererStats;
}
