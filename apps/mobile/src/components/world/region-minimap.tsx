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
  /** KENDİ agent UUID'miz (session.state agentId) — işaretli gösterilir. */
  readonly selfAvatarId?: string | null;
}

const DOT_SIZE = 5;
const SELF_DOT_SIZE = 9;

export function RegionMinimap({
  sizeX,
  sizeY,
  entities,
  maxDots = 400,
  selfAvatarId = null,
}: RegionMinimapProps) {
  const shown = entities.slice(0, maxDots);
  return (
    <View style={styles.wrap} testID="world-minimap">
      <View style={[styles.map, { aspectRatio: Math.max(sizeX, 1) / Math.max(sizeY, 1) }]}>
        {shown.map((entity) => {
          const leftPct = (entity.position.x / sizeX) * 100;
          const topPct = (1 - entity.position.y / sizeY) * 100; // kuzey yukarı
          const isSelf = entity.kind === 'avatar' && entity.id === selfAvatarId;
          const size = isSelf ? SELF_DOT_SIZE : DOT_SIZE;
          return (
            <View
              key={entity.id}
              style={[
                styles.dot,
                entity.kind === 'avatar' ? styles.dotAvatar : styles.dotObject,
                isSelf ? styles.dotSelf : null,
                {
                  left: `${Math.min(100, Math.max(0, leftPct))}%`,
                  top: `${Math.min(100, Math.max(0, topPct))}%`,
                  width: size,
                  height: size,
                  borderRadius: size / 2,
                  marginLeft: -size / 2,
                  marginTop: -size / 2,
                },
              ]}
              testID={isSelf ? 'minimap-self' : undefined}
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
  dotSelf: {
    backgroundColor: '#38BDF8',
    borderColor: '#0C4A6E',
    borderWidth: 2,
  },
  axisRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
  },
});
