#!/usr/bin/env python3
"""
Sets a single stat directly to a target value on the local human player's
own creature, via ArmelloCustomCards.dll's StatSetTriggerPatch - the same
proven trigger-file mechanism as grant_followers.py. Built 2026-11-29 to
test Rot-threshold-gated mechanics (e.g. Creedspeaker of the Blighted's
RotDamageImmunity, which only manifests once Rot reaches
GameConfig.CorruptedRot=5) without grinding the stat up through real play.

CLI usage: python3 set_stat.py Rot 5
"""

from __future__ import annotations

import sys

from desktop_automation import WSL_TEMP_DIR, set_status
from cycle_turn import cycle_turn

TRIGGER_FILE = WSL_TEMP_DIR / "armello_set_stat.trigger"


class SetStatFailed(Exception):
    """Raised if the trigger file is still sitting there, unconsumed, after
    cycle_turn() completes - means StatSetTriggerPatch never actually ran
    (plugin not loaded/deployed, or Game.Instance wasn't ready even after a
    full turn cycle)."""
    def __init__(self):
        super().__init__("Stat-set trigger file was not consumed even after a full cycle_turn().")


def set_stat(stat_name: str, target_value: int) -> None:
    """Create the trigger file ('<StatType>,<value>'), cycle a full turn to
    force the resource-lookup burst StatSetTriggerPatch needs, and confirm
    the trigger file was actually consumed. Raises SetStatFailed if not.

    CAUTION: this calls cycle_turn() - see that module's own docstring on
    why that should only happen once per game/session."""
    set_status(f"Setting {stat_name} to {target_value}: creating trigger file...")
    TRIGGER_FILE.write_text(f"{stat_name},{target_value}")

    cycle_turn()

    if TRIGGER_FILE.exists():
        set_status("FAILED to set stat (trigger file never consumed).")
        raise SetStatFailed()

    set_status(f"{stat_name} set to {target_value}.")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        print("Usage: python3 set_stat.py <StatName> <value>")
        sys.exit(1)
    set_stat(sys.argv[1], int(sys.argv[2]))
    print(f"Set {sys.argv[1]} to {sys.argv[2]}.")
