#!/usr/bin/env python3
"""
Derive the "inside" mask: the decorative frame/border graphic drawn on top
of a card's art and text panels, extracted as its own reusable RGBA layer,
so it can be composited onto any other card's art without needing a live
in-game capture per card. Companion to derive_outer_mask.py (that one
handles the torn-parchment SILHOUETTE against the random 3D board behind
the whole popup - a completely different problem, see that script's own
docstring for why the two can't be solved by the same trick).

Technique (Sean, 2026-11-29): temporarily swap ONE representative card's
art to a 100% solid magenta sheet (same buildart self-clone pipeline used
for the real animated-art swap - see build_oakfall notes), capture its
full view in-game, then chroma-key out the magenta. Magenta was chosen
deliberately (same logic as a traditional chroma-key green/blue screen) -
real card frame art (gold/parchment/clan-color trim) should never
legitimately produce that exact color.

Unlike the outer mask's problem (background is a complex, ANIMATED 3D
scene - real noise, needed morphological cleanup), the backdrop here is a
single, perfectly flat, known color with zero competing content - there's
no scene animation to produce false signal. A straightforward distance-
from-magenta threshold, not needing the outer mask's opening/flood-fill
machinery, should already separate "frame" from "art window" cleanly. If
it doesn't turn out clean against real data, the next step up in
precision (not yet implemented here) is a real two-unknown chroma-key
solve per edge pixel - distance_transform_edt to find each ambiguous
pixel's nearest confidently-opaque neighbor, use that neighbor's color as
the local frame-color estimate F, then solve
  alpha = (observed - magenta) / (F - magenta)   [per channel, averaged]
instead of just feathering a binary cutout.

Border color is known to vary by at least 4 named variants (red/green/
blue/yellow, one representative card given per color by Sean) - this
script processes one card at a time; run it once per color variant and
compare the 4 results before assuming a single universal frame works
across all 45 (the OUTER silhouette is universal in shape - confirmed
earlier - but nothing yet confirms the INNER frame is too, beyond the
border's trim *color* changing, which is the whole reason for sampling
more than one).

CLI usage:
    python3 derive_inner_mask.py card_shown_magenta.png output_mask.png [output_preview.png]
"""

from __future__ import annotations

import sys

import numpy as np
from PIL import Image, ImageFilter

MAGENTA = np.array([255, 0, 255], dtype=np.int16)
DISTANCE_THRESHOLD = 40  # tuned by eye against real data, not yet validated - see module docstring
FEATHER_RADIUS = 2.0  # starting guess - this edge should be much crisper than the outer mask's, re-tune by eye


def derive_inner_mask(card_shown_magenta_path: str) -> Image.Image:
    img = np.array(Image.open(card_shown_magenta_path).convert("RGB")).astype(np.int16)
    distance = np.abs(img - MAGENTA).sum(axis=2)

    is_frame = distance > DISTANCE_THRESHOLD
    mask = (is_frame.astype(np.uint8)) * 255
    mask_img = Image.fromarray(mask)
    return mask_img.filter(ImageFilter.GaussianBlur(radius=FEATHER_RADIUS))


def apply_mask(card_path: str, mask: Image.Image) -> Image.Image:
    """Composite `mask` as alpha onto the (non-magenta) card image at
    card_path - lets you sanity-check the extracted frame against the
    SAME card's real art (same region, same frame, only the art differs),
    or cross-check it against a DIFFERENT card sharing the same border
    color."""
    card = Image.open(card_path).convert("RGBA")
    arr = np.array(card)
    arr[:, :, 3] = np.array(mask.resize(card.size))
    return Image.fromarray(arr)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        print("Usage: python3 derive_inner_mask.py card_shown_magenta.png output_mask.png [output_preview.png]")
        sys.exit(1)
    mask = derive_inner_mask(sys.argv[1])
    mask.save(sys.argv[2])
    print(f"Saved mask: {sys.argv[2]}")
    if len(sys.argv) > 3:
        preview = apply_mask(sys.argv[1], mask)
        preview.save(sys.argv[3])
        print(f"Saved preview (frame over its own magenta source, should look identical minus the art): {sys.argv[3]}")
