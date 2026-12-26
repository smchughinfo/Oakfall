#!/usr/bin/env python3
"""storm.py "<card>" --src TAG --tag NAME  -- tornado + thunderstorm pass for wyldwind passage.
 * leaves orbit COUNTER-CLOCKWISE (seen from above) on rings fitted to the painted funnel: centre x(y), semi-axis a(y), flattening b/a, ring tilt
 * clouds in the purple sky drift a few px (masked, feathered) and light up from inside with staggered lightning strikes (no bolts; glow lobes + stutter)
 * leaves pick up the flash light as it happens.  Everything is a whole number of cycles / decays inside the loop -> exact loop."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--n", type=int, default=28); ap.add_argument("--flash", type=float, default=0.45); ap.add_argument("--drift", type=float, default=4.0)
ap.add_argument("--leafalpha", type=float, default=0.8); ap.add_argument("--seed", type=int, default=12); ap.add_argument("--cw", action="store_true"); ap.add_argument("--leaflight_at", type=int, default=-1)
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
rng = np.random.default_rng(a.seed)
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
base = fr[0]; hsv = cv2.cvtColor((base * 255).astype(np.uint8)[:, :, ::-1], cv2.COLOR_RGB2HSV)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
# ---- fitted funnel rings (pixels, measured off the painting): y, centre x, semi-major a, semi-minor b, ring tilt (deg, negative = right side higher)
ring = np.array([[60, 790, 175, 52, -14], [130, 790, 142, 43, -13], [190, 795, 112, 34, -12], [250, 805, 88, 27, -11], [315, 822, 100, 28, -10]], np.float32)
def fit(y):
    return [np.interp(y, ring[:, 0], ring[:, k]) for k in range(1, 5)]
# ---- cloud mask (purple storm sky), feathered, kept off trees/funnel highlights
H_, S_, V_ = hsv[..., 0], hsv[..., 1], hsv[..., 2]
Kc = ((H_ >= 118) & (H_ <= 168) & (S_ >= 22) & (V_ >= 40)).astype(np.float32); Kc[int(0.36 * H):] = 0; Kc[:, :int(0.38 * W)] = 0
Kc = cv2.GaussianBlur(cv2.morphologyEx(Kc, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)), (0, 0), 7); Kc = np.clip(Kc * 1.6, 0, 1)
# ---- lightning: strikes inside the clouds (x, y fractions, start frame, size px, strength); staggered stutter envelopes
ENV = np.array([0.35, 1.0, 0.2, 0.75, 0.45, 0.2, 0.08])
strikes = [(0.58, 0.10, 4, 150, 1.0), (0.82, 0.06, 7, 120, 0.7), (0.70, 0.18, 19, 150, 0.9), (0.92, 0.12, 22, 110, 0.6), (0.50, 0.16, 26, 110, 0.5)]
def flash_at(t):    # light field L(y,x) at frame t (sum of lobes), 0..~1.3
    L = np.zeros((H, W), np.float32)
    for sx, sy, t0, sz, k in strikes:
        i = (t - t0) % N
        if i < len(ENV): L += np.exp(-(((xx - sx * W) / (sz * 1.5)) ** 2 + ((yy - sy * H) / sz) ** 2)) * ENV[i] * k
    return L
LF = [flash_at(t) for t in range(N)]
if a.leaflight_at >= 0:   # leaves lit by the SAME soft flash flash.py put in the source frames (its envelope + light-source falloff), no extra cloud lightning drawn
    FE = np.zeros(N); FP = [0.35, 1.0, 0.2, 0.75, 0.45, 0.2, 0.08]
    for i_, v_ in enumerate(FP): FE[(a.leaflight_at + i_) % N] = v_
    fmask = (np.clip(0.12 + 0.88 * np.exp(-np.hypot(xx - 0.7 * W, (yy - 0.12 * H) * 1.4) / 300), 0, 1) * (0.5 + 0.5 * (1 - yy / H * 0.6))).astype(np.float32)
    LF = [fmask * FE[t] for t in range(N)]
tint = np.array([0.80, 0.76, 1.0], np.float32)
# ---- leaves on fitted rings
cols = [np.array(c, np.float32) for c in ([0.16, 0.11, 0.07], [0.22, 0.16, 0.08], [0.78, 0.52, 0.2], [0.55, 0.33, 0.14], [0.2, 0.25, 0.1])]
leaves = []
for i in range(a.n):
    y = rng.uniform(70, 320); cx, A, B, tl = fit(y)
    leaves.append(dict(y=y, cx=cx, A=A * rng.uniform(0.55, 1.05), B=B, tl=np.radians(tl), k=int(rng.choice([1, 1, 2])), ph=rng.uniform(0, 2 * np.pi), sz=rng.uniform(2.6, 5.6) * (1.25 - 0.45 * (y - 70) / 250), c=cols[int(rng.integers(0, len(cols)))] * rng.uniform(0.85, 1.2), flap=rng.uniform(0, 6.28)))
sgn = 1 if a.cw else -1      # counter-clockwise seen from above: the near (lower) side travels to the right
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    th = 2 * np.pi * t / N; img = fr[t]
    if a.drift:   # slow cloud drift: shifted copy blended in only inside the cloud mask
        dx, dy = a.drift * np.sin(th), 0.4 * a.drift * np.cos(th)
        M = np.float32([[1, 0, dx], [0, 1, dy]]); sh = cv2.warpAffine(img, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
        img = img * (1 - Kc[..., None]) + sh * Kc[..., None]
    out = img.copy(); L = LF[t]
    if a.flash > 0 and L.any():   # lightning light inside the clouds (strongest where cloud is), plus a trace on the funnel's upper bands
        lay = np.clip(L * (0.15 + 0.85 * Kc) * a.flash, 0, 1)[..., None] * tint
        out = 1 - (1 - out) * (1 - lay)
    items = []
    for lf in leaves:
        ang = sgn * lf["k"] * th + lf["ph"]; X, Y = lf["A"] * np.cos(ang), lf["B"] * np.sin(ang); c, s = np.cos(lf["tl"]), np.sin(lf["tl"])
        items.append((np.sin(ang), lf["cx"] + X * c - Y * s, lf["y"] + X * s + Y * c + 4 * np.sin(th + lf["flap"]), lf, ang))
    for depth, x, y, lf, ang in sorted(items, key=lambda z: z[0]):
        al = a.leafalpha * (0.55 + 0.45 * (depth > 0)); pad = 10; xi, yi = int(x), int(y)
        if not (pad < xi < W - pad and pad < yi < H - pad): continue
        lit = min(1.0, 2.2 * float(L[yi, xi]))     # leaf catches the lightning where it flashes
        col = lf["c"] * (1 - lit) + np.array([0.93, 0.9, 1.0], np.float32) * lit
        patch = np.zeros((2 * pad, 2 * pad), np.float32); tang = np.degrees(np.arctan2(np.cos(ang) * lf["B"], -np.sin(ang) * lf["A"]))
        sz = lf["sz"] * (0.8 + 0.3 * depth); cv2.ellipse(patch, (pad, pad), (max(1, int(sz * (0.6 + 0.4 * abs(np.cos(3 * ang + lf["flap"]))) + 1)), max(1, int(sz * 0.42))), tang, 0, 360, 1.0, -1, cv2.LINE_AA)
        patch = cv2.GaussianBlur(patch, (0, 0), 0.6) * min(1.0, al + 0.2 * lit); sl = (slice(yi - pad, yi + pad), slice(xi - pad, xi + pad))
        out[sl] = out[sl] * (1 - patch[..., None]) + patch[..., None] * col
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
