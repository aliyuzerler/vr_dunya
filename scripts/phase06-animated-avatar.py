#!/usr/bin/env python3
"""FAZ 06 — animasyonlu avatar placeholder GLB (RENDERER_SPIKE_PLAN.md §3).

Üretim: pygltflib ile sıfırdan glTF 2.0 binary:
  - iki mesh (kutu gövde + küre kafa) düz renk materyal
  - node hiyerarşisi: Avatar(root) -> Head(child)
  - animasyon: gövde y-bob (translation) + kafa sallanma (quaternion rotation),
    2 sn döngü, lineer interpolasyon, 24 kare.

Bilinçli SINIR (plan §3 ve GltfExporter sınırları): LibreMetaverse
GltfExporter kemik/skin export etmez; bu varlık NODE-TRS animasyonludur,
skin/rig DEĞİLDİR. Renderer'ların animasyon oynatıcı hatlarını ölçmek için
yeterli; skinned mesh testi gerçek avatar hattında (Faz 10) yapılır.

Kullanım: python3 scripts/phase06-animated-avatar.py [çıkış_dizini]
"""

import math
import struct
import sys
from pathlib import Path

from pygltflib import (
    GLTF2,
    Accessor,
    Animation,
    AnimationChannel,
    AnimationChannelTarget,
    AnimationSampler,
    Buffer,
    BufferView,
    Material,
    Mesh,
    Node,
    PbrMetallicRoughness,
    Primitive,
    Scene,
)

OUT_DIR = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("spike-assets/glb")
OUT_FILE = OUT_DIR / "avatar_placeholder_animated.glb"

FPS = 12
DURATION_S = 2.0
KEYFRAMES = int(FPS * DURATION_S) + 1  # 25 (0..2sn dahil)

COMPONENT_FLOAT = 5126
TARGET_ARRAY_BUFFER = 34962
TARGET_ELEMENT_ARRAY_BUFFER = 34963


def box_mesh(size=(0.9, 1.4, 0.5), origin=(0.0, 0.0, 0.0)):
    """Kutu: 6 yüz × 2 üçgen, indekssiz (36 tepe) + normal."""
    w, h, d = (s / 2 for s in size)
    ox, oy, oz = origin
    faces = [
        # (normal, 4 köşe CCW)
        ((0, 0, 1), [(-w, -h, d), (w, -h, d), (w, h, d), (-w, h, d)]),
        ((0, 0, -1), [(w, -h, -d), (-w, -h, -d), (-w, h, -d), (w, h, -d)]),
        ((1, 0, 0), [(w, -h, d), (w, -h, -d), (w, h, -d), (w, h, d)]),
        ((-1, 0, 0), [(-w, -h, -d), (-w, -h, d), (-w, h, d), (-w, h, -d)]),
        ((0, 1, 0), [(-w, h, d), (w, h, d), (w, h, -d), (-w, h, -d)]),
        ((0, -1, 0), [(-w, -h, -d), (w, -h, -d), (w, -h, d), (-w, -h, d)]),
    ]
    verts, normals = [], []
    for normal, quad in faces:
        for idx in (0, 1, 2, 0, 2, 3):
            x, y, z = quad[idx]
            verts.append((x + ox, y + oy, z + oz))
            normals.append(normal)
    return verts, normals


def sphere_mesh(radius=0.38, origin=(0.0, 0.0, 0.0), seg=14, rings=10):
    """Küre: enlem-boylam ızgarası, indekssiz üçgenler + normal."""
    ox, oy, oz = origin
    verts, normals = [], []
    for i in range(rings):
        for j in range(seg):
            corners = []
            for (di, dj) in ((0, 0), (1, 0), (1, 1), (0, 1)):
                phi = math.pi * (i + di) / rings
                theta = 2 * math.pi * (j + dj) / seg
                x = radius * math.sin(phi) * math.cos(theta)
                y = radius * math.cos(phi)
                z = radius * math.sin(phi) * math.sin(theta)
                corners.append((x + ox, y + oy, z + oz))
            for a, b, c in ((0, 1, 2), (0, 2, 3)):
                p1, p2, p3 = corners[a], corners[b], corners[c]
                # dışa bakan normal
                u = tuple(p2[k] - p1[k] for k in range(3))
                v = tuple(p3[k] - p1[k] for k in range(3))
                n = (
                    u[1] * v[2] - u[2] * v[1],
                    u[2] * v[0] - u[0] * v[2],
                    u[0] * v[1] - u[1] * v[0],
                )
                ln = math.sqrt(sum(n[k] ** 2 for k in range(3))) or 1.0
                verts.extend((p1, p2, p3))
                normals.extend((tuple(n[k] / ln for k in range(3)),) * 3)
    return verts, normals


def pack_floats(values):
    """Düz float listesine düzleştir ve little-endian paketle."""
    flat = []
    for v in values:
        if isinstance(v, (tuple, list)):
            flat.extend(v)
        else:
            flat.append(v)
    return struct.pack("<" + "f" * len(flat), *flat)


class GlbBuilder:
    def __init__(self):
        self.gltf = GLTF2()
        self.buffer_data = bytearray()
        self.buffer_views = []
        self.accessors = []

    def _add_buffer_view(self, data, target):
        view = BufferView(
            buffer=0,
            byteOffset=len(self.buffer_data),
            byteLength=len(data),
            target=target,
        )
        self.buffer_data.extend(data)
        self.buffer_views.append(view)
        return len(self.buffer_views) - 1

    def add_accessor(self, values, component_type, gltf_type, target):
        """Değerleri (tuple listesi veya skaler listesi) accessor'a ekle."""
        if gltf_type == "SCALAR":
            n = 1
        elif gltf_type == "VEC3":
            n = 3
        elif gltf_type == "VEC4":
            n = 4
        else:
            raise ValueError(gltf_type)
        data = pack_floats(values)
        view = self._add_buffer_view(data, target)
        count = len(values)
        flat = [x for v in values for x in (v if isinstance(v, (tuple, list)) else (v,))]
        mins = [min(flat[k::n]) for k in range(n)]
        maxs = [max(flat[k::n]) for k in range(n)]
        accessor = Accessor(
            bufferView=view,
            componentType=component_type,
            count=count,
            type=gltf_type,
            min=mins,
            max=maxs,
        )
        self.accessors.append(accessor)
        return len(self.accessors) - 1

    def add_mesh(self, verts, normals, material_idx, name):
        pos_acc = self.add_accessor(verts, COMPONENT_FLOAT, "VEC3", TARGET_ARRAY_BUFFER)
        norm_acc = self.add_accessor(normals, COMPONENT_FLOAT, "VEC3", TARGET_ARRAY_BUFFER)
        mesh = Mesh(
            name=name,
            primitives=[Primitive(
                attributes={"POSITION": pos_acc, "NORMAL": norm_acc},
                material=material_idx,
                mode=4,  # TRIANGLES
            )],
        )
        self.gltf.meshes.append(mesh)
        return len(self.gltf.meshes) - 1

    def build(self):
        # GLB paketleme kuralı (pygltflib): uri'siz tek buffer + set_binary_blob
        # ile ham baytlar (buffers_to_binary_blob bunu okur).
        self.gltf.buffers = [Buffer(byteLength=len(self.buffer_data))]
        self.gltf.set_binary_blob(bytes(self.buffer_data))
        self.gltf.bufferViews = self.buffer_views
        self.gltf.accessors = self.accessors
        return self.gltf


def main():
    b = GlbBuilder()

    # Materyaller (düz renk, doku yok)
    body_mat = Material(
        name="BodyMat",
        pbrMetallicRoughness=PbrMetallicRoughness(
            baseColorFactor=[0.23, 0.42, 0.72, 1.0], metallicFactor=0.0, roughnessFactor=0.8
        ),
    )
    head_mat = Material(
        name="HeadMat",
        pbrMetallicRoughness=PbrMetallicRoughness(
            baseColorFactor=[0.86, 0.68, 0.51, 1.0], metallicFactor=0.0, roughnessFactor=0.8
        ),
    )
    b.gltf.materials.extend([body_mat, head_mat])

    # Mesh'ler
    body_verts, body_norms = box_mesh(size=(0.9, 1.4, 0.5), origin=(0.0, 0.9, 0.0))
    body_mesh_idx = b.add_mesh(body_verts, body_norms, material_idx=0, name="Body")
    head_verts, head_norms = sphere_mesh(radius=0.38, origin=(0.0, 1.95, 0.0))
    head_mesh_idx = b.add_mesh(head_verts, head_norms, material_idx=1, name="Head")

    # Node hiyerarşisi: Avatar(root) -> Head
    head_node = Node(name="Head", mesh=head_mesh_idx)
    avatar_node = Node(name="Avatar", mesh=body_mesh_idx, children=[1])
    b.gltf.nodes.extend([avatar_node, head_node])
    head_node_idx = 1
    avatar_node_idx = 0

    # Animasyon: gövde bob (translation) + kafa sallanma (rotation)
    times = [DURATION_S * i / (KEYFRAMES - 1) for i in range(KEYFRAMES)]
    translations = []
    head_rotations = []
    for t in times:
        bob = 0.06 * math.sin(2 * math.pi * t / DURATION_S)
        translations.append((0.0, bob, 0.0))
        yaw = 0.35 * math.sin(2 * math.pi * t / DURATION_S)
        half = yaw / 2
        head_rotations.append((0.0, math.sin(half), 0.0, math.cos(half)))  # Y ekseni sallanma
    times_acc = b.add_accessor(times, COMPONENT_FLOAT, "SCALAR", TARGET_ARRAY_BUFFER)
    trans_acc = b.add_accessor(translations, COMPONENT_FLOAT, "VEC3", TARGET_ARRAY_BUFFER)
    head_rot_acc = b.add_accessor(head_rotations, COMPONENT_FLOAT, "VEC4", TARGET_ARRAY_BUFFER)

    anim = Animation(
        name="IdleSway",
        samplers=[
            AnimationSampler(input=times_acc, interpolation="LINEAR", output=trans_acc),
            AnimationSampler(input=times_acc, interpolation="LINEAR", output=head_rot_acc),
        ],
        channels=[
            AnimationChannel(
                sampler=0,
                target=AnimationChannelTarget(node=avatar_node_idx, path="translation"),
            ),
            AnimationChannel(
                sampler=1,
                target=AnimationChannelTarget(node=head_node_idx, path="rotation"),
            ),
        ],
    )
    b.gltf.animations.append(anim)

    b.gltf.scene = 0
    b.gltf.scenes.append(Scene(name="AvatarScene", nodes=[avatar_node_idx]))

    gltf = b.build()
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    gltf.save_binary(str(OUT_FILE))

    size = OUT_FILE.stat().st_size
    print(f"PASS: {OUT_FILE} ({size} bayt) — node-TRS animasyon (skin değil), "
          f"{KEYFRAMES} kare/{DURATION_S}s, gövde bob + kafa sallanma")


if __name__ == "__main__":
    main()
