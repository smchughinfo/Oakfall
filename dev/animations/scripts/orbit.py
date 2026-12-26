#!/usr/bin/env python3
"""orbit.py "<card>" --src TAG --tag NAME [--n 44] [--axis x_top,x_bot] [--ytop f --ybot f] [--rtop f --rbot f]
Leaves swirling around a funnel/vortex axis (tornado): each leaf makes 1 or 2 whole orbits per loop (exact loop), tilted ellipse for depth; nothing painted is moved."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--n", type=int, default=44); ap.add_argument("--axis", default="0.74,0.79"); ap.add_argument("--ytop", type=float, default=0.16); ap.add_argument("--ybot", type=float, default=0.68)
ap.add_argument("--rtop", type=float, default=0.15); ap.add_argument("--rbot", type=float, default=0.03); ap.add_argument("--alpha", type=float, default=0.8); ap.add_argument("--seed", type=int, default=12)
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
rng = np.random.default_rng(a.seed); ax0, ax1 = [float(v) for v in a.axis.split(",")]
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
cols = [np.array(c, np.float32) for c in ([0.16, 0.11, 0.07], [0.22, 0.16, 0.08], [0.78, 0.52, 0.2], [0.55, 0.33, 0.14], [0.2, 0.25, 0.1])]
L = []
for i in range(a.n):
    u = rng.uniform(0, 1); y0 = (a.ytop + u * (a.ybot - a.ytop)) * H; cx = (ax0 + u * (ax1 - ax0)) * W
    R = (a.rtop + u * (a.rbot - a.rtop)) * W * rng.uniform(0.6, 1.1)
    L.append(dict(y0=y0, cx=cx, R=R, k=int(rng.choice([1, 1, 2])), ph=rng.uniform(0, 2 * np.pi), sz=rng.uniform(2.5, 5.5) * (1.3 - 0.5 * u), c=cols[int(rng.integers(0, len(cols)))] * rng.uniform(0.85, 1.2), tilt=rng.uniform(0.15, 0.3), flap=rng.uniform(0, 6.28)))
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    th = 2 * np.pi * t / N; out = fr[t].copy(); items = []
    for lf in L:
        ang = lf["k"] * th + lf["ph"]; x = lf["cx"] + lf["R"] * np.cos(ang); y = lf["y0"] + lf["tilt"] * lf["R"] * np.sin(ang) + 4 * np.sin(th + lf["flap"])
        items.append((np.sin(ang), x, y, lf, ang))
    for depth, x, y, lf, ang in sorted(items, key=lambda z: z[0]):      # back leaves first
        al = a.alpha * (0.55 + 0.45 * (depth > 0)); pad = 10; xi, yi = int(x), int(y)
        if not (pad < xi < W - pad and pad < yi < H - pad): continue
        patch = np.zeros((2 * pad, 2 * pad), np.float32); tang = np.degrees(np.arctan2(lf["tilt"] * np.cos(ang), -np.sin(ang)))
        sz = lf["sz"] * (0.8 + 0.3 * depth); cv2.ellipse(patch, (pad, pad), (max(1, int(sz * (0.6 + 0.4 * abs(np.cos(3 * ang + lf["flap"]))) + 1)), max(1, int(sz * 0.42))), tang, 0, 360, 1.0, -1, cv2.LINE_AA)
        patch = cv2.GaussianBlur(patch, (0, 0), 0.6) * al; sl = (slice(yi - pad, yi + pad), slice(xi - pad, xi + pad))
        out[sl] = out[sl] * (1 - patch[..., None]) + patch[..., None] * lf["c"]
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
