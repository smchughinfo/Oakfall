#!/usr/bin/env python3
"""fx.py "<card>" --tag NAME [--parallax 5] [--bloom 0.12] [--shafts 0.12] [--motes 60] [--fog 0.08]
Procedural 32-frame / 24fps seamless loop built ONLY from the original card art (no AI repaint -> no flicker).
Every time-varying quantity is a sum of integer-cycle sines of theta=2*pi*t/32, so the loop is exact.
Writes cards-x/<card>/NN_<tag>.gif (+ .mp4 at true 24fps), NN sequential. Frames in <card>/work/frames_<tag>/.
--parallax needs <card>/work/depth.png (the depth-map script was removed; parallax is banned, see notes.md)."""
import os, re, sys, argparse, subprocess, shutil
import numpy as np, cv2

W, H, N, FPS = 1024, 512, 32, 24
here = os.path.dirname(os.path.abspath(__file__))
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--tag", required=True)
ap.add_argument("--parallax", type=float, default=0); ap.add_argument("--bloom", type=float, default=0)
ap.add_argument("--shafts", type=float, default=0); ap.add_argument("--motes", type=int, default=0)
ap.add_argument("--fog", type=float, default=0); ap.add_argument("--seed", type=int, default=7)
ap.add_argument("--roi", default="0.15,0.0,0.65,0.7", help="x0,y0,x1,y1 (fractions) where light/shafts/motes live")
ap.add_argument("--light", default="0.35,0.0", help="x,y (fractions) of light source for shaft direction")
a = ap.parse_args()
rng = np.random.default_rng(a.seed)
d = os.path.join(here, a.card)

def load(p, gray=False):
    im = cv2.imread(p, cv2.IMREAD_GRAYSCALE if gray else cv2.IMREAD_COLOR)
    h, w = im.shape[:2]; nw = int(round(h * 2))          # cover-crop to 2:1
    x0 = max((w - nw) // 2, 0); im = im[:, x0:x0 + min(nw, w)]
    if im.shape[1] < h * 2: im = im[: int(im.shape[1] / 2)]
    return cv2.resize(im, (W, H), interpolation=cv2.INTER_AREA)

base = load(d + "/00_original.jpg")[:, :, ::-1].astype(np.float32) / 255            # RGB 0..1
luma = cv2.cvtColor(base, cv2.COLOR_RGB2GRAY)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
x0, y0, x1, y1 = [float(v) for v in a.roi.split(",")]
roi = np.clip(1 - np.maximum.reduce([(x0 * W - xx) / 120, (xx - x1 * W) / 120, (y0 * H - yy) / 90, (yy - y1 * H) / 90]), 0, 1)
roi = cv2.GaussianBlur(roi, (0, 0), 25)
warm = np.array([1.0, 0.92, 0.72], np.float32)

# ---------- static precomputation ----------
hi = np.clip((luma - 0.55) / 0.35, 0, 1) ** 1.5                                      # highlights
bloom_a, bloom_b = cv2.GaussianBlur(hi, (0, 0), 10), cv2.GaussianBlur(hi, (0, 0), 28)
bloom = (0.6 * bloom_a + 0.8 * bloom_b)
depth = load(d + "/work/depth.png", gray=True).astype(np.float32) / 255 if a.parallax else None

# shafts: stripes fanning out from the light source, each stripe breathes with its own phase
lx, ly = [float(v) for v in a.light.split(",")]; lx, ly = lx * W, ly * H - 60
ang = np.arctan2(yy - ly, xx - lx); dist = np.hypot(xx - lx, yy - ly)
n_str = 9; sph = rng.uniform(0, 2 * np.pi, n_str); sfreq = rng.integers(1, 3, n_str)
sang = np.linspace(ang.min() * 0 + 0.55, 1.45, n_str)       # fan roughly down-right of the source
sw = 0.055
shaft_stripes = [np.exp(-((ang - sang[i]) / (sw * (0.6 + 0.8 * rng.random()))) ** 2) for i in range(n_str)]
shaft_fall = np.exp(-dist / 520).astype(np.float32)
shaft_mask = shaft_fall * (0.35 + 0.65 * roi) * (0.5 + 0.5 * cv2.GaussianBlur(luma, (0, 0), 20))

# motes: sampled where light is (roi * brightness), orbit in place on integer-cycle paths
motes = []
if a.motes:
    prob = (roi * (0.2 + cv2.GaussianBlur(luma, (0, 0), 15))) ** 2; prob /= prob.sum()
    idx = rng.choice(W * H, a.motes, p=prob.ravel())
    for i in idx:
        motes.append(dict(x=i % W, y=i // W, r=rng.uniform(5, 20), ph=rng.uniform(0, 6.28), m=int(rng.integers(1, 3)),
                          tw=int(rng.integers(1, 4)), tph=rng.uniform(0, 6.28), s=rng.uniform(0.9, 2.4), g=rng.uniform(0.5, 1.0)))

# fog: random Fourier modes; phase sways (sin) so pattern wobbles in place -> exact loop, no net drift
modes = []
if a.fog:
    for _ in range(14):
        lam = rng.uniform(140, 420); th = rng.uniform(0, np.pi)
        modes.append(dict(kx=2 * np.pi / lam * np.cos(th), ky=2 * np.pi / lam * np.sin(th) * 1.6, ph=rng.uniform(0, 6.28),
                          sw=rng.uniform(1.2, 3.2), n=int(rng.integers(1, 3)), amp=rng.uniform(0.5, 1.0)))
fog_mask = cv2.GaussianBlur(np.clip(0.25 + 0.75 * roi + 0.5 * np.clip((yy / H - 0.55) * 2, 0, 1), 0, 1), (0, 0), 30)

# ---------- render ----------
fdir = os.path.join(d, "work", f"frames_{a.tag}"); shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    th = 2 * np.pi * t / N
    img = base
    if a.parallax:   # 2.5D sway: near things move more than far things; 1.5% zoom hides the border
        cx, cy = a.parallax * np.sin(th), a.parallax * 0.45 * np.cos(th)
        sh = depth - 0.45
        mx, my = xx - cx * sh, yy - cy * sh
        z = 1.015; mx = (mx - W / 2) / z + W / 2; my = (my - H / 2) / z + H / 2
        img = cv2.remap(base, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT)
    out = img.copy()
    if a.bloom:      # glow breathes, as a gentle travelling wave across the picture
        gain = a.bloom * (1 + 0.55 * np.sin(th + xx / W * 2 * np.pi * 0.8))
        out = 1 - (1 - out) * (1 - np.clip(bloom * gain, 0, 1)[..., None] * warm)
    if a.shafts:
        s = sum(shaft_stripes[i] * (0.55 + 0.45 * np.sin(sfreq[i] * th + sph[i])) for i in range(n_str))
        lay = np.clip(s * shaft_mask, 0, 1) * a.shafts * 3
        out = 1 - (1 - out) * (1 - lay[..., None] * warm)
    if a.fog:
        f = np.zeros((H, W), np.float32)
        for m in modes: f += m["amp"] * np.cos(m["kx"] * xx + m["ky"] * yy + m["ph"] + m["sw"] * np.sin(m["n"] * th))
        f = np.clip(f / 3.0 + 0.15, 0, 1) * fog_mask * a.fog * 4
        out = out * (1 - f[..., None]) + f[..., None] * np.array([0.96, 0.95, 0.9], np.float32)
    if motes:
        S = 4; lay = np.zeros((H * S, W * S), np.float32)
        for m in motes:
            px = m["x"] + m["r"] * np.cos(m["m"] * th + m["ph"]); py = m["y"] + m["r"] * 0.7 * np.sin(m["m"] * th + m["ph"])
            b = m["g"] * (0.25 + 0.75 * (0.5 + 0.5 * np.sin(m["tw"] * th + m["tph"])) ** 1.5)
            cv2.circle(lay, (int(px * S), int(py * S)), max(1, int(m["s"] * S * 0.6)), float(b), -1, cv2.LINE_AA)
        lay = cv2.GaussianBlur(cv2.resize(lay, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 0.9)
        out = 1 - (1 - out) * (1 - np.clip(lay * 1.4, 0, 1)[..., None] * warm)
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))

# ---------- encode ----------
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]
base_name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", str(FPS), "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{base_name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf",
    "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{base_name}.gif")
print(f"{d}/{base_name}.gif")
