#!/usr/bin/env python3
"""fx2.py "<card>" --tag NAME [effects...]   (superset of fx.py; fx.py left untouched)
Procedural 32-frame / 24fps seamless loop from the ORIGINAL card pixels (no AI repaint -> no flicker).
All motion = integer-cycle sines of theta=2*pi*t/32 -> exact loop.  Output: cards-x/<card>/NN_<tag>.gif + .mp4
Effects (all optional):
  --parallax A            depth sway in px (banned; needs a depth map, the generator script was removed)
  --aura H0,H1,Smin,Vmin,gain[,flicker]   (repeatable) color-keyed glow that breathes. OpenCV hue 0-179
                          (amber 8-25, yellow-green 28-45, green 40-70, cyan 80-100, pink 160-179); flicker adds candle jitter
  --bloom g               breathing glow on all highlights
  --shafts g --light x,y  light shafts fanning from a source (fractions); --roi x0,y0,x1,y1 where light/motes live
  --glint gain,x0,y0,x1,y1  one specular band sweeping diagonally across bright pixels inside the box (fractions)
  --ripples cx,cy,amp     concentric water ripples (fractions, px amp) below --ripple-y0
  --motes N --motecolor r,g,b --moteroi x0,y0,x1,y1   looping orbiting specks
  --fog g --fogwhere low|roi|all --fogcolor r,g,b     faint haze that sways in place
"""
import os, re, argparse, subprocess, shutil
import numpy as np, cv2

W, H = 1024, 512; N = int(os.environ.get("FX_N", 32)); FPS = int(os.environ.get("FX_FPS", 24))   # game plays 24 frames at ~20fps: FX_N=24 FX_FPS=20
here = os.path.dirname(os.path.abspath(__file__))
ap = argparse.ArgumentParser(); ap.add_argument("card"); ap.add_argument("--tag", required=True)
ap.add_argument("--parallax", type=float, default=0); ap.add_argument("--aura", action="append", default=[])
ap.add_argument("--bloom", type=float, default=0); ap.add_argument("--shafts", type=float, default=0)
ap.add_argument("--glint", default=""); ap.add_argument("--pulse", type=float, default=0.5); ap.add_argument("--sporadic", type=float, default=0.0); ap.add_argument("--selfmod", type=float, default=0.12); ap.add_argument("--sway", type=float, default=0); ap.add_argument("--swaypoly", default=""); ap.add_argument("--swayvmax", type=float, default=150); ap.add_argument("--swaylam", default="70,180"); ap.add_argument("--swayxw", type=float, default=1.0); ap.add_argument("--swayyw", type=float, default=1.0); ap.add_argument("--swayheight", action="store_true"); ap.add_argument("--swaymodes", type=int, default=8); ap.add_argument("--spmax", type=int, default=9); ap.add_argument("--spdecay", type=float, default=0.0); ap.add_argument("--spmin", type=int, default=2); ap.add_argument("--shaftmod", type=float, default=0.45); ap.add_argument("--twinkle", type=float, default=0.75); ap.add_argument("--desync", action="store_true"); ap.add_argument("--glintkey", default=""); ap.add_argument("--glintspan", type=float, default=0.72); ap.add_argument("--skyclouds", default=""); ap.add_argument("--stars", default=""); ap.add_argument("--starharm", default="2,5"); ap.add_argument("--auralate", action="append", default=[]); ap.add_argument("--starsm", type=float, default=0.6); ap.add_argument("--skytint", default="0.78,0.84,0.93"); ap.add_argument("--skystatic", type=float, default=0.0); ap.add_argument("--skyhalf", action="store_true"); ap.add_argument("--skyfrac", type=float, default=0.5); ap.add_argument("--glintline", default=""); ap.add_argument("--glintangle", type=float, default=0.6); ap.add_argument("--glintluma", type=float, default=0.42); ap.add_argument("--glintdist", type=float, default=1.0); ap.add_argument("--glintwidth", type=float, default=1.0); ap.add_argument("--ripples", default=""); ap.add_argument("--ripple-y0", type=float, default=0.4); ap.add_argument("--rippleexcl", default="")
ap.add_argument("--motes", type=int, default=0); ap.add_argument("--moteexcl", default=""); ap.add_argument("--moteorbit", type=float, default=1.0); ap.add_argument("--motesize", type=float, default=1.0); ap.add_argument("--motecolor", default="1.0,0.92,0.72"); ap.add_argument("--moteroi", default="")
ap.add_argument("--fog", type=float, default=0); ap.add_argument("--fogwhere", default="low"); ap.add_argument("--fogcolor", default="0.96,0.95,0.9")
ap.add_argument("--shaftflip", action="store_true"); ap.add_argument("--slow", action="store_true"); ap.add_argument("--roi", default="0.15,0.0,0.65,0.7"); ap.add_argument("--light", default="0.35,0.0"); ap.add_argument("--seed", type=int, default=7)
a = ap.parse_args(); rng = np.random.default_rng(a.seed); d = os.path.join(here, a.card)
P = lambda s: [float(v) for v in s.split(",")]

def load(p, gray=False):
    im = cv2.imread(p, cv2.IMREAD_GRAYSCALE if gray else cv2.IMREAD_COLOR); h, w = im.shape[:2]
    nw = min(int(round(h * 2)), w); x0 = (w - nw) // 2; im = im[:, x0:x0 + nw]
    if nw < h * 2: im = im[: nw // 2]
    return cv2.resize(im, (W, H), interpolation=cv2.INTER_AREA)

base = load(d + "/" + os.environ.get("FX_ORIG", "00_original.jpg"))[:, :, ::-1].astype(np.float32) / 255
luma = cv2.cvtColor(base, cv2.COLOR_RGB2GRAY)
hsv = cv2.cvtColor((base * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def box(s, soft=40):
    x0, y0, x1, y1 = P(s)
    m = np.clip(1 - np.maximum.reduce([(x0 * W - xx) / soft, (xx - x1 * W) / soft, (y0 * H - yy) / (soft * .75), (yy - y1 * H) / (soft * .75)]), 0, 1)
    return cv2.GaussianBlur(m, (0, 0), soft / 3)
roi = box(a.roi, 120)
warm = np.array([1.0, 0.92, 0.72], np.float32)
depth = load(d + "/work/depth.png", gray=True).astype(np.float32) / 255 if a.parallax else None

# ---- precompute ----
auras = []
def make_glow(K, tint=None):
    src = (K[..., None] * np.array(tint, np.float32)) if tint is not None else base * K[..., None]
    return 0.5 * cv2.GaussianBlur(src, (0, 0), 7) + 0.8 * cv2.GaussianBlur(src, (0, 0), 22) + 0.6 * cv2.GaussianBlur(src, (0, 0), 55)
def add_aura(s_):
    v = P(s_); h0, h1, smin, vmin, gain = v[:5]; fl = v[5] if len(v) > 5 else 0
    hmask = ((hsv[..., 0] >= h0) & (hsv[..., 0] <= h1)) if h0 <= h1 else ((hsv[..., 0] >= h0) | (hsv[..., 0] <= h1))   # h0>h1 wraps around red
    K = (hmask & (hsv[..., 1] >= smin) & (hsv[..., 2] >= vmin)).astype(np.float32)
    K = cv2.GaussianBlur(K, (0, 0), 1.5); subs = []; tint = v[10:13] if len(v) >= 13 and v[10] >= 0 else None; asp = (int(v[13]), int(v[14])) if len(v) >= 15 else (a.spmin, a.spmax)   # params 14,15: this glow's own sporadic harmonic range (10-12 = tint, use -1,-1,-1 for none)   # optional glow color r,g,b (0-1) as params 11-13
    if len(v) >= 10: K = K * box(",".join(map(str, v[6:10])), 20)   # optional region limit: ...,gain,flicker,x0,y0,x1,y1 (fractions)
    if a.desync and not (len(v) >= 16 and v[15] > 0):   # each spatial cluster of lit pixels gets its own random phase -> independent shimmer, not one global breath
        lab_n, lab = cv2.connectedComponents(cv2.dilate((K > 0.3).astype(np.uint8), np.ones((31, 31), np.uint8)))
        for li in range(1, lab_n):
            Ki = K * (lab == li)
            if Ki.sum() > 0.5: subs.append(dict(K=Ki, glow=make_glow(Ki, tint), ph=rng.uniform(0, 6.28), xg=0))
    if not subs: subs = [dict(K=K, glow=make_glow(K, tint), ph=rng.uniform(0, 6.28), xg=1.2)]
    for sb in subs:
        tt = 2 * np.pi * np.arange(N) / N; ks = np.arange(asp[0], asp[1] + 1)
        e = sum(rng.uniform(0.3, 1.0) / (k ** a.spdecay) * np.cos(k * tt + rng.uniform(0, 6.28)) for k in ks)   # spdecay>0: low harmonics dominate = slower, smoother swells
        e = (e - e.mean()) / (e.std() + 1e-9)
        sb["sp"] = np.clip(e - 0.35, -0.7, 1.4)        # brief flares above a dim baseline; irregular, never a clean sine
    auras.append(dict(subs=subs, gain=gain, fl=fl, **({"sm": v[16]} if len(v) >= 17 else {})))
for s_ in a.aura: add_aura(s_)
if a.stars:   # independent star twinkle: "gain,x0,y0,x1,y1" -- stars found as small bright points (top-hat), each with its own fast-ish random flicker
    sg = P(a.stars); star_gain = sg[0]
    th_ = np.clip((luma - cv2.GaussianBlur(luma, (0, 0), 4) - 0.06) / 0.1, 0, 1) * box(",".join(map(str, sg[1:5])), 20) * np.clip((0.40 - cv2.GaussianBlur(luma, (0, 0), 7)) / 0.08, 0, 1)   # only on DARK surroundings: excludes cloud edges
    Ks = cv2.GaussianBlur(th_.astype(np.float32), (0, 0), 0.8); subs = []
    lab_n, lab = cv2.connectedComponents(cv2.dilate((Ks > 0.25).astype(np.uint8), np.ones((9, 9), np.uint8)))
    for li in range(1, lab_n):
        Ki = Ks * (lab == li)
        if Ki.sum() <= 0.3: continue
        e = sum(rng.uniform(0.3, 1.0) * np.cos(k * 2 * np.pi * np.arange(N) / N + rng.uniform(0, 6.28)) for k in range(int(a.starharm.split(',')[0]), int(a.starharm.split(',')[1]) + 1)); e = (e - e.mean()) / (e.std() + 1e-9)
        subs.append(dict(K=Ki, glow=cv2.GaussianBlur(base * Ki[..., None], (0, 0), 2.0) * 1.0, ph=0, xg=0, sp=np.clip(e - 0.2, -1.0, 1.4)))
    auras.append(dict(subs=subs, gain=star_gain, fl=0, sm=a.starsm, forcesp=1.0)); print("stars found:", len(subs))
for s_ in a.auralate: add_aura(s_)   # built AFTER stars so adding them never reshuffles the stars' random patterns
hi = np.clip((luma - 0.55) / 0.35, 0, 1) ** 1.5
bloom = 0.6 * cv2.GaussianBlur(hi, (0, 0), 10) + 0.8 * cv2.GaussianBlur(hi, (0, 0), 28)

lx, ly = [float(v) * s for v, s in zip(a.light.split(","), (W, H))]; ly -= 60
ang = np.arctan2(yy - ly, (lx - xx) if a.shaftflip else (xx - lx)); dist = np.hypot(xx - lx, yy - ly); n_str = 9
sph = rng.uniform(0, 6.28, n_str); sfreq = rng.integers(1, 3, n_str)
if a.slow: sfreq[:] = 1
sang = np.linspace(0.55, 1.45, n_str)
stripes = [np.exp(-((ang - sang[i]) / (0.055 * (0.6 + 0.8 * rng.random()))) ** 2) for i in range(n_str)]
shaft_mask = np.exp(-dist / 520) * (0.35 + 0.65 * roi) * (0.5 + 0.5 * cv2.GaussianBlur(luma, (0, 0), 20))

if a.glint:
    gv = P(a.glint); g_gain = gv[0]; gbox = box(",".join(map(str, gv[1:5])), 20)
    if a.glintline:   # restrict glint to thick lines: "x0,y0,x1,y1,thickness_frac_of_width;..." (fractions) e.g. leather straps
        lm = np.zeros((H, W), np.float32)
        for ln in a.glintline.split(";"):
            x0_, y0_, x1_, y1_, th_ = [float(c) for c in ln.split(",")]
            cv2.line(lm, (int(x0_ * W), int(y0_ * H)), (int(x1_ * W), int(y1_ * H)), 1.0, max(1, int(th_ * W)))
        gbox = cv2.GaussianBlur(lm, (0, 0), 3)
    gmask = np.clip((luma - a.glintluma) / 0.35, 0, 1) * gbox
    if a.glintkey:   # restrict the glint to pixels of a given hue family (H0,H1,Smin,Vmin) so it never lights up sky/background
        k0, k1, ksm, kvm = P(a.glintkey)
        gk = ((hsv[..., 0] >= k0) & (hsv[..., 0] <= k1) & ((hsv[..., 1] >= ksm) if ksm >= 0 else (hsv[..., 1] <= -ksm)) & (hsv[..., 2] >= kvm)).astype(np.float32)   # Smin<0 means 'saturation <= |Smin|' (neutral/silver)
        gmask = gmask * cv2.GaussianBlur(gk, (0, 0), 1.2)
    ca, sa = np.cos(a.glintangle), np.sin(a.glintangle); proj = xx * ca + yy * sa   # band travel direction (rad): 0.6 = down-right; 2.54 = down-left (sun from top right)
    pm = proj[gbox > 0.5]; p0, p1 = (pm.min(), pm.max()) if pm.size else (0, W); gw = max((p1 - p0) * 0.07, 10) * a.glintwidth

if a.ripples:
    rc = P(a.ripples); rcx, rcy, ramp = rc[0] * W, rc[1] * H, rc[2]
    rr = np.hypot(xx - rcx, (yy - rcy) * 2.4); rfall = np.exp(-rr / 190).astype(np.float32)
    rwater = np.clip((yy / H - a.ripple_y0) * 6, 0, 1); rdx = (xx - rcx) / (rr + 1); rdy = (yy - rcy) * 2.4 / (rr + 1)
    if a.rippleexcl:   # outline (fractions "x,y;x,y;...") of things standing in the water that must NOT move (stump, belt)
        ep = np.array([[float(c) for c in pt.split(",")] for pt in a.rippleexcl.split(";")]) * [W, H]
        em = np.zeros((H, W), np.float32); cv2.fillPoly(em, [ep.astype(np.int32)], 1.0)
        rwater = rwater * (1 - np.clip(cv2.GaussianBlur(cv2.dilate(em, np.ones((9, 9), np.uint8)), (0, 0), 3), 0, 1))

sway_m = None
if a.sway:   # localized flowing displacement (smoke/steam): drifting waves, strictly inside a hand-drawn polygon, weighted toward DARK pixels
    pts = np.array([[float(c) for c in pt.split(",")] for pt in a.swaypoly.split(";")]) * [W, H]
    pm_ = np.zeros((H, W), np.float32); cv2.fillPoly(pm_, [pts.astype(np.int32)], 1.0)
    sway_m = cv2.GaussianBlur(cv2.GaussianBlur(pm_, (0, 0), 10) * np.clip((a.swayvmax - hsv[..., 2]) / 40, 0, 1), (0, 0), 3)
    if a.swayheight:   # grass/wind: bend more toward the TOP of the outlined area than its base (tips move, roots stay)
        ys_ = np.nonzero(pm_.any(1))[0]; yt_, yb_ = ys_.min(), ys_.max()
        sway_m = sway_m * np.clip((yb_ - yy) / max(yb_ - yt_, 1), 0, 1) ** 1.2
    r2 = np.random.default_rng(11); sway_modes = []
    lam0, lam1 = P(a.swaylam)
    for i in range(a.swaymodes):
        lam = r2.uniform(lam0, lam1); ang_ = r2.uniform(0, 2 * np.pi)
        sway_modes.append(dict(kx=2 * np.pi / lam * np.cos(ang_), ky=2 * np.pi / lam * np.sin(ang_), px=r2.uniform(0, 6.28), py=r2.uniform(0, 6.28),
                               n=int(r2.choice([-1, 1])), w=lam / lam1))
    sway_norm = sum(m["w"] for m in sway_modes)
sky_modes = None
if a.skyclouds:   # drifting wisps confined to a sky patch: "amp,period_px,x0,y0,x1,y1". Traveling waves with integer cycles per loop => exact seamless wrap.
    sv = P(a.skyclouds); sky_amp, sky_P = sv[0], sv[1]; sky_v = sky_P / N          # px per frame; slower drift = smaller period
    skym = box(",".join(map(str, sv[2:6])), 30) * np.clip((luma - 0.55) / 0.25, 0, 1)   # bright pixels only (sky, not trees)
    skym = cv2.GaussianBlur(skym.astype(np.float32), (0, 0), 6)
    r3 = np.random.default_rng(21); sky_modes = []
    for _ in range(36):   # many overlapping waves -> soft blobs instead of slanted streaks
        m_ = int(r3.integers(1, 4)); ny = int(r3.integers(0, 6))
        sky_modes.append(dict(k=2 * np.pi * m_ / sky_P, ky=(1 if r3.random() < 0.5 else -1) * 2 * np.pi * ny / r3.uniform(70, 180), ph=r3.uniform(0, 6.28), amp=r3.uniform(0.5, 1.0) / (m_ + ny * 0.5) ** 0.5))
    sky_static = []
    if a.skystatic > 0:   # broad cloud shapes that hold still (any wavelength, no time term) while only the fine wisps above drift
        for _ in range(18):
            sky_static.append(dict(kx=2 * np.pi / r3.uniform(70, 220) * (1 if r3.random() < .5 else -1), ky=2 * np.pi / r3.uniform(40, 120) * (1 if r3.random() < .5 else -1), ph=r3.uniform(0, 6.28), amp=r3.uniform(0.5, 1.0)))
    sky_norm = sum(m["amp"] for m in sky_modes) + a.skystatic * sum(m["amp"] for m in sky_static); sky_col = np.array(P(a.skytint), np.float32)
motes = []
if a.motes:
    mroi = box(a.moteroi, 60) if a.moteroi else roi
    if a.moteexcl: mroi = mroi * (1 - box(a.moteexcl, 25))   # keep particles out of this box (soft edge)
    prob = (mroi * (0.2 + cv2.GaussianBlur(luma, (0, 0), 15))) ** 2; prob /= prob.sum()
    for i in rng.choice(W * H, a.motes, p=prob.ravel()):
        motes.append(dict(x=i % W, y=i // W, r=rng.uniform(5, 20) * (0.55 if a.slow else 1) * a.moteorbit, ph=rng.uniform(0, 6.28), m=1 if a.slow and rng.integers(1, 3) else int(rng.integers(1, 3)), tw=1 if a.slow and rng.integers(1, 4) else int(rng.integers(1, 4)),
                          tph=rng.uniform(0, 6.28), s=rng.uniform(0.9, 2.4), g=rng.uniform(0.5, 1.0)))
mcol = np.array(P(a.motecolor), np.float32)

modes = []
if a.fog:
    for _ in range(14):
        lam = rng.uniform(140, 420); th = rng.uniform(0, np.pi)
        modes.append(dict(kx=2 * np.pi / lam * np.cos(th), ky=2 * np.pi / lam * np.sin(th) * 1.6, ph=rng.uniform(0, 6.28),
                          sw=rng.uniform(1.2, 3.2), n=int(rng.integers(1, 3)), amp=rng.uniform(0.5, 1.0)))
    low = np.clip((yy / H - 0.45) * 2.2, 0, 1)
    fog_mask = cv2.GaussianBlur({"low": low, "roi": roi, "all": np.ones((H, W), np.float32)}[a.fogwhere] * 1.0, (0, 0), 30)
fcol = np.array(P(a.fogcolor), np.float32)

# ---- render ----
fdir = os.path.join(d, "work", f"frames_{a.tag}"); shutil.rmtree(fdir, ignore_errors=True); os.makedirs(fdir)
screen = lambda o, lay: 1 - (1 - o) * (1 - np.clip(lay, 0, 1))
frames = []
for t in range(N):
    th = 2 * np.pi * t / N; img = base
    if a.parallax or a.ripples or a.sway:
        mx, my = xx.copy(), yy.copy()
        if a.parallax:
            sh = depth - 0.45; cx, cy = a.parallax * np.sin(th), a.parallax * 0.45 * np.cos(th)
            mx -= cx * sh; my -= cy * sh; z = 1.015; mx = (mx - W / 2) / z + W / 2; my = (my - H / 2) / z + H / 2
        if a.sway:
            dxs = sum(m["w"] * np.cos(m["kx"] * xx + m["ky"] * yy + m["px"] - m["n"] * th) for m in sway_modes) / sway_norm
            dys = sum(m["w"] * np.sin(m["kx"] * xx + m["ky"] * yy + m["py"] - m["n"] * th) for m in sway_modes) / sway_norm
            mx -= a.sway * a.swayxw * dxs * sway_m; my -= a.sway * a.swayyw * dys * sway_m
        if a.ripples:
            ph = 2 * np.pi * rr / 34 - th; dsp = ramp * np.sin(ph) * rfall * rwater
            mx += dsp * rdx; my += dsp * rdy * 0.5
        img = cv2.remap(base, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT)
    out = img.copy()
    if a.ripples:   # faint specular on the ring crests so they read as water
        out = screen(out, (0.05 * np.cos(ph) * rfall * rwater * (0.4 + luma))[..., None] * np.array([0.8, 0.9, 1.0], np.float32))
    for A_ in auras:
        for sb in A_["subs"]:
            mod = 1 + (A_.get("forcesp", 0) * sb["sp"][t] if A_.get("forcesp") else a.sporadic * sb["sp"][t] if a.sporadic else a.pulse * np.sin(th + sb["ph"] + (xx / W * sb["xg"] if sb["xg"] else 0))) \
                + A_["fl"] * (0.6 * np.sin(3 * th + 1.3 + sb["ph"]) + 0.4 * np.sin(5 * th + 0.4) + 0.3 * np.sin(2 * th + 2.1))
            mod = mod if np.ndim(mod) == 0 else mod
            m3 = (mod[..., None] if np.ndim(mod) == 2 else mod)
            out = screen(out, sb["glow"] * A_["gain"] * m3)
            out = out * (1 + sb["K"][..., None] * A_.get("sm", a.selfmod) * (m3 - 1))
    if a.bloom:
        out = screen(out, (bloom * a.bloom * (1 + 0.55 * np.sin(th + xx / W * 2 * np.pi * 0.8)))[..., None] * warm)
    if a.glint:
        u = t / N; span = p1 - p0 + 5 * gw; s_ = p0 - 2.5 * gw + span * a.glintdist * (u / a.glintspan) if u < a.glintspan else -1e6; env = (np.sin(np.pi * u / a.glintspan) ** 0.7 if (u < a.glintspan and a.glintdist < 1) else 1.0)   # partial sweep fades in/out instead of popping
        band = np.exp(-((proj - s_) / gw) ** 2) * gmask
        out = screen(out, (band * env * g_gain * 2.5)[..., None] * np.array([1.0, 0.97, 0.88], np.float32))
    if a.shafts:
        s = sum(stripes[i] * ((1 - a.shaftmod) + a.shaftmod * np.sin(sfreq[i] * th + sph[i])) for i in range(n_str))
        out = screen(out, (np.clip(s * shaft_mask, 0, 1) * a.shafts * 3)[..., None] * warm)
    if a.fog:
        f = np.zeros((H, W), np.float32)
        for m in modes: f += m["amp"] * np.cos(m["kx"] * xx + m["ky"] * yy + m["ph"] + m["sw"] * np.sin(m["n"] * th))
        f = np.clip(f / 3.0 + 0.15, 0, 1) * fog_mask * a.fog * 4
        out = out * (1 - f[..., None]) + f[..., None] * fcol
    if sky_modes:
        if a.skyhalf:   # half-speed drift: move only P/2 per loop, cross-fading to a copy shifted by P/2 so the loop still wraps exactly
            D_ = sky_P * a.skyfrac; vh = D_ / N; w_ = 0.5 - 0.5 * np.cos(np.pi * t / N)   # travel D_ px per loop (skyfrac of the pattern width); skyfrac 1 = full speed, 0.5 = half, 0.333 = a third
            fa = sum(m["amp"] * np.cos(m["k"] * (xx - vh * t) + m["ky"] * yy + m["ph"]) for m in sky_modes) / sky_norm
            fb = sum(m["amp"] * np.cos(m["k"] * (xx - vh * t + D_) + m["ky"] * yy + m["ph"]) for m in sky_modes) / sky_norm
            f_ = (1 - w_) * fa + w_ * fb
        else:
            f_ = (sum(m["amp"] * np.cos(m["k"] * (xx - sky_v * t) + m["ky"] * yy + m["ph"]) for m in sky_modes) + (a.skystatic * sum(m["amp"] * np.cos(m["kx"] * xx + m["ky"] * yy + m["ph"]) for m in sky_static) if sky_static else 0)) / sky_norm
        al = np.clip(0.5 + 0.9 * f_, 0, 1) ** 2 * sky_amp * skym
        out = out * (1 - al[..., None]) + al[..., None] * sky_col
    if motes:
        S = 4; lay = np.zeros((H * S, W * S), np.float32)
        for m in motes:
            px = m["x"] + m["r"] * np.cos(m["m"] * th + m["ph"]); py = m["y"] + m["r"] * 0.7 * np.sin(m["m"] * th + m["ph"])
            b = m["g"] * ((1 - a.twinkle) + a.twinkle * (0.5 + 0.5 * np.sin(m["tw"] * th + m["tph"])) ** 1.5)
            cv2.circle(lay, (int(px * S), int(py * S)), max(1, int(m["s"] * a.motesize * S * 0.6)), float(b), -1, cv2.LINE_AA)
        lay = cv2.GaussianBlur(cv2.resize(lay, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 0.9)
        out = screen(out, np.clip(lay * 1.4, 0, 1)[..., None] * mcol)
    out = np.clip(out, 0, 1); frames.append(out)
    cv2.imwrite(f"{fdir}/{t:03d}.png", (out[:, :, ::-1] * 255 + 0.5).astype(np.uint8))

# ---- encode + QC ----
nums = [int(m.group(1)) for f in os.listdir(d) if (m := re.match(r"(\d+)_", f))]
name = f"{max(nums + [0]) + 1:02d}_{a.tag}"
run = lambda *c: subprocess.run(c, check=True, capture_output=True)
run("ffmpeg", "-y", "-framerate", str(FPS), "-i", f"{fdir}/%03d.png", "-pix_fmt", "yuv420p", "-crf", "12", f"{d}/{name}.mp4")
run("ffmpeg", "-y", "-framerate", str(20 if FPS == 20 else 25), "-i", f"{fdir}/%03d.png", "-vf",
    "split[a][b];[a]palettegen=stats_mode=full:max_colors=255[p];[b][p]paletteuse=dither=sierra2_4a", "-loop", "0", f"{d}/{name}.gif")
F = np.array(frames); step = float(np.abs(np.diff(F, axis=0)).mean() * 255); seam = float(np.abs(F[0] - F[-1]).mean() * 255)
nstep = float(np.abs(F[1] - F[0]).mean() * 255); drift = float(np.abs(F.mean((1, 2, 3)) - base.mean()).max() * 255)
wash = float(np.abs(F - base).mean((1, 2, 3)).max() * 255)
rngmap = np.clip((F.max(0) - F.min(0)).mean(2) * 255 * 5, 0, 255).astype(np.uint8)
tile = lambda im: cv2.resize(im, (512, 256), interpolation=cv2.INTER_AREA)
qc = np.hstack([tile((F[i][:, :, ::-1] * 255).astype(np.uint8)) for i in (0, 11, 22)] + [tile(cv2.cvtColor(rngmap, cv2.COLOR_GRAY2BGR))])
cv2.imwrite(f"{d}/work/qc_{a.tag}.png", qc)
print(f"{name}  avgstep={step:.2f} seam={seam:.2f} (vs step {nstep:.2f}) meanLumaDrift={drift:.2f} maxDevFromOriginal={wash:.2f}")
