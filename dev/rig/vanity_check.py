#!/usr/bin/env python3
"""
Full vanity check across all 45 live cards: get each one's real in-game
art into full view and screenshot it, for a fresh set of card-compendium
captures (used by vibes.seanmchugh.dev/oakfall).

CAPTURE ONLY as of 2026-11-29 - the art-offset verification against our
old static source art (verify_card_art.py) was stripped out on Sean's
call: cards now use real animated art (32 genuine frames, not one image
repeated), so whichever frame happens to be showing at capture time
wouldn't pixel-match that check anymore - it would just produce spurious
FAILs, not real ones. If art-correctness verification is ever needed again
for the animated set, it needs a different technique (e.g. checking against
the known frame sheet, not a single static image) - don't just re-add the
old verify_card_art call back in.

Two different pipelines for two different kinds of card, since Followers
can't be drawn into a hand at all (see stack_deck.py's own docstring):

  - 37 non-Follower cards: kill Armello -> stack_deck(card, 5000) -> retry
    fresh launches (run_full_flow()) until the card is found in hand ->
    find_card_in_hand() (screenshot + save, no verification). One full
    relaunch cycle per card.

    find_card_in_hand (2026-11-30) replaces the old OCR-based
    show_card_in_hand - that depended on "special projects/hand_ocr.sh", a
    separate project's gemma4 pipeline that's gone from this machine
    (confirmed missing everywhere: whole repo, both other worktrees, full
    git reflog, Recycle Bin - it was never git-tracked to begin with).
    stack_deck(card, 5000) only BIASES draw odds, it doesn't guarantee hand
    dominance - confirmed live, a fresh Day 1 hand with one card stacked to
    5000 still came back 4/5 unrelated cards, in no fixed slot - so instead
    of reading each slot's name, find_card_in_hand clicks each slot in turn
    and checks ITS art against the target's own real source art via this
    project's existing correlation tool (find_art_offset.find_offset, the
    same one verify_card_art.py already used) - whichever slot's art
    matches is the right card, no text-reading needed at all.

  - 8 Followers: a hero can only hold FOLLOWER_BATCH_SIZE (3) equipped
    Followers at once (confirmed live 2026-09-02 - granting all 8 in one
    call only ever left 3 actually equipped, the other 5 silently didn't
    stick), so these run across separate fresh launches in batches of 3 -
    each batch: grant_followers(batch) grants exactly that batch in one
    End Turn (see cycle_turn.py / grant_followers.py - the trigger file's
    own content now names which specific Followers to grant, not always
    "everyone"), then open_inventory() once, then show_hero_card() +
    screenshot + dismiss_zoomed_card() per name in that batch (confirmed
    2026-09-02: clicking the empty Inventory background dismisses a zoomed
    Follower card back to the Party list without needing to reopen
    Inventory). No automated art-offset check wired up for these -
    CARD_VIEW_REGION/ART_SUB_REGION in verify_card_art.py were calibrated
    against the hand-card zoom layout, and the Party-panel zoom has a
    visibly different frame (an "EQUIP TO HERO" ribbon hand cards don't
    have) - comparing them without recalibrating that offset risks false
    failures, so these are captured only; the results file flags them for
    a human to eyeball.

Writes one row to vanity_check_results.json per card AS IT FINISHES (not
buffered to the end, and a rerun replaces that card's row rather than
duplicating it) - so a crash partway through doesn't lose progress already
made, and this can be safely re-run to redo just the cards that errored.

CLI usage: python3 vanity_check.py
"""

from __future__ import annotations

import json
import subprocess
import sys
import time
from pathlib import Path

from rig_config import cfg
from status_overlay import status_display
from desktop_automation import set_status, screenshot, crop_region
from armello_test_flow import run_full_flow, ARMELLO_SCREEN
from cycle_turn import CycleTurnFailed
from stack_deck import NAME_TO_WYL_ID, DEFAULT_DECK_COUNTS, stack_deck, reset_all_to_defaults
from find_card_in_hand import find_card_in_hand, CardNotFoundInHandError
from screen_layout import CARD_VIEW_REGION, DEFAULT_OUTPUT_DIR as CARD_CAPTURES_DIR
from grant_followers import grant_followers, FollowerGrantFailed
from open_inventory import open_inventory
from screen_layout import HeroCardNotFound
from find_follower_in_party import find_follower_in_party

FOLLOWER_NAMES = [
    "Brother Fennick",
    "Creedspeaker of the Blighted",
    "Grandmother Vole",
    "The Hollow-Market Fence",
    "The Stonesinger",
    "The Vanished Courier",
    "Warden of the Treeline",
    "The Charm-Seller",  # WYL45, second batch (2026-09-02) - see stack_deck.py
]
NON_FOLLOWER_NAMES = [name for name in NAME_TO_WYL_ID if name not in FOLLOWER_NAMES]

RESULTS_PATH = Path(__file__).parent / "vanity_check_results.json"
HAND_LOAD_MAX_ATTEMPTS = cfg.timing("hand_load_attempts")


def _safe_filename(card_name: str) -> str:
    return card_name.replace("'", "").replace(" ", "-").lower()


def _load_results() -> list[dict]:
    if RESULTS_PATH.exists():
        return json.loads(RESULTS_PATH.read_text())
    return []


def _record(row: dict) -> None:
    """Write `row` to RESULTS_PATH immediately, replacing any earlier row
    for the same card rather than duplicating it."""
    results = [r for r in _load_results() if r["card_name"] != row["card_name"]]
    results.append(row)
    RESULTS_PATH.write_text(json.dumps(results, indent=2))
    print(f"[{row['status']}] {row['card_name']}" + (f" (score {row['score']:.3f})" if "score" in row else ""))


def _kill_armello() -> None:
    subprocess.run(["powershell.exe", "-Command", "Stop-Process -Name armello -Force -ErrorAction SilentlyContinue"])
    time.sleep(cfg.timing("wait_after_kill"))


def check_non_follower_card(card_name: str) -> dict:
    """Stack `card_name`'s deck, then retry fresh games (run_full_flow())
    until it lands in hand and gets captured - or we run out of attempts.
    Returns (and does not itself write) the result row. Capture only, no
    art verification (see module docstring)."""
    set_status(f"Vanity check: '{card_name}' - stacking deck...")
    _kill_armello()
    stack_deck(card_name, 5000)

    last_error: Exception | None = None

    for attempt in range(1, HAND_LOAD_MAX_ATTEMPTS + 1):
        print(f"=== '{card_name}': hand attempt {attempt}/{HAND_LOAD_MAX_ATTEMPTS} ===")
        set_status(f"Vanity check: '{card_name}' - hand attempt {attempt}/{HAND_LOAD_MAX_ATTEMPTS}...")
        try:
            run_full_flow()
            screenshot_path = find_card_in_hand(card_name)
            return {"card_name": card_name, "status": "CAPTURED", "screenshot": str(screenshot_path)}
        except CardNotFoundInHandError:
            print(f"'{card_name}' not found in any hand slot - retrying with a fresh game.")
            continue
        except Exception as e:
            last_error = e
            print(f"'{card_name}' attempt {attempt} errored: {e}")

    return {"card_name": card_name, "status": "ERROR",
             "error": f"never landed in hand / kept erroring after {HAND_LOAD_MAX_ATTEMPTS} attempts. Last error: {last_error}"}


FOLLOWER_BATCH_SIZE = 3  # a hero can only hold 3 equipped Followers at once (confirmed live 2026-09-02 - see grant_followers.py's own docstring)


def _follower_batches() -> list[list[str]]:
    return [FOLLOWER_NAMES[i:i + FOLLOWER_BATCH_SIZE] for i in range(0, len(FOLLOWER_NAMES), FOLLOWER_BATCH_SIZE)]


def check_follower_batch(names: list[str]) -> list[dict]:
    """One fresh launch, one batch of (<=3) Followers - grant exactly this
    batch (see grant_followers.grant_followers), then capture each in turn
    from the same Party panel. Returns (does not write) the result rows."""
    set_status(f"Vanity check: Followers {names} - resetting decks and launching...")
    _kill_armello()
    reset_all_to_defaults()

    try:
        run_full_flow()
        grant_followers(names)
    except (RuntimeError, FollowerGrantFailed, CycleTurnFailed) as e:
        # Broad on purpose (real bug hit 2026-09-02: CycleTurnFailed wasn't
        # caught here, so one batch's setup failure crashed the ENTIRE
        # script, losing the run of every OTHER batch and any non-Follower
        # cards not yet reached - even though all already-written rows in
        # vanity_check_results.json were safe). Record and move on, same
        # resilience check_non_follower_card already has for its own
        # per-card failures.
        return [{"card_name": name, "status": "ERROR", "error": f"setup failed before capture: {e}"} for name in names]

    open_inventory()

    results = []
    for name in names:
        set_status(f"Vanity check: capturing Follower '{name}'...")
        try:
            out_path = find_follower_in_party(name, output_dir=CARD_CAPTURES_DIR)
            results.append({"card_name": name, "status": "CAPTURED", "screenshot": str(out_path)})
        except HeroCardNotFound as e:
            results.append({"card_name": name, "status": "ERROR", "error": str(e)})

    return results


def check_all_followers() -> list[dict]:
    """All 8 Followers, across separate fresh launches in batches of
    FOLLOWER_BATCH_SIZE (a hero can only hold 3 equipped at once). Returns
    (does not write) the combined result rows."""
    results = []
    for batch in _follower_batches():
        results.extend(check_follower_batch(batch))
    return results


def run_vanity_check(resume: bool = False) -> None:
    """Run every card. With resume=True, skip any card whose LAST recorded
    row in vanity_check_results.json already says PASS/CAPTURED - added
    2026-09-02 so a rerun after fixing a bug doesn't waste a full relaunch
    cycle re-confirming cards that already passed cleanly (each relaunch
    is a real cost, ~1-3 real minutes). A FAIL/ERROR row is always retried
    regardless of `resume` - only a genuine pass is worth skipping."""
    already_good = set()
    if resume:
        already_good = {r["card_name"] for r in _load_results() if r["status"] in ("PASS", "CAPTURED")}
        if already_good:
            print(f"Resuming: skipping {len(already_good)} already-passed card(s).")

    for card_name in NON_FOLLOWER_NAMES:
        if card_name in already_good:
            continue
        row = check_non_follower_card(card_name)
        _record(row)

    remaining_followers = [n for n in FOLLOWER_NAMES if n not in already_good]
    for batch in [remaining_followers[i:i + FOLLOWER_BATCH_SIZE] for i in range(0, len(remaining_followers), FOLLOWER_BATCH_SIZE)]:
        for row in check_follower_batch(batch):
            _record(row)

    results = _load_results()
    passed = sum(1 for r in results if r["status"] in ("PASS", "CAPTURED"))
    print(f"\nDone: {passed}/{len(results)} cards passed/captured. Full results: {RESULTS_PATH}")


if __name__ == "__main__":
    with status_display():  # one banner for the whole run, closed at the end
        run_vanity_check(resume="--resume" in sys.argv)
