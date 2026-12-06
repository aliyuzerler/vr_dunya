#!/usr/bin/env python3
"""Faz 09 arkadaşlık olay şemaları (tek kaynak üretim — chat-message kalıbıyla).
6 olay: friends.snapshot / online / offline / offer / response / removed."""

import json

BASE = "https://raw.githubusercontent.com/opensim-client/opensim-client/main/packages/contracts/schemas/v1/events/"
DIR = "/home/z/my-project/packages/contracts/schemas/v1/events/"
UUID_PAT = "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"

def friend_ref():
    return {
        "type": "object",
        "additionalProperties": False,
        "required": ["friendId", "name", "online"],
        "properties": {
            "friendId": {"type": "string", "pattern": UUID_PAT, "description": "Arkadaş avatar UUID."},
            "name": {"type": ["string", "null"], "maxLength": 255, "description": "Görünen ad; grid henüz çözmediyse null (FriendNames sonrası dolar)."},
            "online": {"type": "boolean", "description": "Arkadaşın grid çevrimiçi durumu."},
        },
    }

def friend_id_and_name(required=("friendId", "name")):
    props = {}
    if "friendId" in required:
        props["friendId"] = {"type": "string", "pattern": UUID_PAT, "description": "Arkadaş avatar UUID."}
    if "name" in required:
        props["name"] = {"type": ["string", "null"], "maxLength": 255, "description": "Görünen ad; bilinmiyorsa null."}
    return props

SCHEMAS = {
    "friends-snapshot.schema.json": {
        "type": "friends.snapshot",
        "title": "OpenSimClient v1 friends.snapshot olayı",
        "description": "Arkadaş listesi tamamlandığında (LibreMetaverse friendsListReady) gateway'in gönderdiği tam görüntü. Liste değişkeni: GERÇEK — Friends.FriendList.",
        "payload": {
            "type": "object",
            "additionalProperties": False,
            "required": ["friends"],
            "properties": {"friends": {"type": "array", "items": friend_ref(), "maxItems": 500}},
        },
        "required": ["friends"],
    },
    "friends-online.schema.json": {
        "type": "friends.online",
        "title": "OpenSimClient v1 friends.online olayı",
        "description": "Arkadaş çevrimiçi oldu (GERÇEK: Friends.FriendOnline).",
        "payload": {"type": "object", "additionalProperties": False, "required": ["friendId", "name"], "properties": friend_id_and_name()},
        "required": ["friendId", "name"],
    },
    "friends-offline.schema.json": {
        "type": "friends.offline",
        "title": "OpenSimClient v1 friends.offline olayı",
        "description": "Arkadaş çevrimdışı oldu (GERÇEK: Friends.FriendOffline).",
        "payload": {"type": "object", "additionalProperties": False, "required": ["friendId", "name"], "properties": friend_id_and_name()},
        "required": ["friendId", "name"],
    },
    "friends-offer.schema.json": {
        "type": "friends.offer",
        "title": "OpenSimClient v1 friends.offer olayı",
        "description": "Gelen arkadaşlık teklifi (GERÇEK: Friends.FriendshipOffered). İstemci friends.accept/friends.decline komutuyla yanıt verir.",
        "payload": {
            "type": "object",
            "additionalProperties": False,
            "required": ["friendId", "name", "imSessionId", "message"],
            "properties": {
                **friend_id_and_name(),
                "imSessionId": {"type": "string", "pattern": UUID_PAT, "description": "IM oturum kimliği — kabul/red komutlarında geri gönderilir."},
                "message": {"type": ["string", "null"], "maxLength": 255, "description": "Teklife eşlik eden mesaj; yoksa null."},
            },
        },
        "required": ["friendId", "name", "imSessionId", "message"],
    },
    "friends-response.schema.json": {
        "type": "friends.response",
        "title": "OpenSimClient v1 friends.response olayı",
        "description": "Gönderdiğimiz teklife verilen yanıt (GERÇEK: Friends.FriendshipResponse).",
        "payload": {
            "type": "object",
            "additionalProperties": False,
            "required": ["friendId", "name", "accepted"],
            "properties": {**friend_id_and_name(), "accepted": {"type": "boolean", "description": "Karşı taraf kabul ettiyse true."}},
        },
        "required": ["friendId", "name", "accepted"],
    },
    "friends-removed.schema.json": {
        "type": "friends.removed",
        "title": "OpenSimClient v1 friends.removed olayı",
        "description": "Arkadaşlık sonlandırıldı (GERÇEK: Friends.FriendshipTerminated).",
        "payload": {"type": "object", "additionalProperties": False, "required": ["friendId", "name"], "properties": friend_id_and_name()},
        "required": ["friendId", "name"],
    },
}

for fname, spec in SCHEMAS.items():
    schema = {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": BASE + fname,
        "title": spec["title"],
        "description": spec["description"],
        "allOf": [{"$ref": "../event-envelope.schema.json"}],
        "type": "object",
        "properties": {
            "type": {"const": spec["type"]},
            "payload": spec["payload"],
        },
    }
    with open(DIR + fname, "w") as f:
        json.dump(schema, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print("yazıldı:", fname)
