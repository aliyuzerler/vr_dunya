import { PrivacySafeLogger, redactSecrets, redactText, type LogSink } from '@/lib/logger';

describe('redactSecrets', () => {
  it('gizli anahtar adlı alanları maskeler, diğerlerini korur', () => {
    const input = {
      accessToken: 'gizli-deger',
      refreshToken: 'gizli-deger-2',
      username: 'ayse',
      nested: { password: 'parola', keep: 42 },
    };
    const result = redactSecrets(input) as Record<string, unknown>;
    expect(result.accessToken).toBe('[redacted]');
    expect(result.refreshToken).toBe('[redacted]');
    expect(result.username).toBe('ayse');
    const nested = result.nested as Record<string, unknown>;
    expect(nested.password).toBe('[redacted]');
    expect(nested.keep).toBe(42);
  });

  it('orijinal nesneyi değiştirmez (mutasyon yok)', () => {
    const input = { password: 'parola' };
    redactSecrets(input);
    expect(input.password).toBe('parola');
  });

  it('dizilerdeki elemanları tarar', () => {
    const result = redactSecrets([{ apiKey: 'x' }, 'temiz']) as unknown[];
    expect((result[0] as Record<string, unknown>).apiKey).toBe('[redacted]');
    expect(result[1]).toBe('temiz');
  });

  it('Bearer içeren metinleri maskeler', () => {
    const result = redactSecrets({
      header: 'Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.payload',
    }) as Record<string, unknown>;
    expect(result.header).toBe('Authorization: Bearer [redacted]');
  });

  it('ilkel değerleri olduğu gibi döndürür', () => {
    expect(redactSecrets(42)).toBe(42);
    expect(redactSecrets(null)).toBe(null);
    expect(redactSecrets(undefined)).toBe(undefined);
  });

  it('derin döngüsel referansları [deep] ile keser', () => {
    const a: Record<string, unknown> = {};
    a.self = a;
    const result = redactSecrets(a) as Record<string, unknown>;
    // İç içe kopya en fazla 6 seviye derinleşir, sonra [deep] ile kesilir.
    let current: unknown = result;
    let depth = 0;
    while (typeof current === 'object' && current !== null && depth < 20) {
      current = (current as Record<string, unknown>).self;
      depth += 1;
    }
    expect(current).toBe('[deep]');
    expect(depth).toBeLessThanOrEqual(7);
  });
});

describe('redactText', () => {
  it('Bearer token değerlerini maskeler', () => {
    expect(redactText('Bearer abc123.xyz')).toBe('Bearer [redacted]');
    expect(redactText('öncesinde Bearer tokendeğer sonra')).toBe(
      'öncesinde Bearer [redacted] sonra',
    );
  });

  it('Bearer olmayan metne dokunmaz', () => {
    expect(redactText('merhaba dünya')).toBe('merhaba dünya');
  });
});

describe('PrivacySafeLogger', () => {
  function makeSinkSpy() {
    const entries: { level: string; scope: string; message: string; data?: unknown }[] = [];
    const sink: LogSink = {
      write(level, scope, message, data) {
        entries.push({ level, scope, message, data });
      },
    };
    return { entries, sink };
  }

  it('seviye, kapsam, mesaj ve redakte edilmiş veriyi yazar', () => {
    const { entries, sink } = makeSinkSpy();
    const l = new PrivacySafeLogger(sink);
    l.warn('test', 'mesaj', { token: 'gizli', keep: 1 });
    expect(entries).toHaveLength(1);
    expect(entries[0]).toMatchObject({ level: 'warn', scope: 'test', message: 'mesaj' });
    expect((entries[0].data as Record<string, unknown>).token).toBe('[redacted]');
    expect((entries[0].data as Record<string, unknown>).keep).toBe(1);
  });

  it('veri verilmediğinde data alanı tanımsız kalır', () => {
    const { entries, sink } = makeSinkSpy();
    const l = new PrivacySafeLogger(sink);
    l.info('test', 'mesaj');
    expect(entries[0]?.data).toBeUndefined();
  });
});
