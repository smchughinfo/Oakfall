#!/usr/bin/env python3
"""verify.py N : compare _build/r<N>/ (a fresh render from recipe.json) with the saved cards/<card>/frames<N>/."""
import os, sys, glob, cv2, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); N = int(sys.argv[1])
def load(d): return np.array([cv2.imread(f).astype(np.int16) for f in sorted(glob.glob(d + "/*.png"))])
rows = []
for c in sorted(os.listdir(HERE + "/cards")):
    a = load(f"{HERE}/cards/{c}/frames{N}"); b = load(f"{HERE}/_build/r{N}/{c}/work/frames_final")
    if a.shape != b.shape: rows.append((999.0, c, "shape", a.shape, b.shape)); continue
    d = np.abs(a - b); rows.append((round(float(d.mean()), 4), c, "max", int(d.max())))
for r in sorted(rows, reverse=True)[:12]: print(*r)
print("identical:", sum(r[0] == 0 for r in rows), " close (<0.25):", sum(0 < r[0] < 0.25 for r in rows), " off:", sum(r[0] >= 0.25 for r in rows), "of", len(rows))
