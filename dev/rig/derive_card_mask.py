#!/usr/bin/env python3
"""
Derives ONE reusable alpha mask that separates a captured "zoomed card"
screenshot's card silhouette (jagged torn-parchment edge) from the blurred
3D game board bleeding through in the notches/corners around it.

Background: card_captures/*.png are full-screen captures of the in-game
"view card" popup (see vanity_check.py / capture_card.py). The card itself
has an irregular torn-paper silhouette, not a clean rectangle - the board
behind it is visible in the gaps. Confirmed 2026-09-03 by comparing two
different cards' captures pixel-by-pixel: the silhouette's OUTER SHAPE is
at the exact same pixel position in every capture (it's a fixed UI overlay
template, only the interior content and border trim COLOR change per
card) - so instead of segmenting each image individually, we derive ONE
mask from ALL the captures combined and reuse it for every image.

## v2 technique (2026-11-26) - replaces the v1 darkness/sharpness approach

v1 (darkness + local-sharpness thresholding) turned out to have a real,
fairly large false positive: it mis-flagged almost the ENTIRE bottom
crenellated edge as "background leaking through" when checked against a
dim gray test backdrop, because dim gray hides subtle wrongness. Re-
checked this session against a hot-magenta test backdrop (any non-
transparent pixel screams at you) and discovered that whole area is
actually FIXED CARD TEMPLATE content, not background at all - a color-
coded accent strip whose exact shade is keyed to card TYPE (confirmed:
sampling one pixel in that strip across all 45 captures returns only
~5-6 distinct values, and they group perfectly by type - e.g. all 8
Follower cards show the exact same value, all Item cards a different
one). v1's darkness/sharpness signals just didn't register this strip as
"template" because it's a flat mid-brightness fill with no hard edge of
its own, not because it was ever actually background.

The real general-purpose signal this points to: **per-pixel distinct-
value count across all samples**. Fixed template content (recolored by
only a handful of categories - rarity, type, etc) can only ever take a
handful of distinct values across 45 independent captures. True
background (a different, essentially unrelated board render behind each
different card) should take up to ~45 near-unique values. This cuts
cleanly - the two populations are separated by a huge gap (p50 ~= 8
distinct values, p60 ~= 39, nothing in between) - and correctly classifies
the type-colored strip as template, fixing the false positive without
needing per-region tuning.

Technique: round each sample to 8-level color buckets (dodges PNG/
compression noise inflating the count), count distinct colors per pixel
across all samples, threshold low (<=10) as "ring" (template/boundary),
close small gaps (kernel small enough - 21px - to not re-flatten the
torn-edge crenellation the way the old 41px v1 kernel did), flood-fill
from the image corners to find everything enclosed, keep the largest
connected blob, feather for anti-aliased compositing.

## KNOWN REMAINING LIMITATION - root-caused this session, not yet fixed

Three small zones (near the corner "coin emblem" icons - confirmed at
least bottom-right, likely also bottom-left/top-right per the original
v1-era notes) still leak a small chunk of real background. Root cause is
now understood and is DIFFERENT from what v1's docstring guessed: this
capture tool appears to use a FIXED camera/board position for every
single screenshot - confirmed by diffing the "leaking" patch across two
totally different cards (dawnpetal-salve vs barkward) and finding
pixel-for-pixel IDENTICAL background scenery (same rock/crystal
formation, same hue) behind both. Since that patch of real background
never varies across the 45-capture sample set, it's statistically
indistinguishable from genuine fixed template content by the distinct-
count signal (or any other "does this vary across samples" signal) -
confirmed directly: even a flood-fill with ZERO closing already treats
this patch as fully enclosed/fixed, not a closing-induced bridge.

Attempted and abandoned this session: a local single-image darkness
threshold + flood-fill scoped to just that corner (doesn't need cross-
sample stats since the content is static) - correctly identified the
background pocket, but the simple darkness cutoff also ate into the
icon's own dark interior pixels where they're adjacent to the real
background with only a thin boundary between them, cutting a visible
chunk out of the icon itself. Needs a better local discriminator (e.g.
color-based: the icon/border palette is olive/gold/brown while the real
background here is blue/green, a hue-based rule might separate them
better than brightness alone) or hand-drawn polygon coordinates - punted
rather than ship something that damages the icon.

**The real fix likely belongs in the capture tool, not the mask deriver**:
if vanity_check.py/capture_card.py varied the camera angle or board
position between captures (or took 2+ differently-positioned samples per
card), the background would gain the cross-sample variation every other
signal in this file depends on, and these 3 zones would very likely
resolve the same way the bottom-edge false-positive did. Worth trying
first, next time a fresh capture batch is taken, before re-attempting a
mask-side fix.

Re-run this after any fresh batch of card_captures (e.g. after the next
vanity_check.py run) - it's a pure function of whatever *.png files are
directly inside card_captures/ (not the crops/ subfolder).

CLI usage: python3 derive_card_mask.py
Writes: card_mask_template.png (this IS the reusable mask - see
apply_card_mask.py to use it)
"""

import glob
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

TOOLS_DIR = Path(__file__).parent
CAPTURES_DIR = TOOLS_DIR.parent / "captures"
OUTPUT_MASK_PATH = TOOLS_DIR / "card_mask_template.png"

# Bucket width for color rounding before counting distinct values per
# pixel - absorbs PNG/compression noise that would otherwise inflate a
# truly-fixed pixel's distinct count by a few spurious near-duplicates.
COLOR_BUCKET = 8

# A pixel counts as "fixed template" (ring/boundary candidate) only if it
# takes this few or fewer distinct (bucketed) colors across every sample.
# Real background pixels take up to ~45 (near-unique per capture); fixed
# template content recolored by a handful of categories (rarity/type)
# takes a handful. The gap between these two populations is huge (p50 ~=8,
# p60 ~=39) so this threshold isn't sensitive to being off by a few.
DISTINCT_COUNT_THRESHOLD = 10

# Bridges small real gaps in the detected ring into one closed loop,
# without being so large it re-flattens the torn edge's real small
# crenellation gaps into solid "card" (confirmed empirically: 41px, v1's
# value, did exactly that across almost the whole bottom edge before the
# distinct-count signal fix made that moot anyway - kept smaller here as
# a matter of principle now that the ring signal itself is more complete).
CLOSE_KERNEL_SIZE = 21

FEATHER_KERNEL = (5, 5)  # for soft/anti-aliased edges when compositing


def build_mask() -> np.ndarray:
    paths = sorted(glob.glob(str(CAPTURES_DIR / "*.png")))
    if not paths:
        raise SystemExit(f"No captures found in {CAPTURES_DIR}")
    print(f"Building mask from {len(paths)} capture(s)")

    imgs = [np.array(Image.open(p).convert("RGB")).astype(np.int32) for p in paths]
    stack = np.stack(imgs, axis=0)  # N,H,W,3
    N, H, W, _ = stack.shape

    rounded = (stack // COLOR_BUCKET) * COLOR_BUCKET
    codes = (
        (rounded[:, :, :, 0].astype(np.int64) << 16)
        | (rounded[:, :, :, 1].astype(np.int64) << 8)
        | rounded[:, :, :, 2].astype(np.int64)
    )
    codes = codes.reshape(N, H * W).T  # (H*W, N) - one row per pixel

    distinct_count = np.empty(H * W, dtype=np.int32)
    for i in range(codes.shape[0]):
        distinct_count[i] = len(np.unique(codes[i]))
    distinct_count = distinct_count.reshape(H, W)

    ring = (distinct_count <= DISTINCT_COUNT_THRESHOLD).astype(np.uint8) * 255

    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (CLOSE_KERNEL_SIZE, CLOSE_KERNEL_SIZE))
    closed = cv2.morphologyEx(ring, cv2.MORPH_CLOSE, kernel)

    # Flood-fill background from several points guaranteed to be outside
    # the card (corners + edge midpoints) - whatever ISN'T reached is
    # either the ring itself or fully enclosed by it (the card).
    ff_scratch = np.zeros((H + 2, W + 2), np.uint8)
    flood = closed.copy()
    seeds = [(0, 0), (W - 1, 0), (0, H - 1), (W - 1, H - 1),
             (W // 2, 0), (0, H // 2), (W - 1, H // 2), (W // 2, H - 1)]
    for seed in seeds:
        if flood[seed[1], seed[0]] == 0:
            cv2.floodFill(flood, ff_scratch, seed, 128)
    card_mask = (flood != 128).astype(np.uint8) * 255

    # Keep only the largest connected blob - drops any small stray islands
    # (isolated specks that happened to form their own tiny closed loop).
    n, labels, stats, _ = cv2.connectedComponentsWithStats(card_mask, connectivity=4)
    if n > 1:
        largest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        card_mask = (labels == largest).astype(np.uint8) * 255

    feathered = cv2.GaussianBlur(card_mask, FEATHER_KERNEL, 0)
    print(f"Keep fraction: {(feathered > 127).mean():.3f}")
    return feathered


if __name__ == "__main__":
    mask = build_mask()
    cv2.imwrite(str(OUTPUT_MASK_PATH), mask)
    print(f"Wrote {OUTPUT_MASK_PATH}")
