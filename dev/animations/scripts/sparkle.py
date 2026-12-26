#!/usr/bin/env python3
"""sparkle.py "<card>" --src TAG --tag NAME [--coin x,y,size] [--scatter N --boxes "x0,y0,x1,y1;..."] [--bokeh N --bokehbox x0,y0,x1,y1] [--rays amp --raylight x,y]
Overlay on existing frames: 4-point star flares (a real glint: fast rise, quick fall, once per loop, own phase each) at the coin and at
auto-detected specular points; optional drifting bokeh lights and slow awning light rays. All loop-exact (flares decay inside the loop)."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--coin", default=""); ap.add_argument("--coinat", type=int, default=6); ap.add_argument("--coindur", type=int, default=6); ap.add_argument("--coin2", type=int, default=-1); ap.add_argument("--extra", default=""); ap.add_argument("--scatter", type=int, default=0)
ap.add_argument("--boxes", default="0.3,0.0,0.8,0.45;0.86,0.45,1.0,1.0;0.25,0.62,0.85,1.0"); ap.add_argument("--size", type=float, default=1.0)
ap.add_argument("--gain", type=float, default=1.0); ap.add_argument("--seed", type=int, default=3)
ap.add_argument("--bokeh", type=int, default=0); ap.add_argument("--bokehbox", default="0.0,0.05,0.42,0.75"); ap.add_argument("--bokehgain", type=float, default=0.07)
ap.add_argument("--rays", type=float, default=0.0); ap.add_argument("--raylight", default="0.05,-0.05")
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
rng = np.random.default_rng(a.seed)
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
base = fr[0]; luma = cv2.cvtColor(base, cv2.COLOR_RGB2GRAY); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
warm = np.array([1.0, 0.96, 0.85], np.float32)
ENV = np.array([0.12, 0.55, 1.0, 0.6, 0.25, 0.08])           # fast bloom, quick fade = a glint, not a throb
def sprite(x, y, s):
    r = np.hypot(xx - x, yy - y); core = np.exp(-(r / (0.35 * s)) ** 2)
    dx, dy = np.abs(xx - x), np.abs(yy - y)
    arms = np.exp(-(dy / (0.09 * s)) ** 2) * np.exp(-(dx / (2.6 * s))) + np.exp(-(dx / (0.09 * s)) ** 2) * np.exp(-(dy / (2.6 * s)))
    u, v = (xx - x + yy - y) / 1.414, (xx - x - (yy - y)) / 1.414
    diag = 0.35 * (np.exp(-(v / (0.1 * s)) ** 2) * np.exp(-np.abs(u) / (1.3 * s)) + np.exp(-(u / (0.1 * s)) ** 2) * np.exp(-np.abs(v) / (1.3 * s)))
    return (core * 1.1 + 0.8 * arms + diag).astype(np.float32)
flares = []   # (x, y, size, t0, strength)
if a.coin:
    cx, cy, cs = [float(v) for v in a.coin.split(",")]; flares.append((cx * W, cy * H, cs * a.size, a.coinat, 1.0, a.coindur))
    if a.coin2 >= 0: flares.append((cx * W, cy * H, cs * a.size, a.coin2, 1.0, a.coindur))
if a.scatter:
    th = np.clip(luma - cv2.GaussianBlur(luma, (0, 0), 5) - 0.05, 0, 1) * np.clip((luma - 0.55) / 0.2, 0, 1)
    msk = np.zeros((H, W), np.float32)
    for b in a.boxes.split(";"):
        x0, y0, x1, y1 = [float(v) for v in b.split(",")]; msk[int(y0 * H):int(y1 * H), int(x0 * W):int(x1 * W)] = 1
    th = th * msk; pts = []
    for _ in range(a.scatter * 3):
        i = np.argmax(th); y, x = divmod(i, W)
        if th[y, x] < 0.02: break
        pts.append((x, y)); th[max(0, y - 45):y + 45, max(0, x - 45):x + 45] = 0
    sel = pts[:a.scatter]
    ts = np.linspace(0, N, len(sel), endpoint=False) + rng.uniform(-1.5, 1.5, len(sel)); rng.shuffle(ts)   # spread over the loop, shuffled
    for (x, y), t0 in zip(sel, ts): flares.append((x, y, rng.uniform(5, 9) * a.size, int(t0) % N, rng.uniform(0.5, 0.9), 6))
    print("scatter points:", len(sel))
for e_ in [e for e in a.extra.split(";") if e]:
    q = [float(v) for v in e_.split(",")]; flares.append((q[0] * W, q[1] * H, q[2] * a.size, int(q[3]), 1.0, int(q[4]) if len(q) > 4 else 6))   # extra flares: x,y,size,start frame
spr = [sprite(x, y, s) for x, y, s, t0, k, dd in flares]
prof = lambda D: np.interp(np.arange(D), np.linspace(0, D - 1, len(ENV)), ENV)   # same glint shape stretched over D frames
boke = []
if a.bokeh:
    x0, y0, x1, y1 = [float(v) for v in a.bokehbox.split(",")]
    for _ in range(a.bokeh):
        boke.append(dict(x=rng.uniform(x0, x1) * W, y=rng.uniform(y0, y1) * H, r=rng.uniform(10, 26), ph=rng.uniform(0, 6.28), o=rng.uniform(4, 9), g=rng.uniform(0.5, 1.0)))
rays = None
if a.rays:
    lx, ly = [float(v) for v in a.raylight.split(",")]; ang = np.arctan2(yy - ly * H, xx - lx * W); dist = np.hypot(xx - lx * W, yy - ly * H)
    rays = []; rr = np.random.default_rng(5)
    for i in range(7):
        c = rr.uniform(0.35, 1.2); w = rr.uniform(0.03, 0.07); rays.append((np.exp(-((ang - c) / w) ** 2), rr.uniform(0, 6.28), int(rr.integers(1, 2))))
    rfall = np.exp(-dist / 650).astype(np.float32)
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    th_ = 2 * np.pi * t / N; out = fr[t]
    lay = np.zeros((H, W), np.float32)
    for sp, (x, y, s, t0, k, dd) in zip(spr, flares):
        i = (t - t0) % N
        if i < dd: lay += sp * prof(dd)[i] * k
    if lay.any(): out = 1 - (1 - out) * (1 - np.clip(lay * a.gain, 0, 1)[..., None] * warm)
    if boke:
        bl = np.zeros((H, W), np.float32)
        for b in boke:
            px = b["x"] + b["o"] * np.cos(th_ + b["ph"]); py = b["y"] + b["o"] * 0.6 * np.sin(th_ + b["ph"])
            cv2.circle(bl, (int(px), int(py)), int(b["r"]), float(b["g"] * (0.75 + 0.25 * np.sin(th_ + b["ph"] * 2))), -1, cv2.LINE_AA)
        bl = cv2.GaussianBlur(bl, (0, 0), 7) * np.clip((luma - 0.45) / 0.3, 0, 1)
        out = 1 - (1 - out) * (1 - (bl * a.bokehgain)[..., None] * warm)
    if rays is not None:
        s_ = sum(r[0] * (0.7 + 0.3 * np.sin(r[2] * th_ + r[1])) for r in rays) * rfall
        out = 1 - (1 - out) * (1 - np.clip(s_ * a.rays, 0, 1)[..., None] * warm)
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
