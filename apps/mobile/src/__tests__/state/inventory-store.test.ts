import type { EventEnvelope } from '@opensim-client/contracts';
import type { InventoryFolderPage } from '@/services/api/gateway-client';
import { GatewayApiError, GatewayOfflineError } from '@/services/api/gateway-client';
import { defaultServices } from '@/services';
import { useAuthStore } from '@/state/auth-store';
import { applyInventoryEvent, createInventoryStore } from '@/state/inventory-store';

/**
 * Envanter store testleri (Faz 10): REST lazy load + sayfa birleştirme +
 * breadcrumb yolu + inventory.changed bayatma. API istemcisi casuslanır
 * (etiketli test double — protokol test edilmez).
 */

const SESSION_ID = '447eee71-4f3b-4251-b033-71dfde1b1c46';
const ACCESS_TOKEN = 'test-access-token';

const ROOT_ID = 'd7a9e1f2-3333-4444-8555-666677778888';
const SUB_ID = 'c7a9e1f2-3333-4444-8555-666677778888';

function page(
  folderId: string | null,
  name: string,
  entries: Record<string, unknown>[],
  opts: { page?: number; totalEntries?: number; hasMore?: boolean } = {},
): InventoryFolderPage {
  return {
    folder: {
      folderId: folderId ?? ROOT_ID,
      name,
      parentId: null,
      descendentCount: entries.length,
      ownedBySession: true,
    },
    agentId: '11111111-1111-4111-8111-111111111111',
    page: opts.page ?? 1,
    pageSize: 50,
    totalEntries: opts.totalEntries ?? entries.length,
    hasMore: opts.hasMore ?? false,
    entries: entries as unknown as InventoryFolderPage['entries'],
  };
}

function folderEntry(id: string, name: string): Record<string, unknown> {
  return {
    id,
    kind: 'Folder',
    name,
    parentId: ROOT_ID,
    ownerId: '11111111-1111-4111-8111-111111111111',
    assetId: null,
    assetType: null,
    inventoryType: 'Folder',
    descendentCount: 2,
    permissions: null,
    assetFetchable: false,
  };
}

function itemEntry(id: string, name: string, own: boolean): Record<string, unknown> {
  return {
    id,
    kind: 'Item',
    name,
    parentId: ROOT_ID,
    ownerId: own ? '11111111-1111-4111-8111-111111111111' : '2d5f67b7-63e8-488f-9b06-3301e244345e',
    assetId: '9a9d2e3f-1111-4222-8333-555566667777',
    assetType: 'Texture',
    inventoryType: 'Texture',
    descendentCount: null,
    permissions: { canCopy: true, canModify: false, canTransfer: true },
    assetFetchable: own,
  };
}

describe('inventory store (Faz 10)', () => {
  beforeEach(() => {
    useAuthStore.setState({ status: 'loggedIn', accessToken: ACCESS_TOKEN });
  });

  afterEach(() => {
    jest.restoreAllMocks();
    useAuthStore.setState({ status: 'loggedOut', accessToken: null });
  });

  it('kök klasör yüklenir: (root) anahtarına sayfa yazılır', async () => {
    const store = createInventoryStore();
    const spy = jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValue(page(null, 'My Inventory', [folderEntry(SUB_ID, 'Kıyafetler')]));

    await store.getState().loadFolder(SESSION_ID);

    expect(spy).toHaveBeenCalledWith(ACCESS_TOKEN, SESSION_ID, { folderId: undefined, page: 1 });
    const root = store.getState().folders['(root)'];
    expect(root?.folderName).toBe('My Inventory');
    expect(root?.entries).toHaveLength(1);
    expect(root?.stale).toBe(false);
  });

  it('loadMore: sonraki sayfa aynı klasör önbelleğine BİRLEŞTİRİLİR', async () => {
    const store = createInventoryStore();
    const entries1 = [folderEntry(SUB_ID, 'Kıyafetler')];
    const entries2 = [itemEntry('8f8c1d2e-1111-4222-8333-444455556666', 'not', true)];
    const spy = jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValueOnce(
        page(null, 'My Inventory', entries1, { page: 1, totalEntries: 2, hasMore: true }),
      )
      .mockResolvedValueOnce(
        page(null, 'My Inventory', entries2, { page: 2, totalEntries: 2, hasMore: false }),
      );

    await store.getState().loadFolder(SESSION_ID);
    await store.getState().loadMore(SESSION_ID);

    const root = store.getState().folders['(root)'];
    expect(root?.entries).toHaveLength(2);
    expect(root?.hasMore).toBe(false);
    expect(root?.lastPage).toBe(2);
    expect(spy).toHaveBeenCalledTimes(2);
  });

  it('enterFolder/navigateBack: yol kurulur ve klasör anahtarıyla yüklenir', async () => {
    const store = createInventoryStore();
    const spy = jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValue(
        page(SUB_ID, 'Kıyafetler', [
          itemEntry('8f8c1d2e-1111-4222-8333-444455556666', 't-shirt', true),
        ]),
      );

    await store.getState().enterFolder(SESSION_ID, SUB_ID, 'Kıyafetler');

    expect(store.getState().path.at(-1)?.folderId).toBe(SUB_ID);
    expect(store.getState().folders[SUB_ID]?.folderName).toBe('Kıyafetler');

    spy.mockResolvedValue(page(null, 'My Inventory', [folderEntry(SUB_ID, 'Kıyafetler')]));
    await store.getState().navigateBack(SESSION_ID, null);

    expect(store.getState().path).toHaveLength(0);
  });

  it('markStale(folderId): yalnız ilgili klasör bayatlar; null tümünü bayatlar', async () => {
    const store = createInventoryStore();
    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValue(page(null, 'My Inventory', [folderEntry(SUB_ID, 'Kıyafetler')]));
    await store.getState().loadFolder(SESSION_ID);
    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockResolvedValue(page(SUB_ID, 'Kıyafetler', []));
    await store.getState().enterFolder(SESSION_ID, SUB_ID, 'Kıyafetler');

    store.getState().markStale(SUB_ID);
    expect(store.getState().folders[SUB_ID]?.stale).toBe(true);
    expect(store.getState().folders['(root)']?.stale).toBe(false);

    store.getState().markStale(null);
    expect(store.getState().folders[SUB_ID]?.stale).toBe(true);
    expect(store.getState().folders['(root)']?.stale).toBe(true);
  });

  it('applyInventoryEvent: folderId payload\u2019dan geçirilir; bozuk payload yoksayılır', () => {
    const seen: (string | null)[] = [];
    const fakeStore = {
      markStale(folderId: string | null) {
        seen.push(folderId);
      },
    };

    applyInventoryEvent(
      {
        eventId: 'e-1',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 'ses-1',
        type: 'inventory.changed',
        payload: {
          kind: 'ItemCreated',
          folderId: SUB_ID,
          itemId: '8f8c1d2e-1111-4222-8333-444455556666',
        },
      } as unknown as EventEnvelope,
      fakeStore,
    );
    applyInventoryEvent(
      {
        eventId: 'e-2',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 'ses-1',
        type: 'inventory.changed',
        payload: { kind: 'FolderChanged' },
      } as unknown as EventEnvelope,
      fakeStore,
    );
    applyInventoryEvent(
      {
        eventId: 'e-3',
        occurredAt: '2026-12-06T12:00:00Z',
        schemaVersion: 1,
        sessionId: 'ses-1',
        type: 'chat.message',
        payload: { from: 'x', message: 'm' },
      } as unknown as EventEnvelope,
      fakeStore,
    );

    expect(seen).toEqual([SUB_ID, null]);
  });

  it('hata kodları açık etiketlenir: FOLDER_NOT_FOUND / offline', async () => {
    const store = createInventoryStore();

    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockRejectedValue(
        new GatewayApiError('FOLDER_NOT_FOUND', 404, 'Klasör bilinmiyor.', 'corr'),
      );
    await store.getState().loadFolder(SESSION_ID);
    expect(store.getState().error).toBe('FOLDER_NOT_FOUND');

    jest
      .spyOn(defaultServices.api, 'getInventoryFolder')
      .mockRejectedValue(new GatewayOfflineError());
    await store.getState().loadFolder(SESSION_ID);
    expect(store.getState().error).toBe('offline');
  });

  it('giriş yoksa istek atılmaz (auth hatası açık)', async () => {
    useAuthStore.setState({ status: 'loggedOut', accessToken: null });
    const store = createInventoryStore();
    const spy = jest.spyOn(defaultServices.api, 'getInventoryFolder');

    await store.getState().loadFolder(SESSION_ID);

    expect(spy).not.toHaveBeenCalled();
    expect(store.getState().error).toBe('auth');
  });

  it('reset: klasörler, yol ve hata temizlenir', () => {
    const store = createInventoryStore();
    store.setState({ path: [{ folderId: SUB_ID, name: 'K' }], error: 'offline' });
    store.getState().reset();

    expect(store.getState().folders).toEqual({});
    expect(store.getState().path).toHaveLength(0);
    expect(store.getState().error).toBeNull();
  });
});
