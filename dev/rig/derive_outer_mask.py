#!/usr/bin/env python3
"""
Derive the universal "outside" mask (the torn-parchment card silhouette
against the random 3D board behind it) from an EXACT before/after pair,
instead of the old v1/v2 approach of inferring it statistically across all
45 samples (see project-armello-card-capture-masking memory for that
history). Found 2026-11-29 (Sean): since the capture camera position is
provably identical for every card (confirmed via a 0-pixel-mismatch diff
between real masked captures of different cards), a screenshot of the
SAME region with no card open shows the exact real background that would
otherwise be showing through the card's silhouette gaps - no need to
infer it from cross-sample statistics anymore.

Inputs needed (capture both at CARD_VIEW_REGION, same screen, back to
back so the board animates as little as possible between them):
  - plain_background.png - the board with no card popup open
  - card_shown.png        - any one card brought into full view

Procedure:
  1. Per-pixel abs difference, summed over RGB channels.
  2. Threshold low-diff pixels as "background showing through" (DIFF_THRESHOLD).
     Scene animation (wind, water, light shafts) between the two shots means
     this is noisy - it's NOT a clean statistical gap like the old
     distinct-color-count signal was, expect speckle.
  3. Morphological OPENING (erode then dilate, kernel OPEN_KERNEL) to break
     thin spurious bridges before flood-fill - found necessary live: a
     moving light-shaft in the 3D scene produced a thin diagonal line of
     coincidentally-low diff UNDER solid opaque card content (the clan
     emblem medallion), connected all the way to the real exterior, which
     cut a false notch into the silhouette. Opening severs thin bridges
     like that while leaving the real (thick) exterior region intact.
  4. Flood-fill / connected-components: keep ONLY the background region(s)
     that actually touch the image border - this discards interior
     "speckle" (pixels that coincidentally diff low despite being real
     card content) since they're surrounded by card, not connected to the
     true exterior.
  5. Invert -> binary card-silhouette mask.
  6. MANUAL TOUCH-UP EXPECTED: Sean hand-closed some remaining small gaps
     in card_mask_opened.png directly in an image editor after step 5 -
     this is a real, expected part of the pipeline, not a one-off. Treat
     the hand-touched-up file as the source of truth, not something to
     regenerate from the algorithm alone.
  7. Feather: Gaussian blur the final binary mask (FEATHER_RADIUS) so the
     edge isn't a hard aliased cutout. Tuned live by look, not computed -
     2.5 "looked terrible" (too hard), kept doubling/tripling until it
     read right. 7.5 was the last value confirmed good.

This produces ONE mask, reusable for all 45 cards (same proof as above -
the camera position never moves), unlike the old per-capture-set derived
template which had to be re-derived statistically every time the capture
batch changed.

CLI usage:
    python3 derive_outer_mask.py plain_background.png card_shown.png output_mask.png
"""

from __future__ import annotations

import sys

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

DIFF_THRESHOLD = 30
OPEN_KERNEL = 7  # square, pixels
FEATHER_RADIUS = 7.5  # confirmed good 2026-11-29; re-tune by eye if the capture region/scale ever changes


def derive_outer_mask(plain_path: str, card_shown_path: str) -> Image.Image:
    bg = np.array(Image.open(plain_path).convert("RGB")).astype(np.int16)
    card = np.array(Image.open(card_shown_path).convert("RGB")).astype(np.int16)
    if bg.shape != card.shape:
        raise ValueError(f"shape mismatch: {bg.shape} vs {card.shape} - must be the same crop region")

    diff = np.abs(bg - card).sum(axis=2)
    is_background = diff <= DIFF_THRESHOLD

    opened = ndimage.binary_opening(is_background, structure=np.ones((OPEN_KERNEL, OPEN_KERNEL), dtype=bool))

    labeled, _ = ndimage.label(opened)
    border_labels = set(labeled[0, :]) | set(labeled[-1, :]) | set(labeled[:, 0]) | set(labeled[:, -1])
    border_labels.discard(0)
    true_exterior = np.isin(labeled, list(border_labels))

    card_mask = (~true_exterior).astype(np.uint8) * 255
    mask_img = Image.fromarray(card_mask)
    return mask_img.filter(ImageFilter.GaussianBlur(radius=FEATHER_RADIUS))


def apply_mask(card_shown_path: str, mask: Image.Image) -> Image.Image:
    """Apply `mask` (mode L, same size as the card capture) as the alpha
    channel, then crop to the resulting content's bounding box."""
    card = Image.open(card_shown_path).convert("RGBA")
    arr = np.array(card)
    arr[:, :, 3] = np.array(mask.resize(card.size))
    masked = Image.fromarray(arr)
    bbox = masked.getbbox()
    return masked.crop(bbox) if bbox else masked


if __name__ == "__main__":
    if len(sys.argv) != 4:
        print("Usage: python3 derive_outer_mask.py plain_background.png card_shown.png output_mask.png")
        sys.exit(1)
    mask = derive_outer_mask(sys.argv[1], sys.argv[2])
    mask.save(sys.argv[3])
    print(f"Saved mask: {sys.argv[3]}")
