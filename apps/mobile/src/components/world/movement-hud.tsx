/**
 * Hareket HUD (Faz 08 — docs/05_UI_UX.md 'HUD sade': hareket kontrolü).
 *
 * Basılı tutma semantiği (docs/contracts/WEBSOCKET.md): düğmeye basılı
 * sürece bayrak true, bırakınca false; komutlar MovementController tick'i
 * ile rate-limit güvenli (≤10 komut/sn < gateway 30/sn limiti) gönderilir.
 *
 * Bu bileşen protokol bilmez: yalnız enjekte edilen `onCommand` (kind +
 * payload) çağırır — WS ayrıntısı worldConnection'da (AGENTS.md §4).
 */

import { useEffect, useRef, useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { strings } from '@/strings';
import {
  MovementController,
  type MovementFlag,
  type MovementTickCommand,
} from '@/world/movement-controller';

export interface MovementHudProps {
  /** Bağlı/aktif oturum yoksa true: düğmeler devre dışı, tick göndermez. */
  readonly disabled?: boolean;
  /** Test enjeksiyonu; gerçek kullanımda iç örnek. */
  readonly controller?: MovementController;
  /** Test enjeksiyonu; gerçek kullanımda worldConnection.sendCommand. */
  readonly onCommand?: (command: MovementTickCommand) => void;
  /** Tick aralığı (ms); testlerde kısaltılabilir. */
  readonly tickIntervalMs?: number;
}

const DIRECTIONS: readonly { flag: MovementFlag; label: string; testID: string }[] = [
  { flag: 'forward', label: strings.world.movement.forward, testID: 'hud-forward' },
  { flag: 'backward', label: strings.world.movement.backward, testID: 'hud-backward' },
  { flag: 'left', label: strings.world.movement.left, testID: 'hud-left' },
  { flag: 'right', label: strings.world.movement.right, testID: 'hud-right' },
  { flag: 'up', label: strings.world.movement.up, testID: 'hud-up' },
  { flag: 'down', label: strings.world.movement.down, testID: 'hud-down' },
];

const TOGGLES: readonly { flag: MovementFlag; label: string; testID: string }[] = [
  { flag: 'run', label: strings.world.movement.run, testID: 'hud-run' },
  { flag: 'fly', label: strings.world.movement.fly, testID: 'hud-fly' },
];

export function MovementHud({
  disabled = false,
  controller,
  onCommand,
  tickIntervalMs = 100,
}: MovementHudProps) {
  // Enjekte edilmezse bileşen ömrü boyunca tek örnek (useState initializer —
  // render sırasında ref OKUMAK yasak: react-hooks/refs).
  const [ownController] = useState(() => new MovementController());
  const ctrl = controller ?? ownController;
  // Komut gönderimi ref üzerinden: interval closure'u en son onCommand'ı kullanır.
  // (React kuralı: ref yalnız effect içinde yazılır — render sırasında değil.)
  const sendRef = useRef<((command: MovementTickCommand) => void) | null>(null);
  useEffect(() => {
    sendRef.current = onCommand ?? null;
  });

  useEffect(() => {
    // Tick döngüsü: değişen bayrakları komuta çevirir; devre dışıyken
    // komut üretilmez (girdi yok → tick null döner).
    const timer = setInterval(() => {
      if (disabled) {
        return;
      }
      const command = ctrl.tick(Date.now());
      if (command !== null) {
        sendRef.current?.(command);
      }
    }, tickIntervalMs);
    return () => {
      clearInterval(timer);
      // Ekran/bağlantı kapanışı: aktif bayrakları bırak, durdurma komutu git.
      const stop = ctrl.releaseAll();
      if (stop !== null) {
        sendRef.current?.(stop);
      }
    };
  }, [ctrl, disabled, tickIntervalMs]);

  const press = (flag: MovementFlag) => ({
    onPressIn: () => ctrl.setFlag(flag, true),
    onPressOut: () => ctrl.setFlag(flag, false),
  });

  const isToggleActive = (flag: MovementFlag) => ctrl.activeFlags().has(flag);

  return (
    <ThemedView type="backgroundElement" style={styles.card} testID="movement-hud">
      <ThemedText type="smallBold" style={styles.title}>
        {strings.world.movement.title}
      </ThemedText>
      <ThemedText type="small" themeColor="textSecondary" style={styles.hint}>
        {strings.world.movement.hint}
      </ThemedText>
      <View style={styles.dpad}>
        <Pressable
          accessibilityRole="button"
          accessibilityState={{ disabled, busy: isToggleActive('forward') }}
          disabled={disabled}
          style={({ pressed }) => [
            styles.pad,
            pressed || isToggleActive('forward') ? styles.padActive : null,
          ]}
          {...press('forward')}
          testID="hud-forward"
        >
          <ThemedText type="smallBold">▲ {strings.world.movement.forward}</ThemedText>
        </Pressable>
      </View>
      <View style={styles.midRow}>
        {DIRECTIONS.filter((d) => d.flag !== 'forward').map((d) => (
          <Pressable
            key={d.flag}
            accessibilityRole="button"
            accessibilityState={{ disabled, busy: isToggleActive(d.flag) }}
            disabled={disabled}
            style={({ pressed }) => [
              styles.pad,
              pressed || isToggleActive(d.flag) ? styles.padActive : null,
            ]}
            {...press(d.flag)}
            testID={d.testID}
          >
            <ThemedText type="smallBold">
              {d.flag === 'backward'
                ? '▼'
                : d.flag === 'left'
                  ? '◀'
                  : d.flag === 'right'
                    ? '▶'
                    : d.flag === 'up'
                      ? '⤒'
                      : '⤓'}{' '}
              {d.label}
            </ThemedText>
          </Pressable>
        ))}
      </View>
      <View style={styles.midRow}>
        {TOGGLES.map((t) => (
          <Pressable
            key={t.flag}
            accessibilityRole="button"
            accessibilityState={{ disabled, busy: isToggleActive(t.flag) }}
            disabled={disabled}
            onPress={() => ctrl.setFlag(t.flag, !isToggleActive(t.flag))}
            style={[styles.pad, isToggleActive(t.flag) ? styles.padActive : null]}
            testID={t.testID}
          >
            <ThemedText type="smallBold">{t.label}</ThemedText>
          </Pressable>
        ))}
      </View>
    </ThemedView>
  );
}

const styles = StyleSheet.create({
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  title: {
    marginBottom: Spacing.one,
  },
  hint: {
    marginBottom: Spacing.two,
  },
  dpad: {
    alignItems: 'center',
    marginBottom: Spacing.one,
  },
  midRow: {
    flexDirection: 'row',
    justifyContent: 'center',
    gap: Spacing.two,
    marginBottom: Spacing.one,
    flexWrap: 'wrap',
  },
  pad: {
    backgroundColor: '#212225',
    borderRadius: 10,
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two + Spacing.one,
    minWidth: 88,
    alignItems: 'center',
  },
  padActive: {
    backgroundColor: '#38BDF8',
  },
});
