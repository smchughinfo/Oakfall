#!/usr/bin/env python3
"""
Verify a card's artist-credit tooltip reads correctly - our own credit
("The Wyld Bunch" + our hand signature), not a leaked real donor name/
signature (the exact bug this whole tool exists to catch - see
project memory: WYL05 Wyldwind Passage was found showing Simon Boxer's
real donor credit, and WYL24 Withering Whisper showed a split two-box
"Art: The Wyld Bunch / Animation: Teuvo Heikkila" from an unfixed
AnimatorAssetId field).

Unlike verify_card_art.py (which compares against a DIFFERENT source image
per card, at an unknown scale, hence find_art_offset.py's scale search),
every one of our cards' credit box should render byte-for-byte identically
- same fixed screen position, same text, same signature graphic, since
it's all one shared credit ("The Wyld Bunch") reused across every card.
So this is a much simpler direct region comparison against ONE saved
baseline (art_credit_baseline.png), not a scale/offset search - a single
cv2.matchTemplate call over two equal-sized images (a matchTemplate with
template size == image size is just a single correlation coefficient - one
score, no location search needed).

The credit tooltip only appears on HOVER (confirmed 2026-09-02 - it's not
part of the card's normal zoomed view, and fades after a few seconds
without one), so this hovers over the art via move_cursor (NOT click - a
click could trigger an unwanted game action) before capturing.

Assumes a card is already shown in full view (call this after
capture_card()/show_card_in_hand(), same precondition as verify_card_art.py -
there's no card art to hover over before that).

CLI usage: python3 verify_art_credit.py "Withering Whisper"
"""

from __future__ import annotations

import sys
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

from rig_config import cfg
from desktop_automation import move_cursor, screenshot, crop_region, set_status

ARMELLO_SCREEN = cfg.screen

# Confirmed 2026-09-02: center of a card's art in the full zoomed-card view -
# hovering here reliably triggers the credit tooltip. Same point used
# throughout this session's manual checks.
ART_HOVER_POINT = cfg.point("art_hover")

# Confirmed 2026-09-02: the credit tooltip's own screen region - fixed,
# since the tooltip renders at a constant position regardless of which
# card is shown.
CREDIT_REGION = cfg.region("art_credit")

BASELINE_PATH = cfg.baseline("art_credit")
PASS_THRESHOLD = cfg.tolerance("art_match_pass")  # same convention as verify_card_art.py

HOVER_SETTLE_SECONDS = cfg.timing("hover_settle")  # let the tooltip finish rendering before capturing


class CreditVerificationFailed(Exception):
    """Raised when a card's credit tooltip scores below PASS_THRESHOLD
    against the baseline - could mean a leaked real donor credit, a
    still-split two-box layout, a missing/wrong signature graphic, or just
    the tooltip not showing at all (hover didn't land, or timing). Either
    way, flagged for a human to look at (see art_credit_debug/), not
    auto-failed silently."""
    def __init__(self, card_name: str, score: float):
        self.card_name = card_name
        self.score = score
        super().__init__(
            f"'{card_name}' credit tooltip scored {score:.3f}, below the {PASS_THRESHOLD} pass threshold - "
            f"needs manual investigation. See art_credit_debug/ for the compared images."
        )


def verify_art_credit(card_name: str, save_debug_images: bool = True) -> float:
    """Hover over `card_name`'s art (assumed already shown in full view) to
    trigger its credit tooltip, capture it, and compare against the saved
    baseline. Returns the match score if it clears PASS_THRESHOLD. Raises
    CreditVerificationFailed if it doesn't."""
    set_status(f"Verifying art credit for '{card_name}'...")
    move_cursor(*ART_HOVER_POINT, screen_number=ARMELLO_SCREEN)
    time.sleep(HOVER_SETTLE_SECONDS)

    shot = screenshot(ARMELLO_SCREEN)
    live_crop_path = crop_region(shot, *CREDIT_REGION)

    baseline_gray = cv2.cvtColor(np.array(Image.open(BASELINE_PATH).convert("RGB")), cv2.COLOR_RGB2GRAY)
    live_gray = cv2.cvtColor(np.array(Image.open(live_crop_path).convert("RGB")), cv2.COLOR_RGB2GRAY)

    if baseline_gray.shape != live_gray.shape:
        raise CreditVerificationFailed(card_name, -1.0)

    result = cv2.matchTemplate(live_gray, baseline_gray, cv2.TM_CCOEFF_NORMED)
    score = float(result[0, 0])

    if save_debug_images:
        debug_dir = Path(__file__).parent / "art_credit_debug"
        debug_dir.mkdir(exist_ok=True)
        safe_name = card_name.replace("'", "").replace(" ", "-").lower()
        Image.open(live_crop_path).save(debug_dir / f"{safe_name}_live.png")
        baseline_img = Image.open(BASELINE_PATH).convert("RGB")
        live_img = Image.open(live_crop_path).convert("RGB")
        side_by_side = np.hstack([np.array(baseline_img), np.full((baseline_img.height, 4, 3), 255, dtype=np.uint8), np.array(live_img)])
        Image.fromarray(side_by_side).save(debug_dir / f"{safe_name}_side_by_side.png")

    if score < PASS_THRESHOLD:
        set_status(f"'{card_name}' credit FAILED verification (score {score:.3f} < {PASS_THRESHOLD}).")
        raise CreditVerificationFailed(card_name, score)

    set_status(f"'{card_name}' credit verified (score {score:.3f}).")
    return score


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print('Usage: python3 verify_art_credit.py "Card Name"')
        sys.exit(1)
    score = verify_art_credit(sys.argv[1])
    print(f"PASS: {sys.argv[1]} scored {score:.3f}")
