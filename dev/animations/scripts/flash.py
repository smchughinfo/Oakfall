#!/usr/bin/env python3
"""flash.py "<card>" --src TAG --tag NAME [--amp 0.5] [--cx .62 --cy .35] [--ambient .3] [--smoke H0,H1,Smin,Vmin] [--at 8]
Adds a storm-flash (stuttering lightning-style brightening, lit hardest around a source and in keyed smoke) on top of an
existing frame set work/frames_<src>/. Envelope is zero at frame 0 and again from ~frame at+8, so the loop stays seamless."""
import os, re, sys, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--src", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--amp", type=float, default=0.5); ap.add_argument("--cx", type=float, default=0.62); ap.add_argument("--cy", type=float, default=0.35)
ap.add_argument("--ambient", type=float, default=0.3); ap.add_argument("--smoke", default="125,150,60,110"); ap.add_argument("--smokegain", type=float, default=1.2)
ap.add_argument("--dip", type=float, default=0.0); ap.add_argument("--at", type=int, default=8); ap.add_argument("--tint", default="0.80,0.76,1.0"); ap.add_argument("--rad", type=float, default=330)
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card)
W, H, N = 1024, 512, 32
env = np.zeros(N); pat = [0.35, 1.0, 0.2, 0.75, 0.45, 0.2, 0.08]        # stutter: strike, dip, re-strike, fade
for i, v in enumerate(pat): env[(a.at + i) % N] = v
fr = [cv2.imread(f"{d}/work/frames_{a.src}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255 for t in range(N)]
base = fr[0]; hsv = cv2.cvtColor((base * 255).astype(np.uint8)[:, :, ::-1], cv2.COLOR_BGR2HSV)
h0, h1, s0, v0 = [float(x) for x in a.smoke.split(",")]
K = ((hsv[..., 0] >= h0) & (hsv[..., 0] <= h1) & (hsv[..., 1] >= s0) & (hsv[..., 2] >= v0)).astype(np.float32)
K = cv2.GaussianBlur(K, (0, 0), 6); K = np.clip(K * 2.5, 0, 1)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
src = np.exp(-np.hypot(xx - a.cx * W, (yy - a.cy * H) * 1.4) / a.rad)
mask = np.clip(a.ambient + (1 - a.ambient) * src, 0, 1) * (0.5 + 0.5 * (1 - yy / H * 0.6))       # sky/upper half takes more light
smoke = K * a.smokegain; tint = np.array([float(x) for x in a.tint.split(",")], np.float32)
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    e = env[t]; img = fr[t]
    if a.dip and (t - (a.at - 2)) % N in (0, 1): img = img * (1 - a.dip)   # brief hush just before the strike
    if e > 0:
        lay = np.clip((mask + smoke) * e * a.amp, 0, 1)[..., None] * tint
        img = 1 - (1 - img) * (1 - lay)
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(img, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]
name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
