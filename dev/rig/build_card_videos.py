#!/usr/bin/env python3
"""Card-wall videos (ProRes 4444, transparent background) built from captures/animated/*.webp.

  1_all45_1080.mov      all 45 on one 1920x1080 screen
  2a_first23_1080.mov   first 23 cards (alphabetical), 1920x1080
  2b_last22_1080.mov    last 22 cards, 1920x1080
  3_all45_tall.mov      all 45 in 3 columns, 1920 wide and tall (scroll it in Resolve)

Timing: the animation loops every 24 frames x 50 ms = 1.2 s. 30 fps (36 video frames per loop, art frames
repeat in a 2-1 pattern), 8 loops = 9.6 s. Change LOOPS / FPS below."""
import glob, math, struct, subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image

DEV = Path(__file__).resolve().parent.parent
SRC = DEV / "captures" / "effected" / "paper" / "animated"   # cards with the outer stroke + shadow (padded 48px)
OUT = DEV / "captures" / "videos"
FPS, LOOPS, ART_FRAMES = 30, 8, 24              # art plays at 20 fps; at 30 fps the 1.2 s loop is exactly 36 video frames
LOOP_FRAMES = FPS * ART_FRAMES * 50 // 1000      # 36
CARD_AR = 996 / 1897                             # height / width of an effected (padded) card
MARGIN, GAP = 20, 4                              # the padding supplies most of the visible gap

def webp_frames(path):
    """Decode to exactly 24 RGBA frames (the encoder merged identical neighbours; expand by duration)."""
    d = open(path, "rb").read(); i = 12; durs = []
    while i < len(d) - 8:
        tag = d[i:i+4]; sz = struct.unpack("<I", d[i+4:i+8])[0]
        if tag == b"ANMF": durs.append(int.from_bytes(d[i+8+12:i+8+15], "little"))
        i += 8 + sz + (sz & 1)
    im = Image.open(path); out = []
    for k in range(im.n_frames):
        im.seek(k); fr = im.convert("RGBA").copy()
        out += [fr] * max(1, round(durs[k] / 50))
    assert len(out) == ART_FRAMES, (path, len(out))
    return out

def layout(n, cols, W, H, top_align=False):
    w = (W - 2*MARGIN - (cols-1)*GAP) // cols; h = round(w * CARD_AR)
    rows = math.ceil(n / cols); block_h = rows*h + (rows-1)*GAP
    y0 = MARGIN if top_align else (H - block_h) // 2
    pos = []
    for r in range(rows):
        k = min(cols, n - r*cols); row_w = k*w + (k-1)*GAP; x0 = (W - row_w) // 2
        pos += [(x0 + c*(w+GAP), y0 + r*(h+GAP)) for c in range(k)]
    return w, h, pos, block_h

def scaled(frames, w, h):
    return [np.array(f.convert("RGBa").resize((w, h), Image.LANCZOS).convert("RGBA")) for f in frames]

def build(name, names, cols, W, H=None, tall=False):
    n = len(names)
    if tall:
        w, h, pos, block = layout(n, cols, W, 10**6, top_align=True); H = block + 2*MARGIN
        H += H % 2; w, h, pos, _ = layout(n, cols, W, H, top_align=True)
    else:
        w, h, pos, _ = layout(n, cols, W, H)
    print(f"{name}: {n} cards, {cols} cols, card {w}x{h}, canvas {W}x{H}", flush=True)
    canvases = [np.zeros((H, W, 4), np.uint8) for _ in range(ART_FRAMES)]
    for (x, y), nm in zip(pos, names):
        for k, fr in enumerate(scaled(webp_frames(SRC / f"{nm}.webp"), w, h)):
            canvases[k][y:y+h, x:x+w] = fr
    raw = [c.tobytes() for c in canvases]
    OUT.mkdir(exist_ok=True)
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{W}x{H}", "-r", str(FPS),
           "-i", "-", "-c:v", "prores_ks", "-profile:v", "4", "-pix_fmt", "yuva444p10le", "-vendor", "apl0",
           "-r", str(FPS), str(OUT / name)]
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    for _ in range(LOOPS):
        for t in range(LOOP_FRAMES): p.stdin.write(raw[t * 20 // FPS])
    p.stdin.close(); p.wait()
    print(f"  wrote {name} ({LOOPS*LOOP_FRAMES/FPS:.1f}s)", flush=True)

if __name__ == "__main__":
    names = sorted(Path(f).stem for f in glob.glob(str(SRC / "*.webp"))); assert len(names) == 45
    which = sys.argv[1:] or ["1", "2", "3"]
    if "1" in which: build("1_all45_1080.mov", names, 7, 1920, 1080)
    if "2" in which:
        build("2a_first23_1080.mov", names[:23], 5, 1920, 1080)
        build("2b_last22_1080.mov", names[23:], 5, 1920, 1080)
    if "3" in which: build("3_all45_tall.mov", names, 3, 1920, tall=True)
