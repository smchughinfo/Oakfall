#!/usr/bin/env python3
"""flame.py "<card>" --src TAG --tag NAME --bases "x,y,h,w;..." (pixels in the 1024x512 frame) [--sparks N] [--gain G] [--cool r,g,b --hot r,g,b]
Adds flickering flame tongues (drawn additively on top, existing pixels are never moved) rising from the base points; each tongue has its own
integer-cycle flicker/sway so the loop is exact. Optional small rising sparks fade in/out inside the loop."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--bases", required=True); ap.add_argument("--gain", type=float, default=0.8); ap.add_argument("--sparks", type=int, default=0)
ap.add_argument("--cool", default="0.55,0.25,1.0"); ap.add_argument("--hot", default="0.45,0.9,1.0"); ap.add_argument("--flick", type=float, default=0.22); ap.add_argument("--lean", type=float, default=-0.25); ap.add_argument("--seed", type=int, default=9)
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
rng = np.random.default_rng(a.seed); cool = np.array([float(v) for v in a.cool.split(",")], np.float32); hot = np.array([float(v) for v in a.hot.split(",")], np.float32)
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
tong = []
for b in a.bases.split(";"):
    x, y, h, w = [float(v) for v in b.split(",")]
    tong.append(dict(x=x, y=y, h=h, w=w, ph=rng.uniform(0, 6.28, 4), k=[int(v) for v in rng.choice([1, 2, 3, 4], 3, replace=False)], sway=rng.uniform(5, 12)))
sparks = [dict(x=rng.uniform(0, 1), seed=i, t0=rng.uniform(0, N), dx=rng.uniform(-25, 10), rise=rng.uniform(45, 85), ph=rng.uniform(0, 6.28), bt=rng.integers(0, len(tong))) for i in range(a.sparks)]
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
R = 150
for t in range(N):
    th = 2 * np.pi * t / N; lay = np.zeros((H, W, 3), np.float32)
    for tg in tong:
        fl = 1 + a.flick * (np.sin(tg["k"][0] * th + tg["ph"][0]) + 0.7 * np.sin(tg["k"][1] * th + tg["ph"][1]) + 0.5 * np.sin(tg["k"][2] * th + tg["ph"][2])) / 1.6
        hh = tg["h"] * fl; x0, y0 = int(tg["x"]) - R, int(tg["y"]) - int(hh) - 30; y1 = int(tg["y"]) + 30
        x0c, x1c, y0c, y1c = max(0, x0), min(W, x0 + 2 * R), max(0, y0), min(H, y1)
        if x1c <= x0c or y1c <= y0c: continue
        gy, gx = np.mgrid[y0c:y1c, x0c:x1c].astype(np.float32); acc = np.zeros(gx.shape, np.float32); heat = np.zeros(gx.shape, np.float32)
        for s in np.linspace(0, 1, 22):
            cx = tg["x"] + a.lean * s * hh + tg["sway"] * np.sin(th + tg["ph"][3] + 2.2 * s) * s ** 1.3 + 4 * np.sin(2 * th + 5 * s + tg["ph"][0]) * s
            cy = tg["y"] - s * hh; rad = max(1.5, tg["w"] * (1 - s) ** 0.85 + 1.5); inten = (1 - s) ** 1.1
            g = np.exp(-(((gx - cx) ** 2) / (rad ** 2) + ((gy - cy) ** 2) / ((rad * 1.8) ** 2))) * inten
            acc = np.maximum(acc, g); heat = np.maximum(heat, g * (1 - s))
        col = cool[None, None] * (1 - np.clip(heat * 1.4, 0, 1))[..., None] + hot[None, None] * np.clip(heat * 1.4, 0, 1)[..., None]
        lay[y0c:y1c, x0c:x1c] = np.maximum(lay[y0c:y1c, x0c:x1c], col * acc[..., None])
    for sp in sparks:
        i = (t - sp["t0"]) % N; LIFE = 22
        if i >= LIFE: continue
        u = i / LIFE; al = np.sin(np.pi * u) ** 1.5; tg = tong[sp["bt"]]
        px = tg["x"] + a.lean * tg["h"] * 0.6 + sp["dx"] * u + 6 * np.sin(2 * np.pi * u + sp["ph"]); py = tg["y"] - tg["h"] * 0.5 - sp["rise"] * u
        if 3 < px < W - 3 and 3 < py < H - 3: cv2.circle(lay, (int(px), int(py)), 1, tuple(float(c * al) for c in hot), -1, cv2.LINE_AA)
    lay = cv2.GaussianBlur(lay, (0, 0), 1.2)
    out = 1 - (1 - fr[t]) * (1 - np.clip(lay * a.gain, 0, 1))
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
