#!/usr/bin/env python3
"""
Calibrate the exact scale + pixel offset between a live screen capture of a
card's zoomed art and the "true" art frame that's actually baked into the
game's sprite sheet - what verify_card_art needs to compare the two
pixel-for-pixel.

**Why this exists**: Sean bumping the Armello window (even slightly) shifts
every screen coordinate we've hardcoded. Re-deriving the art-region
alignment by eye each time would be slow and error-prone - this script
re-derives it automatically from two images, via template matching
(OpenCV's matchTemplate, real normalized cross-correlation). Keep this file
around and re-run it after any window move, rather than recalibrating by hand.

**The "true" baseline isn't the raw source jpg.** It's the frame
build_card_texture.py's build_frame() actually produces (center-crop to
exactly 2:1, resize to 1024x512) - that's what got packed into the game's
art bundle.

**History of two wrong approaches, so we don't repeat them:**
  1. First guess: the live art crop (850x425) is the FULL 1024x512
     reference frame at one fixed scale (850/1024 == 425/512 ==
     0.830078125 *exactly*, which looked like strong evidence). Wrong -
     visually, the live crop showed less background / more zoomed-in
     detail than that resize implied, and the numbers confirmed it (pass-2
     whole-region correlation: 0.20, near-random for a real match).
  2. Second guess: search scale AND offset, but localize with a small
     (32x32) patch from the live crop. Also unreliable - Withering
     Whisper's armor has repetitive plate/rivet texture, so a small patch
     can score deceptively high (0.93) against the WRONG location
     elsewhere in similar-looking texture. Confirmed by a second low
     whole-region score (0.04) even after "finding" a plausible-looking
     scale.
  3. **What actually works**: use the WHOLE live crop as the matchTemplate
     template (not a small patch) against the resized reference. A false
     match on repetitive texture can win a small-patch search; it can't
     win a whole-image search, since the rest of the image has to line up
     too. This also gives a hard, provable lower bound on the scale search
     range instead of a guessed one: the live crop can't show more content
     than exists in the full native frame, so if the resized reference
     must be at least as big as the live crop in both dimensions,
     scale >= max(live_w/1024, live_h/512) - for an 850x425 crop that's
     exactly 0.830078125 again, but this time as a lower BOUND on the
     search range, not an assumed exact answer.

**Two passes, coarse then fine** (matches Sean's original plan, just with
the whole crop as the matching unit instead of a small window):
  Pass 1: ~20 scales across the full valid range, whole-crop matchTemplate
    each, keep the best-scoring scale.
  Pass 2: ~15 finer-grained scales centered on pass 1's winner - this
    refined score is the final confidence, and its (scale, offset) is the
    calibration result. Saves the two compared regions to
    art_offset_debug/ so a human can eyeball them, not just trust the score.

CLI usage:
    python3 find_art_offset.py "Withering Whisper" <path_to_live_art_crop.png>
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from build_card_texture import build_frame  # reuse the real pipeline, don't reimplement it

CARDS_ART_DIR = Path(__file__).resolve().parents[2] / "art" / "cards"
NATIVE_FRAME_W, NATIVE_FRAME_H = 1024, 512  # build_frame()'s fixed output size

COARSE_STEPS = 20
FINE_STEPS = 15
FINE_WINDOW_FRACTION = 0.15  # fine pass searches +/- this fraction of the coarse scale around it
MAX_SCALE = 3.0  # confirmed 2026-09-02: Withering Whisper's true scale is ~1.74 (the UI *magnifies* the art well past native res in this zoomed card view) - 1.5 was too tight and silently clipped the real optimum at the search boundary. If a future card's best scale lands at or near this new boundary again, that's the same symptom - widen it further, don't trust a boundary result.


def _normalize(s: str) -> str:
    return re.sub(r"[^a-z0-9]", "", s.lower())


def source_jpg_path(card_name: str) -> Path:
    """Card name -> source art filename.

    Real bug found 2026-09-02: the old naive convention (lowercase,
    apostrophes stripped, everything else kept) assumed filenames always
    match the card name exactly apart from case/apostrophes - false for
    real files in this repo (e.g. "Terror of the Treeline" needs
    "terror of the tree line.jpg", an extra space that isn't in the card
    name at all). Same inconsistency `build_card_texture.py`'s own driver
    script hit and fixed the same way this session: normalize both sides
    to bare alphanumerics before comparing, so spacing/hyphen/apostrophe
    differences can't cause a false "file not found"."""
    target = _normalize(card_name)
    for jpg in CARDS_ART_DIR.glob("*.jpg"):
        if _normalize(jpg.stem) == target:
            return jpg
    raise FileNotFoundError(f"No source art found for '{card_name}' (normalized '{target}') under {CARDS_ART_DIR}")


def build_reference_native_gray(card_name: str) -> np.ndarray:
    """The true 1024x512 in-game art frame for `card_name`, at native
    resolution - grayscale numpy array. The scale search resizes this."""
    src_path = source_jpg_path(card_name)  # raises FileNotFoundError itself if no match
    frame = build_frame(str(src_path))  # PIL Image, exactly what's in the sprite sheet
    return cv2.cvtColor(np.array(frame), cv2.COLOR_RGB2GRAY)


def load_gray(path: Path) -> np.ndarray:
    img = Image.open(path).convert("RGB")
    return cv2.cvtColor(np.array(img), cv2.COLOR_RGB2GRAY)


def _best_whole_crop_match(reference_native: np.ndarray, live: np.ndarray, scales) -> tuple[float, float, tuple[int, int]]:
    """Try each candidate scale; resize the native reference, match the
    WHOLE live crop against it (not a small patch - see module docstring
    for why that matters), keep the best-scoring scale. Returns
    (best_scale, best_score, best_offset)."""
    live_h, live_w = live.shape
    best_scale, best_score, best_loc = None, -1.0, (0, 0)
    for scale in scales:
        w, h = round(NATIVE_FRAME_W * scale), round(NATIVE_FRAME_H * scale)
        if w < live_w or h < live_h:
            continue  # reference smaller than the live crop at this scale - can't contain it
        resized_ref = cv2.resize(reference_native, (w, h), interpolation=cv2.INTER_AREA)
        result = cv2.matchTemplate(resized_ref, live, cv2.TM_CCOEFF_NORMED)
        _, score, _, loc = cv2.minMaxLoc(result)
        if score > best_score:
            best_scale, best_score, best_loc = float(scale), float(score), loc
    return best_scale, best_score, best_loc


def find_offset(card_name: str, live_crop_path: Path, save_debug_images: bool = True) -> dict:
    """Find the scale (how much of the native 1024x512 reference frame the
    live crop's content spans) and (offset_x, offset_y) - the live crop's
    top-left corner, in the scaled reference's coordinate space. Returns a
    dict with scale, offset, and the final (pass-2) confidence score
    (matchTemplate's TM_CCOEFF_NORMED, range -1..1, 1.0 = perfect)."""
    reference_native = build_reference_native_gray(card_name)
    live = load_gray(live_crop_path)
    live_h, live_w = live.shape

    # Hard lower bound: the live crop can't show more content than exists
    # in the full native frame, so the resized reference must be at least
    # as big as the live crop in both dimensions.
    min_scale = max(live_w / NATIVE_FRAME_W, live_h / NATIVE_FRAME_H)

    coarse_scales = np.linspace(min_scale, MAX_SCALE, COARSE_STEPS)
    coarse_scale, coarse_score, _ = _best_whole_crop_match(reference_native, live, coarse_scales)
    if coarse_scale is None:
        raise RuntimeError(f"No valid scale found for '{card_name}' - live crop ({live_w}x{live_h}) may be larger than MAX_SCALE={MAX_SCALE} allows.")

    fine_lo = max(min_scale, coarse_scale * (1 - FINE_WINDOW_FRACTION))
    fine_hi = coarse_scale * (1 + FINE_WINDOW_FRACTION)
    fine_scales = np.linspace(fine_lo, fine_hi, FINE_STEPS)
    scale, score, (off_x, off_y) = _best_whole_crop_match(reference_native, live, fine_scales)

    if save_debug_images:
        w, h = round(NATIVE_FRAME_W * scale), round(NATIVE_FRAME_H * scale)
        resized_ref = cv2.resize(reference_native, (w, h), interpolation=cv2.INTER_AREA)
        ref_region = resized_ref[off_y:off_y + live_h, off_x:off_x + live_w]

        debug_dir = Path(__file__).parent / "art_offset_debug"
        debug_dir.mkdir(exist_ok=True)
        safe_name = card_name.replace("'", "").replace(" ", "-").lower()
        Image.fromarray(ref_region).save(debug_dir / f"{safe_name}_reference.png")
        Image.fromarray(live).save(debug_dir / f"{safe_name}_live.png")
        side_by_side = np.hstack([ref_region, np.full((live_h, 4), 255, dtype=np.uint8), live])
        Image.fromarray(side_by_side).save(debug_dir / f"{safe_name}_side_by_side.png")

    return {
        "card_name": card_name,
        "scale": scale,
        "offset_x": int(off_x),
        "offset_y": int(off_y),
        "coarse_score": coarse_score,
        "score": score,
    }


if __name__ == "__main__":
    if len(sys.argv) != 3:
        print('Usage: python3 find_art_offset.py "Card Name" <live_art_crop.png>')
        sys.exit(1)
    result = find_offset(sys.argv[1], Path(sys.argv[2]))
    for k, v in result.items():
        print(f"{k}: {v}")
