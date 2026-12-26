#!/usr/bin/env python3
"""
Launch Armello and play through the menus to a loaded board, then STOP.
No hand search, no card check - Sean prefers to get the card into his hand
himself (burn cards and redraw, or restart the game); the hand finder's
slot coordinates are also unreliable. Use load_armello_with_card.py only
when WE need a specific card in view (our own automated checks).

Usage: python3 launch_to_board.py
(ARMELLO_PATH must be set, same as every other rig script.)
"""
from armello_test_flow import run_full_flow

if __name__ == "__main__":
    run_full_flow()
    print("Board is loaded. Not looking for any card.")
