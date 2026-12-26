#!/usr/bin/env python3
"""Cut every capture in ../captures out of the game board -> transparent RGBA.

  captures/masked/   full 1900x925 frame
  captures/cropped/  same, cropped tight to the card (box printed below)

Uses the soft edge from derive_edge_alpha.py (drop shadow + translucent torn paper, solved from the captures
taken in front of the plain board) - run that first if card_edge_template.npz is missing or masks changed.
"""
import glob
from pathlib import Path
import numpy as np
from PIL import Image
import derive_edge_alpha as E

CAPS = Path(__file__).resolve().parent.parent / "captures"

def crop_box(alpha):
    ys, xs = np.nonzero(alpha >= 0.5)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1

def main():
    if not (E.RIG / "card_edge_template.npz").exists():
        t = E.derive(); E.save_template(t)
    t = E.load_template(); a = E.final_alpha(t); box = crop_box(a)
    print("crop box", box, "->", box[2]-box[0], "x", box[3]-box[1])
    (CAPS / "masked").mkdir(exist_ok=True); (CAPS / "cropped").mkdir(exist_ok=True)
    for p in sorted(glob.glob(str(CAPS / "*.png"))):
        cap = np.array(Image.open(p).convert("RGB"))
        if cap.shape[:2] != a.shape: print("SKIP", p); continue
        im = Image.fromarray(E.apply_template(cap, t, a))
        im.save(CAPS / "masked" / Path(p).name); im.crop(box).save(CAPS / "cropped" / Path(p).name)
    print("done")

if __name__ == "__main__":
    main()
