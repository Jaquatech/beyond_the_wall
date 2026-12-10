"""Generate storyteller voiceover MP3s for all NordicStoryCatalog beats using edge-tts."""

from __future__ import annotations

import argparse
import asyncio
import re
import subprocess
import sys
import time
from pathlib import Path

import edge_tts
import imageio_ffmpeg


def split_into_subtitle_beats(raw_body: str) -> list[str]:
    """Mirror StoryScreenOverlay.SplitIntoSubtitleBeats verbatim."""
    dest: list[str] = []
    if not raw_body or not raw_body.strip():
        return ["..."]

    paragraphs = [p for p in re.split(r"\n\n|\n", raw_body) if p]
    for para in paragraphs:
        trimmed = para.strip()
        if not trimmed:
            continue
        if len(trimmed) <= 135:
            dest.append(trimmed)
            continue

        start = 0
        while start < len(trimmed):
            search_from = min(len(trimmed) - 1, start + 55)
            dot = trimmed.find(". ", search_from)
            if dot < 0 or dot - start > 175:
                dest.append(trimmed[start:].strip())
                break
            dest.append(trimmed[start : dot + 1].strip())
            start = dot + 2

    if not dest:
        dest.append(raw_body.strip())
    return dest


def unescape_cs_string(raw: str) -> str:
    return (
        raw.replace(r"\"", '"')
        .replace(r"\n", "\n")
        .replace(r"\r", "\r")
        .replace(r"\t", "\t")
        .replace(r"\\", "\\")
    )


def parse_catalog(catalog_path: Path) -> list[tuple[str, int, int, str]]:
    """Parse NordicStoryCatalog.cs into (story_id, slide_idx, beat_idx, text) tuples."""
    text = catalog_path.read_text(encoding="utf-8")

    story_blocks = list(re.finditer(r'\bStoryId\s*=\s*(PrologueStoryId|"([^"]+)")', text))
    prologue_const = re.search(r'PrologueStoryId\s*=\s*"([^"]+)"', text)
    if not prologue_const:
        raise RuntimeError("Could not resolve PrologueStoryId constant")
    prologue_id = prologue_const.group(1)

    slide_pattern = re.compile(
        r'new\(\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"\s*,\s*StoryIllustrationKind\.\w+\s*\)',
        re.DOTALL,
    )

    entries: list[tuple[str, int, int, str]] = []
    for idx, m in enumerate(story_blocks):
        story_id = prologue_id if m.group(1) == "PrologueStoryId" else m.group(2)
        block_start = m.end()
        block_end = story_blocks[idx + 1].start() if idx + 1 < len(story_blocks) else len(text)
        block = text[block_start:block_end]

        slides = list(slide_pattern.finditer(block))
        if not slides:
            raise RuntimeError(f"No slides found for story {story_id}")

        for slide_idx, sm in enumerate(slides):
            body = unescape_cs_string(sm.group(2))
            beats = split_into_subtitle_beats(body)
            for beat_idx, beat_text in enumerate(beats):
                entries.append((story_id, slide_idx, beat_idx, beat_text))

    return entries


def probe_duration_seconds(ffmpeg_exe: str, mp3_path: Path) -> float | None:
    proc = subprocess.run([ffmpeg_exe, "-i", str(mp3_path)], capture_output=True, text=True)
    m = re.search(r"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)", proc.stderr)
    if not m:
        return None
    h, mn, s = int(m.group(1)), int(m.group(2)), float(m.group(3))
    return h * 3600 + mn * 60 + s


async def generate_one(
    sem: asyncio.Semaphore,
    out_path: Path,
    text: str,
    voice: str,
    rate: str,
    pitch: str,
) -> None:
    async with sem:
        tmp_path = out_path.with_suffix(".mp3.tmp")
        communicate = edge_tts.Communicate(text=text, voice=voice, rate=rate, pitch=pitch)
        await communicate.save(str(tmp_path))
        if not tmp_path.exists() or tmp_path.stat().st_size <= 128:
            raise RuntimeError(f"Generated empty clip for {out_path.name}")
        tmp_path.replace(out_path)


async def generate_all(
    entries: list[tuple[str, int, int, str]],
    out_dir: Path,
    voice: str,
    rate: str,
    pitch: str,
    concurrency: int = 6,
) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    sem = asyncio.Semaphore(concurrency)
    tasks = [
        generate_one(
            sem,
            out_dir / f"{story_id}_s{slide_idx}_b{beat_idx}.mp3",
            beat_text,
            voice,
            rate,
            pitch,
        )
        for story_id, slide_idx, beat_idx, beat_text in entries
    ]
    await asyncio.gather(*tasks)


def main(argv: list[str] | None = None) -> int:
    repo_root = Path(__file__).resolve().parent.parent
    default_catalog = repo_root / "src" / "Scripts" / "Core" / "RPG" / "NordicStoryCatalog.cs"
    default_out = repo_root / "src" / "Assets" / "Audio" / "Narration"

    parser = argparse.ArgumentParser(description="Generate story narration MP3s via edge-tts.")
    parser.add_argument("--voice", default="en-US-ChristopherNeural", help="edge-tts voice name")
    parser.add_argument("--rate", default="+0%", help="edge-tts speaking rate (e.g. +0%%, +5%%)")
    parser.add_argument("--pitch", default="-3Hz", help="edge-tts pitch adjustment (e.g. -3Hz)")
    parser.add_argument("--filter", default="", help="Optional substring filter on story_id")
    parser.add_argument("--allow-new", action="store_true", help="Allow newly added story beats not yet in out-dir")
    parser.add_argument("--catalog", default=str(default_catalog), help="Path to NordicStoryCatalog.cs")
    parser.add_argument("--out-dir", default=str(default_out), help="Destination Narration folder")
    args = parser.parse_args(argv if argv is not None else sys.argv[1:])

    catalog_path = Path(args.catalog)
    out_dir = Path(args.out_dir)

    all_entries = parse_catalog(catalog_path)
    expected_names = {f"{s}_s{si}_b{bi}.mp3" for s, si, bi, _ in all_entries}
    existing_names = {p.name for p in out_dir.glob("*.mp3")} if out_dir.is_dir() else set()

    if existing_names and expected_names != existing_names:
        missing = sorted(existing_names - expected_names)
        extra = sorted(expected_names - existing_names)
        if missing or not args.allow_new:
            print(f"ERROR: Parsed beat filenames do not match existing MP3s!\n  missing={missing}\n  extra={extra}", file=sys.stderr)
            return 2

    target_entries = (
        [e for e in all_entries if args.filter in e[0]]
        if args.filter
        else all_entries
    )
    if not target_entries:
        print(f"No stories matched filter={args.filter!r}", file=sys.stderr)
        return 1

    print(
        f"Verified {len(all_entries)} beat mappings (parity OK). "
        f"Generating {len(target_entries)} clips with voice={args.voice}, rate={args.rate}, pitch={args.pitch}..."
    )
    t0 = time.perf_counter()
    asyncio.run(generate_all(target_entries, out_dir, args.voice, args.rate, args.pitch))
    elapsed = time.perf_counter() - t0
    print(f"Generated {len(target_entries)} MP3s in {elapsed:.1f}s.\n")

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    prologue_slides: dict[int, float] = {}
    print("Prologue durations:")
    for s, si, bi, _ in all_entries:
        if "prologue" not in s:
            continue
        p = out_dir / f"{s}_s{si}_b{bi}.mp3"
        dur = probe_duration_seconds(ffmpeg_exe, p) or 0.0
        prologue_slides[si] = prologue_slides.get(si, 0.0) + dur
        print(f"  {p.name}: {dur:.2f}s")

    print("\nPrologue total spoken duration per slide:")
    for si in sorted(prologue_slides):
        print(f"  Scene {si + 1} (s{si}): {prologue_slides[si]:.2f}s")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
