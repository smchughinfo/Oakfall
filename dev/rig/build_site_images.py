#!/usr/bin/env python3
"""Website card images from the paper-outline cards (captures/effected/paper).

  <out>/cards-thumb/<slug>.webp   static, 400 px wide  (table rows, the Fennick/Creedspeaker pair)
  <out>/cards-large/<slug>.webp   ANIMATED, 960 px wide (the click-to-zoom view), 24 frames @ 50 ms, lossless

<slug> is the site's own slug of the card's CURRENT name (data/english.txt), e.g. rootpull, sticky-fingers,
the same rule /oakfall's JS uses. Usage: python3 build_site_images.py <out dir, e.g. <vibes>/static/oakfall> [--only slug ...]"""
import re, sys
from multiprocessing import Pool
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_effected import webp_frames              # noqa: E402
from stack_deck import NAME_TO_WYL_ID                   # noqa: E402

DEV = Path(__file__).resolve().parent.parent
REPO = DEV.parent
PAPER = DEV / "captures" / "effected" / "paper"
THUMB_W, LARGE_W = 400, 960

def site_slug(name): return re.sub(r"[^a-z0-9]+", "-", name.lower().replace("'", "")).strip("-")
def capture_stem(name): return name.replace("'", "").replace(" ", "-").lower()   # vanity_check._safe_filename

def live_names():
    t = (REPO / "data" / "english.txt").read_text(encoding="utf-8")
    return {m.group(1): m.group(2) for m in re.finditer(r'^CARD_(WYL\d+)_NAME,"(.*)"$', t, re.M)}

def jobs():
    names = live_names(); out = []
    for old, wid in NAME_TO_WYL_ID.items(): out.append((capture_stem(old), site_slug(names[wid])))
    return out

def one(args):
    stem, slug, outdir = args
    still = Image.open(PAPER / "stills" / f"{stem}.png").convert("RGBA")
    h = round(still.height * THUMB_W / still.width)
    still.resize((THUMB_W, h), Image.LANCZOS).save(Path(outdir) / "cards-thumb" / f"{slug}.webp", quality=88, alpha_quality=95, method=5)
    frames = [Image.fromarray(f).resize((LARGE_W, round(f.shape[0] * LARGE_W / f.shape[1])), Image.LANCZOS) for f in webp_frames(PAPER / "animated" / f"{stem}.webp")]
    frames[0].save(Path(outdir) / "cards-large" / f"{slug}.webp", save_all=True, append_images=frames[1:], duration=50, loop=0, lossless=True, quality=100, method=6)
    return slug

if __name__ == "__main__":
    out = Path(sys.argv[1]); only = set(sys.argv[3:]) if len(sys.argv) > 2 and sys.argv[2] == "--only" else None
    (out / "cards-thumb").mkdir(parents=True, exist_ok=True); (out / "cards-large").mkdir(parents=True, exist_ok=True)
    work = [(s, g, str(out)) for s, g in jobs() if not only or g in only]
    with Pool(6) as p:
        for i, g in enumerate(p.imap_unordered(one, work), 1): print(f"{i}/{len(work)} {g}", flush=True)
