import { PrivacySafeLogger, type LogSink } from '@/lib/logger';
import {
  WorldSocket,
  type SocketFactory,
  type SocketLike,
  type WorldConnectionStatus,
} from '@/services/ws/world-socket';

/**
 * WorldSocket taşıma durum makinesi testleri — kontrollü sahte socket +
 * sahte zamanlayıcılar.
 * Kapsam: durum geçişleri, heartbeat (sessionId bilinmeden gönderilmez),
 * bozuk mesajlar, yeniden bağlanma geri çekilmesi, deneme sınırı → failed,
 * kullanıcı kapatması → yeniden bağlanma yok.
 */

// expo-crypto: jest-expo taklidi UUID üretmez → deterministik UUID döndür.
jest.mock('expo-crypto', () => ({
  randomUUID: () => 'aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee',
}));

class FakeSocket implements SocketLike {
  sent: string[] = [];
  closedWith: { code?: number; reason?: string } | null = null;
  onopen: (() => void) | null = null;
  onmessage: ((event: { data: unknown }) => void) | null = null;
  onclose: ((event: { code?: number; reason?: string }) => void) | null = null;
  onerror: ((event: unknown) => void) | null = null;

  send(data: string): void {
    this.sent.push(data);
  }

  close(code?: number, reason?: string): void {
    this.closedWith = { code, reason };
    this.onclose?.({ code, reason });
  }

  // Test tetikleyicileri
  open(): void {
    this.onopen?.();
  }

  message(raw: unknown): void {
    this.onmessage?.({ data: raw });
  }

  drop(code = 1006): void {
    this.onclose?.({ code });
  }
}

const silentLogger = new PrivacySafeLogger({ write() {} } satisfies LogSink);

function makeSocket() {
  const sockets: FakeSocket[] = [];
  const factory: SocketFactory = () => {
    const socket = new FakeSocket();
    sockets.push(socket);
    return socket;
  };
  return { sockets, factory };
}

function makeSocketUnderTest(
  overrides: Partial<ConstructorParameters<typeof WorldSocket>[0]> = {},
) {
  const { sockets, factory } = makeSocket();
  const statuses: WorldConnectionStatus[] = [];
  const events: { type: string; sessionId: string | null }[] = [];
  const socket = new WorldSocket(
    { url: 'ws://gateway.test/ws', token: 'tok-1', socketFactory: factory, ...overrides },
    {
      onStatusChange: (status) => {
        statuses.push(status);
      },
      onEvent: (event) => {
        events.push({ type: event.type, sessionId: event.sessionId });
      },
    },
  );
  return { socket, sockets, statuses, events, factory };
}

const SESSION_STATE_ACTIVE = JSON.stringify({
  eventId: 'b8d9e6f0-1111-4222-8333-000000000001',
  type: 'session.state',
  schemaVersion: 1,
  sessionId: '5b5d7d7f-2222-4333-8444-000000000002',
  occurredAt: '2026-12-05T00:00:00Z',
  payload: { status: 'Active', reconnectState: 'None' },
});

describe('WorldSocket', () => {
  beforeEach(() => {
    jest.useFakeTimers();
  });

  afterEach(() => {
    jest.useRealTimers();
    jest.clearAllMocks();
  });

  it('connect → connecting; açılış → connected; olay akışı iletir', () => {
    const t = makeSocketUnderTest({ logger: silentLogger });
    t.socket.connect();
    expect(t.statuses).toEqual(['connecting']);
    expect(t.socket.getStatus()).toBe('connecting');

    t.sockets[0]?.open();
    expect(t.statuses).toEqual(['connecting', 'connected']);

    t.sockets[0]?.message(SESSION_STATE_ACTIVE);
    expect(t.events).toEqual([
      { type: 'session.state', sessionId: '5b5d7d7f-2222-4333-8444-000000000002' },
    ]);
    expect(t.socket.getSessionId()).toBe('5b5d7d7f-2222-4333-8444-000000000002');
  });

  it('sessionId bilindikten sonra heartbeat komutu periyodik gönderilir', () => {
    const t = makeSocketUnderTest({ logger: silentLogger, heartbeatIntervalMs: 30_000 });
    t.socket.connect();
    t.sockets[0]?.open();
    t.sockets[0]?.message(SESSION_STATE_ACTIVE);

    const active = t.sockets[0];
    if (active === undefined) {
      throw new Error('socket yok');
    }
    active.sent = [];
    jest.advanceTimersByTime(30_000);

    expect(active.sent).toHaveLength(1);
    const command = JSON.parse(active.sent[0] ?? '{}');
    expect(command).toMatchObject({
      // jest-expo taklidinde deterministik UUID (bkz. jest.mock üstte)
      commandId: 'aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee',
      type: 'heartbeat',
      schemaVersion: 1,
      sessionId: '5b5d7d7f-2222-4333-8444-000000000002',
    });
  });

  it('sessionId bilinmeden heartbeat GÖNDERİLMEZ (SESSION_MISMATCH önlenir)', () => {
    const t = makeSocketUnderTest({ logger: silentLogger, heartbeatIntervalMs: 30_000 });
    t.socket.connect();
    t.sockets[0]?.open();

    jest.advanceTimersByTime(90_000);
    expect(t.sockets[0]?.sent).toHaveLength(0);
  });

  it('bozuk JSON ve zarf olmayan mesajlar yok sayılır (çökme yok)', () => {
    const t = makeSocketUnderTest({ logger: silentLogger });
    t.socket.connect();
    t.sockets[0]?.open();

    expect(() => {
      t.sockets[0]?.message('{bozuk');
      t.sockets[0]?.message('123');
      t.sockets[0]?.message(JSON.stringify({ foo: 1 }));
      t.sockets[0]?.message(undefined);
    }).not.toThrow();
    expect(t.events).toHaveLength(0);
    expect(t.socket.getStatus()).toBe('connected');
  });

  it('sunucu kopuşunda geri çekilmeli yeniden bağlanma planlanır', () => {
    const t = makeSocketUnderTest({ logger: silentLogger, reconnectBaseDelayMs: 1_000 });
    t.socket.connect();
    t.sockets[0]?.open();
    t.sockets[0]?.drop(1006);

    expect(t.socket.getStatus()).toBe('reconnecting');
    expect(t.sockets).toHaveLength(1);

    jest.advanceTimersByTime(1_000);
    expect(t.sockets).toHaveLength(2);
    expect(t.socket.getStatus()).toBe('reconnecting');

    t.sockets[1]?.open();
    expect(t.socket.getStatus()).toBe('connected');
    // Başarılı yeniden bağlanma deneme sayacını sıfırlar
    t.sockets[1]?.drop(1006);
    jest.advanceTimersByTime(1_000);
    expect(t.sockets).toHaveLength(3);
  });

  it('deneme sınırı aşılınca failed olur', () => {
    const t = makeSocketUnderTest({
      logger: silentLogger,
      reconnectBaseDelayMs: 1_000,
      reconnectMaxAttempts: 2,
    });
    t.socket.connect();
    t.sockets[0]?.open();

    t.sockets[0]?.drop();
    jest.advanceTimersByTime(1_000); // 1. deneme
    t.sockets[1]?.drop();
    jest.advanceTimersByTime(2_000); // 2. deneme
    t.sockets[2]?.drop();

    expect(t.socket.getStatus()).toBe('failed');
    expect(t.sockets).toHaveLength(3);
  });

  it('kullanıcı kapatmasında yeniden bağlanma PLANLANMAZ', () => {
    const t = makeSocketUnderTest({ logger: silentLogger, reconnectBaseDelayMs: 1_000 });
    t.socket.connect();
    t.sockets[0]?.open();

    t.socket.close();

    expect(t.socket.getStatus()).toBe('disconnected');
    expect(t.sockets[0]?.closedWith).toMatchObject({ code: 1000, reason: 'client-close' });

    jest.advanceTimersByTime(60_000);
    expect(t.sockets).toHaveLength(1);
  });

  it('connect zaten bağlanırken/hazırken no-op işlem yapar', () => {
    const t = makeSocketUnderTest({ logger: silentLogger });
    t.socket.connect();
    t.socket.connect();
    expect(t.sockets).toHaveLength(1);
    expect(t.statuses).toEqual(['connecting']);
  });

  it('failed durumundan kullanıcı yeniden bağlanmayı deneyebilir', () => {
    const t = makeSocketUnderTest({
      logger: silentLogger,
      reconnectBaseDelayMs: 1_000,
      reconnectMaxAttempts: 0,
    });
    t.socket.connect();
    t.sockets[0]?.open();
    t.sockets[0]?.drop();

    expect(t.socket.getStatus()).toBe('failed');

    t.socket.connect();
    expect(t.socket.getStatus()).toBe('connecting');
  });
});
