#!/usr/bin/env python3
"""wind.py "<card>" --src TAG --tag NAME [--gust A] [--leaves N] [--mist A]
Wind WITHOUT warping any pixels (warp/sway is banned): (1) --gust: soft light/dark gust bands travelling through the foliage (brightness only, leaf-coloured pixels);
(2) --leaves: a few small leaves blown across, each fades in/out inside the loop; (3) --mist: faint drifting haze streaks in the background. All loop-exact."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--gust", type=float, default=0); ap.add_argument("--gustlam", type=float, default=700); ap.add_argument("--leaves", type=int, default=0)
ap.add_argument("--leafcolor", default="0.30,0.42,0.18"); ap.add_argument("--leafbox", default="0.0,0.1,0.75,0.75"); ap.add_argument("--leafdist", default="140,260")
ap.add_argument("--mist", type=float, default=0); ap.add_argument("--wisps", type=float, default=0); ap.add_argument("--wispy", type=float, default=0.68); ap.add_argument("--wispcolor", default="0.62,0.68,0.78"); ap.add_argument("--wispsig", type=float, default=0.1); ap.add_argument("--wispexcl", default=""); ap.add_argument("--wispx", default="0.0,0.78"); ap.add_argument("--mistbox", default="0.0,0.15,1.0,0.75"); ap.add_argument("--seed", type=int, default=4)
ap.add_argument("--keyhue", default="25,95"); ap.add_argument("--keybox", default="0.0,0.0,1.0,0.75")
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
rng = np.random.default_rng(a.seed)
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
base = fr[0]; hsv = cv2.cvtColor((base * 255).astype(np.uint8)[:, :, ::-1], cv2.COLOR_RGB2HSV); luma = cv2.cvtColor(base, cv2.COLOR_RGB2GRAY)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def box(s, soft=30):
    x0, y0, x1, y1 = [float(v) for v in s.split(",")]
    m = np.clip(1 - np.maximum.reduce([(x0 * W - xx) / soft, (xx - x1 * W) / soft, (y0 * H - yy) / soft, (yy - y1 * H) / soft]), 0, 1); return m.astype(np.float32)
if a.gust:
    h0, h1 = [float(v) for v in a.keyhue.split(",")]
    K = ((hsv[..., 0] >= h0) & (hsv[..., 0] <= h1) & (hsv[..., 1] >= 40)).astype(np.float32)
    K = cv2.GaussianBlur(K, (0, 0), 4) * box(a.keybox)
if a.mist:
    M = box(a.mistbox, 50) * np.clip(0.3 + 0.7 * cv2.GaussianBlur(luma, (0, 0), 20), 0, 1)
    modes = [dict(k=2 * np.pi * int(rng.integers(1, 3)) / W, ky=2 * np.pi * int(rng.integers(0, 4)) / rng.uniform(120, 260), ph=rng.uniform(0, 6.28), amp=rng.uniform(0.5, 1)) for _ in range(14)]
    norm = sum(m_["amp"] for m_ in modes)
wmodes = []
if a.wisps:   # thin horizontal strands with gaps (not a uniform haze); each mode travels right at an exact whole cycle per loop
    wr = np.random.default_rng(11); wx0, wx1 = [float(v) for v in a.wispx.split(",")]
    for _ in range(26):
        m_ = int(wr.integers(2, 6)); wmodes.append(dict(k=2 * np.pi * m_ / W, ky=2 * np.pi / wr.uniform(34, 95) * (1 if wr.random() < .5 else -1), kyy=2 * np.pi / wr.uniform(500, 900), ph=wr.uniform(0, 6.28), amp=wr.uniform(0.5, 1.0)))
    wnorm = sum(m_["amp"] for m_ in wmodes) / 2.2
    vmask = np.exp(-((yy / H - a.wispy) / a.wispsig) ** 2) * np.clip(1 - np.maximum((wx0 * W - xx) / 80, (xx - wx1 * W) / 80), 0, 1)
    if a.wispexcl:   # polygon (fractions "x,y;x,y;...") where wisps must not appear, e.g. a figure standing in the scene
        pp = (np.array([[float(c) for c in pt.split(",")] for pt in a.wispexcl.split(";")]) * [W, H]).astype(np.int32); em = np.zeros((H, W), np.float32)
        cv2.fillPoly(em, [pp], 1.0); vmask = vmask * (1 - cv2.GaussianBlur(em, (0, 0), 12))
    wcol = np.array([float(v) for v in a.wispcolor.split(",")], np.float32)
leaves = []
dmin, dmax = [float(v) for v in a.leafdist.split(",")]; lc = np.array([float(v) for v in a.leafcolor.split(",")], np.float32)
x0_, y0_, x1_, y1_ = [float(v) for v in a.leafbox.split(",")]
for i in range(a.leaves):
    leaves.append(dict(x=rng.uniform(x0_, x1_) * W, y=rng.uniform(y0_, y1_) * H, dx=rng.uniform(dmin, dmax), dy=rng.uniform(-30, 40), start=rng.uniform(0, N), wob=rng.uniform(6, 16), ph=rng.uniform(0, 6.28),
                       sz=rng.uniform(3.5, 6.5), spin=rng.uniform(0.6, 1.4) * (1 if rng.random() < .5 else -1), ang0=rng.uniform(0, 3.14), c=lc * rng.uniform(0.85, 1.25)))
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
LIFE = 20   # frames a leaf is visible
for t in range(N):
    th = 2 * np.pi * t / N; out = fr[t].copy()
    if a.gust:
        g = np.sin(2 * np.pi * ((xx + 0.35 * yy) / a.gustlam - t / N)); g = np.clip(g, -1, 1)
        out = out * (1 + a.gust * g * K)[..., None]
    if a.mist:
        f_ = sum(m_["amp"] * np.cos(m_["k"] * (xx - W * t / N * 0.0) + m_["ky"] * yy + m_["ph"] + 2 * np.pi * t / N * (1 if m_["k"] > 0 else 0)) for m_ in modes) / norm
        lay = np.clip(0.5 + 0.8 * f_, 0, 1) * M * a.mist
        out = out * (1 - lay[..., None]) + lay[..., None] * np.array([0.92, 0.95, 0.93], np.float32)
    if wmodes:
        f_ = sum(m_["amp"] * np.cos(m_["k"] * xx + m_["ky"] * (yy + 40 * np.sin(m_["kyy"] * xx + m_["ph"])) + m_["ph"] - 2 * np.pi * t / N) for m_ in wmodes) / wnorm
        lay = np.clip((f_ - 0.15) / 0.7, 0, 1) ** 1.3 * vmask * a.wisps
        out = out * (1 - lay[..., None]) + lay[..., None] * wcol
    for lf in leaves:
        i = (t - lf["start"]) % N
        if i >= LIFE: continue
        u = i / LIFE; al = np.sin(np.pi * u) ** 2 * 0.85
        px = lf["x"] + lf["dx"] * u; py = lf["y"] + lf["dy"] * u + lf["wob"] * np.sin(2 * np.pi * u + lf["ph"])
        ang = lf["ang0"] + lf["spin"] * 2 * np.pi * u * 0.5
        pad = 14; xi, yi = int(px), int(py)
        if not (pad < xi < W - pad and pad < yi < H - pad): continue
        patch = np.zeros((2 * pad, 2 * pad), np.float32)
        cv2.ellipse(patch, (pad, pad), (max(1, int(lf["sz"] * (0.5 + 0.5 * abs(np.cos(ang * 2))) + 1)), max(1, int(lf["sz"] * 0.45))), np.degrees(ang), 0, 360, 1.0, -1, cv2.LINE_AA)
        patch = cv2.GaussianBlur(patch, (0, 0), 0.7) * al
        sl = (slice(yi - pad, yi + pad), slice(xi - pad, xi + pad)); out[sl] = out[sl] * (1 - patch[..., None]) + patch[..., None] * lf["c"]
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
