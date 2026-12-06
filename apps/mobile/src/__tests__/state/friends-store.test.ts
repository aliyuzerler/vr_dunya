import type { EventEnvelope } from '@opensim-client/contracts';

import { createFriendsStore, useFriendsStore } from '@/state/friends-store';

const FRIEND_ID = '8f8c1d2e-1111-4222-8333-444455556666';
const FRIEND_ID_2 = '8f8c1d2e-2222-4222-8333-444455556666';
const IM_SESSION = '9a9d2e3f-1111-4222-8333-555566667777';

/** friends.* zarfı üretici (test verisi — şema alanlarıyla). */
function friendsEnvelope(type: string, payload: Record<string, unknown>): EventEnvelope {
  return {
    eventId: 'ev-' + type + '-' + Math.random(),
    occurredAt: '2026-12-06T12:00:00Z',
    schemaVersion: 1,
    sessionId: 'ses-1',
    type: type as EventEnvelope['type'],
    payload,
  };
}

describe('friends store (Faz 09)', () => {
  it('friends.snapshot: liste tam görüntüyle değiştirilir', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.snapshot', {
        friends: [
          { friendId: FRIEND_ID, name: 'Dost Bir', online: true },
          { friendId: FRIEND_ID_2, name: null, online: false },
        ],
      }),
    );

    const friends = store.getState().friends;
    expect(Object.keys(friends)).toHaveLength(2);
    expect(friends[FRIEND_ID]).toEqual({ friendId: FRIEND_ID, name: 'Dost Bir', online: true });
    expect(friends[FRIEND_ID_2]?.online).toBe(false);
  });

  it('friends.snapshot: bozuk kayıtlar yoksayılır (geçersiz UUID)', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.snapshot', {
        friends: [
          { friendId: 'not-uuid', name: 'X', online: true },
          { friendId: FRIEND_ID, name: 'Dost Bir', online: true },
        ],
      }),
    );

    expect(Object.keys(store.getState().friends)).toEqual([FRIEND_ID]);
  });

  it('friends.online/offline: çevrim durumu güncellenir; bilinmeyen arkadaş eklenir', () => {
    const store = createFriendsStore();
    store
      .getState()
      .applyEvent(friendsEnvelope('friends.online', { friendId: FRIEND_ID, name: 'Dost Bir' }));

    expect(store.getState().friends[FRIEND_ID]?.online).toBe(true);

    store
      .getState()
      .applyEvent(friendsEnvelope('friends.offline', { friendId: FRIEND_ID, name: 'Dost Bir' }));
    expect(store.getState().friends[FRIEND_ID]?.online).toBe(false);
  });

  it('friends.online: isim null ise mevcut ad korunur', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.snapshot', {
        friends: [{ friendId: FRIEND_ID, name: 'Dost Bir', online: false }],
      }),
    );
    store
      .getState()
      .applyEvent(friendsEnvelope('friends.online', { friendId: FRIEND_ID, name: null }));

    expect(store.getState().friends[FRIEND_ID]?.name).toBe('Dost Bir');
  });

  it('friends.offer: bekleyen tekliflere eklenir; aynı imSessionId dedup', () => {
    const store = createFriendsStore();
    const offerPayload = {
      friendId: FRIEND_ID,
      name: 'Teklif Eden',
      imSessionId: IM_SESSION,
      message: 'selam',
    };
    store.getState().applyEvent(friendsEnvelope('friends.offer', offerPayload));
    store.getState().applyEvent(friendsEnvelope('friends.offer', offerPayload));

    expect(store.getState().offers).toHaveLength(1);
    expect(store.getState().offers[0].friendId).toBe(FRIEND_ID);
  });

  it('friends.response: bildirim üretilir; kabulde bilinmeyen arkadaş listeye girer', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.response', {
        friendId: FRIEND_ID,
        name: 'Dost Bir',
        accepted: true,
      }),
    );

    expect(store.getState().lastNotice).toContain('kabul etti');
    expect(store.getState().friends[FRIEND_ID]?.online).toBe(true);

    store
      .getState()
      .applyEvent(
        friendsEnvelope('friends.response', { friendId: FRIEND_ID_2, name: null, accepted: false }),
      );
    expect(store.getState().lastNotice).toContain('reddetti');
    expect(store.getState().friends[FRIEND_ID_2]).toBeUndefined();
  });

  it('friends.removed: listeden ve bekleyen tekliflerden düşürür', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.snapshot', {
        friends: [{ friendId: FRIEND_ID, name: 'Dost Bir', online: true }],
      }),
    );
    store.getState().applyEvent(
      friendsEnvelope('friends.offer', {
        friendId: FRIEND_ID,
        name: 'Dost Bir',
        imSessionId: IM_SESSION,
        message: null,
      }),
    );

    store
      .getState()
      .applyEvent(friendsEnvelope('friends.removed', { friendId: FRIEND_ID, name: null }));

    expect(store.getState().friends[FRIEND_ID]).toBeUndefined();
    expect(store.getState().offers).toHaveLength(0);
  });

  it('removeOffer: iyimser kaldırma (komut gönderimi sonrası)', () => {
    const store = createFriendsStore();
    store.getState().applyEvent(
      friendsEnvelope('friends.offer', {
        friendId: FRIEND_ID,
        name: null,
        imSessionId: IM_SESSION,
        message: null,
      }),
    );

    store.getState().removeOffer(IM_SESSION);
    expect(store.getState().offers).toHaveLength(0);
  });

  it('friends.* dışı olaylar ve bozuk UUID yoksayılır', () => {
    const store = createFriendsStore();
    store.getState().applyEvent({
      eventId: 'e-chat',
      occurredAt: '2026-12-06T12:00:00Z',
      schemaVersion: 1,
      sessionId: 'ses-1',
      type: 'chat.message',
      payload: { from: 'x', message: 'm' },
    } as unknown as EventEnvelope);
    store
      .getState()
      .applyEvent(friendsEnvelope('friends.online', { friendId: 'bozuk', name: null }));

    expect(store.getState().friends).toEqual({});
    expect(store.getState().offers).toHaveLength(0);
  });

  it('reset: liste/teklif/bildirim temizlenir (tekil örnek)', () => {
    useFriendsStore.getState().applyEvent(
      friendsEnvelope('friends.offer', {
        friendId: FRIEND_ID,
        name: null,
        imSessionId: IM_SESSION,
        message: null,
      }),
    );
    useFriendsStore.getState().reset();

    expect(useFriendsStore.getState().offers).toHaveLength(0);
    expect(useFriendsStore.getState().lastNotice).toBeNull();
  });
});
