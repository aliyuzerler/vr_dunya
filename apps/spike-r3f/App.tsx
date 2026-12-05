/**
 * FAZ 06 SPIKE — Aday A: @react-three/fiber (native) + expo-gl + three
 * (RENDERER_SPIKE_PLAN.md §1 Aday A).
 *
 * Sahne (aday B ile BİREBİR aynı içerik/yöntem — plan §2/§3):
 * - ışık (ambient + directional), arazi, 20 prim (4 kutu/8 küre/8 silindir),
 *   linkset_20_obj GLB, animasyonlu avatar GLB, isteğe bağlı stres sahnesi
 *   (~100 prim).
 * - Kamera: 20 sn periyot otomatik yörünge (deterministik senaryo).
 * - Ölçüm: 60 sn senaryo; useFrame kare zamanları → saniyelik FPS/ort/max
 *   kare süresi + özet; CSV konsola (adb logcat / Metro'da görünür).
 * - Dokunma: primitive'lere basınca seçim (three.js raycast — R3F yerleşik).
 *
 * NOT: Bu bir SPIKE uygulamasıdır; core uygulamaya bağımlılık YAYILMAZ.
 */

import { Canvas, useFrame, useLoader } from '@react-three/fiber/native';
import { useAssets } from 'use-assets';
import { Suspense, useEffect, useMemo, useRef, useState } from 'react';
import { GLTFLoader, type GLTF } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { AnimationMixer, PerspectiveCamera } from 'three';
import { Pressable, StyleSheet, Text, View } from 'react-native';

const GLB = {
  box: require('./assets/glb/box.glb'),
  sphere: require('./assets/glb/sphere.glb'),
  cylinder: require('./assets/glb/cylinder.glb'),
  linkset: require('./assets/glb/linkset_20_obj.glb'),
  terrain: require('./assets/glb/terrain.glb'),
  avatar: require('./assets/glb/avatar_placeholder_animated.glb'),
  stress: require('./assets/glb/scene_stress.glb'),
} as const;

const SCENARIO_SECONDS = 60;

function median(values: number[]): number {
  if (values.length === 0) {
    return 0;
  }
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor(sorted.length / 2)] ?? 0;
}

/** GLB yükleme: use-assets (suspense) + useLoader(GLTFLoader); animasyon opsiyonel. */
function GltfModel({
  source,
  position,
  animated = false,
  onSelected,
}: {
  source: number;
  position: [number, number, number];
  animated?: boolean;
  onSelected?: (name: string) => void;
}) {
  // use-assets suspense ile indirir; çözülmeden useLoader'a geçmez.
  // useLoader tek kaynak için de union tip döndürür — GLTF'ye daraltılır.
  const [assets] = useAssets([source]);
  const { scene, animations } = useLoader(GLTFLoader, assets[0]) as GLTF;
  const mixerRef = useRef<AnimationMixer | null>(null);

  // Mixer clone üzerinde kurulur (animasyon hedefleri ada göre bulunur).
  const object = useMemo(() => {
    const clone = scene.clone(true);
    clone.position.set(...position);
    if (animated && animations.length > 0) {
      const mixer = new AnimationMixer(clone);
      const clip = animations[0];
      if (clip) {
        mixer.clipAction(clip).play();
      }
      mixerRef.current = mixer;
    }
    return clone;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [scene, animations, animated, position]);

  useEffect(() => {
    return () => {
      mixerRef.current?.stopAllAction();
      mixerRef.current = null;
    };
  }, []);

  // R3F delta SANİYE cinsindendir.
  useFrame((_, deltaSeconds) => {
    mixerRef.current?.update(deltaSeconds);
  });

  return (
    <primitive
      object={object}
      onPointerDown={onSelected ? () => onSelected('model') : undefined}
    />
  );
}

/** Otomatik yörünge kamerası + kare zamanı örnekleyici. */
function OrbitCamera({ onFrame }: { onFrame: (deltaMs: number) => void }) {
  const cameraRef = useRef<PerspectiveCamera | null>(null);

  useFrame((state, deltaSeconds) => {
    onFrame(deltaSeconds * 1000);
    const camera = cameraRef.current ?? (state.camera as PerspectiveCamera);
    cameraRef.current = camera;
    const t = state.clock.elapsedTime;
    const radius = 18;
    camera.position.set(
      Math.cos((2 * Math.PI * t) / 20) * radius,
      8,
      Math.sin((2 * Math.PI * t) / 20) * radius,
    );
    camera.lookAt(0, 1.2, 0);
  });
  return null;
}

interface MetricsState {
  startedAt: number;
  secondStart: number;
  framesThisSecond: number;
  sumMsThisSecond: number;
  maxMsThisSecond: number;
  perSecondFps: number[];
}

function emptyMetrics(): MetricsState {
  return {
    startedAt: 0,
    secondStart: 0,
    framesThisSecond: 0,
    sumMsThisSecond: 0,
    maxMsThisSecond: 0,
    perSecondFps: [],
  };
}

export default function App() {
  const [selected, setSelected] = useState('—');
  const [stressEnabled, setStressEnabled] = useState(false);
  const [running, setRunning] = useState(false);
  const [summary, setSummary] = useState('');
  const metrics = useRef<MetricsState>(emptyMetrics());

  const onFrame = (deltaMs: number) => {
    if (!running) {
      return;
    }
    const m = metrics.current;
    const now = Date.now();
    if (m.startedAt === 0) {
      m.startedAt = now;
      m.secondStart = now;
    }
    m.framesThisSecond += 1;
    m.sumMsThisSecond += deltaMs;
    m.maxMsThisSecond = Math.max(m.maxMsThisSecond, deltaMs);

    if (now - m.secondStart >= 1000) {
      m.perSecondFps.push(m.framesThisSecond);
      const avg = m.sumMsThisSecond / Math.max(1, m.framesThisSecond);
      console.log(
        `csv,spike-r3f,sn${m.perSecondFps.length},fps=${m.framesThisSecond},avg_ms=${avg.toFixed(1)},max_ms=${m.maxMsThisSecond.toFixed(1)}`,
      );
      m.framesThisSecond = 0;
      m.sumMsThisSecond = 0;
      m.maxMsThisSecond = 0;
      m.secondStart = now;
    }
    if (now - m.startedAt >= SCENARIO_SECONDS * 1000) {
      const fpsValues = m.perSecondFps;
      const maxFps = fpsValues.length > 0 ? Math.max(...fpsValues) : 0;
      const minFps = fpsValues.length > 0 ? Math.min(...fpsValues) : 0;
      console.log(
        `summary,spike-r3f,seconds=${fpsValues.length},fps_median=${median(fpsValues)},fps_min=${minFps},fps_max=${maxFps}`,
      );
      setSummary(`Medyan FPS: ${median(fpsValues)} (${fpsValues.length} sn)`);
      setRunning(false);
      metrics.current = emptyMetrics();
    }
  };

  const startScenario = () => {
    metrics.current = emptyMetrics();
    setSummary('');
    setRunning(true);
  };

  return (
    <View style={S.root}>
      <Canvas style={S.canvas} shadows={false}>
        <OrbitCamera onFrame={onFrame} />
        <ambientLight intensity={0.6} />
        <directionalLight position={[5, 10, 7]} intensity={1.0} />
        <Suspense fallback={null}>
          <GltfModel source={GLB.terrain} position={[0, -0.2, 0]} />
          <GltfModel source={GLB.linkset} position={[0, 0, 0]} />
          <GltfModel
            source={GLB.avatar}
            position={[2.5, 0.2, 0]}
            animated
            onSelected={setSelected}
          />
          {/* 20 prim: 4 kutu + 8 küre + 8 silindir — halka üzerinde (aday B ile aynı yerleşim) */}
          {Array.from({ length: 20 }, (_, i) => {
            const angle = (2 * Math.PI * i) / 20;
            const radius = 8.5;
            const position: [number, number, number] = [
              Math.cos(angle) * radius,
              1.2,
              Math.sin(angle) * radius,
            ];
            const source = i < 4 ? GLB.box : i < 12 ? GLB.sphere : GLB.cylinder;
            return <GltfModel key={i} source={source} position={position} />;
          })}
          {stressEnabled ? <GltfModel source={GLB.stress} position={[0, 3, 0]} /> : null}
        </Suspense>
      </Canvas>

      <View style={S.hud} pointerEvents="box-none">
        <Text style={S.text}>spike-r3f (aday A) — seçili: {selected}</Text>
        <Text style={S.text}>
          {running ? `Ölçüm sürüyor… (${SCENARIO_SECONDS} sn)` : summary || 'Ölçüm bekleniyor'}
        </Text>
        <Pressable style={S.button} onPress={startScenario}>
          <Text style={S.buttonText}>Ölçümü başlat (60 sn)</Text>
        </Pressable>
        <Pressable style={S.button} onPress={() => setStressEnabled((v) => !v)}>
          <Text style={S.buttonText}>
            Stres sahnesi: {stressEnabled ? 'AÇIK' : 'KAPALI'} (~100 prim)
          </Text>
        </Pressable>
      </View>
    </View>
  );
}

// Basit HUD stilleri — spike kapsamında stil tekrarı bilinçli (izolasyon).
const S = StyleSheet.create({
  root: { flex: 1 },
  canvas: { flex: 1 },
  hud: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: 24,
    gap: 6,
    backgroundColor: 'rgba(0,0,0,0.55)',
    padding: 10,
    borderRadius: 10,
  },
  text: { color: '#fff', fontSize: 13 },
  button: { backgroundColor: '#3c87f7', borderRadius: 8, padding: 8, marginTop: 2 },
  buttonText: { color: '#fff', textAlign: 'center', fontSize: 13 },
});
