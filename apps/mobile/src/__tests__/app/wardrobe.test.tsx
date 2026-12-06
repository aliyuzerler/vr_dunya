import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';

import WardrobeScreen from '@/app/wardrobe';
import { useWardrobeStore } from '@/state/wardrobe-store';
import { strings } from '@/strings';

/**
 * Dolap ekranı testleri (Faz 10): uygulama-yönetimli GLB kombinleri —
 * OpenSim envanteriyle eşleşme ETİKETLİDİR (disclaimer + boş durum).
 */
describe('WardrobeScreen (Faz 10)', () => {
  afterEach(() => {
    cleanup();
    useWardrobeStore.getState().reset();
  });

  it('disclaimer açık etiketlidir ve boş durum görünür (sahte kombin yok)', async () => {
    const { getByTestId, getByText } = await render(<WardrobeScreen />);

    expect(getByTestId('wardrobe-disclaimer')).toBeTruthy();
    expect(getByTestId('wardrobe-empty')).toBeTruthy();
    expect(getByText(strings.wardrobe.emptyTitle)).toBeTruthy();
  });

  it('geçerli girdiyle kombin eklenir: liste satırı görünür + notice', async () => {
    const { getByTestId, getByText } = await render(<WardrobeScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.type(getByTestId('wardrobe-name-input'), 'Gündüz kıyafeti');
    await user.type(getByTestId('wardrobe-url-input'), 'https://cdn.example.com/outfit1.glb');
    await user.press(getByTestId('wardrobe-add'));

    await waitFor(() => {
      expect(getByTestId('wardrobe-list')).toBeTruthy();
    });
    expect(getByText('Gündüz kıyafeti')).toBeTruthy();
    expect(getByTestId('wardrobe-notice')).toBeTruthy();
    expect(useWardrobeStore.getState().outfits).toHaveLength(1);
  });

  it('geçersiz URL: ekleme kapalı, ipucu görünür', async () => {
    const { getByTestId, queryByTestId } = await render(<WardrobeScreen />);
    const user = userEvent.setup({ delay: 0 });

    await user.type(getByTestId('wardrobe-name-input'), 'Kombin X');
    await user.type(getByTestId('wardrobe-url-input'), 'http://insecure.example.com/x.glb');

    expect(getByTestId('wardrobe-invalid-url')).toBeTruthy();
    await user.press(getByTestId('wardrobe-add'));
    expect(useWardrobeStore.getState().outfits).toHaveLength(0);
    expect(queryByTestId('wardrobe-list')).toBeNull();
  });

  it('kombin kaldırma: listeden düşer', async () => {
    useWardrobeStore.getState().addOutfit('Kombin Y', 'https://cdn.example.com/y.glb');
    const outfitId = useWardrobeStore.getState().outfits[0].id;
    const { getByTestId } = await render(<WardrobeScreen />);

    expect(getByTestId('wardrobe-list')).toBeTruthy();
    await userEvent
      .setup({ delay: 0 })
      .press(getByTestId(`wardrobe-remove-${outfitId.slice(0, 8)}`));

    await waitFor(() => {
      expect(useWardrobeStore.getState().outfits).toHaveLength(0);
    });
  });
});
