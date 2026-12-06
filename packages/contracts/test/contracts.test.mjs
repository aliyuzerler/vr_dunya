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

test('session-state.schema.json: agentId alanı (Faz 08) — Active ile dolu, diğerinde null', () => {
  // Active oturumda gateway agent UUID'si gönderir
  const active = {
    eventId: 'f77c82a0-23ce-4991-91cf-c6275d4736a8',
    type: 'session.state',
    schemaVersion: 1,
    sessionId: '447eee71-4f3b-4251-b033-71dfde1b1c46',
    occurredAt: '2026-12-05T01:37:38.7722516+00:00',
    payload: {
      status: 'Active',
      reconnectState: 'None',
      agentId: '33333333-3333-4333-8333-333333333333',
    },
  };
  assert.equal(validateSessionState(active), true, JSON.stringify(validateSessionState.errors));

  // Grid'e bağlanmamış oturumda agentId null
  const inactive = {
    ...active,
    payload: { status: 'AwaitingGrid', reconnectState: 'Pending', agentId: null },
  };
  assert.equal(validateSessionState(inactive), true, JSON.stringify(validateSessionState.errors));

  // agentId string olmalı (sayı/nesne reddedilir)
  const invalidType = {
    ...active,
    payload: { status: 'Active', reconnectState: 'None', agentId: 42 },
  };
  assert.equal(validateSessionState(invalidType), false);
});

// ── Faz 04: normalleştirilmiş dünya olayları + komut sözleşmesi ──────────────

/** Olay şemasını allOf (envelope) ile derler ve geçerli/geçersiz örnek koşar. */
function testEventSchema(name, validPayload, invalidPayloads, expectValid = true) {
  const schema = loadSchema(join('events', name));
  const validate = ajv.compile(schema);

  test(`${name}: geçerli olay doğrulanır`, () => {
    const valid = {
      eventId: 'd1c2b3a4-1111-4222-8333-555566667777',
      type: schema.properties.type.const,
      schemaVersion: 1,
      sessionId: '447eee71-4f3b-4251-b033-71dfde1b1c46',
      occurredAt: '2026-12-05T12:00:00Z',
      payload: validPayload,
    };
    assert.equal(validate(valid), true, JSON.stringify(validate.errors));
  });

  for (const [label, payload] of Object.entries(invalidPayloads)) {
    test(`${name}: ${label} reddedilir`, () => {
      const invalid = {
        eventId: 'd1c2b3a4-1111-4222-8333-555566667777',
        type: schema.properties.type.const,
        schemaVersion: 1,
        sessionId: null,
        occurredAt: '2026-12-05T12:00:00Z',
        payload,
      };
      assert.equal(validate(invalid), false, `beklenen red gelmedi: ${label}`);
    });
  }
  return validate;
}

const vec3 = (x = 1, y = 2, z = 3) => ({ x, y, z });
const quat = () => ({ x: 0, y: 0, z: 0, w: 1 });

testEventSchema(
  'region-joined.schema.json',
  { name: 'TestDunya', handle: '1099511628032000', sizeX: 256, sizeY: 256, sizeZ: 256, epoch: 3 },
  {
    'eksi boyut': { name: 'X', handle: '1', sizeX: -256, sizeY: 256, sizeZ: 256 },
    'eksik alan': { name: 'X', handle: '1', sizeX: 256 },
    'negatif epoch': { name: 'X', handle: '1', sizeX: 256, sizeY: 256, epoch: -1 },
  },
);

testEventSchema(
  'chat-message.schema.json',
  {
    from: 'Test Bir',
    fromAgentId: '1d5f67b7-63e8-488f-9b06-3301e244345e',
    sourceType: 'Agent',
    chatType: 'Normal',
    audibleLevel: 'Fully',
    message: 'merhaba dunya',
    position: vec3(),
  },
  {
    'bilinmeyen sourceType': {
      from: 'x', fromAgentId: null, sourceType: 'Alien', chatType: 'Normal',
      audibleLevel: 'Fully', message: 'm', position: vec3(),
    },
    'null fromAgentId sisteme ozgu degil, izinli — bunun yerine bos mesaj reddi': {
      from: 'x', fromAgentId: null, sourceType: 'System', chatType: 'Normal',
      audibleLevel: 'Fully', message: '', position: vec3(),
    },
  },
);

testEventSchema(
  'avatar-upsert.schema.json',
  { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', localId: 123, name: null, position: vec3(), rotation: quat() },
  { 'gecersiz UUID': { avatarId: 'not-uuid', localId: 1, name: null, position: vec3(), rotation: quat() } },
);

testEventSchema(
  'avatar-transform.schema.json',
  { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', localId: 123, position: vec3(1.5, 2.5, 26.1), rotation: quat() },
  { 'eksik rotasyon': { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', localId: 1, position: vec3() } },
);

testEventSchema(
  'avatar-remove.schema.json',
  { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', localId: 123 },
  { 'negatif localId': { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', localId: -1 } },
);

testEventSchema(
  'object-upsert.schema.json',
  { objectId: 'c7a9e1f2-3333-4444-8555-666677778888', localId: 456, pcode: 'Prim', position: vec3(), rotation: quat(), scale: vec3(1, 1, 1), parentId: 0, text: null },
  {
    'bilinmeyen pcode': { objectId: 'c7a9e1f2-3333-4444-8555-666677778888', localId: 1, pcode: 'Sculpt', position: vec3(), rotation: quat(), scale: vec3(), parentId: 0 },
    'ek üst payload alani': { objectId: 'c7a9e1f2-3333-4444-8555-666677778888', localId: 1, pcode: 'Prim', position: vec3(), rotation: quat(), scale: vec3(), parentId: 0, ekstra: true },
  },
);

testEventSchema(
  'object-remove.schema.json',
  { objectId: 'c7a9e1f2-3333-4444-8555-666677778888', localId: 456 },
  { 'eksik localId': { objectId: 'c7a9e1f2-3333-4444-8555-666677778888' } },
);

testEventSchema(
  'system-notification.schema.json',
  { level: 'warning', code: 'GRID_DISCONNECTED', message: 'Grid bağlantısı koptu.' },
  { 'kucuk harf kod': { level: 'info', code: 'grid_disconnected', message: 'm' } },
);

const validateCommandRejected = testEventSchema(
  'command-rejected.schema.json',
  { commandId: 'e1f2a3b4-1111-4222-8333-666677778999', code: 'RATE_LIMITED', message: 'Çok fazla komut.' },
  { 'bilinmeyen kod': { commandId: 'e1f2a3b4-1111-4222-8333-666677778999', code: 'WHATEVER', message: 'm' } },
);

// ── Faz 12: teleport/region epoch şemaları ──────────────────────────────────
// (tek testEventSchema: Ajv şema örneği bir kez derlenir; Failed+errorCode valid örnek)

testEventSchema(
  'teleport-state.schema.json',
  { phase: 'Failed', message: 'The destination region is full', errorCode: 'DESTINATION_FULL' },
  {
    'bilinmeyen faz': { phase: 'Begun' },
    'bilinmeyen hata kodu': { phase: 'Failed', errorCode: 'MYSTERY' },
  },
);


testEventSchema(
  'inventory-changed.schema.json',
  { kind: 'Snapshot' },
  { 'bilinmeyen tur': { kind: 'Deleted' } },
);

// ── Faz 11: etkileşim/animasyon olayları ─────────────────────────────────────

testEventSchema(
  'world-avatar-animation.schema.json',
  { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', animations: ['wave', '8f8c1d2e-1111-4222-8333-444455556666'] },
  {
    'bos animations': { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', animations: [] },
    'gecersiz avatarId': { avatarId: 'not-uuid', animations: ['wave'] },
    'cok uzun animasyon': { avatarId: '1d5f67b7-63e8-488f-9b06-3301e244345e', animations: ['x'.repeat(65)] },
  },
);

testEventSchema(
  'world-object-dialog.schema.json',
  { channel: -1234567, message: 'Ödeme onayı?', objectName: 'Terminal', objectId: '9a9d2e3f-1111-4222-8333-555566667777', buttons: ['Evet', 'İptal'] },
  {
    'bos buton etiketi': { channel: 0, message: 'm', objectName: 'o', objectId: '9a9d2e3f-1111-4222-8333-555566667777', buttons: [''] },
    'eksik buttons': { channel: 0, message: 'm', objectName: 'o', objectId: '9a9d2e3f-1111-4222-8333-555566667777' },
    'gecersiz objectId': { channel: 0, message: 'm', objectName: 'o', objectId: 'nope', buttons: ['x'] },
  },
);

// ── Faz 09: arkadaşlık olayları + komutları ──────────────────────────────────

const friendId = '8f8c1d2e-1111-4222-8333-444455556666';
const imSession = '9a9d2e3f-1111-4222-8333-555566667777';

testEventSchema(
  'friends-snapshot.schema.json',
  { friends: [{ friendId, name: 'Dost Bir', online: true }, { friendId: '8f8c1d2e-2222-4222-8333-444455556666', name: null, online: false }] },
  {
    'gecersiz friendId': { friends: [{ friendId: 'not-uuid', name: null, online: false }] },
    'friends degil dizi': { friends: { friendId, name: null, online: false } },
    'online eksik': { friends: [{ friendId, name: null }] },
  },
);

testEventSchema(
  'friends-online.schema.json',
  { friendId, name: 'Dost Bir' },
  {
    'friendId eksik': { name: 'Dost Bir' },
    'name sayı': { friendId, name: 42 },
  },
);

testEventSchema(
  'friends-offline.schema.json',
  { friendId, name: null },
  { 'friendId uuid degil': { friendId: 'x', name: null } },
);

testEventSchema(
  'friends-offer.schema.json',
  { friendId, name: 'Dost Bir', imSessionId: imSession, message: 'arkadaş olalım mı?' },
  {
    'imSession eksik': { friendId, name: 'Dost Bir', message: null },
    'message sayı': { friendId, name: 'Dost Bir', imSessionId: imSession, message: 1 },
  },
);

testEventSchema(
  'friends-response.schema.json',
  { friendId, name: 'Dost Bir', accepted: true },
  {
    'accepted eksik': { friendId, name: 'Dost Bir' },
    'accepted string': { friendId, name: 'Dost Bir', accepted: 'evet' },
  },
);

testEventSchema(
  'friends-removed.schema.json',
  { friendId, name: null },
  { 'ek alan': { friendId, name: null, reason: 'x' } },
);

test('command-envelope: friends.offer agentId zorunlu, message opsiyonel', () => {
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.offer', payload: { agentId: friendId } }),
    true,
    JSON.stringify(validateCommand.errors),
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.offer', payload: { agentId: friendId, message: 'selam' } }),
    true,
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.offer', payload: {} }),
    false, // agentId eksik
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.offer', payload: { agentId: friendId, message: 'x'.repeat(256) } }),
    false, // sınır üstü
  );
});

test('command-envelope: friends.accept/decline friendId + imSessionId zorunlu', () => {
  for (const type of ['friends.accept', 'friends.decline']) {
    assert.equal(
      validateCommand({ ...validCommandBase, type, payload: { friendId, imSessionId: imSession } }),
      true,
      type + ': ' + JSON.stringify(validateCommand.errors),
    );
    assert.equal(
      validateCommand({ ...validCommandBase, type, payload: { friendId } }),
      false, // imSessionId eksik
    );
    // yabancı payload alanı reddedilir
    assert.equal(
      validateCommand({ ...validCommandBase, type, payload: { friendId, imSessionId: imSession, message: 'x' } }),
      false,
    );
  }
});

test('command-envelope: friends.remove friendId zorunlu', () => {
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.remove', payload: { friendId } }),
    true,
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'friends.remove', payload: {} }),
    false,
  );
});

// ── Komut zarfı (command-envelope) ──────────────────────────────────────────

const commandSchema = loadSchema(join('commands', 'command-envelope.schema.json'));
const validateCommand = ajv.compile(commandSchema);

const validCommandBase = {
  commandId: 'aabbccdd-1111-4222-8333-777788889900',
  schemaVersion: 1,
  sessionId: '447eee71-4f3b-4251-b033-71dfde1b1c46',
  sentAt: '2026-12-05T12:00:00Z',
};

test('command-envelope: avatar.move geçerli (bayraklar opsiyonel)', () => {
  const valid = { ...validCommandBase, type: 'avatar.move', payload: { forward: true, run: false } };
  assert.equal(validateCommand(valid), true, JSON.stringify(validateCommand.errors));
});

test('command-envelope: avatar.look yaw/pitch zorunlu ve aralıkta', () => {
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'avatar.look', payload: { yaw: -0.5, pitch: 0 } }),
    true,
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'avatar.look', payload: { yaw: 1.5, pitch: 0 } }),
    false, // aralık dışı
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'avatar.look', payload: { yaw: 0 } }),
    false, // pitch eksik
  );
});

test('command-envelope: chat.send message zorunlu, maxLength korunur', () => {
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'chat.send', payload: { message: 'merhaba' } }),
    true,
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'chat.send', payload: {} }),
    false, // message eksik
  );
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'chat.send', payload: { message: 'x'.repeat(1025) } }),
    false, // sınır üstü
  );
});

test('command-envelope: heartbeat bos payload ile gecerli', () => {
  assert.equal(
    validateCommand({ ...validCommandBase, type: 'heartbeat', payload: {} }),
    true,
  );
});

test('command-envelope: allowlist dışı komut reddedilir (teleport.request)', () => {
  const invalid = { ...validCommandBase, type: 'teleport.request', payload: { region: 'X' } };
  assert.equal(validateCommand(invalid), false);
  assert.ok(validateCommand.errors.some((e) => e.keyword === 'enum'));
});

test('command-envelope: tipe yabancı payload alanı reddedilir (if/then)', () => {
  // avatar.move payload'ında chat alanı olamaz (tür bazlı payload ayrımı)
  const invalid = { ...validCommandBase, type: 'avatar.move', payload: { forward: true, message: 'x' } };
  assert.equal(validateCommand(invalid), false);
});

test('command-envelope: sessionId UUID değilse reddedilir (SESSION_MISMATCH sunucu tarafında)', () => {
  const invalid = { ...validCommandBase, type: 'heartbeat', payload: {}, sessionId: 'kendi-oturumum-degil' };
  assert.equal(validateCommand(invalid), false);
});

test('command-rejected: gatewayin göndereceği red zarfı şemaya uyar', () => {
  // WS akışında gateway'in ürettiği olay (gateway CommandFlowTests ile uçtan uca doğrulanır)
  const valid = {
    eventId: '11223344-1111-4222-8333-99990000aaaa',
    type: 'command.rejected',
    schemaVersion: 1,
    sessionId: '447eee71-4f3b-4251-b033-71dfde1b1c46',
    occurredAt: '2026-12-05T12:00:00Z',
    payload: { commandId: 'aabbccdd-1111-4222-8333-777788889900', code: 'SESSION_MISMATCH', message: 'Oturum eşleşmiyor.' },
  };
  assert.equal(validateCommandRejected(valid), true, JSON.stringify(validateCommandRejected.errors));
});
