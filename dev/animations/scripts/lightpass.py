#!/usr/bin/env python3
"""lightpass.py "<card>" --dim TAG --bright TAG --tag NAME [--angle DEG] [--sigma PX] [--start F --end F]
Replaces pulsing with a light PASS-OVER: a soft band sweeps across the card once per loop and the glow is stronger only where the band is.
--dim / --bright are two STATIC fx2 renders (--pulse 0 --sporadic 0) of the same glows at low and high gain; out = dim*(1-w) + bright*w.
The band is fully off-screen at the first/last frames, so the loop is exact."""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--dim", required=True); ap.add_argument("--bright", required=True); ap.add_argument("--tag", required=True)
ap.add_argument("--angle", type=float, default=-30); ap.add_argument("--sigma", type=float, default=120); ap.add_argument("--start", type=int, default=1); ap.add_argument("--end", type=int, default=30)
ap.add_argument("--soft", type=float, default=1.0)
a = ap.parse_args(); here = os.path.dirname(os.path.abspath(__file__)); d = os.path.join(here, a.card); W, H, N = 1024, 512, 32
ld = lambda tag, t=0: cv2.imread(f"{d}/work/frames_{tag}/{t:03d}.png").astype(np.float32)[:, :, ::-1] / 255
D, Bt = ld(a.dim), ld(a.bright)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); ang = np.radians(a.angle); dx, dy = np.cos(ang), np.sin(ang)
u = xx * dx + yy * dy; u0, u1 = u.min() - 2.4 * a.sigma, u.max() + 2.4 * a.sigma
fdir = f"{d}/work/frames_{a.tag}"; shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
for t in range(N):
    c = u0 + (u1 - u0) * np.clip((t - a.start) / (a.end - a.start), 0, 1)
    w = np.exp(-((u - c) / a.sigma) ** 2)[..., None] * a.soft
    out = D * (1 - w) + Bt * w
    cv2.imwrite(f"{fdir}/{t:03d}.png", (np.clip(out, 0, 1)[:, :, ::-1] * 255 + 0.5).astype(np.uint8))
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]; name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", "24", "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", "25", "-i", f"{fdir}/%03d.png", "-vf", "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
print(name)
