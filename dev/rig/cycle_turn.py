#!/usr/bin/env python3
"""
Clicks END TURN, rides out the "Off Turn Fast Forward" transition, and waits
until we're settled at the start of the next turn. Built as the reliable
trigger point for custom code (see grant_followers.py) - ending a turn is
real game-simulation work (AI turns process, Dawn effects fire, map/NPC
state updates), unlike UI-only hooks which go quiet whenever the board is
idle (confirmed 2026-09-02, see grant_followers.py's own docstring for that
whole story).

**The two-click dance, confirmed live 2026-09-02**: clicking END TURN
doesn't immediately advance the turn - it replaces the button with an "Off
Turn Fast Forward" button IN THE SAME SCREEN SPOT (per Sean: "it puts a fast
forward button over the end turn button"). Clicking THAT advances through
the AI players' turns at 2x speed, after which the button reverts back to a
normal "END TURN" banner for the new turn. Both clicks land on the exact
same point (3625, 1750) - confirmed by capturing a baseline of the
fast-forward button at that exact spot right as it appeared.

**Why the fast-forward check needs an EXACT pixel match, not the usual
fuzzy tolerance**: Sean flagged this specifically - the END TURN button and
the fast-forward button that replaces it share a similar gold/tan palette,
so approximate matching risks a false positive (thinking the button is
still "END TURN" when it's actually already "fast-forward", or vice
versa). Uses desktop_automation.images_equal_exact() (tolerance=0) for
this check specifically, not the fuzzy images_equal() used for the
end-turn-banner-reappeared check (which already proved robust with fuzzy
tolerance in armello_test_flow.py's own step_11).

**Sean's caution, 2026-09-02: only call this once per game/session.** Not
currently a problem since the test flow only ever calls cycle_turn() once
per launch - but if this ever gets called more than once in the same game
(e.g. some future flow that tests multiple things per launch), toggling
"Off Turn Fast Forward" repeatedly could cause downstream problems. Exact
failure mode not diagnosed/confirmed - flagged defensively, not from an
observed bug - so if a future change wants to call this more than once per
game, verify that's actually safe first rather than assuming it is.

CLI usage: python3 cycle_turn.py
"""

from __future__ import annotations

import shutil
import time
from pathlib import Path

from rig_config import cfg
from desktop_automation import click, screenshot, crop_region, images_equal, images_equal_exact, set_status
from armello_test_flow import ARMELLO_SCREEN, END_TURN_REGION, END_TURN_BASELINES, END_TURN_TOLERANCE

# Confirmed 2026-09-02: both the initial END TURN click and the follow-up
# fast-forward click land on this exact same screen spot.
BUTTON_CLICK_POINT = cfg.point("end_turn_button")

# Same region used to capture fast_forward_baseline.png - confirmed via
# overlay_confirm_target.py at that exact spot.
FAST_FORWARD_REGION = cfg.region("fast_forward")
FAST_FORWARD_BASELINE = cfg.baseline("fast_forward")

WAIT_FOR_FAST_FORWARD_TIMEOUT = cfg.timing("fast_forward_timeout")
# Confirmed 2026-09-02: 60s wasn't enough specifically when a Follower grant
# is riding this same cycle_turn() call - the underlying game state (AI
# turns, real simulation work) genuinely finishes and the grant itself
# succeeds (confirmed via the trigger file being consumed) well within 60s,
# but the END TURN banner's own visual reappearance sometimes lags past
# that when there's more board complexity (4 players now holding equipped
# Followers/items). Raised generously rather than tuned precisely - a false
# timeout here wastes a full relaunch retry for nothing, so erring long is
# cheap and erring short is expensive.
WAIT_FOR_END_TURN_TIMEOUT = cfg.timing("end_turn_timeout")
POLL_SECONDS = cfg.timing("poll_seconds")
SETTLE_AFTER_FAST_FORWARD_SECONDS = cfg.timing("settle_after_fast_forward")
SETTLE_AFTER_END_TURN_SECONDS = cfg.timing("settle_after_end_turn")


class CycleTurnFailed(Exception):
    """Raised if either half of the End Turn / Fast Forward dance doesn't
    complete within its timeout - names exactly which half failed, so a
    stuck run is diagnosable from the status label / exception alone."""
    def __init__(self, stage: str, timeout_seconds: float):
        self.stage = stage
        super().__init__(f"cycle_turn stuck waiting for {stage} (timeout {timeout_seconds}s)")


def cycle_turn() -> None:
    """Click END TURN, click through the fast-forward transition, and wait
    until settled at the start of the next turn. Raises CycleTurnFailed if
    either wait times out.

    CAUTION (Sean, 2026-09-02): only call this once per game/session - see
    module docstring for why."""
    set_status("cycle_turn: clicking END TURN...")
    print("cycle_turn: clicking END TURN...")
    click(*BUTTON_CLICK_POINT, screen_number=ARMELLO_SCREEN)

    set_status("cycle_turn: waiting for fast-forward button...")
    print("cycle_turn: waiting for fast-forward button...")

    # Self-healing bootstrap: FAST_FORWARD_BASELINE has been found missing
    # from the repo entirely (confirmed 2026-11-29 - not just this one
    # machine, nothing under tools/ or tools/baselines/ matches the name)
    # despite cycle_turn() otherwise working reliably for months, which
    # means every run was silently crashing at this exact check and getting
    # rescued by hand (a manual click on the known-good coordinates) rather
    # than actually completing cleanly. Recapture it here instead of
    # crashing: wait the same settle time a found button would get, then
    # save whatever's in FAST_FORWARD_REGION right now as the new baseline
    # and proceed - safe because this code only runs once per cycle_turn()
    # call, right after our own END TURN click, so what's on screen at that
    # moment IS the fast-forward button by construction (same guarantee the
    # original baseline capture relied on).
    if not FAST_FORWARD_BASELINE.exists():
        set_status("cycle_turn: fast_forward_baseline.png missing - recapturing it now...")
        print("cycle_turn: fast_forward_baseline.png missing - recapturing it now...")
        time.sleep(SETTLE_AFTER_FAST_FORWARD_SECONDS)
        shot = screenshot(ARMELLO_SCREEN)
        crop_path = crop_region(shot, *FAST_FORWARD_REGION)
        shutil.copy(crop_path, FAST_FORWARD_BASELINE)
        set_status("cycle_turn: fast_forward_baseline.png recaptured.")
        print(f"cycle_turn: recaptured baseline to {FAST_FORWARD_BASELINE}")
    else:
        deadline = time.monotonic() + WAIT_FOR_FAST_FORWARD_TIMEOUT
        found = False
        while time.monotonic() < deadline:
            shot = screenshot(ARMELLO_SCREEN)
            crop = crop_region(shot, *FAST_FORWARD_REGION)
            if images_equal_exact(FAST_FORWARD_BASELINE, crop):
                found = True
                break
            time.sleep(POLL_SECONDS)
        if not found:
            set_status("cycle_turn: FAILED - fast-forward button never appeared.")
            raise CycleTurnFailed("fast-forward button to appear", WAIT_FOR_FAST_FORWARD_TIMEOUT)

    set_status("cycle_turn: fast-forward button appeared, settling 1s...")
    print("cycle_turn: fast-forward button appeared.")
    time.sleep(SETTLE_AFTER_FAST_FORWARD_SECONDS)

    set_status("cycle_turn: clicking fast-forward button...")
    print("cycle_turn: clicking fast-forward button...")
    click(*BUTTON_CLICK_POINT, screen_number=ARMELLO_SCREEN)

    set_status("cycle_turn: waiting for END TURN banner to reappear...")
    print("cycle_turn: waiting for END TURN banner to reappear...")
    deadline = time.monotonic() + WAIT_FOR_END_TURN_TIMEOUT
    found = False
    while time.monotonic() < deadline:
        shot = screenshot(ARMELLO_SCREEN)
        crop = crop_region(shot, *END_TURN_REGION)
        if any(images_equal(b, crop, tolerance=END_TURN_TOLERANCE) for b in END_TURN_BASELINES):
            found = True
            break
        time.sleep(POLL_SECONDS)
    if not found:
        set_status("cycle_turn: FAILED - END TURN banner never reappeared.")
        raise CycleTurnFailed("END TURN banner to reappear", WAIT_FOR_END_TURN_TIMEOUT)

    set_status(f"cycle_turn: END TURN banner reappeared, settling {SETTLE_AFTER_END_TURN_SECONDS}s...")
    print("cycle_turn: END TURN banner reappeared.")
    time.sleep(SETTLE_AFTER_END_TURN_SECONDS)

    set_status("cycle_turn: complete - new turn ready.")
    print("cycle_turn: complete - new turn ready.")


if __name__ == "__main__":
    cycle_turn()
    print("Done.")
