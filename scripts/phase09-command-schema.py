#!/usr/bin/env python3
"""Faz 09: command-envelope.schema.json'a friends komutları eklenir
(enum + if/then payload kuralları — Faz 04 kalıbıyla)."""

import json

P = "/home/z/my-project/packages/contracts/schemas/v1/commands/command-envelope.schema.json"
UUID_PAT = "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"

schema = json.load(open(P))

schema["description"] = (
    "Mobil → gateway komut zarfı (docs/02_MIMARI.md). Allowlist (Faz 04 + Faz 09): "
    "avatar.move, avatar.look, chat.send, heartbeat, friends.offer, friends.accept, "
    "friends.decline, friends.remove. Diğer komut türleri sonraki fazlarda "
    "(teleport.request, inventory.request…)."
)
schema["properties"]["type"]["enum"] = [
    "avatar.move", "avatar.look", "chat.send", "heartbeat",
    "friends.offer", "friends.accept", "friends.decline", "friends.remove",
]
schema["properties"]["type"]["description"] = (
    "Komut türü — allowlist (docs/contracts/WEBSOCKET.md). Diğer türler COMMAND_UNKNOWN reddi alır."
)

uuid_field = lambda desc: {"type": "string", "pattern": UUID_PAT, "description": desc}

def branch(cmd_type, required, properties):
    return {
        "if": {"properties": {"type": {"const": cmd_type}}},
        "then": {"properties": {"payload": {
            "type": "object",
            "additionalProperties": False,
            "required": required,
            "properties": properties,
        }}},
    }

schema["allOf"] += [
    branch("friends.offer", ["agentId"], {
        "agentId": uuid_field("Arkadaşlık teklifi gönderilecek avatar UUID."),
        "message": {"type": "string", "minLength": 1, "maxLength": 255, "description": "Opsiyonel teklif mesajı."},
    }),
    branch("friends.accept", ["friendId", "imSessionId"], {
        "friendId": uuid_field("Teklifin geldiği avatar UUID."),
        "imSessionId": uuid_field("friends.offer olayından gelen IM oturum kimliği."),
    }),
    branch("friends.decline", ["friendId", "imSessionId"], {
        "friendId": uuid_field("Teklifin geldiği avatar UUID."),
        "imSessionId": uuid_field("friends.offer olayından gelen IM oturum kimliği."),
    }),
    branch("friends.remove", ["friendId"], {
        "friendId": uuid_field("Arkadaşlığı sonlandırılacak avatar UUID."),
    }),
]

json.dump(schema, open(P, "w"), indent=2, ensure_ascii=False)
open(P, "a").write("\n")
print("command-envelope güncellendi: 8 komut tipi")
