#!/usr/bin/env python3
"""
Find and bring a granted Follower into full view from the Inventory
screen's Party panel, WITHOUT the gemma4 OCR pipeline
(`special projects/read_cards.ps1`) - same missing dependency as
show_card_in_hand.py's hand_ocr.sh (confirmed gone from this machine,
2026-11-30 - see find_card_in_hand.py's own docstring for the full story).
This is the Party-panel equivalent of that script's fix: same
art-correlation technique (find_art_offset.find_offset against the
target's own real source art), applied to the Party panel's 3 fixed
slots instead of the hand's up-to-8 slots.

**Precondition: only call this after open_inventory() has been called** -
there's no Party panel to read before that, same as the OCR version this
replaces.

Slot geometry and the safe dismiss point are reused AS-IS from
show_hero_card.py (FOLLOWER_SLOT_REGIONS, CLICK_X, DISMISS_ZOOM_POINT) -
those were already confirmed correct 2026-09-02 and are independent of how
a slot's content gets IDENTIFIED, only OCR-reading it needed replacing.

CLI usage:
    python3 find_follower_in_party.py "Creedspeaker of the Blighted"
"""

from __future__ import annotations

import time
from pathlib import Path

from rig_config import cfg
from desktop_automation import click, screenshot, crop_region, set_status
from screen_layout import ARMELLO_SCREEN, FOLLOWER_SLOT_REGIONS, CLICK_X, DISMISS_ZOOM_POINT, HeroCardNotFound
from screen_layout import CARD_VIEW_REGION, DEFAULT_OUTPUT_DIR, ART_SUB_REGION, PASS_THRESHOLD
from find_art_offset import find_offset

ZOOM_SETTLE_SECONDS = cfg.timing("zoom_settle")


def _dismiss() -> None:
    click(*DISMISS_ZOOM_POINT, screen_number=ARMELLO_SCREEN)
    time.sleep(cfg.timing("dismiss_settle"))


def find_follower_in_party(hero_name: str, output_dir: Path = DEFAULT_OUTPUT_DIR) -> Path:
    """Click through the 3 Party slots until `hero_name`'s own art is found
    via correlation. Raises HeroCardNotFound if none matched (including if
    fewer than 3 Followers are currently equipped - an empty slot just
    fails to correlate and gets skipped, not treated as a hard error on its
    own)."""
    for slot_index, (x1, y1, x2, y2) in enumerate(FOLLOWER_SLOT_REGIONS):
        set_status(f"find_follower_in_party: trying Party slot {slot_index} for '{hero_name}'...")
        click(CLICK_X, y2, screen_number=ARMELLO_SCREEN)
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
            result = find_offset(hero_name, art_crop_path, save_debug_images=False)
            score = result["score"]
        except Exception as e:
            set_status(f"find_follower_in_party: slot {slot_index} errored ({e}), treating as empty/no-match")
            _dismiss()
            continue

        if score >= PASS_THRESHOLD:
            set_status(f"find_follower_in_party: '{hero_name}' found in Party slot {slot_index} (score {score:.3f})")
            output_dir.mkdir(parents=True, exist_ok=True)
            safe_name = hero_name.replace("'", "").replace(" ", "-").lower()
            out_path = output_dir / f"{safe_name}.png"
            full_card_path.replace(out_path)
            return out_path

        set_status(f"find_follower_in_party: slot {slot_index} scored {score:.3f} (not '{hero_name}'), trying next")
        _dismiss()

    raise HeroCardNotFound(hero_name)


if __name__ == "__main__":
    import sys
    if len(sys.argv) != 2:
        print('Usage: python3 find_follower_in_party.py "Hero Name"')
        sys.exit(1)
    path = find_follower_in_party(sys.argv[1])
    print(f"Saved: {path}")
