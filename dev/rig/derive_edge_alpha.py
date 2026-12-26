#!/usr/bin/env python3
"""Soft outer edge (drop shadow + translucent torn paper) for card captures.

The board behind the card differs between captures, so it can't be un-mixed per card. But only ~10
captures were taken in front of rig/plain_background.png (known board B). On those,
    capture = a*C + (1-a)*B   with C = black (drop shadow) or pale paper.
The edge is the same template on every card, so: solve (a, C) once from those cards wherever they agree
with each other, then paste that template (colour+alpha) over every card's edge ring. Anything that
doesn't fit (real card border/art) is left as the card's own opaque pixels.
Writes rig/card_edge_template.png (RGBA; alpha 0 outside, 255 = 'use the card's own pixel' where
marked by rig/card_edge_use.png)."""
import glob
import cv2, numpy as np
from PIL import Image
from pathlib import Path

RIG = Path(__file__).resolve().parent; CAPS = RIG.parent / "captures"
OUTER_PX, INNER_PX, STD_MAX, RESID_MAX, PLAIN_ERR = 26, 38, 6.0, 16.0, 6.0
W = np.array([228, 225, 195], np.float32)

def load(p): return np.array(Image.open(p).convert("RGB")).astype(np.float32)
def ell(r): return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2*r+1, 2*r+1))

def plain_cards(B, far):
    out = []
    for p in sorted(glob.glob(str(CAPS / "*.png"))):
        if np.abs(load(p)[far] - B[far]).mean() < PLAIN_ERR: out.append(p)
    return out

def derive():
    B = load(RIG / "plain_background.png")
    b = (np.array(Image.open(RIG / "card_mask_binary.png")) > 127).astype(np.uint8)
    outer = cv2.dilate(b, ell(OUTER_PX)) > 0
    inner = cv2.erode(b, ell(INNER_PX)) > 0
    far = cv2.dilate(b, ell(61)) == 0
    ps = plain_cards(B, far); print(len(ps), "captures share the plain-background board")
    stack = np.stack([load(p) for p in ps]); m = stack.mean(0); s = stack.std(0).max(2)
    consistent = s < STD_MAX
    # shadow model: m = (1-a) B ; paper model: m - B = a (W - B)
    a_s = np.clip(1 - (m*B).sum(2) / np.maximum((B*B).sum(2), 1), 0, 1)
    r_s = np.abs(m - (1-a_s)[..., None]*B).max(2)
    d = W - B
    a_p = np.clip(((m-B)*d).sum(2) / np.maximum((d*d).sum(2), 1), 0, 1)
    r_p = np.abs(m - (a_p[..., None]*W + (1-a_p)[..., None]*B)).max(2)
    use_p = r_p < r_s
    a = np.where(use_p, a_p, a_s); r = np.where(use_p, r_p, r_s)
    fits = consistent & (r <= RESID_MAX)
    # keep fitted pixels only if they connect to the outside (not stray fits on card art)
    ring = outer & ~inner
    tmpl_use = fits & ring
    a = np.where(a < 0.04, 0, a)
    C = np.where((a > 0.04)[..., None], (m - (1-a)[..., None]*B) / np.maximum(a, 0.04)[..., None], 0)
    A = a.copy(); A[~outer] = 0
    boardlike = np.median(np.abs(stack - B).max(3), 0) < 25
    return dict(use=tmpl_use, A=A, C=np.clip(C, 0, 255), outer=outer, inner=inner, ring=ring, board=boardlike & ring, binary=b > 0, n=len(ps))

def final_alpha(t):
    """Universal alpha: 1 inside, 0 outside, template in the ring, unresolved ring pixels follow the hand-cleaned silhouette."""
    ring = t["ring"]
    a = np.where(t["binary"], 1.0, 0.0).astype(np.float32)          # unresolved -> silhouette
    a[ring & t["board"]] = 0                                       # flickering board stays out
    a[ring & t["use"]] = t["A"][ring & t["use"]]                   # solved shadow/paper
    a[t["inner"]] = 1; a[~t["outer"]] = 0
    return cv2.GaussianBlur(a, (0, 0), 0.7)

def apply_template(cap_rgb, t, a):
    """cap_rgb uint8 HxWx3 -> RGBA uint8 (template colour where the edge was solved)."""
    solved = t["ring"] & t["use"] & (t["A"] > 0.04)
    rgb = np.where(solved[..., None], t["C"], cap_rgb.astype(np.float32))
    return np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), (a*255+0.5).astype(np.uint8)])

def ring_geometry():
    """binary/outer/inner/ring all come from card_mask_binary.png, so only ring pixels need storing."""
    b = (np.array(Image.open(RIG / "card_mask_binary.png")) > 127).astype(np.uint8)
    outer = cv2.dilate(b, ell(OUTER_PX)) > 0; inner = cv2.erode(b, ell(INNER_PX)) > 0
    return b > 0, outer, inner, outer & ~inner

def save_template(t):
    idx = np.flatnonzero(t["ring"])
    np.savez_compressed(RIG / "card_edge_template.npz", idx=idx.astype(np.int32), use=t["use"].ravel()[idx],
                        board=t["board"].ravel()[idx], A=t["A"].ravel()[idx].astype(np.float16),
                        C=t["C"].reshape(-1, 3)[idx].astype(np.uint8))

def load_template():
    z = np.load(RIG / "card_edge_template.npz"); binary, outer, inner, ring = ring_geometry()
    shape = binary.shape; idx = z["idx"]
    use = np.zeros(shape, bool).ravel(); use[idx] = z["use"]
    board = np.zeros(shape, bool).ravel(); board[idx] = z["board"]
    A = np.zeros(shape, np.float32).ravel(); A[idx] = z["A"]
    C = np.zeros((shape[0]*shape[1], 3), np.float32); C[idx] = z["C"]
    return dict(use=use.reshape(shape), board=board.reshape(shape), A=A.reshape(shape), C=C.reshape(shape + (3,)),
                binary=binary, outer=outer, inner=inner, ring=ring)

if __name__ == "__main__":
    t = derive(); save_template(t); a = final_alpha(t)
    Image.fromarray((a*255+0.5).astype(np.uint8)).save(RIG / "card_edge_alpha.png")
    print("ring px", t["ring"].sum(), "solved", (t["ring"] & t["use"]).sum(), "board", (t["ring"] & t["board"]).sum())
