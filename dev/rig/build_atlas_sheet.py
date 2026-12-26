#!/usr/bin/env python3
"""Pack 24 play-order frames (000..023.png) into the 4096x4096 sheet squares the
card's UIAtlas actually reads (Card_Anim01..24; same list on all 45 WYL cards).

Usage: build_atlas_sheet.py <frames_dir> <output_png>
"""
import sys
from PIL import Image

CELLS = [0,1,2,3,4,5,6,7,8,9,10,11,12,16,20,24,28,13,14,15,17,18,19,21]

frames = [Image.open(f"{sys.argv[1]}/{i:03d}.png").convert("RGB") for i in range(24)]
assert all(f.size == (1024, 512) for f in frames)
sheet = Image.new("RGB", (4096, 4096))
for cell in range(32):  # squares the game never reads just get frame 0
    f = frames[CELLS.index(cell)] if cell in CELLS else frames[0]
    sheet.paste(f, (cell % 4 * 1024, cell // 4 * 512))
sheet.save(sys.argv[2])
