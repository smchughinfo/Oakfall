#!/usr/bin/env python3
"""
Builds an Armello-compatible card art texture from a single source image.

Armello card art is a 4096x4096 sheet packed as a 4-col x 8-row grid of
1024x512 frames (an animation flipbook), filled in row-major order, 32
slots max. Real cards like CON08 (Mountain Moss) only fill 24 of them,
leaving 8 black - but the per-card sprite/frame metadata that decides
which slots actually get shown during playback lives elsewhere (a UIAtlas
component we don't touch), so a non-animated card can't safely assume
"24 filled, matching CON08's pattern" is enough; a periodic black flash
was observed when the player cycles into one of the blank cells. Filling
all 32 slots removes the possibility of ever landing on a blank one.

Usage:
    python3 build_card_texture.py <source_image> <output_png>
"""
import sys
from PIL import Image

COLS, ROWS = 4, 8
FRAME_W, FRAME_H = 1024, 512
SHEET_W, SHEET_H = COLS * FRAME_W, ROWS * FRAME_H
FILLED_FRAMES = 32  # fill every slot - no blanks the player could land on


def build_frame(source_path: str) -> Image.Image:
    src = Image.open(source_path).convert("RGB")
    target_ratio = FRAME_W / FRAME_H
    src_ratio = src.width / src.height

    # Cover-crop to the 2:1 frame aspect, then resize to exact frame size.
    if src_ratio > target_ratio:
        new_w = int(src.height * target_ratio)
        left = (src.width - new_w) // 2
        src = src.crop((left, 0, left + new_w, src.height))
    else:
        new_h = int(src.width / target_ratio)
        top = (src.height - new_h) // 2
        src = src.crop((0, top, src.width, top + new_h))

    return src.resize((FRAME_W, FRAME_H), Image.LANCZOS)


def build_sheet(frame: Image.Image) -> Image.Image:
    sheet = Image.new("RGB", (SHEET_W, SHEET_H), (0, 0, 0))
    for i in range(FILLED_FRAMES):
        r, c = divmod(i, COLS)
        sheet.paste(frame, (c * FRAME_W, r * FRAME_H))
    return sheet


def main():
    if len(sys.argv) != 3:
        print(f"Usage: {sys.argv[0]} <source_image> <output_png>")
        sys.exit(1)

    source_path, output_path = sys.argv[1], sys.argv[2]
    frame = build_frame(source_path)
    sheet = build_sheet(frame)
    sheet.save(output_path)
    print(f"Wrote {output_path} ({sheet.width}x{sheet.height}, {FILLED_FRAMES} frames filled)")


if __name__ == "__main__":
    main()
