#!/usr/bin/env python3
"""
Grants + equips real WYL Follower cards on demand, via
ArmelloCustomCards.dll's FollowerGrantTriggerPatch (see that class's own
comment in Class1.cs for the full story - it checks for a trigger file from
inside Trace_LookupResourceBundle.Postfix, the one Harmony patch in this
project confirmed 100% reliable across an entire session of testing).

**A hero can only hold 3 equipped Followers at once** - confirmed live
2026-09-02: granting all 8 in one call only ever left 3 actually equipped
(the other 5 silently didn't stick - not a bug in this module, a real
Armello equip-slot limit). To test all 8, grant them in batches of <=3
across separate fresh launches (see FOLLOWER_NAMES/batches in
vanity_check.py) - `grant_all_followers()` (no argument) still grants the
full default list for a quick one-off check, but `grant_followers(names)`
lets a caller request a specific subset, which the trigger file now
carries as content (comma-separated WYL ids) instead of always meaning
"grant everyone" - see Class1.cs's own comment on this same change.

**The real trigger mechanism is cycle_turn(), not mouse nudging.**
ResourceBundles.LookupResourceBundle - the method FollowerGrantTriggerPatch
piggybacks on - only fires in response to real UI/rendering activity (new
art/textures being looked up), NOT on a steady per-frame clock. Confirmed
2026-09-02: with the board sitting fully idle, BepInEx's LogOutput.log went
a full minute-plus with zero new activity, and even repeated mouse nudges
over already-cached UI elements produced nothing (an EARLIER version of
this module tried exactly that and it wasn't reliable). Ending a turn is
real game-simulation work (AI turns process, map/NPC state updates) that
reliably produces a burst of fresh lookups regardless of caching state -
confirmed live, repeatedly. So this module creates the trigger file, then
calls cycle_turn.cycle_turn() to force that burst, then confirms the
trigger file was actually consumed as proof the grant really happened.

**cycle_turn() should only be called once per game/session** (see its own
docstring) - this module calls it exactly once per grant_all_followers()
call, and grant_all_followers() itself should only be called once per
launched game for the same reason.

Followers specifically can't be surfaced via DeckCount stacking at all -
see stack_deck.py's own docstring - they're granted through a separate
quest/reward mechanism the automation can't otherwise control. This is the
real fix, not a workaround.

CLI usage: python3 grant_followers.py
"""

from __future__ import annotations

import sys

from desktop_automation import WSL_TEMP_DIR, set_status
from cycle_turn import cycle_turn
from stack_deck import NAME_TO_WYL_ID

TRIGGER_FILE = WSL_TEMP_DIR / "armello_grant_followers.trigger"


class FollowerGrantFailed(Exception):
    """Raised if the trigger file is still sitting there, unconsumed, after
    cycle_turn() completes - means FollowerGrantTriggerPatch never actually
    ran (plugin not loaded/deployed, or Game.Instance wasn't ready even
    after a full turn cycle - see that patch's own retry-safe design)."""
    def __init__(self):
        super().__init__("Follower grant trigger file was not consumed even after a full cycle_turn().")


def grant_followers(names: list[str] | None = None) -> None:
    """Create the trigger file (its content names exactly which Followers to
    grant, by real card name - translated to WYL ids via
    stack_deck.NAME_TO_WYL_ID; None/omitted means "the plugin's own default
    full list", for backward compatibility), cycle a full turn to force the
    resource-lookup burst FollowerGrantTriggerPatch needs, and confirm the
    trigger file was actually consumed. Raises FollowerGrantFailed if it
    wasn't. See module docstring for why a caller usually wants a <=3-name
    subset, not everyone at once."""
    if names is None:
        set_status("Granting the default Followers: creating trigger file...")
        TRIGGER_FILE.write_text("")
    else:
        wyl_ids = [NAME_TO_WYL_ID[n] for n in names]
        set_status(f"Granting {len(names)} Follower(s) ({', '.join(names)})...")
        TRIGGER_FILE.write_text(",".join(wyl_ids))

    cycle_turn()

    if TRIGGER_FILE.exists():
        set_status("FAILED to grant Followers (trigger file never consumed).")
        raise FollowerGrantFailed()

    set_status("Followers granted.")


def grant_all_followers() -> None:
    """Back-compat alias: grants the plugin's own default full Follower list
    (see FollowerAssetIds in Class1.cs) in one call - note only 3 of them
    will actually end up equipped (see module docstring)."""
    grant_followers(None)


if __name__ == "__main__":
    if len(sys.argv) > 1:
        grant_followers(sys.argv[1:])
        print(f"Granted: {', '.join(sys.argv[1:])}")
    else:
        grant_all_followers()
        print("Granted the default Follower list.")
