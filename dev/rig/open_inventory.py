#!/usr/bin/env python3
"""
Opens the inventory screen - where equipped Followers (and other equipped
gear) actually render, confirmed 2026-09-02. The hero portrait area itself
never shows equip icons no matter how many Followers are granted; this is
the real place to look.

**Precondition: only call this after a turn has actually started** - i.e.
after cycle_turn() (see that module) or equivalently after clicking END
TURN and getting through the fast-forward transition. Not yet confirmed
safe/meaningful to call from the main menu, mid-fast-forward, or any other
pre-board state - this project has already hit real hangs from clicking
things at the wrong moment (see ArmelloCustomCards/Class1.cs's own history
of dead ends), so don't assume this is safe earlier in the flow without
verifying first.

CLI usage: python3 open_inventory.py
"""

from __future__ import annotations

from rig_config import cfg
from desktop_automation import click, set_status

ARMELLO_SCREEN = cfg.screen

# Confirmed 2026-09-02: the inventory icon in the top-right icon stack.
INVENTORY_BUTTON_POINT = cfg.point("inventory_button")


def open_inventory() -> None:
    """Click the inventory button. Only call after a turn is underway - see
    module docstring."""
    set_status("Opening inventory...")
    print("open_inventory: clicking inventory button...")
    click(*INVENTORY_BUTTON_POINT, screen_number=ARMELLO_SCREEN)
    set_status("Inventory opened.")


if __name__ == "__main__":
    open_inventory()
    print("Done.")
