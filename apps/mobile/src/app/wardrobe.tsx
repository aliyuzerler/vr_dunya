import { Stack } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { isValidOutfitName, isValidOutfitUrl, useWardrobeStore } from '@/state/wardrobe-store';
import { strings } from '@/strings';

/**
 * Dolap ekranı (Faz 10 — prompts/10 §6): UYGULAMA-YÖNETİMLİ GLB kıyafet
 * kombinleri. OpenSimulator envanteriyle EŞLEŞMEZ — ekranın en üstünde açık
 * etiket vardır (AGENTS.md §9 sahte başarı yok; tam appearance akışı ayrı faz,
 * uyumluluk matrisi PHASE-10.md §5).
 */
export default function WardrobeScreen() {
  const outfits = useWardrobeStore((state) => state.outfits);
  const lastNotice = useWardrobeStore((state) => state.lastNotice);

  const [nameDraft, setNameDraft] = useState('');
  const [urlDraft, setUrlDraft] = useState('');
  const nameValid = isValidOutfitName(nameDraft);
  const urlValid = isValidOutfitUrl(urlDraft);

  const add = () => {
    useWardrobeStore.getState().addOutfit(nameDraft, urlDraft);
    setNameDraft('');
    setUrlDraft('');
  };

  const noticeText =
    lastNotice === 'added'
      ? strings.wardrobe.notices.added
      : lastNotice === 'duplicate'
        ? strings.wardrobe.notices.duplicate
        : null;

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.wardrobe.title }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.wardrobe.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.card} testID="wardrobe-disclaimer">
        <ThemedText type="small" themeColor="textSecondary">
          {strings.wardrobe.disclaimer}
        </ThemedText>
      </ThemedView>

      {noticeText !== null ? (
        <ThemedText type="small" themeColor="textSecondary" testID="wardrobe-notice">
          {noticeText}
        </ThemedText>
      ) : null}

      {outfits.length === 0 ? (
        <ThemedView type="backgroundElement" style={styles.empty} testID="wardrobe-empty">
          <ThemedText type="smallBold">{strings.wardrobe.emptyTitle}</ThemedText>
          <ThemedText type="small" themeColor="textSecondary">
            {strings.wardrobe.emptyBody}
          </ThemedText>
        </ThemedView>
      ) : (
        <ThemedView type="backgroundElement" style={styles.listCard} testID="wardrobe-list">
          {outfits.map((outfit) => (
            <View
              key={outfit.id}
              style={styles.row}
              testID={`wardrobe-outfit-${outfit.id.slice(0, 8)}`}
            >
              <View style={styles.rowMain}>
                <ThemedText type="smallBold">{outfit.name}</ThemedText>
                <ThemedText type="small" themeColor="textSecondary" numberOfLines={1}>
                  {outfit.glbUrl}
                </ThemedText>
              </View>
              <Pressable
                accessibilityRole="button"
                onPress={() => useWardrobeStore.getState().removeOutfit(outfit.id)}
                style={styles.chip}
                testID={`wardrobe-remove-${outfit.id.slice(0, 8)}`}
              >
                <ThemedText type="small">{strings.wardrobe.remove}</ThemedText>
              </Pressable>
            </View>
          ))}
        </ThemedView>
      )}

      <ThemedView type="backgroundElement" style={styles.card} testID="wardrobe-add-form">
        <ThemedText type="smallBold" style={styles.cardTitle}>
          {strings.wardrobe.addTitle}
        </ThemedText>
        <TextInput
          style={styles.input}
          value={nameDraft}
          onChangeText={setNameDraft}
          placeholder={strings.wardrobe.nameLabel}
          placeholderTextColor="#9CA3AF"
          editable
          testID="wardrobe-name-input"
        />
        <TextInput
          style={styles.input}
          value={urlDraft}
          onChangeText={setUrlDraft}
          placeholder={strings.wardrobe.urlLabel}
          placeholderTextColor="#9CA3AF"
          autoCapitalize="none"
          autoCorrect={false}
          editable
          testID="wardrobe-url-input"
        />
        {!nameValid && nameDraft.length > 0 ? (
          <ThemedText type="small" themeColor="textSecondary">
            {strings.wardrobe.invalidName}
          </ThemedText>
        ) : null}
        {!urlValid && urlDraft.length > 0 ? (
          <ThemedText type="small" themeColor="textSecondary" testID="wardrobe-invalid-url">
            {strings.wardrobe.invalidUrl}
          </ThemedText>
        ) : null}
        <Pressable
          accessibilityRole="button"
          disabled={!nameValid || !urlValid}
          onPress={add}
          style={[styles.chip, styles.addChip, nameValid && urlValid ? styles.chipActive : null]}
          testID="wardrobe-add"
        >
          <ThemedText type="smallBold">{strings.wardrobe.add}</ThemedText>
        </Pressable>
      </ThemedView>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.two,
  },
  card: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  cardTitle: {
    marginBottom: Spacing.two,
  },
  listCard: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingVertical: Spacing.one,
    gap: Spacing.two,
  },
  rowMain: {
    flex: 1,
    gap: 2,
  },
  chip: {
    borderRadius: 10,
    paddingHorizontal: Spacing.two + Spacing.one,
    paddingVertical: Spacing.one,
    backgroundColor: '#212225',
    alignSelf: 'flex-start',
  },
  chipActive: {
    backgroundColor: '#38BDF8',
  },
  addChip: {
    marginTop: Spacing.two,
  },
  input: {
    borderRadius: 10,
    borderWidth: 1,
    borderColor: '#38BDF8',
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
    marginBottom: Spacing.two,
    color: '#FFFFFF',
    fontSize: 14,
    minHeight: 44,
  },
  empty: {
    borderRadius: 12,
    padding: Spacing.four,
    minHeight: 130,
    alignItems: 'center',
    justifyContent: 'center',
    gap: Spacing.two,
    marginBottom: Spacing.three,
  },
});
