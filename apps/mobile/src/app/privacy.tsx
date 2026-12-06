import { Link, Stack } from 'expo-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Switch, TextInput, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import type {
  DirectMessagePermission,
  FriendListVisibility,
  ModerationReasonCode,
} from '@opensim-client/contracts';
import { GatewayApiClient, GatewayApiError } from '@/services/api/gateway-client';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';

/**
 * Gizlilik ve Güvenlik ekranı (Faz 14 — prompts/14 Görev 1, 4, 5):
 * - Gizlilik ayarları: DM izni / çevrimiçi durum / arkadaş görünürlüğü /
 *   konum görünürlüğü (yalnız kullanıcının kendi ayarları);
 * - Engellenen kullanıcılar: kimlikle engelleme + listeden kaldırma;
 * - Şikâyet gönderme + şikâyet durumu (şeffaf takip);
 * - Verilerimi indir (KVKK/GDPR taşınabilirlik) + hesap silme talebi
 *   (7 gün bekleme süresiyle; vazgeçilebilir).
 */
export default function PrivacyScreen() {
  const accessToken = useAuthStore((state) => state.accessToken);
  const enabled = accessToken !== null;
  const client = GatewayApiClient.fromEnv();
  const queryClient = useQueryClient();

  const [blockInput, setBlockInput] = useState('');
  const [reportTarget, setReportTarget] = useState('');
  const [reason, setReason] = useState<ModerationReasonCode>('Harassment');
  const [description, setDescription] = useState('');
  const [notice, setNotice] = useState<string | null>(null);
  const [dmPermission, setDmPermission] = useState<DirectMessagePermission>('Friends');
  const [showOnline, setShowOnline] = useState(true);
  const [friendVisibility, setFriendVisibility] = useState<FriendListVisibility>('Friends');
  const [showLocation, setShowLocation] = useState(false);
  const [loaded, setLoaded] = useState(false);

  const settingsQuery = useQuery({
    queryKey: ['privacy-settings', accessToken],
    queryFn: async () => {
      const view = await client.getPrivacySettings(accessToken!);
      // Yerel formları ilk yüklemede doldur (kullanıcının mevcut ayarları).
      setDmPermission(view.allowDirectMessages);
      setShowOnline(view.showOnlineStatus);
      setFriendVisibility(view.friendListVisibility);
      setShowLocation(view.showLocation);
      setLoaded(true);
      return view;
    },
    enabled,
  });
  void settingsQuery; // sorgu yalnız state doldurmak için kullanılır (invalidate akışı)

  const blocks = useQuery({
    queryKey: ['privacy-blocks', accessToken],
    queryFn: () => client.getBlocks(accessToken!),
    enabled,
  });

  const reports = useQuery({
    queryKey: ['privacy-reports', accessToken],
    queryFn: () => client.getMyReports(accessToken!),
    enabled,
  });

  const saveSettings = useMutation({
    mutationFn: () =>
      client.updatePrivacySettings(accessToken!, {
        allowDirectMessages: dmPermission,
        showOnlineStatus: showOnline,
        friendListVisibility: friendVisibility,
        showLocation,
      }),
    onSuccess: () => {
      setNotice(strings.privacy.saved);
      void queryClient.invalidateQueries({ queryKey: ['privacy-settings'] });
    },
  });

  const block = useMutation({
    mutationFn: (userId: string) => client.blockUser(accessToken!, userId),
    onSuccess: () => {
      setBlockInput('');
      void queryClient.invalidateQueries({ queryKey: ['privacy-blocks'] });
    },
  });

  const unblock = useMutation({
    mutationFn: (userId: string) => client.unblockUser(accessToken!, userId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['privacy-blocks'] });
    },
  });

  const report = useMutation({
    mutationFn: () =>
      client.reportTarget(
        accessToken!,
        'User',
        null,
        reportTarget.trim(),
        reason,
        description.trim(),
      ),
    onSuccess: () => {
      setReportTarget('');
      setDescription('');
      setNotice(strings.privacy.reportSent);
      void queryClient.invalidateQueries({ queryKey: ['privacy-reports'] });
    },
  });

  const deleteAccount = useMutation({
    mutationFn: () => client.requestAccountDeletion(accessToken!),
    onSuccess: () => {
      setNotice(strings.privacy.deleteRequested);
    },
  });

  if (!enabled) {
    return (
      <ScreenContainer>
        <Stack.Screen options={{ title: strings.privacy.title }} />
        <ThemedText type="subtitle">{strings.privacy.title}</ThemedText>
        <ThemedText type="small" themeColor="textSecondary" testID="privacy-auth-required">
          {strings.privacy.authRequired}
        </ThemedText>
      </ScreenContainer>
    );
  }

  const errorText = (mutationError: unknown, fallback: string) =>
    mutationError instanceof GatewayApiError
      ? strings.privacy.deleteError(mutationError.code)
      : fallback;

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.privacy.title }} />
      <ScrollView contentContainerStyle={styles.content}>
        <ThemedText type="subtitle" style={styles.title}>
          {strings.privacy.title}
        </ThemedText>

        {notice !== null ? (
          <ThemedView type="backgroundSelected" style={styles.card} testID="privacy-notice">
            <ThemedText type="smallBold">{notice}</ThemedText>
          </ThemedView>
        ) : null}

        {/* Gizlilik ayarları */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.settingsSection}
        </ThemedText>
        {!loaded ? (
          <ThemedText type="small" themeColor="textSecondary" testID="privacy-loading">
            {strings.privacy.loading}
          </ThemedText>
        ) : (
          <ThemedView type="backgroundElement" style={styles.card}>
            <View style={styles.switchRow}>
              <ThemedText type="small">{strings.privacy.showOnline}</ThemedText>
              <Switch
                value={showOnline}
                onValueChange={setShowOnline}
                testID="privacy-switch-online"
              />
            </View>
            <View style={styles.switchRow}>
              <ThemedText type="small">{strings.privacy.showLocation}</ThemedText>
              <Switch
                value={showLocation}
                onValueChange={setShowLocation}
                testID="privacy-switch-location"
              />
            </View>
            <ThemedText type="small" style={styles.rowLabel}>
              {strings.privacy.dmPermission}
            </ThemedText>
            <View style={styles.optionRow}>
              {(['Everyone', 'Friends', 'None'] as const).map((option) => (
                <Pressable
                  key={option}
                  accessibilityRole="button"
                  style={[styles.chip, dmPermission === option && styles.chipActive]}
                  onPress={() => {
                    setDmPermission(option);
                  }}
                  testID={`privacy-dm-${option}`}
                >
                  <ThemedText type="smallBold">{strings.privacy.dmOptions[option]}</ThemedText>
                </Pressable>
              ))}
            </View>
            <ThemedText type="small" style={styles.rowLabel}>
              {strings.privacy.friendVisibility}
            </ThemedText>
            <View style={styles.optionRow}>
              {(['Everyone', 'Friends', 'Private'] as const).map((option) => (
                <Pressable
                  key={option}
                  accessibilityRole="button"
                  style={[styles.chip, friendVisibility === option && styles.chipActive]}
                  onPress={() => {
                    setFriendVisibility(option);
                  }}
                  testID={`privacy-friends-${option}`}
                >
                  <ThemedText type="smallBold">{strings.privacy.friendOptions[option]}</ThemedText>
                </Pressable>
              ))}
            </View>
            <View style={styles.buttonRow}>
              <Pressable
                accessibilityRole="button"
                style={styles.primaryChip}
                onPress={() => {
                  saveSettings.mutate();
                }}
                disabled={saveSettings.isPending}
                testID="privacy-save"
              >
                <ThemedText type="smallBold">{'Kaydet'}</ThemedText>
              </Pressable>
            </View>
          </ThemedView>
        )}

        {/* Engellenen kullanıcılar */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.blockedSection}
        </ThemedText>
        <ThemedView type="backgroundElement" style={styles.card}>
          {(blocks.data?.items.length ?? 0) === 0 ? (
            <ThemedText type="small" themeColor="textSecondary" testID="privacy-blocks-empty">
              {strings.privacy.blockedEmpty}
            </ThemedText>
          ) : (
            blocks.data?.items.map((entry) => (
              <View key={entry.appUserId} style={styles.switchRow}>
                <ThemedText type="small">{entry.appUserId.slice(0, 13)}…</ThemedText>
                <Pressable
                  accessibilityRole="button"
                  style={styles.chip}
                  onPress={() => {
                    unblock.mutate(entry.appUserId);
                  }}
                  testID={`privacy-unblock-${entry.appUserId}`}
                >
                  <ThemedText type="smallBold">{strings.privacy.unblock}</ThemedText>
                </Pressable>
              </View>
            ))
          )}
          <ThemedText type="small" style={styles.rowLabel}>
            {strings.privacy.blockLabel}
          </ThemedText>
          <TextInput
            value={blockInput}
            onChangeText={setBlockInput}
            placeholder={strings.privacy.blockPlaceholder}
            placeholderTextColor="#60646C"
            style={styles.input}
            testID="privacy-block-input"
            autoCapitalize="none"
            autoCorrect={false}
          />
          <View style={styles.buttonRow}>
            <Pressable
              accessibilityRole="button"
              style={styles.chip}
              onPress={() => {
                block.mutate(blockInput.trim());
              }}
              disabled={block.isPending || blockInput.trim().length === 0}
              testID="privacy-block-button"
            >
              <ThemedText type="smallBold">{strings.privacy.blockButton}</ThemedText>
            </Pressable>
          </View>
        </ThemedView>

        {/* Şikâyet gönderme */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.reportSection}
        </ThemedText>
        <ThemedView type="backgroundElement" style={styles.card}>
          <ThemedText type="small" style={styles.rowLabel}>
            {strings.privacy.reportTargetUser}
          </ThemedText>
          <TextInput
            value={reportTarget}
            onChangeText={setReportTarget}
            placeholder={strings.privacy.reportTargetPlaceholder}
            placeholderTextColor="#60646C"
            style={styles.input}
            testID="privacy-report-target"
            autoCapitalize="none"
            autoCorrect={false}
          />
          <ThemedText type="small" style={styles.rowLabel}>
            {strings.privacy.reportReason}
          </ThemedText>
          <View style={styles.optionRow}>
            {(Object.keys(strings.privacy.reasons) as ModerationReasonCode[]).map((code) => (
              <Pressable
                key={code}
                accessibilityRole="button"
                style={[styles.chip, reason === code && styles.chipActive]}
                onPress={() => {
                  setReason(code);
                }}
                testID={`privacy-reason-${code}`}
              >
                <ThemedText type="smallBold">{strings.privacy.reasons[code]}</ThemedText>
              </Pressable>
            ))}
          </View>
          <ThemedText type="small" style={styles.rowLabel}>
            {strings.privacy.reportDescription}
          </ThemedText>
          <TextInput
            value={description}
            onChangeText={setDescription}
            placeholder={strings.privacy.reportDescription}
            placeholderTextColor="#60646C"
            style={styles.input}
            testID="privacy-report-description"
            multiline
          />
          {report.isError ? (
            <ThemedText type="small" themeColor="textSecondary" testID="privacy-report-error">
              {errorText(report.error, strings.privacy.offline)}
            </ThemedText>
          ) : null}
          <View style={styles.buttonRow}>
            <Pressable
              accessibilityRole="button"
              style={styles.primaryChip}
              onPress={() => {
                report.mutate();
              }}
              disabled={report.isPending || reportTarget.trim().length === 0}
              testID="privacy-report-button"
            >
              <ThemedText type="smallBold">{strings.privacy.reportButton}</ThemedText>
            </Pressable>
          </View>
        </ThemedView>

        {/* Şikâyetlerim */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.reportsSection}
        </ThemedText>
        <ThemedView type="backgroundElement" style={styles.card}>
          {(reports.data?.items.length ?? 0) === 0 ? (
            <ThemedText type="small" themeColor="textSecondary" testID="privacy-reports-empty">
              {strings.privacy.reportsEmpty}
            </ThemedText>
          ) : (
            reports.data?.items.map((entry) => (
              <View key={entry.caseId} style={styles.switchRow}>
                <ThemedText type="small">
                  {strings.privacy.reasons[entry.reasonCode] ?? entry.reasonCode}
                </ThemedText>
                <ThemedText type="smallBold">
                  {strings.privacy.statusLabels[entry.status] ?? entry.status}
                </ThemedText>
              </View>
            ))
          )}
        </ThemedView>

        {/* Verilerim */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.exportSection}
        </ThemedText>
        <ThemedView type="backgroundElement" style={styles.card}>
          <View style={styles.buttonRow}>
            <Pressable
              accessibilityRole="button"
              style={styles.chip}
              onPress={() => {
                client
                  .exportAccount(accessToken!)
                  .then((exported) => {
                    setNotice(
                      `Dışa aktarma hazır: ${exported.blocks.length} engel, ${exported.reportsFiled.length} şikâyet.`,
                    );
                  })
                  .catch(() => {
                    setNotice(strings.privacy.offline);
                  });
              }}
              testID="privacy-export"
            >
              <ThemedText type="smallBold">{strings.privacy.exportButton}</ThemedText>
            </Pressable>
          </View>
        </ThemedView>

        {/* Hesap silme */}
        <ThemedText type="smallBold" style={styles.sectionTitle}>
          {strings.privacy.deleteSection}
        </ThemedText>
        <ThemedView type="backgroundElement" style={styles.card}>
          {deleteAccount.isError ? (
            <ThemedText type="small" themeColor="textSecondary" testID="privacy-delete-error">
              {errorText(deleteAccount.error, strings.privacy.offline)}
            </ThemedText>
          ) : null}
          <View style={styles.buttonRow}>
            <Pressable
              accessibilityRole="button"
              style={styles.dangerChip}
              onPress={() => {
                deleteAccount.mutate();
              }}
              disabled={deleteAccount.isPending}
              testID="privacy-delete"
            >
              <ThemedText type="smallBold">{strings.privacy.deleteButton}</ThemedText>
            </Pressable>
          </View>
        </ThemedView>

        <Link href="/settings" testID="privacy-back" style={styles.link}>
          <ThemedText type="smallBold">Ayarlara Dön</ThemedText>
        </Link>
      </ScrollView>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  content: { paddingBottom: Spacing.four },
  title: { marginBottom: Spacing.three },
  sectionTitle: { marginBottom: Spacing.two },
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.two,
    gap: Spacing.one,
  },
  switchRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    gap: Spacing.two,
  },
  rowLabel: { marginTop: Spacing.one },
  optionRow: { flexDirection: 'row', flexWrap: 'wrap', gap: Spacing.two },
  input: {
    borderRadius: 8,
    borderColor: '#2E3135',
    borderWidth: 1,
    padding: Spacing.two,
    color: '#ffffff',
  },
  buttonRow: { flexDirection: 'row', marginTop: Spacing.two, gap: Spacing.two },
  chip: {
    borderRadius: 10,
    backgroundColor: '#212225',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
  },
  chipActive: { backgroundColor: '#38BDF8' },
  primaryChip: {
    borderRadius: 10,
    backgroundColor: '#38BDF8',
    paddingHorizontal: Spacing.four,
    paddingVertical: Spacing.two,
  },
  dangerChip: {
    borderRadius: 10,
    backgroundColor: '#7F1D1D',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
  },
  link: { marginTop: Spacing.two, alignSelf: 'center' },
});
