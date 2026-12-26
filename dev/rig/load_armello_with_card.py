#!/usr/bin/env python3
"""
Get Armello into a state where a specific named card is sitting in hand,
ready to test - the top-level entry point for the card-testing rig.

Two layers of retry, for two different kinds of failure:
  1. armello_test_flow.run_full_flow() retries up to 3x internally for
     MECHANICAL failures (window didn't open, a menu didn't load in time,
     etc.) - see its own docstring.
  2. This function retries the WHOLE THING (a fresh run_full_flow() call,
     i.e. a brand new kill+relaunch+hand) up to `max_attempts` times for a
     completely different reason: the launch worked fine, but this
     particular random hand just didn't contain the card we need. That's
     expected, ordinary variance (per Sean: "despite our best efforts
     -stacking the deck count- the card we are looking for wont always be
     in your hand. that's just math") - not a bug to fix, just something to
     retry past with a fresh hand.

CLI usage: python3 load_armello_with_card.py "Withering Whisper"
"""

from __future__ import annotations

import sys

from rig_config import cfg
from status_overlay import status_display
from desktop_automation import set_status
from armello_test_flow import run_full_flow
from find_card_in_hand import find_card_in_hand, CardNotFoundInHandError

DEFAULT_MAX_ATTEMPTS = cfg.timing("hand_load_attempts")


def load_armello_with_card(card_name: str, max_attempts: int = DEFAULT_MAX_ATTEMPTS) -> None:
    """Launch (or relaunch) Armello, repeating with a fresh game each time,
    until `card_name` shows up in hand. Raises RuntimeError if it still
    hasn't after max_attempts fresh games."""
    for attempt in range(1, max_attempts + 1):
        set_status(f"load_armello_with_card '{card_name}': hand attempt {attempt}/{max_attempts} - launching...")
        print(f"=== Hand attempt {attempt}/{max_attempts} for '{card_name}' ===")
        run_full_flow()
        try:
            find_card_in_hand(card_name)
            print(f"'{card_name}' found and shown on hand attempt {attempt}/{max_attempts}.")
            return
        except CardNotFoundInHandError:
            set_status(f"'{card_name}' not in hand (attempt {attempt}/{max_attempts}) - retrying with a fresh game...")
            print(f"'{card_name}' not in this hand - retrying with a fresh game.")

    set_status(f"'{card_name}' not found after {max_attempts} fresh games.")
    raise RuntimeError(f"'{card_name}' did not appear in hand after {max_attempts} fresh games.")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print('Usage: python3 load_armello_with_card.py "Card Name"')
        sys.exit(1)
    with status_display():
        load_armello_with_card(sys.argv[1])
    print(f"Ready with: {sys.argv[1]}")
