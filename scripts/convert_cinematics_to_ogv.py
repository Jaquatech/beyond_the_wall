"""Convert Google Flow .mp4 cinematics in src/Assets/Cinematics/raw/ to Godot-native .ogv (Theora + Vorbis)."""

from __future__ import annotations

import argparse
import subprocess
import sys
import time
from pathlib import Path

import imageio_ffmpeg


STEM_OVERRIDES: dict[str, str] = {
    "prologue_s1_v2": "prologue_s1_b0",
    "prologue_s1": "prologue_s1_b1",
    "pillagers_s0": "story_pillager_camps_s0",
    "pillagers_s1": "story_pillager_camps_s1",
    "pillagers_s2": "story_pillager_camps_s2",
}

SPEED_OVERRIDES: dict[str, float] = {
    "prologue_s0": 0.68,
}


def convert_all(raw_dir: Path, out_dir: Path, force: bool = False, only: str = "") -> int:
    if not raw_dir.is_dir():
        print(f"Raw cinematics folder does not exist: {raw_dir}")
        return 0

    mp4s = sorted(raw_dir.glob("*.mp4"), key=lambda p: p.name.lower())
    if not mp4s:
        print(f"No .mp4 files found in {raw_dir}")
        return 0

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    out_dir.mkdir(parents=True, exist_ok=True)
    converted = 0
    skipped = 0
    errors = 0

    for src in mp4s:
        out_stem = STEM_OVERRIDES.get(src.stem.lower(), src.stem)
        if only and only.lower() not in src.name.lower() and only.lower() not in out_stem.lower():
            continue
        dst = out_dir / f"{out_stem}.ogv"
        if not force and dst.exists() and dst.stat().st_size > 0 and dst.stat().st_mtime >= src.stat().st_mtime:
            print(f"[SKIP] {src.name} -> {dst.name} already up to date ({dst.stat().st_size / (1024 * 1024):.2f} MB)")
            skipped += 1
            continue

        t0 = time.perf_counter()
        speed = SPEED_OVERRIDES.get(out_stem, 1.0)
        vf = "scale='min(1280,iw)':-2"
        extra_audio: list[str] = []
        if abs(speed - 1.0) > 1e-3:
            vf = f"setpts={1.0 / speed:.4f}*PTS,{vf}"
            extra_audio = ["-af", f"atempo={speed:.4f}"]

        cmd = [
            ffmpeg_exe,
            "-i", str(src),
            "-vf", vf,
            *extra_audio,
            "-c:v", "libtheora",
            "-q:v", "8",
            "-c:a", "libvorbis",
            "-q:a", "5",
            "-y",
            str(dst),
        ]
        proc = subprocess.run(cmd, capture_output=True, text=True)
        elapsed = time.perf_counter() - t0
        if proc.returncode != 0 or not dst.exists() or dst.stat().st_size == 0:
            print(f"[ERROR] {src.name} failed (code={proc.returncode}): {proc.stderr[-500:]}")
            errors += 1
            continue

        in_mb = src.stat().st_size / (1024 * 1024)
        out_mb = dst.stat().st_size / (1024 * 1024)
        print(f"[CONVERTED] {src.name} ({in_mb:.2f} MB) -> {dst.name} ({out_mb:.2f} MB) in {elapsed:.1f}s")
        converted += 1

    print(f"\nDone: converted={converted}, skipped={skipped}, errors={errors}")
    return 1 if errors > 0 else 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Convert .mp4 cinematics to Godot .ogv (Ogg Theora + Vorbis).")
    repo_root = Path(__file__).resolve().parent.parent
    default_out = repo_root / "src" / "Assets" / "Cinematics"
    default_raw = default_out / "raw"
    parser.add_argument("--raw-dir", default=str(default_raw), help="Folder containing source .mp4 clips")
    parser.add_argument("--out-dir", default=str(default_out), help="Destination folder for Godot .ogv clips")
    parser.add_argument("--force", action="store_true", help="Re-encode even if .ogv is up to date")
    parser.add_argument("--only", default="", help="Optional substring filter on source filename or output stem")
    args = parser.parse_args(argv if argv is not None else sys.argv[1:])
    return convert_all(Path(args.raw_dir), Path(args.out_dir), force=args.force, only=args.only)


if __name__ == "__main__":
    raise SystemExit(main())
