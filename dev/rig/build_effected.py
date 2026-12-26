"""Outer-stroke look (DaVinci Resolve "Outer Stroke" style): a ragged white outline that follows each card's
torn-paper silhouette, plus a soft drop shadow.  Stills AND animated cards.
Reads captures/cropped + captures/animated, writes captures/effected/<style>/{stills,animated}/<card>.{png,webp}
Usage: python build_effected.py [style ...] [--only card]   (styles: white paper)"""
import sys, zlib, struct
from pathlib import Path
import numpy as np, cv2
from PIL import Image
from multiprocessing import Pool

CAP = Path(__file__).resolve().parent.parent / "captures"
PAD = 48
STYLES = {
    "white": dict(R=13, rough=5, color=(1, 1, 1), grain=0),
    "paper": dict(R=14, rough=6, color=(.96, .94, .86), grain=.07),
}

def noise(shape, scale, seed):
    r = np.random.RandomState(seed); n = r.rand(shape[0]//scale+3, shape[1]//scale+3).astype(np.float32)
    return cv2.resize(n, (shape[1], shape[0]), interpolation=cv2.INTER_CUBIC)

def layers(al, R, rough, color, grain, seed):
    """From the card alpha build: body (card), stroke colour layer, total alpha A, shadow alpha."""
    t = np.clip((al-.35)/.4, 0, 1); body = t*t*(3-2*t)
    dist = cv2.distanceTransform(1-(al > .45).astype(np.uint8), cv2.DIST_L2, 5)
    r = R + rough*(noise(al.shape,18,seed)-.5)*2 + rough*.5*(noise(al.shape,6,seed+1)-.5)*2
    s = cv2.GaussianBlur(np.clip(r-dist+.5, 0, 1), (0,0), .8)
    s = np.maximum(s, body)
    col = np.ones(al.shape+(3,), np.float32)*np.array(color, np.float32)
    if grain: col = np.clip(col + ((noise(al.shape,3,seed+5)-.5)*grain)[...,None], 0, 1)
    sw = s*(1-body)
    A = body + sw
    sa = np.roll(cv2.GaussianBlur(A,(0,0),9),(7,5),(0,1))*.55
    Ao = A + sa*(1-A)
    return body, col, sw, A, Ao

def comp(rgb, L):
    body, col, sw, A, Ao = L
    C = (rgb*body[...,None] + col*sw[...,None]) / np.maximum(A,1e-4)[...,None]
    Co = C*(A/np.maximum(Ao,1e-4))[...,None]
    return np.clip(np.dstack([Co, Ao])*255+.5, 0, 255).astype(np.uint8)

def webp_frames(path):
    d = open(path,"rb").read(); i = 12; durs = []
    while i < len(d)-8:
        tag = d[i:i+4]; sz = struct.unpack("<I", d[i+4:i+8])[0]
        if tag == b"ANMF": durs.append(int.from_bytes(d[i+8+12:i+8+15], "little"))
        i += 8+sz+(sz&1)
    im = Image.open(path); out = []
    for k in range(im.n_frames):
        im.seek(k); out += [np.array(im.convert("RGBA"))]*max(1, round(durs[k]/50))
    assert len(out) == 24, (path, len(out)); return out

def pad(a): return np.pad(a, ((PAD,PAD),(PAD,PAD))+((0,0),)*(a.ndim-2))

def one(args):
    name, style = args
    kw = STYLES[style]; seed = zlib.crc32(name.encode()) & 0xffff
    out = CAP/"effected"/style; (out/"stills").mkdir(parents=True, exist_ok=True); (out/"animated").mkdir(parents=True, exist_ok=True)
    still = pad(np.array(Image.open(CAP/"cropped"/f"{name}.png").convert("RGBA")).astype(np.float32)/255)
    L = layers(still[...,3], seed=seed, **kw)
    Image.fromarray(comp(still[...,:3], L)).save(out/"stills"/f"{name}.png", optimize=True)
    fr = [Image.fromarray(comp(pad(f.astype(np.float32)/255)[...,:3], L)) for f in webp_frames(CAP/"animated"/f"{name}.webp")]
    fr[0].save(out/"animated"/f"{name}.webp", save_all=True, append_images=fr[1:], duration=50, loop=0,
               quality=90, alpha_quality=100, method=4)
    return name

if __name__ == "__main__":
    a = sys.argv[1:]; only = None
    if "--only" in a: i = a.index("--only"); only = a[i+1]; a = a[:i]+a[i+2:]
    styles = a or list(STYLES)
    names = [p.stem for p in sorted((CAP/"cropped").glob("*.png"))]
    if only: names = [only]
    jobs = [(n, s) for s in styles for n in names]
    with Pool(6) as p:
        for k, n in enumerate(p.imap_unordered(one, jobs), 1): print(k, len(jobs), n, flush=True)
