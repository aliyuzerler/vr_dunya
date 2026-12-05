/**
 * Sözleşme doğrulama testleri — node:test + ajv.
 *
 * Amacı: TS tipleri ile JSON Schema dosyalarının aynı şekli tanımladığını
 * kanıtlamak ve şemaların geçerli/ geçersiz örnekleri doğru ayırt ettiğini
 * göstermek (prompts/01_MONOREPO_TEMELI.md 'Testler': Contract schema validation).
 *
 * Çalıştırma: npm test  (→ node --test test/)
 */
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
// Şemalar draft 2020-12 bildiriyor; ajv 8 için bu sürüm ayrı giriş noktasından yüklenir
const Ajv2020 = require('ajv/dist/2020').default;
const ajv = new Ajv2020({ strict: false, allErrors: true });

const here = dirname(fileURLToPath(import.meta.url));
const schemasDir = join(here, '..', 'schemas', 'v1');

/** @returns {any} */
function loadSchema(name) {
  return JSON.parse(readFileSync(join(schemasDir, name), 'utf8'));
}

const errorSchema = loadSchema('error.schema.json');
const eventEnvelopeSchema = loadSchema('event-envelope.schema.json');
const validateError = ajv.compile(errorSchema);
const validateEventEnvelope = ajv.compile(eventEnvelopeSchema);

test('error.schema.json: geçerli hata zarfı doğrulanır', () => {
  const valid = {
    schemaVersion: 1,
    code: 'INTERNAL_ERROR',
    message: 'Sunucuda beklenmeyen bir hata oluştu.',
    correlationId: 'b0f3e2c1-4d5a-4c6b-9d7e-8f1a2b3c4d5e',
    occurredAt: '2026-12-05T12:00:00.123Z',
    details: { hint: 'example' },
  };
  assert.equal(validateError(valid), true, JSON.stringify(validateError.errors));
});

test('error.schema.json: zorunlu alan eksikse reddedilir', () => {
  const invalid = { schemaVersion: 1, code: 'X', message: 'm' };
  assert.equal(validateError(invalid), false);
  assert.ok(validateError.errors.some((e) => e.keyword === 'required'));
});

test('error.schema.json: geçersiz code deseni reddedilir', () => {
  const invalid = {
    schemaVersion: 1,
    code: 'internal-error', // küçük harf ve tire izinli değil
    message: 'm',
    correlationId: 'abc',
    occurredAt: '2026-12-05T12:00:00Z',
  };
  assert.equal(validateError(invalid), false);
  assert.ok(validateError.errors.some((e) => e.keyword === 'pattern'));
});

test('error.schema.json: schemaVersion 1 dışındaki değer reddedilir', () => {
  const invalid = {
    schemaVersion: 2,
    code: 'X',
    message: 'm',
    correlationId: 'abc',
    occurredAt: '2026-12-05T12:00:00Z',
  };
  assert.equal(validateError(invalid), false);
  assert.ok(validateError.errors.some((e) => e.keyword === 'const'));
});

test('event-envelope.schema.json: geçerli olay zarfı doğrulanır', () => {
  const valid = {
    eventId: 'c1d2e3f4-1111-4222-8333-444455556666',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: '7f9c1a2b-3d4e-4f5a-b6c7-d8e9f0a1b2c3',
    occurredAt: '2026-12-05T12:00:00Z',
    payload: { state: 'connected' },
  };
  assert.equal(validateEventEnvelope(valid), true, JSON.stringify(validateEventEnvelope.errors));
});

test('event-envelope.schema.json: bozuk eventId reddedilir', () => {
  const invalid = {
    eventId: 'not-a-uuid',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: null,
    occurredAt: '2026-12-05T12:00:00Z',
    payload: {},
  };
  assert.equal(validateEventEnvelope(invalid), false);
  assert.ok(validateEventEnvelope.errors.some((e) => e.keyword === 'pattern'));
});

test('event-envelope.schema.json: payload zorunludur, ek üst alan izinli değildir', () => {
  const noPayload = {
    eventId: 'c1d2e3f4-1111-4222-8333-444455556666',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: null,
    occurredAt: '2026-12-05T12:00:00Z',
  };
  assert.equal(validateEventEnvelope(noPayload), false);

  const extraField = {
    ...noPayload,
    payload: {},
    unknownTopLevel: true,
  };
  assert.equal(validateEventEnvelope(extraField), false);
  assert.ok(validateEventEnvelope.errors.some((e) => e.keyword === 'additionalProperties'));
});

test('şemalar draft 2020-12 meta-şemasına derlenebilir (ajv strict dışı derleme başarılı)', () => {
  // compile yukarıda yapıldı; burada iki şemanın da fonksiyon ürettiğini doğruluyoruz
  assert.equal(typeof validateError, 'function');
  assert.equal(typeof validateEventEnvelope, 'function');
});

// ── session.state olayı (Faz 02) ────────────────────────────────────────────

const sessionStateSchema = loadSchema(join('events', 'session-state.schema.json'));
const validateSessionState = ajv.compile(sessionStateSchema);

test('session-state.schema.json: geçerli WS açılış olayı doğrulanır', () => {
  // Gateway'in WS açılışında gerçekten gönderdiği biçim (gateway WebSocketTests'te doğrulandı)
  const valid = {
    eventId: 'f77c82a0-23ce-4991-91cf-c6275d4736a8',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: '447eee71-4f3b-4251-b033-71dfde1b1c46',
    occurredAt: '2026-12-05T01:37:38.7722516+00:00',
    payload: { status: 'AwaitingGrid', reconnectState: 'Pending' },
  };
  assert.equal(validateSessionState(valid), true, JSON.stringify(validateSessionState.errors));
});

test('session-state.schema.json: geçersiz status değeri reddedilir', () => {
  const invalid = {
    eventId: 'f77c82a0-23ce-4991-91cf-c6275d4736a8',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: null,
    occurredAt: '2026-12-05T01:37:38Z',
    payload: { status: 'Connected', reconnectState: 'None' }, // enum dışı değer
  };
  assert.equal(validateSessionState(invalid), false);
});

test('session-state.schema.json: event-envelope sözleşmesini genişletir (allOf ref çözülür)', () => {
  // Yanlış zarf alanı (eventId UUID değil) allOf üzerinden reddedilmeli
  const invalidEnvelope = {
    eventId: 'not-uuid',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: null,
    occurredAt: '2026-12-05T01:37:38Z',
    payload: { status: 'Active', reconnectState: 'None' },
  };
  assert.equal(validateSessionState(invalidEnvelope), false);
});
