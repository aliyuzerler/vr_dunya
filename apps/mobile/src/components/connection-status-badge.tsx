import { StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { Spacing } from '@/constants/theme';
import { strings } from '@/strings';
import type { WorldConnectionStatus } from '@/services/ws/world-socket';

/**
 * Bağlantı durumu göstergesi (prompts/05 Görev 6).
 *
 * Erişilebilirlik (docs/05_UI_UX.md): renk TEK BAŞINA durum anlatmaz —
 * nokta + metin + (bağlanma sırasında) dönen gösterge birlikte kullanılır.
 */

const STATUS_CONFIG: Record<
  WorldConnectionStatus,
  { color: string; busy: boolean; label: string }
> = {
  disconnected: { color: '#9CA3AF', busy: false, label: strings.connection.disconnected },
  connecting: { color: '#3B82F6', busy: false, label: strings.connection.connecting },
  connected: { color: '#22C55E', busy: false, label: strings.connection.connected },
  reconnecting: { color: '#F59E0B', busy: false, label: strings.connection.reconnecting },
  failed: { color: '#EF4444', busy: false, label: strings.connection.failed },
};

export type ConnectionStatusBadgeProps = {
  status: WorldConnectionStatus;
  testID?: string;
};

export function ConnectionStatusBadge({ status, testID }: ConnectionStatusBadgeProps) {
  const config = STATUS_CONFIG[status];
  return (
    <View
      style={styles.container}
      testID={testID}
      accessibilityRole="text"
      accessibilityLabel={config.label}
    >
      <View
        style={[styles.dot, { backgroundColor: config.color }]}
        testID={`${testID ?? 'connection-status'}-dot`}
      />
      <ThemedText type="smallBold" style={styles.label}>
        {config.label}
      </ThemedText>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: Spacing.two,
  },
  dot: {
    width: 10,
    height: 10,
    borderRadius: 5,
  },
  label: {
    // ThemedText ile aynı satır yüksekliği
    lineHeight: 20,
  },
});
