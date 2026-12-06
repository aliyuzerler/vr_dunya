import { Stack } from 'expo-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Pressable, ScrollView, StyleSheet, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { GatewayApiClient, GatewayApiError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';

/**
 * Mağaza ekranı (Faz 13 — prompts/13 Görev 4).
 *
 * Veri: React Query (sunucu state'i — docs/05 'React Query/TanStack').
 * Katalog + bakiye GET; satın alma mutation (yalnız sku + idempotencyKey —
 * FİYAT İSTEMCİDEN ASLA GÖNDERİLMEZ; sunucudan çözülür). Sandbox kredi
 * yükleme düğmesi AÇIK ETİKETLİ test/geliştirme işlevidir; üretimde uç kapalı
 * döner (PROVIDER_UNAVAILABLE — gerçek ödeme sağlayıcısı entegre değildir).
 */
function newIdempotencyKey(): string {
  return `p-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
}

export default function StoreScreen() {
  const accessToken = useAuthStore((state) => state.accessToken);
  const queryClient = useQueryClient();
  const enabled = accessToken !== null;
  const client = GatewayApiClient.fromEnv();

  const wallet = useQuery({
    queryKey: ['store-wallet', accessToken],
    queryFn: () => client.getWallet(accessToken!, 1, 5),
    enabled,
  });

  const catalog = useQuery({
    queryKey: ['store-catalog', accessToken],
    queryFn: () => client.getCatalog(accessToken!),
    enabled,
  });

  const purchase = useMutation({
    mutationFn: (sku: string) => client.purchase(accessToken!, sku, newIdempotencyKey()),
    onSuccess: () => {
      // Bakiye + sahiplik işaretleri bayatlar → yeniden çekilir.
      void queryClient.invalidateQueries({ queryKey: ['store-wallet'] });
      void queryClient.invalidateQueries({ queryKey: ['store-catalog'] });
    },
  });

  const topup = useMutation({
    mutationFn: () => client.sandboxTopup(accessToken!, 500, newIdempotencyKey()),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['store-wallet'] });
    },
  });

  if (!enabled) {
    return (
      <ScreenContainer>
        <Stack.Screen options={{ title: strings.store.title }} />
        <ThemedText type="subtitle">{strings.store.title}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary" testID="store-auth-required">
          {strings.store.authRequired}
        </ThemedText>
      </ScreenContainer>
    );
  }

  const purchaseError = purchase.error instanceof GatewayApiError ? purchase.error.code : null;

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.store.title }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.store.title}
      </ThemedText>

      {/* Bakiye kartı + sandbox kredi (test/geliştirme) */}
      <ThemedView type="backgroundElement" style={styles.card} testID="store-balance-card">
        <View style={styles.balanceRow}>
          <ThemedText type="small">{strings.store.balanceLabel}</ThemedText>
          <ThemedText type="smallBold" testID="store-balance">
            {wallet.data !== undefined
              ? strings.store.balanceValue(wallet.data.balance)
              : strings.store.loading}
          </ThemedText>
        </View>
        <View style={styles.buttonRow}>
          <Pressable
            accessibilityRole="button"
            style={styles.chip}
            onPress={() => {
              topup.mutate();
            }}
            disabled={topup.isPending}
            testID="store-sandbox-topup"
          >
            <ThemedText type="smallBold">{strings.store.topupButton}</ThemedText>
          </Pressable>
        </View>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.store.topupNote}
        </ThemedText>
      </ThemedView>

      {purchaseError !== null ? (
        <ThemedView type="backgroundSelected" style={styles.card} testID="store-purchase-error">
          <ThemedText type="smallBold">{strings.store.purchaseFailed(purchaseError)}</ThemedText>
        </ThemedView>
      ) : null}

      {/* Katalog */}
      {catalog.isPending ? (
        <ThemedText type="small" themeColor="textSecondary" testID="store-loading">
          {strings.store.loading}
        </ThemedText>
      ) : catalog.isError ? (
        <ThemedText type="small" themeColor="textSecondary" testID="store-error">
          {catalog.error instanceof GatewayApiError
            ? strings.store.purchaseFailed(catalog.error.code)
            : strings.store.offline}
        </ThemedText>
      ) : (
        <ScrollView contentContainerStyle={styles.list}>
          {catalog.data?.products.length === 0 ? (
            <ThemedText type="small" themeColor="textSecondary" testID="store-empty">
              {strings.store.empty}
            </ThemedText>
          ) : (
            catalog.data?.products.map((product) => (
              <ThemedView key={product.sku} type="backgroundElement" style={styles.card}>
                <View style={styles.productRow}>
                  <View style={styles.productInfo}>
                    <ThemedText type="smallBold" testID={`store-product-name-${product.sku}`}>
                      {product.name}
                    </ThemedText>
                    <ThemedText type="small" themeColor="textSecondary">
                      {strings.store.kindLabels[product.kind]} · {product.description}
                    </ThemedText>
                  </View>
                  <ThemedText type="smallBold" testID={`store-product-price-${product.sku}`}>
                    {strings.store.balanceValue(product.price)}
                  </ThemedText>
                </View>
                <View style={styles.buttonRow}>
                  {product.owned ? (
                    <ThemedText type="smallBold" testID={`store-owned-${product.sku}`}>
                      {strings.store.owned}
                    </ThemedText>
                  ) : (
                    <Pressable
                      accessibilityRole="button"
                      style={styles.chip}
                      onPress={() => {
                        purchase.mutate(product.sku);
                      }}
                      disabled={purchase.isPending}
                      testID={`store-buy-${product.sku}`}
                    >
                      <ThemedText type="smallBold">{strings.store.buy}</ThemedText>
                    </Pressable>
                  )}
                </View>
              </ThemedView>
            ))
          )}
        </ScrollView>
      )}
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.three,
  },
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.two,
  },
  balanceRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    marginBottom: Spacing.one,
  },
  productRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    gap: Spacing.two,
  },
  productInfo: {
    flex: 1,
    gap: Spacing.one,
  },
  buttonRow: {
    flexDirection: 'row',
    gap: Spacing.two,
    marginTop: Spacing.two,
  },
  chip: {
    borderRadius: 10,
    backgroundColor: '#212225',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
  },
  list: {
    paddingBottom: Spacing.four,
  },
});
