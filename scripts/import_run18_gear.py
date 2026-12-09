"""Import and surgically trim Run 18 Full-PBR modular hero gear GLBs into Godot Assets.

Reads Colab Hunyuan3D-2.1 output GLBs from
`research/colab_h100_asset_tests/Gear_01_Results/*/models_glb/*.glb`, removes any
unwanted pedestal stems, neck mannequin caps, or hanging plate sleeves using a
lossless glTF 2.0 triangle-index filter (preserving all UVs, normals, and 2K PBR
Albedo + MetallicRoughness textures bit-for-bit untouched), and writes the
ready-to-use files into `src/Assets/Models/QuaterniusHero/Gear/`.
"""

from __future__ import annotations

import json
import pathlib
import shutil
import struct
from typing import Callable

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC_RESULTS_ROOT = REPO_ROOT / "research" / "colab_h100_asset_tests" / "Gear_01_Results"
DST_GEAR_DIR = REPO_ROOT / "src" / "Assets" / "Models" / "QuaterniusHero" / "Gear"

# Triangle drop predicates operate on triangle centroid (cx, cy, cz) in original GLB coordinates.
TRIM_RULES: dict[str, Callable[[float, float, float], bool]] = {
    # Wave A (Warrior)
    # Drop hanging lower sleeves/gauntlets below pauldron cap so arms swing freely.
    "r18_w2_ironclad_shoulders_game.glb": lambda cx, cy, cz: cy < 0.270 and abs(cx) > 0.112,
    # Drop small black mannequin neck stump inside fur collar opening.
    "r18_w3_huscarl_shoulders_game.glb": lambda cx, cy, cz: cy > 0.390 and abs(cx) < 0.048 and -0.048 < cz < 0.048,
    # Drop display pedestal stand & stem underneath the mythic winged helm.
    "r18_w4_sampo_jarl_helm_game.glb": lambda cx, cy, cz: cy < 0.068 or (cy < 0.095 and abs(cx) < 0.045),
    # Wave B (Sorcerer)
    # Trim wide lower jacket collar below the fur-lined apprentice hood so it sits cleanly above the mantle.
    "r18_s1_apprentice_hood_game.glb": lambda cx, cy, cz: cy < 0.130,
    # Drop narrow white mannequin neck cylinder inside the raven-feather collar.
    "r18_s2_revontulet_mantle_game.glb": lambda cx, cy, cz: cy > 0.375 and abs(cx) < 0.045 and -0.045 < cz < 0.045,
    # Drop white mannequin lower waist/bust and top neck stump from the Arctic fur & frost-crystal mantle.
    "r18_s3_frostweaver_mantle_game.glb": lambda cx, cy, cz: (
        (cy < 0.185 and not (abs(cx) < 0.056 and cz > 0.068))
        or (cy < 0.245 and abs(cx) < 0.095 and -0.025 < cz < 0.072)
        or (cy > 0.375 and abs(cx) < 0.052 and -0.055 < cz < 0.055)
    ),
    # Drop grey mannequin head, face, hair, and bust below the golden antler crown band.
    "r18_s4_archtietaja_crown_game.glb": lambda cx, cy, cz: cy < 0.205,
    # Wave C (Belts & Off-Hand Focuses)
    # Trim upper tunic, pauldrons, and sleeves while preserving wolf-head buckle, side pouches, and fur-trimmed front tasset.
    "r18_c1_warrior_warbelt_game.glb": lambda cx, cy, cz: cy > 0.162,
    # Trim upper sleeveless tunic and mannequin neck while preserving sun-disc buckle, shaman bells, bone charm, and lower sash.
    "r18_c2_sorcerer_sash_game.glb": lambda cx, cy, cz: cy > 0.132,
}


def filter_glb_triangles(
    src_path: pathlib.Path,
    dst_path: pathlib.Path,
    drop_predicate: Callable[[float, float, float], bool],
) -> tuple[int, int]:
    """Filters triangles from a GLB binary without touching images, UVs, or normals."""
    raw = src_path.read_bytes()
    magic, version, _ = struct.unpack("<III", raw[:12])
    if magic != 0x46546C67 or version != 2:
        raise ValueError(f"Not a valid GLB 2.0 file: {src_path}")

    jlen, jtype = struct.unpack("<II", raw[12:20])
    if jtype != 0x4E4F534A:
        raise ValueError(f"Missing JSON chunk in {src_path}")
    gltf = json.loads(raw[20 : 20 + jlen].decode("utf-8"))

    bin_hdr_off = 20 + jlen
    blen, btype = struct.unpack("<II", raw[bin_hdr_off : bin_hdr_off + 8])
    if btype != 0x004E4942:
        raise ValueError(f"Missing BIN chunk in {src_path}")
    bin_data = raw[bin_hdr_off + 8 : bin_hdr_off + 8 + blen]

    buffer_views = gltf["bufferViews"]
    accessors = gltf["accessors"]

    # Copy each bufferView payload so non-index chunks (textures, UVs, normals) remain untouched.
    bv_chunks = [
        bytes(bin_data[bv.get("byteOffset", 0) : bv.get("byteOffset", 0) + bv["byteLength"]])
        for bv in buffer_views
    ]

    total_tris = 0
    kept_tris = 0

    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            pos_acc_idx = prim["attributes"]["POSITION"]
            pos_acc = accessors[pos_acc_idx]
            pos_bv = buffer_views[pos_acc["bufferView"]]
            pos_off = pos_acc.get("byteOffset", 0)
            pos_stride = pos_bv.get("byteStride") or 12
            pos_bytes = bv_chunks[pos_acc["bufferView"]]
            verts = [
                struct.unpack_from("<fff", pos_bytes, pos_off + i * pos_stride)
                for i in range(pos_acc["count"])
            ]

            idx_acc_idx = prim["indices"]
            idx_acc = accessors[idx_acc_idx]
            idx_bv_idx = idx_acc["bufferView"]
            ctype = idx_acc["componentType"]
            if ctype == 5123:  # UNSIGNED_SHORT
                fmt, elem_sz = "<H", 2
            elif ctype == 5125:  # UNSIGNED_INT
                fmt, elem_sz = "<I", 4
            else:
                raise ValueError(f"Unsupported index componentType {ctype} in {src_path}")

            idx_off = idx_acc.get("byteOffset", 0)
            idx_bytes = bv_chunks[idx_bv_idx]
            tri_count = idx_acc["count"] // 3
            total_tris += tri_count

            kept_indices: list[int] = []
            for t in range(tri_count):
                base = idx_off + t * 3 * elem_sz
                i0 = struct.unpack_from(fmt, idx_bytes, base)[0]
                i1 = struct.unpack_from(fmt, idx_bytes, base + elem_sz)[0]
                i2 = struct.unpack_from(fmt, idx_bytes, base + elem_sz * 2)[0]
                v0, v1, v2 = verts[i0], verts[i1], verts[i2]
                cx = (v0[0] + v1[0] + v2[0]) / 3.0
                cy = (v0[1] + v1[1] + v2[1]) / 3.0
                cz = (v0[2] + v1[2] + v2[2]) / 3.0
                if not drop_predicate(cx, cy, cz):
                    kept_indices.extend((i0, i1, i2))

            kept_tris += len(kept_indices) // 3
            packed_indices = struct.pack(f"<{len(kept_indices)}{fmt[1]}", *kept_indices)
            idx_acc["count"] = len(kept_indices)
            idx_acc.pop("min", None)
            idx_acc.pop("max", None)

            # Attach dedicated clean bufferView so shared views cannot corrupt neighboring data.
            new_bv_idx = len(bv_chunks)
            bv_chunks.append(packed_indices)
            buffer_views.append(
                {
                    "buffer": 0,
                    "byteOffset": 0,
                    "byteLength": len(packed_indices),
                    "target": 34963,
                }
            )
            idx_acc["bufferView"] = new_bv_idx
            idx_acc["byteOffset"] = 0

    rebuilt_bin = bytearray()
    for bv, chunk in zip(buffer_views, bv_chunks):
        while len(rebuilt_bin) % 4 != 0:
            rebuilt_bin.append(0)
        bv["byteOffset"] = len(rebuilt_bin)
        bv["byteLength"] = len(chunk)
        rebuilt_bin.extend(chunk)
    while len(rebuilt_bin) % 4 != 0:
        rebuilt_bin.append(0)

    gltf["buffers"][0]["byteLength"] = len(rebuilt_bin)
    json_bytes = json.dumps(gltf, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    while len(json_bytes) % 4 != 0:
        json_bytes += b" "

    total_len = 12 + 8 + len(json_bytes) + 8 + len(rebuilt_bin)
    out = (
        struct.pack("<III", 0x46546C67, 2, total_len)
        + struct.pack("<II", len(json_bytes), 0x4E4F534A)
        + json_bytes
        + struct.pack("<II", len(rebuilt_bin), 0x004E4942)
        + bytes(rebuilt_bin)
    )
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    dst_path.write_bytes(out)
    return total_tris, kept_tris


def main() -> None:
    if not SRC_RESULTS_ROOT.exists():
        raise FileNotFoundError(f"Source directory not found: {SRC_RESULTS_ROOT}")

    DST_GEAR_DIR.mkdir(parents=True, exist_ok=True)
    glb_files = sorted(SRC_RESULTS_ROOT.rglob("*.glb"))
    if not glb_files:
        raise RuntimeError(f"No .glb files found under {SRC_RESULTS_ROOT}")

    for src in glb_files:
        dst = DST_GEAR_DIR / src.name
        if src.name in TRIM_RULES:
            total_tris, kept_tris = filter_glb_triangles(src, dst, TRIM_RULES[src.name])
            removed = total_tris - kept_tris
            print(
                f"[TRIMMED] {src.name}: {kept_tris:,} / {total_tris:,} tris kept "
                f"(-{removed:,} trimmed) -> {dst.stat().st_size / (1024 * 1024):.2f} MB"
            )
        else:
            shutil.copy2(src, dst)
            print(f"[COPIED]  {src.name}: untouched -> {dst.stat().st_size / (1024 * 1024):.2f} MB")

    print(f"Imported {len(glb_files)} Run 18 gear GLBs into {DST_GEAR_DIR}")


if __name__ == "__main__":
    main()
