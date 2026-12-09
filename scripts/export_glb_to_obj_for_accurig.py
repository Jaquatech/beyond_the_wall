"""Convert hero .glb assets into textured Wavefront .obj + .mtl + .png for ActorCore AccuRIG."""

from __future__ import annotations

import json
import os
import struct
from pathlib import Path

import numpy as np

REPO_ROOT = Path(__file__).resolve().parent.parent
OUT_DIR = REPO_ROOT / "research" / "rigging" / "accurig_input"
RIGGED_DIR = REPO_ROOT / "src" / "Assets" / "Models" / "Rigged"

DEFAULT_HERO_EXPORTS = [
    (
        REPO_ROOT / "src" / "Assets" / "Models" / "Generated" / "09_soturi_warrior_apose_game.glb",
        "soturi_warrior",
    ),
    (
        REPO_ROOT / "src" / "Assets" / "Models" / "Generated" / "r07_01_tietaja_sorcerer_hero_game.glb",
        "tietaja_sorcerer",
    ),
]

COMPONENT_DTYPE = {
    5120: np.int8,
    5121: np.uint8,
    5122: np.int16,
    5123: np.uint16,
    5125: np.uint32,
    5126: np.float32,
}

TYPE_COMPONENTS = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
}


def parse_glb(glb_path: Path) -> tuple[dict, bytes]:
    raw = glb_path.read_bytes()
    magic, version, _ = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF" or version != 2:
        raise ValueError(f"{glb_path} is not a valid binary glTF 2.0 file.")

    json_len, json_type = struct.unpack_from("<II", raw, 12)
    if json_type != 0x4E4F534A:
        raise ValueError(f"{glb_path} missing JSON chunk.")
    gltf = json.loads(raw[20 : 20 + json_len].decode("utf-8"))

    bin_off = 20 + json_len
    bin_len, bin_type = struct.unpack_from("<II", raw, bin_off)
    if bin_type != 0x004E4942:
        raise ValueError(f"{glb_path} missing BIN chunk.")
    bin_buf = raw[bin_off + 8 : bin_off + 8 + bin_len]
    return gltf, bin_buf


def read_accessor(gltf: dict, bin_buf: bytes, acc_idx: int) -> np.ndarray:
    acc = gltf["accessors"][acc_idx]
    bv = gltf["bufferViews"][acc["bufferView"]]
    dtype = np.dtype(COMPONENT_DTYPE[acc["componentType"]]).newbyteorder("<")
    ncomp = TYPE_COMPONENTS[acc["type"]]
    count = int(acc["count"])

    base_off = int(bv.get("byteOffset", 0)) + int(acc.get("byteOffset", 0))
    elem_bytes = dtype.itemsize * ncomp
    stride = int(bv.get("byteStride", elem_bytes))

    if stride == elem_bytes:
        arr = np.frombuffer(bin_buf, dtype=dtype, count=count * ncomp, offset=base_off)
        return arr.reshape(count, ncomp) if ncomp > 1 else arr

    out = np.empty((count, ncomp) if ncomp > 1 else (count,), dtype=dtype)
    for i in range(count):
        off = base_off + i * stride
        vals = np.frombuffer(bin_buf, dtype=dtype, count=ncomp, offset=off)
        out[i] = vals if ncomp > 1 else vals[0]
    return out


def extract_image(gltf: dict, bin_buf: bytes, tex_idx: int) -> bytes | None:
    tex = gltf["textures"][tex_idx]
    img = gltf["images"][tex["source"]]
    if "bufferView" not in img:
        return None
    bv = gltf["bufferViews"][img["bufferView"]]
    off = int(bv.get("byteOffset", 0))
    length = int(bv["byteLength"])
    return bin_buf[off : off + length]


def convert_glb_to_obj(glb_path: Path, stem: str, out_dir: Path) -> None:
    gltf, bin_buf = parse_glb(glb_path)
    prim = gltf["meshes"][0]["primitives"][0]
    attrs = prim["attributes"]

    positions = read_accessor(gltf, bin_buf, attrs["POSITION"]).astype(np.float32)
    normals = (
        read_accessor(gltf, bin_buf, attrs["NORMAL"]).astype(np.float32)
        if "NORMAL" in attrs
        else None
    )
    uvs = (
        read_accessor(gltf, bin_buf, attrs["TEXCOORD_0"]).astype(np.float32)
        if "TEXCOORD_0" in attrs
        else None
    )
    if "indices" in prim:
        indices = read_accessor(gltf, bin_buf, prim["indices"]).astype(np.uint32)
    else:
        indices = np.arange(len(positions), dtype=np.uint32)

    if len(indices) % 3 != 0:
        raise ValueError(f"{glb_path} primitive is not pure triangles ({len(indices)} indices).")

    out_dir.mkdir(parents=True, exist_ok=True)
    albedo_name = f"{stem}_albedo.png"
    mtl_name = f"{stem}.mtl"
    obj_path = out_dir / f"{stem}.obj"
    mtl_path = out_dir / mtl_name

    mat_list = gltf.get("materials", [])
    if mat_list:
        pbr = mat_list[0].get("pbrMetallicRoughness", {})
        if "baseColorTexture" in pbr:
            png_bytes = extract_image(gltf, bin_buf, pbr["baseColorTexture"]["index"])
            if png_bytes:
                if not png_bytes.startswith(b"\x89PNG"):
                    raise ValueError(f"{glb_path} baseColorTexture is not PNG.")
                (out_dir / albedo_name).write_bytes(png_bytes)
        if "metallicRoughnessTexture" in pbr:
            orm_bytes = extract_image(gltf, bin_buf, pbr["metallicRoughnessTexture"]["index"])
            if orm_bytes and orm_bytes.startswith(b"\x89PNG"):
                (out_dir / f"{stem}_orm.png").write_bytes(orm_bytes)

    mtl_path.write_text(
        f"# Generated for ActorCore AccuRIG from {glb_path.name}\n"
        f"newmtl hero_mat\n"
        f"Ka 1.000 1.000 1.000\n"
        f"Kd 1.000 1.000 1.000\n"
        f"Ks 0.100 0.100 0.100\n"
        f"d 1.0\n"
        f"illum 2\n"
        f"map_Kd {albedo_name}\n",
        encoding="utf-8",
    )

    lines: list[str] = [
        f"# Exported from {glb_path.name}",
        f"mtllib {mtl_name}",
        f"o {stem}",
    ]
    for x, y, z in positions:
        lines.append(f"v {x:.6f} {y:.6f} {z:.6f}")

    has_uv = uvs is not None
    if uvs is not None:
        for u, v in uvs:
            # glTF V=0 is top; Wavefront OBJ V=0 is bottom.
            lines.append(f"vt {u:.6f} {(1.0 - v):.6f}")

    has_n = normals is not None
    if normals is not None:
        for nx, ny, nz in normals:
            lines.append(f"vn {nx:.6f} {ny:.6f} {nz:.6f}")

    lines.append("usemtl hero_mat")
    tris = indices.reshape(-1, 3) + 1
    if has_uv and has_n:
        for a, b, c in tris:
            lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}")
    elif has_uv:
        for a, b, c in tris:
            lines.append(f"f {a}/{a} {b}/{b} {c}/{c}")
    elif has_n:
        for a, b, c in tris:
            lines.append(f"f {a}//{a} {b}//{b} {c}//{c}")
    else:
        for a, b, c in tris:
            lines.append(f"f {a} {b} {c}")

    obj_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    obj_mb = obj_path.stat().st_size / (1024 * 1024)
    print(f"[OBJ] {obj_path} ({obj_mb:.2f} MB) | verts={len(positions)} | tris={len(tris)}")


def main() -> None:
    RIGGED_DIR.mkdir(parents=True, exist_ok=True)
    for glb_path, stem in DEFAULT_HERO_EXPORTS:
        convert_glb_to_obj(glb_path, stem, OUT_DIR)
    print(f"[DONE] AccuRIG input folder: {OUT_DIR}")
    print(f"[DONE] Drop rigged exports in: {RIGGED_DIR}")


if __name__ == "__main__":
    main()
