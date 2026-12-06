import { cleanup, render, userEvent, waitFor } from '@testing-library/react-native';
import type { InventoryFolderPage } from '@/services/api/gateway-client';

import InventoryScreen from '@/app/inventory';
import { useAuthStore } from '@/state/auth-store';
import { defaultServices } from '@/services';
import { useConnectionStore } from '@/state/connection-store';
import { useInventoryStore } from '@/state/inventory-store';

/**
 * Envanter ekranı testleri (Faz 10): REST lazy load + klasör gezinme + sayfalama
 * düğmesi + hata etiketleri. API istemcisi casuslanır (etiketli test double);
 * store durumu render ÖNCESİ hazırlanır (React 19 + RTL v14 deseni — Faz 09 notu).
 */
const SESSION_ID = '447eee71-4f3b-4251-b033-71dfde1b1c46';
const ACCESS_TOKEN = 'test-token';
const ROOT_ID = 'd7a9e1f2-3333-4444-8555-666677778888';
const SUB_ID = 'c7a9e1f2-3333-4444-8555-666677778888';

function folderPage(
  name: string,
  entries: Record<string, unknown>[],
  opts: { hasMore?: boolean } = {},
): InventoryFolderPage {
  return {
    folder: {
      folderId: ROOT_ID,
      name,
      parentId: null,
      descendentCount: entries.length,
      ownedBySession: true,
    },
    agentId: '11111111-1111-4111-8111-111111111111',
    page: 1,
    pageSize: 50,
    totalEntries: entries.length,
    hasMore: opts.hasMore ?? false,
    entries: entries as unknown as InventoryFolderPage['entries'],
  };
}

function entry(
  kind: 'Folder' | 'Item',
  id: string,
  name: string,
  extra: Record<string, unknown> = {},
): Record<string, unknown> {
  return {
    id,
    kind,
    name,
    parentId: ROOT_ID,
    ownerId: '11111111-1111-4111-8111-111111111111',
    assetId: kind === 'Item' ? '9a9d2e3f-1111-4222-8333-555566667777' : null,
    assetType: kind === 'Item' ? 'Texture' : null,
    inventoryType: kind === 'Item' ? 'Texture' : 'Folder',
    descendentCount: kind === 'Folder' ? 2 : null,
    permissions: kind === 'Item' ? { canCopy: true, canModify: false, canTransfer: true } : null,
    assetFetchable: false,
    ...extra,
  };
}

function setActiveSession() {
  useConnectionStore.setState({
    status: 'connected',
    sessionStatus: 'Active',
    sessionId: SESSION_ID,
  });
  loginTestUser(ACCESS_TOKEN);
}

function loginTestUser(token: string | null) {
  useAuthStore.setState({ status: token === null ? 'loggedOut' : 'loggedIn', accessToken: token });
}

afterEach(() => {
  cleanup();
  jest.restoreAllMocks();
  useInventoryStore.getState().reset();
  useConnectionStore.setState({ status: 'disconnected', sessionStatus: null, sessionId: null });
  loginTestUser(null);
});

describe('InventoryScreen (Faz 10)', () => {
  it('aktif oturumda kök klasör yüklenir: klasör + öğe satırları görünür', async () => {
    setActiveSession();
    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValue(
        folderPage('My Inventory', [
          entry('Folder', SUB_ID, 'Kıyafetler'),
          entry('Item', '8f8c1d2e-1111-4222-8333-444455556666', 'not defteri'),
        ]),
      );

    const { getByTestId, getByText } = await render(<InventoryScreen />);

    await waitFor(() => {
      expect(getByTestId('inventory-list')).toBeTruthy();
    });
    expect(getByTestId(`inventory-folder-${SUB_ID.slice(0, 8)}`)).toBeTruthy();
    expect(getByTestId('inventory-item-8f8c1d2e')).toBeTruthy();
    expect(getByText('Kıyafetler', { exact: false })).toBeTruthy();
    expect(getByText('not defteri')).toBeTruthy();
  });

  it('klasöre girilir: breadcrumb kurulur, alt klasör isteği yollanır', async () => {
    setActiveSession();
    const spy = jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValueOnce(folderPage('My Inventory', [entry('Folder', SUB_ID, 'Kıyafetler')]))
      .mockResolvedValueOnce({
        ...folderPage('Kıyafetler', [
          entry('Item', '8f8c1d2e-1111-4222-8333-444455556666', 't-shirt'),
        ]),
        folder: {
          folderId: SUB_ID,
          name: 'Kıyafetler',
          parentId: ROOT_ID,
          descendentCount: 1,
          ownedBySession: true,
        },
      });

    const { getByTestId } = await render(<InventoryScreen />);
    await waitFor(() => {
      expect(getByTestId('inventory-list')).toBeTruthy();
    });

    await userEvent
      .setup({ delay: 0 })
      .press(getByTestId(`inventory-folder-${SUB_ID.slice(0, 8)}`));

    await waitFor(() => {
      expect(getByTestId('inventory-breadcrumb')).toBeTruthy();
    });
    expect(spy).toHaveBeenLastCalledWith(ACCESS_TOKEN, SESSION_ID, { folderId: SUB_ID, page: 1 });
  });

  it('hasMore varken Daha fazla düğmesi sonraki sayfayı ister', async () => {
    setActiveSession();
    const spy = jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValueOnce(
        folderPage('My Inventory', [entry('Item', '8f8c1d2e-1111-4222-8333-444455556666', 'a')], {
          hasMore: true,
        }),
      )
      .mockResolvedValueOnce(
        folderPage('My Inventory', [entry('Item', '2d5f67b7-1111-4222-8333-444455556666', 'b')], {
          hasMore: false,
        }),
      );

    const { getByTestId } = await render(<InventoryScreen />);
    const loadMore = await waitFor(() => getByTestId('inventory-load-more'));

    await userEvent.setup({ delay: 0 }).press(loadMore);

    await waitFor(() => {
      expect(spy).toHaveBeenLastCalledWith(ACCESS_TOKEN, SESSION_ID, {
        folderId: undefined,
        page: 2,
      });
    });
  });

  it('aktif oturum yokken ekran açık uyarı verir ve istek atılmaz (sahte veri yok)', async () => {
    const spy = jest.spyOn(defaultServices.api, 'getInventoryFolder');
    const { getByTestId } = await render(<InventoryScreen />);

    expect(getByTestId('inventory-unavailable')).toBeTruthy();
    expect(spy).not.toHaveBeenCalled();
    expect(getByTestId('inventory-empty')).toBeTruthy();
  });

  it('hata kodu açık etiketle gösterilir (INVENTORY_UNAVAILABLE)', async () => {
    setActiveSession();
    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockRejectedValue(
        new (
          jest.requireActual(
            '@/services/api/gateway-client',
          ) as typeof import('@/services/api/gateway-client')
        ).GatewayApiError('INVENTORY_UNAVAILABLE', 502, 'x', null),
      );

    const { getByTestId } = await render(<InventoryScreen />);

    await waitFor(() => {
      expect(getByTestId('inventory-error')).toBeTruthy();
    });
  });
});
