#!/usr/bin/env python3
"""
Find and bring a stacked-deck target card into full view WITHOUT the
gemma4 OCR pipeline (`special projects/hand_ocr.sh`) - that dependency
is gone from this machine (confirmed 2026-11-30, searched the whole repo,
every worktree, and the Recycle Bin - nothing). Not reimplementing OCR;
routing around the need for it entirely.

**Why this works without reading card names at all**: `stack_deck(card,
5000)` only biases draw odds, it does NOT guarantee the hand is
dominated by the target - confirmed live (2026-11-30): a fresh Day 1 hand
with Creeping Malaise stacked to 5000 still came back as 5 mostly-
unrelated cards (Mahogany Staff, Moonbite, Creeping Malaise, Wyldsap
Draught, Immolation - only 1 of 5 was the target, and not even in a fixed
slot). So we can't just click "slot 1" and trust it.

Instead: click each hand slot in turn, capture its full view, and reuse
this project's OWN already-proven art-correlation tool
(find_art_offset.find_offset, the exact thing verify_card_art.py already
uses) to check whether ITS art matches the target card's real source art.
Whichever slot matches, keep it; a non-matching slot gets dismissed
(click empty board space - confirmed live 2026-11-30 this closes the zoom
with no side effects, unlike Escape, which opens the pause menu instead)
and the next slot is tried.

Hand slot geometry (screen 6, confirmed live via two independent correct
clicks 2026-11-30): x=154 (constant), y = HAND_SLOT_Y0 + index * HAND_SLOT_STEP,
index 0-based from the top. Re-derive these two numbers if the window
ever moves or the UI layout changes (see find_art_offset.py's own
docstring for why hardcoded screen coordinates are fragile) - don't just
assume they transfer.

CLI usage:
    python3 find_card_in_hand.py "Creeping Malaise"
"""

from __future__ import annotations

import time
from pathlib import Path

from rig_config import cfg
from desktop_automation import click, screenshot, crop_region, set_status
from screen_layout import ARMELLO_SCREEN, CARD_VIEW_REGION, DEFAULT_OUTPUT_DIR, ART_SUB_REGION, PASS_THRESHOLD
from find_art_offset import find_offset

HAND_SLOT_X = cfg.hand("slot_x")
HAND_SLOT_Y0 = cfg.hand("slot_y_first")
HAND_SLOT_STEP = cfg.hand("slot_step")
MAX_HAND_SLOTS = cfg.hand("max_slots")  # generous upper bound - a real hand is rarely this large, harmless to try a few empty slots
DISMISS_POINT = cfg.point("dismiss_empty_board")  # empty board space, confirmed safe live 2026-11-30 (no card/UI there)
ZOOM_SETTLE_SECONDS = cfg.timing("zoom_settle")


class CardNotFoundInHandError(Exception):
    """Raised when none of the hand slots matched the target card's art."""
    def __init__(self, card_name: str, slots_tried: int):
        self.card_name = card_name
        self.slots_tried = slots_tried
        super().__init__(f"'{card_name}' not found in any of {slots_tried} hand slots checked")


def _dismiss() -> None:
    click(*DISMISS_POINT, ARMELLO_SCREEN)
    time.sleep(cfg.timing("dismiss_settle"))


def find_card_in_hand(card_name: str, output_dir: Path = DEFAULT_OUTPUT_DIR) -> Path:
    """Click through hand slots until `card_name`'s own art is found via
    correlation, matching capture_card's save convention (same safe_name,
    same output_dir) so this is a drop-in replacement for
    show_card_in_hand+capture_card in existing capture flows. Raises
    CardNotFoundInHandError if no slot matched."""
    for slot_index in range(MAX_HAND_SLOTS):
        y = round(HAND_SLOT_Y0 + slot_index * HAND_SLOT_STEP)
        set_status(f"find_card_in_hand: trying slot {slot_index} for '{card_name}'...")
        click(HAND_SLOT_X, y, ARMELLO_SCREEN)
        time.sleep(ZOOM_SETTLE_SECONDS)

        shot = screenshot(ARMELLO_SCREEN)
        full_card_path = crop_region(shot, *CARD_VIEW_REGION)

        view_x1, view_y1, _, _ = CARD_VIEW_REGION
        art_x1, art_y1, art_x2, art_y2 = ART_SUB_REGION
        art_crop_path = crop_region(
            full_card_path,
            art_x1 - view_x1, art_y1 - view_y1,
            art_x2 - view_x1, art_y2 - view_y1,
        )

        try:
            result = find_offset(card_name, art_crop_path, save_debug_images=False)
            score = result["score"]
        except Exception as e:
            # empty slot (nothing to click) or some other transient issue -
            # treat as "not a match", not a hard failure, and keep going
            set_status(f"find_card_in_hand: slot {slot_index} errored ({e}), treating as empty/no-match")
            _dismiss()
            continue

        if score >= PASS_THRESHOLD:
            set_status(f"find_card_in_hand: '{card_name}' found in slot {slot_index} (score {score:.3f})")
            output_dir.mkdir(parents=True, exist_ok=True)
            safe_name = card_name.replace("'", "").replace(" ", "-").lower()
            out_path = output_dir / f"{safe_name}.png"
            full_card_path.replace(out_path)
            return out_path

        set_status(f"find_card_in_hand: slot {slot_index} scored {score:.3f} (not '{card_name}'), trying next")
        _dismiss()

    raise CardNotFoundInHandError(card_name, MAX_HAND_SLOTS)


if __name__ == "__main__":
    import sys
    if len(sys.argv) < 2:
        print('Usage: python3 find_card_in_hand.py "Card Name"')
        sys.exit(1)
    path = find_card_in_hand(sys.argv[1])
    print(f"Saved: {path}")
