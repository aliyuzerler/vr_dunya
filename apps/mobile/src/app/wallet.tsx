import { Link, Stack } from 'expo-router';
import { useQuery } from '@tanstack/react-query';
import { ScrollView, StyleSheet, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { GatewayApiClient, GatewayApiError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';

/**
 * Cüzdan ekranı (Faz 13): bakiye + işlem geçmişi (double-entry ledger'in
 * kullanıcı görünümü). Bakiye yazımı için istemcide UÇ YOKTUR — kredi yalnız
 * sandbox sağlayıcıdan (mağaza ekranındaki etiketli düğüm) gelir; üretimde
 * gerçek ödeme sağlayıcısı entegre edilene kadar kredi yüklenemez.
 */
export default function WalletScreen() {
  const accessToken = useAuthStore((state) => state.accessToken);
  const enabled = accessToken !== null;
  const client = GatewayApiClient.fromEnv();

  const wallet = useQuery({
    queryKey: ['store-wallet', accessToken],
    queryFn: () => client.getWallet(accessToken!, 1, 20),
    enabled,
  });

  if (!enabled) {
    return (
      <ScreenContainer>
        <Stack.Screen options={{ title: strings.store.walletTitle }} />
        <ThemedText type="subtitle">{strings.store.walletTitle}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary" testID="wallet-auth-required">
          {strings.store.authRequired}
        </ThemedText>
      </ScreenContainer>
    );
  }

  const items = wallet.data?.transactions.items ?? [];

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.store.walletTitle }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.store.walletTitle}
      </ThemedText>

      <ThemedView type="backgroundSelected" style={styles.balanceCard} testID="wallet-balance-card">
        <ThemedText type="small">{strings.store.balanceLabel}</ThemedText>
        <ThemedText type="title" testID="wallet-balance">
          {wallet.data !== undefined ? strings.store.balanceValue(wallet.data.balance) : '…'}
        </ThemedText>
      </ThemedView>

      <ThemedText type="smallBold" style={styles.sectionTitle}>
        {strings.store.txTitle}
      </ThemedText>

      {wallet.isPending ? (
        <ThemedText type="small" themeColor="textSecondary" testID="wallet-loading">
          {strings.store.loading}
        </ThemedText>
      ) : wallet.isError ? (
        <ThemedText type="small" themeColor="textSecondary" testID="wallet-error">
          {wallet.error instanceof GatewayApiError
            ? strings.store.purchaseFailed(wallet.error.code)
            : strings.store.offline}
        </ThemedText>
      ) : items.length === 0 ? (
        <ThemedText type="small" themeColor="textSecondary" testID="wallet-empty">
          {strings.store.txEmpty}
        </ThemedText>
      ) : (
        <ScrollView contentContainerStyle={styles.list}>
          {items.map((entry) => (
            <ThemedView key={entry.reference} type="backgroundElement" style={styles.txRow}>
              <View style={styles.txInfo}>
                <ThemedText type="smallBold">
                  {strings.store.txKindLabels[entry.kind] ?? entry.kind}
                </ThemedText>
                <ThemedText type="small" themeColor="textSecondary">
                  {entry.createdAt}
                </ThemedText>
              </View>
              <ThemedText
                type="smallBold"
                testID={`wallet-tx-amount-${entry.reference}`}
                themeColor={entry.kind === 'Purchase' ? 'textSecondary' : 'text'}
              >
                {strings.store.txAmount(entry.kind, entry.amount)}
              </ThemedText>
            </ThemedView>
          ))}
        </ScrollView>
      )}

      <Link href="/store" testID="wallet-open-store" style={styles.link}>
        <ThemedText type="smallBold">{strings.store.openStore}</ThemedText>
      </Link>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.three,
  },
  balanceCard: {
    borderRadius: 12,
    padding: Spacing.four,
    alignItems: 'center',
    gap: Spacing.one,
    marginBottom: Spacing.three,
  },
  sectionTitle: {
    marginBottom: Spacing.two,
  },
  txRow: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.two,
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
  },
  txInfo: {
    flex: 1,
    gap: Spacing.one,
  },
  list: {
    paddingBottom: Spacing.two,
  },
  link: {
    marginTop: Spacing.two,
    alignSelf: 'center',
  },
});
