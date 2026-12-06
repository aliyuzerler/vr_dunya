/**
 * Region 2D minimap — kuşbakışı, renderer'sız görünürlük (prompts/07 Görev 2).
 *
 * OpenSim ekseni: +X doğu (sağa), +Y kuzey (yukarı). Region boyutu
 * sizeX/sizeY metre; varlık konumu yüzdeye çevrilerek konumlanır.
 * Bu bileşen 3D renderer DEĞİLDİR: sahne verisinin canlı akışını görsel
 * doğrulayan ince bir katmandır (Faz 08 3D hattı IWorldRenderer ile gelir).
 */

import { StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { Spacing } from '@/constants/theme';
import type { WorldEntity } from '@/world/world-entity';

export interface RegionMinimapProps {
  readonly sizeX: number;
  readonly sizeY: number;
  readonly entities: readonly WorldEntity[];
  readonly maxDots?: number;
}

const DOT_SIZE = 5;

export function RegionMinimap({ sizeX, sizeY, entities, maxDots = 400 }: RegionMinimapProps) {
  const shown = entities.slice(0, maxDots);
  return (
    <View style={styles.wrap} testID="world-minimap">
      <View style={[styles.map, { aspectRatio: Math.max(sizeX, 1) / Math.max(sizeY, 1) }]}>
        {shown.map((entity) => {
          const leftPct = (entity.position.x / sizeX) * 100;
          const topPct = (1 - entity.position.y / sizeY) * 100; // kuzey yukarı
          return (
            <View
              key={entity.id}
              style={[
                styles.dot,
                entity.kind === 'avatar' ? styles.dotAvatar : styles.dotObject,
                {
                  left: `${Math.min(100, Math.max(0, leftPct))}%`,
                  top: `${Math.min(100, Math.max(0, topPct))}%`,
                },
              ]}
            />
          );
        })}
      </View>
      <View style={styles.axisRow}>
        <ThemedText type="small" themeColor="textSecondary">
          K = kuzey · D = doğu
        </ThemedText>
        {entities.length > maxDots ? (
          <ThemedText type="small" themeColor="textSecondary">
            +{entities.length - maxDots} varlık gösterilmiyor
          </ThemedText>
        ) : null}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: { gap: Spacing.half },
  map: {
    width: '100%',
    backgroundColor: '#E5E7EB',
    borderRadius: 8,
    minHeight: 160,
    overflow: 'hidden',
  },
  dot: {
    position: 'absolute',
    width: DOT_SIZE,
    height: DOT_SIZE,
    borderRadius: DOT_SIZE / 2,
    marginLeft: -DOT_SIZE / 2,
    marginTop: -DOT_SIZE / 2,
  },
  dotObject: { backgroundColor: '#0E7490' },
  dotAvatar: { backgroundColor: '#B45309' },
  axisRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
  },
});
