/**
 * FAZ 06 SPIKE — Aday B: react-native-filament + worklets
 * (RENDERER_SPIKE_PLAN.md §1 Aday B).
 *
 * Sahne (aday A ile BİREBİR aynı içerik — plan §2/§3): arazi, 20 prim,
 * linkset_20_obj GLB, animasyonlu avatar GLB, isteğe bağlı stres sahnesi.
 *
 * Bilinçli metodoloji farkları (raporda not edilir):
 * - Kamera yörüngesi 10 Hz React state güncellemesiyle sürer (filament
 *   <Camera> deklaratif prop alır; manipulator API'si spike kapsamı dışı);
 *   render maliyeti kare başına aynıdır, kamera akıcılığı daha düşük çözünürlüklü.
 * - Kare ölçümü FilamentView renderCallback worklet'ından gelir (frameInfo),
 *   sayaçlar SharedValue ile JS'e taşınır (worklet→JS köprüsü).
 * - Işık: DefaultLight (aday A'daki ambient+directional eşlemesi spike kapsamı dışı).
 *
 * NOT: Bu bir SPIKE uygulamasıdır; core uygulamaya bağımlılık YAYILMAZ.
 */

import { FilamentScene, FilamentView } from 'react-native-filament';
import {
  Animator,
  Camera,
  DefaultLight,
  Model,
} from 'react-native-filament';
import { useSharedValue } from 'react-native-worklets-core';
import { useEffect, useRef, useState } from 'react';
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
const ORBIT_PERIOD_S = 20;
const ORBIT_RADIUS = 18;
const CAMERA_HZ = 10; // kamera state güncelleme sıklığı (metodoloji notuna bak)

function median(values: number[]): number {
  if (values.length === 0) {
    return 0;
  }
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor(sorted.length / 2)] ?? 0;
}

/** 20 primin halka yerleşimi — aday A ile birebir aynı (plan §2). */
const PRIM_RING = Array.from({ length: 20 }, (_, i) => {
  const angle = (2 * Math.PI * i) / 20;
  const radius = 8.5;
  const source = i < 4 ? GLB.box : i < 12 ? GLB.sphere : GLB.cylinder;
  const position: [number, number, number] = [
    Math.cos(angle) * radius,
    1.2,
    Math.sin(angle) * radius,
  ];
  return { key: `prim-${String(i)}`, source, position };
});

export default function App() {
  return (
    <FilamentScene>
      <SpikeScene />
    </FilamentScene>
  );
}

function SpikeScene() {
  const [selected, setSelected] = useState('—');
  const [stressEnabled, setStressEnabled] = useState(false);
  const [running, setRunning] = useState(false);
  const [summary, setSummary] = useState('');

  // Kamera yörüngesi: 10 Hz state (t, aday A'daki 20 sn periyot ile aynı yol).
  const [cameraPos, setCameraPos] = useState<[number, number, number]>([18, 8, 0]);
  const orbitRef = useRef(0);

  // Kare ölçümü: worklet → SharedValue sayaçları; JS 1 sn'de bir okur.
  const frameStats = useSharedValue({ count: 0, sumMs: 0, maxMs: 0, lastTs: 0 });
  const scenario = useRef({
    startedAt: 0,
    lastCount: 0,
    perSecondFps: [] as number[],
  });

  useEffect(() => {
    const orbit = setInterval(() => {
      orbitRef.current += 1 / CAMERA_HZ;
      const t = orbitRef.current;
      setCameraPos([
        Math.cos((2 * Math.PI * t) / ORBIT_PERIOD_S) * ORBIT_RADIUS,
        8,
        Math.sin((2 * Math.PI * t) / ORBIT_PERIOD_S) * ORBIT_RADIUS,
      ]);
    }, Math.round(1000 / CAMERA_HZ));
    return () => {
      clearInterval(orbit);
    };
  }, []);

  useEffect(() => {
    if (!running) {
      return;
    }
    const poll = setInterval(() => {
      const s = frameStats.value;
      const fps = s.count - scenario.current.lastCount;
      scenario.current.lastCount = s.count;
      scenario.current.perSecondFps.push(fps);
      const avg = s.count > scenario.current.lastCount ? s.sumMs / Math.max(1, s.count) : 0;
      console.log(
        `csv,spike-filament,sn${scenario.current.perSecondFps.length},fps=${fps},avg_ms=${avg.toFixed(1)},max_ms=${s.maxMs.toFixed(1)}`,
      );
      const elapsed = (Date.now() - scenario.current.startedAt) / 1000;
      if (elapsed >= SCENARIO_SECONDS) {
        const fpsValues = scenario.current.perSecondFps;
        const maxFps = fpsValues.length > 0 ? Math.max(...fpsValues) : 0;
        const minFps = fpsValues.length > 0 ? Math.min(...fpsValues) : 0;
        console.log(
          `summary,spike-filament,seconds=${fpsValues.length},fps_median=${median(fpsValues)},fps_min=${minFps},fps_max=${maxFps}`,
        );
        setSummary(`Medyan FPS: ${median(fpsValues)} (${fpsValues.length} sn)`);
        setRunning(false);
      }
    }, 1000);
    return () => {
      clearInterval(poll);
    };
  }, [running, frameStats]);

  const startScenario = () => {
    frameStats.value = { count: 0, sumMs: 0, maxMs: 0, lastTs: 0 };
    scenario.current = { startedAt: Date.now(), lastCount: 0, perSecondFps: [] };
    setSummary('');
    setRunning(true);
  };

  return (
    <FilamentView
      style={S.canvas}
      renderCallback={(info) => {
        'worklet';
        const s = frameStats.value;
        const dtMs = s.lastTs === 0 ? 16.7 : (info.timestamp - s.lastTs) / 1_000_000;
        frameStats.value = {
          count: s.count + 1,
          sumMs: s.sumMs + dtMs,
          maxMs: Math.max(s.maxMs, dtMs),
          lastTs: info.timestamp,
        };
      }}
    >
      <Camera
        cameraPosition={cameraPos}
        cameraTarget={[0, 1.2, 0]}
        focalLengthInMillimeters={22}
      />
      <DefaultLight />
      <Model
        source={GLB.terrain}
        translate={[0, -0.2, 0]}
        onPress={() => setSelected('terrain')}
      />
      <Model
        source={GLB.linkset}
        translate={[0, 0, 0]}
        onPress={() => setSelected('linkset')}
      />
      <Model
        source={GLB.avatar}
        translate={[2.5, 0.2, 0]}
        onPress={() => setSelected('avatar')}
      >
        <Animator animationIndex={0} />
      </Model>
      {PRIM_RING.map((p) => (
        <Model
          key={p.key}
          source={p.source}
          translate={p.position}
          onPress={() => setSelected(p.key)}
        />
      ))}
      {stressEnabled ? (
        <Model
          source={GLB.stress}
          translate={[0, 3, 0]}
          onPress={() => setSelected('stress')}
        />
      ) : null}
      <View style={S.hud} pointerEvents="box-none">
        <Text style={S.text}>spike-filament (aday B) — seçili: {selected}</Text>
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
    </FilamentView>
  );
}

// Basit HUD stilleri — spike kapsamında stil tekrarı bilinçli (izolasyon).
const S = StyleSheet.create({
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
