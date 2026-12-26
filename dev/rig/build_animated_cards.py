#!/usr/bin/env python3
"""Animated card images: composite each card's 24 art frames into its in-game capture.

The art sits under the card frame at a fixed place: 1024x512 frame scaled to 1800x900,
offset (30,0) in the 1900x925 capture. The art-visible "window" is the same on every card,
so it is derived once (pixels where capture == art, on nearly every card) and reused.
Output: captures/animated/<card>.webp , cropped like captures/cropped."""
import glob, os, sys
sys.path.insert(0, str(__import__('pathlib').Path(__file__).resolve().parent))
import derive_edge_alpha as E
from apply_card_mask import crop_box
import cv2, numpy as np
from PIL import Image
from pathlib import Path

DEV = Path(__file__).resolve().parent.parent
CAPS = DEV / "captures"; ANIM = DEV / "animations" / "cards"; OUT = CAPS / "animated"
W, H, OX, OY = 1800, 900, 30, 0
CROP = (29, 0, 1830, 900)
FRAME_MS = 50  # ~20 fps, what the game plays
DIFF = 40

def placed(frame_bgr):
    f = cv2.resize(frame_bgr, (W, H), interpolation=cv2.INTER_CUBIC)
    can = np.zeros((925, 1900, 3), np.uint8); can[OY:OY+H, OX:OX+W] = f
    return can

def cards():
    for p in sorted(glob.glob(str(CAPS / "*.png"))):
        n = Path(p).stem
        if (ANIM / n / "frames24" / "000.png").exists(): yield n, p

def best_frame(cap, frames):
    rect = (slice(300, 700), slice(900, 1700))
    errs = [np.abs(cap[rect].astype(int) - placed(f)[rect].astype(int)).sum(2).mean() for f in frames]
    return int(np.argmin(errs)), min(errs)

def load(n): return [cv2.imread(str(ANIM / n / "frames24" / f"{k:03d}.png")) for k in range(24)]

def universal_mask(items):
    acc = np.zeros((925, 1900), np.float32)
    for n, cap, frames in items:
        k, _ = best_frame(cap, frames)
        acc += (np.abs(cap.astype(int) - placed(frames[k]).astype(int)).sum(2) < DIFF)
    return acc / len(items)

if __name__ == "__main__":
    items = []
    for n, p in cards():
        items.append((n, cv2.imread(p), load(n)))
    print(len(items), "cards")
    for n, cap, fr in items:
        k, e = best_frame(cap, fr); print(f"  {n}: captured frame {k}, err {e:.1f}") if e > 12 else None
    frac = universal_mask(items)
    win = (frac >= 0.9).astype(np.uint8)
    win[:OY] = 0; win[OY+H:] = 0; win[:, :OX] = 0; win[:, OX+W:] = 0
    win = cv2.morphologyEx(win, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    # keep real window blobs only, fill speckle holes (art that coincidentally differed)
    n_, lab, st, _ = cv2.connectedComponentsWithStats(win)
    keep = np.zeros_like(win)
    for i in range(1, n_):
        if st[i, cv2.CC_STAT_AREA] > 20000: keep[lab == i] = 1
    inv = (1 - keep).astype(np.uint8)
    n_, lab, st, _ = cv2.connectedComponentsWithStats(inv)
    for i in range(1, n_):
        if st[i, cv2.CC_STAT_AREA] < 3000: keep[lab == i] = 1
    win = cv2.erode(keep, np.ones((3, 3), np.uint8))
    m = cv2.GaussianBlur(win.astype(np.float32), (0, 0), 1.0)[..., None]
    cv2.imwrite(str(DEV / "rig" / "art_window_mask.png"), (m[..., 0] * 255).astype(np.uint8))
    tmpl = E.load_template(); alpha_f = E.final_alpha(tmpl); CROPBOX = crop_box(alpha_f)
    OUT.mkdir(exist_ok=True)
    for n, cap, fr in items:
        outs = []
        for f in fr:
            base = E.apply_template(cv2.cvtColor(cap, cv2.COLOR_BGR2RGB), tmpl, alpha_f)   # card edge + frame, RGBA
            comp = base[..., :3].astype(np.float32)[..., ::-1] * (1 - m) + placed(f).astype(np.float32) * m
            rgb = cv2.cvtColor(np.clip(comp, 0, 255).astype(np.uint8), cv2.COLOR_BGR2RGB)
            im = Image.fromarray(np.dstack([rgb, base[..., 3]])).crop(CROPBOX)
            outs.append(im)
        outs[0].save(OUT / f"{n}.webp", save_all=True, append_images=outs[1:], duration=FRAME_MS, loop=0, quality=90, alpha_quality=100, method=4)
        print("wrote", n)
