#!/usr/bin/env python3
"""Faz 04 sözleşme şemalarını üretir (packages/contracts/schemas/v1).

Kaynak: prompts/04_WEBSOCKET_EVENT_BRIDGE.md Görev 1-2, 8 + docs/02_MIMARI.md.
Her olay şeması event-envelope sözleşmesini allOf ile genişletir (session-state
örneğindeki desen). Uygulama durumu (gerçek/şema-only) şema description'ında
VE docs/contracts/WEBSOCKET.md'de tutulur — sahte olay üretimi yapılmaz.
"""
import json
import os

BASE = "/home/z/my-project/packages/contracts/schemas/v1"
EVENTS = os.path.join(BASE, "events")
COMMANDS = os.path.join(BASE, "commands")
os.makedirs(COMMANDS, exist_ok=True)

ENVELOP_REF = {"$ref": "../event-envelope.schema.json"}
EVENT_ENVELOP_REF = {"$ref": "../../event-envelope.schema.json"}

VECTOR3 = {
    "type": "object",
    "additionalProperties": False,
    "required": ["x", "y", "z"],
    "properties": {
        "x": {"type": "number"},
        "y": {"type": "number"},
        "z": {"type": "number"},
    },
}

QUATERNION = {
    "type": "object",
    "additionalProperties": False,
    "required": ["x", "y", "z", "w"],
    "properties": {
        "x": {"type": "number"},
        "y": {"type": "number"},
        "z": {"type": "number"},
        "w": {"type": "number"},
    },
}

UUID_PATTERN = "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"
LOCAL_ID = {"type": "integer", "minimum": 0, "maximum": 4294967295}


def event_schema(fname, event_type, description, payload_required, payload_props):
    schema = {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": f"https://raw.githubusercontent.com/opensim-client/opensim-client/main/packages/contracts/schemas/v1/events/{fname}",
        "title": f"OpenSimClient v1 {event_type} olayı",
        "description": description,
        "allOf": [ENVELOP_REF],
        "type": "object",
        "properties": {
            "type": {"const": event_type},
            "payload": {
                "type": "object",
                "additionalProperties": False,
                "required": payload_required,
                "properties": payload_props,
            },
        },
    }
    with open(os.path.join(EVENTS, fname), "w", encoding="utf-8") as f:
        json.dump(schema, f, indent=1, ensure_ascii=False)
        f.write("\n")


def command_schema(fname, title, description, command_payloads):
    """Komut zarfı: type enum + if/then ile tipe göre payload doğrulaması."""
    type_enum = [t for t in command_payloads]
    conditionals = []
    for ctype, (required, props) in command_payloads.items():
        conditionals.append({
            "if": {"properties": {"type": {"const": ctype}}},
            "then": {"properties": {"payload": {
                "type": "object",
                "additionalProperties": False,
                "required": required,
                "properties": props,
            }}},
        })
    schema = {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": f"https://raw.githubusercontent.com/opensim-client/opensim-client/main/packages/contracts/schemas/v1/commands/{fname}",
        "title": f"OpenSimClient v1 {title}",
        "description": description,
        "type": "object",
        "additionalProperties": False,
        "required": ["commandId", "type", "schemaVersion", "sessionId", "sentAt", "payload"],
        "properties": {
            "commandId": {
                "type": "string",
                "pattern": UUID_PATTERN,
                "description": "Komut başına istemci üretimli benzersiz UUID; komut sonucu (command.rejected) buna referans verir.",
            },
            "type": {
                "type": "string",
                "enum": type_enum,
                "description": "Komut türü — allowlist (docs/contracts/WEBSOCKET.md). Diğer türler COMMAND_UNKNOWN reddi alır.",
            },
            "schemaVersion": {"const": 1},
            "sessionId": {
                "type": "string",
                "pattern": UUID_PATTERN,
                "description": "Bağlantının oturum kimliği; bağlantıyla eşleşmezse SESSION_MISMATCH reddi.",
            },
            "sentAt": {
                "type": "string",
                "pattern": "^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}(\\.\\d+)?(Z|[+-]\\d{2}:\\d{2})$",
                "description": "ISO 8601 zaman damgası (istemci saati; sunucu doğrulamaz, gözlemdir).",
            },
            "payload": {
                "type": "object",
                "description": "Komut türüne özgü yük; tür bazlı kurallar if/then ile aşağıda.",
            },
        },
        "allOf": conditionals,
    }
    with open(os.path.join(COMMANDS, fname), "w", encoding="utf-8") as f:
        json.dump(schema, f, indent=1, ensure_ascii=False)
        f.write("\n")


BOOL_FLAG = {"type": "boolean", "description": "Hareket bayrağı (basılı/tutma semantiği)."}

# ── Olay şemaları ────────────────────────────────────────────────────────────

event_schema(
    "region-joined.schema.json",
    "world.region.joined",
    "Avatar bir region'a girdi (login sonrası ilk bağlanma; teleport/region-crossing Faz 12). "
    "Uygulama durumu (Faz 04): GERÇEK — LibreMetaverse SimConnected olayından üretilir.",
    ["name", "handle", "sizeX", "sizeY"],
    {
        "name": {"type": "string", "minLength": 1, "maxLength": 128, "description": "Region adı."},
        "handle": {"type": "string", "description": "Region'ın 64-bit grid handle değeri (sayısal, string olarak)."},
        "sizeX": {"type": "integer", "minimum": 1, "description": "Region genişliği (metre)."},
        "sizeY": {"type": "integer", "minimum": 1, "description": "Region derinliği (metre)."},
        "sizeZ": {"type": "integer", "minimum": 1, "description": "Region yüksekliği (opsiyonel; LibreMetaverse Simulator çalışma zamanında X/Y boyutunu bildirir)."},
    },
)

event_schema(
    "chat-message.schema.json",
    "chat.message",
    "Normalleştirilmiş yerel sohbet mesajı. Uygulama durumu (Faz 04): GERÇEK — "
    "LibreMetaverse ChatFromSimulator olayından üretilir (kanal 0 yerel sohbet).",
    ["from", "fromAgentId", "sourceType", "chatType", "audibleLevel", "message", "position"],
    {
        "from": {"type": "string", "maxLength": 255, "description": "Gönderenin görünen adı."},
        "fromAgentId": {"type": ["string", "null"], "pattern": UUID_PATTERN, "description": "Gönderen avatar UUID; sistem mesajlarında null."},
        "sourceType": {"enum": ["Agent", "Object", "System"], "description": "Gönderen türü."},
        "chatType": {
            "enum": ["Whisper", "Normal", "Shout", "OwnerSay", "RegionSay", "StartTyping", "StopTyping", "Debug"],
            "description": "Sohbet biçimi (normalleştirilmiş SL/OpenSim adları).",
        },
        "audibleLevel": {"enum": ["Fully", "Barely", "Not"], "description": "Mesafeye göre işitilebilirlik."},
        "message": {"type": "string", "minLength": 1, "maxLength": 1024, "description": "Mesaj içeriği."},
        "position": VECTOR3,
    },
)

event_schema(
    "avatar-upsert.schema.json",
    "world.avatar.upsert",
    "Yakın alandaki bir avatar ilk kez göründü/görünürlük güncellendi. Uygulama durumu (Faz 04): "
    "GERÇEK — LibreMetaverse Objects.AvatarUpdate (IsNew) olayından. Ad çözümleme Faz 08'e: name null olabilir.",
    ["avatarId", "localId", "position", "rotation", "name"],
    {
        "avatarId": {"type": "string", "pattern": UUID_PATTERN, "description": "Avatar UUID'si."},
        "localId": dict(LOCAL_ID, description="Region-yerel nesne kimliği (remove olaylarıyla eşleşir)."),
        "name": {"type": ["string", "null"], "maxLength": 255, "description": "Avatar adı (çözümlenmemişse null)."},
        "position": VECTOR3,
        "rotation": QUATERNION,
    },
)

event_schema(
    "avatar-transform.schema.json",
    "world.avatar.transform",
    "Avatar konum/dönüş güncellemesi (yüksek frekanslı akış; latest-state coalescing uygulanır — "
    "docs/contracts/WEBSOCKET.md 'Backpressure'). Uygulama durumu (Faz 04): GERÇEK (diğer avatarlar).",
    ["avatarId", "localId", "position", "rotation"],
    {
        "avatarId": {"type": "string", "pattern": UUID_PATTERN},
        "localId": LOCAL_ID,
        "position": VECTOR3,
        "rotation": QUATERNION,
    },
)

event_schema(
    "avatar-remove.schema.json",
    "world.avatar.remove",
    "Avatar görünürlükten çıktı (uzaklaştı/region değiştirdi). Uygulama durumu (Faz 04): GERÇEK — "
    "KillObjects (takip edilen localId).",
    ["avatarId", "localId"],
    {
        "avatarId": {"type": "string", "pattern": UUID_PATTERN},
        "localId": LOCAL_ID,
    },
)

event_schema(
    "object-upsert.schema.json",
    "world.object.upsert",
    "Sahnedeki prim/mesh nesnesi göründü veya güncellendi. Uygulama durumu (Faz 04): GERÇEK — "
    "LibreMetaverse Objects.ObjectUpdate (avaturlar hariç). GLB/mesh dönüşümü Faz 07.",
    ["objectId", "localId", "pcode", "position", "rotation", "scale", "parentId"],
    {
        "objectId": {"type": "string", "pattern": UUID_PATTERN},
        "localId": LOCAL_ID,
        "pcode": {"enum": ["None", "Prim", "Avatar", "Grass", "NewTree", "ParticleSystem", "Tree"], "description": "LibreMetaverse PCode adları (birebir; uyarlama yapılmaz)."},
        "position": VECTOR3,
        "rotation": QUATERNION,
        "scale": VECTOR3,
        "parentId": {"type": "integer", "minimum": 0, "description": "Üst nesnenin localId'si (0 = yok)."},
        "text": {"type": ["string", "null"], "maxLength": 256, "description": "Nesne üzerine metin (varsa)."},
        "clickAction": {"type": ["string", "null"], "maxLength": 32},
    },
)

event_schema(
    "object-remove.schema.json",
    "world.object.remove",
    "Nesne sahneden kaldırıldı. Uygulama durumu (Faz 04): GERÇEK — KillObjects (takip edilen localId).",
    ["objectId", "localId"],
    {
        "objectId": {"type": "string", "pattern": UUID_PATTERN},
        "localId": LOCAL_ID,
    },
)

event_schema(
    "system-notification.schema.json",
    "system.notification",
    "Sistem bildirimi — level'e göre system.warning / system.error tipiyle gönderilir. "
    "Uygulama durumu (Faz 04): GERÇEK — örn. grid bağlantısı koptu bildirimi.",
    ["level", "code", "message"],
    {
        "level": {"enum": ["info", "warning", "error"], "description": "Bildirim düzeyi (olay tipiyle tutarlı olmalı)."},
        "code": {"type": "string", "pattern": "^[A-Z][A-Z0-9_]{1,63}$", "description": "Makine tarafından okunur kod."},
        "message": {"type": "string", "maxLength": 512, "description": "Kullanıcıya gösterilebilir mesaj; hassas veri içermez."},
    },
)

event_schema(
    "teleport-state.schema.json",
    "teleport.state",
    "Teleport/region-geçiş durum bildirimi. Uygulama durumu (Faz 04): ŞEMA-ONLY — henüz üretilmez "
    "(teleport akışı Faz 12); sahte olay üretimi yapılmaz.",
    ["phase"],
    {
        "phase": {"enum": ["Requested", "Progress", "Finished", "Failed", "Cancelled"], "description": "Teleport fazı."},
        "message": {"type": ["string", "null"], "maxLength": 512},
        "targetRegion": {"type": ["string", "null"], "maxLength": 128},
        "position": {"type": ["object", "null"], "additionalProperties": True},
    },
)

event_schema(
    "inventory-changed.schema.json",
    "inventory.changed",
    "Envanter değişiklik bildirimi. Uygulama durumu (Faz 04): ŞEMA-ONLY — henüz üretilmez "
    "(envanter akışı Faz 10); sahte olay üretimi yapılmaz.",
    ["kind"],
    {
        "kind": {"enum": ["Snapshot", "Updated", "FolderChanged", "ItemCreated", "ItemRemoved"], "description": "Değişiklik türü."},
        "folderId": {"type": ["string", "null"]},
        "itemId": {"type": ["string", "null"]},
    },
)

event_schema(
    "command-rejected.schema.json",
    "command.rejected",
    "İstemci komutu reddedildi (doğrulama/ownership/rate-limit/allowlist). Uygulama durumu (Faz 04): "
    "GERÇEK — komut işleme hattı her reddi bu olayla bildirir (docs/contracts/WEBSOCKET.md hata kodları).",
    ["commandId", "code", "message"],
    {
        "commandId": {"type": "string", "pattern": UUID_PATTERN, "description": "Reddedilen komutun kimliği (zarftan)."},
        "code": {
            "enum": [
                "MALFORMED_JSON",
                "SCHEMA_VERSION_UNSUPPORTED",
                "COMMAND_UNKNOWN",
                "SESSION_MISMATCH",
                "VALIDATION_FAILED",
                "RATE_LIMITED",
                "NOT_ACTIVE",
                "EXECUTION_FAILED",
            ],
            "description": "Red kodu — dokümandaki tabloyla birebir.",
        },
        "message": {"type": "string", "maxLength": 512, "description": "Kullanıcıya gösterilebilir açıklama."},
    },
)

# ── Komut şeması ────────────────────────────────────────────────────────────

command_schema(
    "command-envelope.schema.json",
    "Komut Zarfı (CommandEnvelope)",
    "Mobil → gateway komut zarfı (docs/02_MIMARI.md). Allowlist (Faz 04): avatar.move, avatar.look, "
    "chat.send, heartbeat. Diğer komut türleri sonraki fazlarda (teleport.request, inventory.request…).",
    {
        "avatar.move": ([], {
            "forward": dict(BOOL_FLAG),
            "backward": dict(BOOL_FLAG),
            "left": dict(BOOL_FLAG),
            "right": dict(BOOL_FLAG),
            "up": dict(BOOL_FLAG),
            "down": dict(BOOL_FLAG),
            "run": {"type": "boolean", "description": "Koşma bayrağı (AlwaysRun)."},
            "fly": {"type": "boolean", "description": "Uçuş modu isteği."},
        }),
        "avatar.look": (["yaw", "pitch"], {
            "yaw": {"type": "number", "minimum": -1, "maximum": 1, "description": "Dönüş yönü/oranı (-1 sol … +1 sağ); basılı tutma semantiği."},
            "pitch": {"type": "number", "minimum": -1, "maximum": 1, "description": "Bakış eğimi (-1 aşağı … +1 yukarı); basılı tutma semantiği."},
        }),
        "chat.send": (["message"], {
            "message": {"type": "string", "minLength": 1, "maxLength": 1024, "description": "Mesaj içeriği."},
            "chatType": {"enum": ["Normal", "Whisper", "Shout"], "description": "Sohbet biçimi (varsayılan Normal)."},
        }),
        "heartbeat": ([], {}),
    },
)

print("Şemalar yazıldı:")
for name in sorted(os.listdir(EVENTS)):
    if name.endswith(".json"):
        print("  events/", name)
for name in sorted(os.listdir(COMMANDS)):
    if name.endswith(".json"):
        print("  commands/", name)
