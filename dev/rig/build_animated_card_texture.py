#!/usr/bin/env python3
"""
Builds an Armello-compatible animated card art texture from a finalized
Card Studio export video.

Companion to build_card_texture.py (which packs a single static image,
repeated into all 32 slots, into the same 4x8 grid). This one instead
extracts every real frame from the source video and tiles them into the
32 slots. The game's per-card animation playback isn't something this
repo controls - per build_card_texture.py's own note, that metadata lives
elsewhere (a UIAtlas component) and always cycles through all 32 slots -
so every slot has to hold something coherent, not black. Repeating the
source clip's own frames keeps every internal tile boundary exactly as
smooth as the clip's own loop point, since Card Studio already built that
clip to loop seamlessly. Only the very last wrap (slot 31 -> slot 0) can
land on an arbitrary mid-loop cut, and only when 32 doesn't divide evenly
by the source's frame count - which is most of the time, since Card
Studio's frame counts are driven by trim length and loop-blend window
size, not by anything that targets 32 specifically.

Usage:
    python3 build_animated_card_texture.py <source_video> <output_png>
"""
import glob
import os
import subprocess
import sys
import tempfile

from PIL import Image

COLS, ROWS = 4, 8
FRAME_W, FRAME_H = 1024, 512
SHEET_W, SHEET_H = COLS * FRAME_W, ROWS * FRAME_H
SLOTS = 32


def extract_frames(video_path, tmp_dir):
    """Every frame of the source video, in order, as individual PNGs."""
    subprocess.run(
        ["ffmpeg", "-y", "-i", video_path, os.path.join(tmp_dir, "frame_%04d.png")],
        capture_output=True, check=True,
    )
    return sorted(glob.glob(os.path.join(tmp_dir, "frame_*.png")))


def to_sheet_frame(path):
    """Cover-crop to the 2:1 frame aspect and resize to exact frame size -
    same logic as build_card_texture.py's build_frame, applied
    defensively; Card Studio's crop tool should already produce 2:1
    content, but this guards against anything slightly off-ratio."""
    src = Image.open(path).convert("RGB")
    target_ratio = FRAME_W / FRAME_H
    src_ratio = src.width / src.height

    if src_ratio > target_ratio:
        new_w = int(src.height * target_ratio)
        left = (src.width - new_w) // 2
        src = src.crop((left, 0, left + new_w, src.height))
    else:
        new_h = int(src.width / target_ratio)
        top = (src.height - new_h) // 2
        src = src.crop((0, top, src.width, top + new_h))

    return src.resize((FRAME_W, FRAME_H), Image.LANCZOS)


def tile_to_slots(frames, slots=SLOTS):
    """Repeats the source frame sequence to fill exactly `slots` entries -
    full copies of the loop plus a prefix for the remainder, so every
    full-cycle boundary is the same seamless loop point Card Studio
    already built, and only the final wrap (if any) lands on an
    arbitrary mid-loop cut instead."""
    n = len(frames)
    if n == 0:
        raise ValueError("no frames to tile")
    full_tiles, remainder = divmod(slots, n)
    return (frames * full_tiles) + frames[:remainder]


def build_sheet(frame_images):
    sheet = Image.new("RGB", (SHEET_W, SHEET_H), (0, 0, 0))
    for i, frame in enumerate(frame_images):
        r, c = divmod(i, COLS)
        sheet.paste(frame, (c * FRAME_W, r * FRAME_H))
    return sheet


def main():
    if len(sys.argv) != 3:
        print(f"Usage: {sys.argv[0]} <source_video> <output_png>")
        sys.exit(1)

    video_path, output_path = sys.argv[1], sys.argv[2]
    with tempfile.TemporaryDirectory() as tmp_dir:
        frame_paths = extract_frames(video_path, tmp_dir)
        if not frame_paths:
            print(f"No frames extracted from {video_path}")
            sys.exit(1)
        sheet_frames = [to_sheet_frame(p) for p in frame_paths]
        tiled = tile_to_slots(sheet_frames)
        sheet = build_sheet(tiled)
        sheet.save(output_path)
        print(f"Wrote {output_path} ({sheet.width}x{sheet.height}, "
              f"{len(frame_paths)} real frames tiled to fill {SLOTS} slots)")


if __name__ == "__main__":
    main()
