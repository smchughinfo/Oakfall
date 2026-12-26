#!/usr/bin/env python3
"""
Set a card's DeckCount in the live gamedatabase.unity3d, so it shows up
reliably in a hand instead of waiting on real shuffle odds - the "stack the
deck" trick load_armello_with_card leans on to avoid needing many retries.
Also resets every OTHER live card back to its real ship DeckCount, so only
one card is ever stacked at a time - matches this project's established
testing discipline (see feedback-armello-deckcount-500-for-tests: flood one
card at a time, so a wrong hand result is unambiguous) and avoids
accumulating multiple stacked cards across repeated test sessions.

Thin Python wrapper around ArmelloModTool's existing `setdeckcounts`
command (Program.cs) - doesn't reimplement any asset-editing logic itself,
just handles: card name -> WYL id lookup, grouping cards by their shared
default count (so resetting "everyone else" is a handful of calls, not 16
of them), running the tool, and the close-game / swap-file dance
setdeckcounts can't do on its own (it writes into a sibling .tmp file since
AssetsManager holds a read lock on the original for the process's
lifetime - the caller has to move that .tmp into place afterward, and
Windows won't allow that while Armello still has the original open).

**Armello must be fully closed before calling this** - not checked here,
caller's responsibility (armello_test_flow.py's kill step is the natural
place to do that before calling this).

Stacking only actually affects draw odds for the 37 non-Follower cards
among all 45 live ones - the 8 Followers (Brother Fennick, Creedspeaker of
the Blighted, Grandmother Vole, The Hollow-Market Fence, The Stonesinger,
The Vanished Courier, Warden of the Treeline, The Charm-Seller) are granted
through a separate quest/reward mechanism, not drawn from a deck, so a high
DeckCount on one does nothing for its odds of showing up. Still a valid
call (e.g. to reset everything back to defaults after testing one), just
not a useful "stack" for that card specifically.

CLI usage: python3 stack_deck.py "Withering Whisper" [deck_count]
"""

from __future__ import annotations

import shutil
import subprocess
import sys
from pathlib import Path

# WYL id per real card name. Corrected 2026-08-29: this was believed to be
# 17 live cards (matching project-armello-old-oak-batch-build.md memory),
# but running ArmelloModTool's read-only `listcards` command directly
# against the live gamedatabase.unity3d found 25 - the memory was stale.
# The extra 8 (WYL03/04/05/07/08/09/10/12) are from an earlier build batch
# (WyldCardBuilder.cs) that turned out to have actually been deployed,
# despite OldOakBatch.cs's own comments suggesting otherwise. Always trust
# `listcards` over this dict or any memory if they ever disagree again.
# Updated 2026-09-02: WYL26-45 (all 20 remaining cards from the 45-card
# spec) wired up and deployed live - see OldOakBatch2.cs. All 45 cards from
# static/old-oak-fell/cards.json are now built into the live game.
NAME_TO_WYL_ID = {
    "Dawnpetal Salve": "WYL01",
    "Wyldsap Draught": "WYL02",
    "Rootwoven Charm": "WYL03",
    "Heart of the Old Oak": "WYL04",
    "Wyldwind Passage": "WYL05",
    "Feast of Ruin": "WYL06",
    "Whispers of the Worm": "WYL07",
    "Barkward": "WYL08",
    "Rotgold Tithe": "WYL09",
    "Creeping Malaise": "WYL10",
    "Cry of the Banes": "WYL11",
    "Tangleroot Snare": "WYL12",
    "Brother Fennick": "WYL13",
    "Creedspeaker of the Blighted": "WYL14",
    "Deepwood Reverie": "WYL15",
    "Grandmother Vole": "WYL16",
    "Marchers' Ration": "WYL17",
    "Secrets of the Hollow": "WYL18",
    "The Hollow-Market Fence": "WYL19",
    "The Stonesinger": "WYL20",
    "The Vanished Courier": "WYL21",
    "Whispered Blame": "WYL22",
    "Warden of the Treeline": "WYL23",
    "Withering Whisper": "WYL24",
    "Wormbone Dirk": "WYL25",
    # Second batch (WYL26-45), wired up 2026-09-02 - see
    # ArmelloModTool/OldOakBatch2.cs for the donor/override audit trail.
    # All 45 cards from static/old-oak-fell/cards.json are now live.
    "Bramble Mail": "WYL26",
    "Wayfinder's Bark-Map": "WYL27",
    "Wyldstone Cache": "WYL28",
    "Offering Bowl": "WYL29",
    "Mirefall": "WYL30",
    "Roots Remember": "WYL31",
    "Terror of the Treeline": "WYL32",
    "Fingers of the Mire": "WYL33",
    "Fled at First Howl": "WYL34",
    "Heartwood Buckler": "WYL35",
    "Fallen Oak Aegis": "WYL36",
    "Circlet of the New Canopy": "WYL37",
    "Wyldheart Talisman": "WYL38",
    "Blightbrand": "WYL39",
    "Lantern of the Old Roads": "WYL40",
    "Sprig of the First Forest": "WYL41",
    "Hollowash Tincture": "WYL42",
    "Stonesung Draught": "WYL43",
    "Emberwine": "WYL44",
    "The Charm-Seller": "WYL45",  # Follower - deck-stacking doesn't help draw it, same caveat as the other 7 (see module docstring)
}

# Real ship DeckCount per card - what "reset to default" means. Source:
# static/old-oak-fell/cards.json (the site's own data, single source of
# truth), confirmed 2026-08-29.
DEFAULT_DECK_COUNTS = {
    "Dawnpetal Salve": 3,
    "Wyldsap Draught": 3,
    "Rootwoven Charm": 1,  # changed from 3 during card-check review 2026-09-03 - see armello-old-oak-expansion-v9-delta.json
    "Heart of the Old Oak": 1,
    "Wyldwind Passage": 3,
    "Feast of Ruin": 3,
    "Whispers of the Worm": 2,
    "Barkward": 3,
    "Rotgold Tithe": 3,
    "Creeping Malaise": 1,
    "Cry of the Banes": 2,
    "Tangleroot Snare": 4,
    "Brother Fennick": 1,
    "Creedspeaker of the Blighted": 1,
    "Deepwood Reverie": 3,
    "Grandmother Vole": 1,
    "Marchers' Ration": 2,
    "Secrets of the Hollow": 3,
    "The Hollow-Market Fence": 1,
    "The Stonesinger": 1,
    "The Vanished Courier": 1,
    "Whispered Blame": 2,
    "Warden of the Treeline": 1,
    "Withering Whisper": 3,
    "Wormbone Dirk": 1,
    "Bramble Mail": 3,
    "Wayfinder's Bark-Map": 3,
    "Wyldstone Cache": 2,
    "Offering Bowl": 1,
    "Mirefall": 2,
    "Roots Remember": 2,
    "Terror of the Treeline": 2,
    "Fingers of the Mire": 1,
    "Fled at First Howl": 2,
    "Heartwood Buckler": 2,
    "Fallen Oak Aegis": 1,
    "Circlet of the New Canopy": 2,
    "Wyldheart Talisman": 2,
    "Blightbrand": 2,
    "Lantern of the Old Roads": 3,
    "Sprig of the First Forest": 2,
    "Hollowash Tincture": 2,
    "Stonesung Draught": 2,
    "Emberwine": 2,
    "The Charm-Seller": 1,
}

DEFAULT_DECK_COUNT = 5000

import os
import subprocess as _sp

# The game folder is always supplied by the caller, never guessed:
#   set ARMELLO_PATH=D:\SteamLibrary\steamapps\common\Armello
_game = os.environ.get("ARMELLO_PATH")
if not _game:
    raise RuntimeError("Set ARMELLO_PATH to your Armello folder (the one containing armello.exe).")
_RB = r"armello_Data\StreamingAssets\ResourceBundles\gamedatabase.unity3d"
GAMEDATABASE_WINDOWS = _game.rstrip("\\/") + "\\" + _RB
GAMEDATABASE_WSL = Path(_sp.run(["wslpath", "-u", GAMEDATABASE_WINDOWS], capture_output=True, text=True).stdout.strip())
_repo_root = Path(__file__).resolve().parents[2]
MODTOOL_DLL_WINDOWS = _sp.run(["wslpath", "-w", str(_repo_root / "tools/ArmelloModTool/bin/Debug/net8.0/ArmelloModTool.dll")], capture_output=True, text=True).stdout.strip()
# WSL-mounted path, not Windows-style - subprocess.run execs this directly
# (no shell in between to translate it), unlike the Windows-style path
# arguments above which are just strings .NET itself resolves once running.
DOTNET_EXE = "/mnt/c/Program Files/dotnet/dotnet.exe"


def _run_setdeckcounts(wyl_ids: list[str], count: int) -> None:
    """Run ArmelloModTool's setdeckcounts for one batch of WYL ids that all
    share the same target count, then install the resulting .tmp file.
    stack_deck() calls this multiple times in sequence - once per distinct
    default value among the "reset to default" cards, then once more for
    the stacked target card - each call building on the previous one's
    already-installed file."""
    if not wyl_ids:
        return
    result = subprocess.run(
        [DOTNET_EXE, MODTOOL_DLL_WINDOWS, "setdeckcounts", GAMEDATABASE_WINDOWS, str(count), *wyl_ids],
        capture_output=True, text=True,
    )
    print(result.stdout)
    if result.returncode != 0:
        raise RuntimeError(f"setdeckcounts failed for {wyl_ids} -> {count}:\n{result.stdout}\n{result.stderr}")
    missing = [line for line in result.stdout.splitlines() if "not found" in line]
    if missing:
        raise RuntimeError(f"setdeckcounts: id(s) not found in live file: {missing}")

    tmp_path = Path(str(GAMEDATABASE_WSL) + ".tmp")
    shutil.move(str(tmp_path), str(GAMEDATABASE_WSL))


def stack_deck(card_name: str, deck_count: int = DEFAULT_DECK_COUNT) -> None:
    """Set `card_name`'s DeckCount to `deck_count`, and reset every OTHER
    live card back to its real ship DeckCount (DEFAULT_DECK_COUNTS) - so
    exactly one card is stacked at a time. Raises ValueError for a name not
    in NAME_TO_WYL_ID (typo, or not one of the 45 live cards), RuntimeError
    if ArmelloModTool itself fails or can't find an id in the live file."""
    if card_name not in NAME_TO_WYL_ID:
        raise ValueError(f"'{card_name}' has no known WYL id - not one of the 45 live cards.")

    by_default_count: dict[int, list[str]] = {}
    for name, wyl_id in NAME_TO_WYL_ID.items():
        if name == card_name:
            continue
        by_default_count.setdefault(DEFAULT_DECK_COUNTS[name], []).append(wyl_id)

    for default_count, wyl_ids in by_default_count.items():
        _run_setdeckcounts(wyl_ids, default_count)

    _run_setdeckcounts([NAME_TO_WYL_ID[card_name]], deck_count)
    print(f"Installed: '{card_name}' DeckCount -> {deck_count}; all other live cards reset to their ship defaults.")


def stack_multiple(cards: dict[str, int]) -> None:
    """Like stack_deck(), but for functional tests that need MORE THAN ONE
    card in hand at once - e.g. a card that only works on a Poisoned target
    (Dawnpetal Salve) needs a real card that CAN poison someone else also
    stacked in the same game, since our own 45 don't include one (see
    project-armello-old-oak-batch-build memory, 2026-09-03 functional
    review). `cards` keys can be either one of our own names (resolved via
    NAME_TO_WYL_ID) or a raw real card id (e.g. "CON10") passed straight
    through - lets a setup card be either ours or real. Every one of OUR
    OTHER 45 cards not named in `cards` still resets to its ship default,
    same discipline as stack_deck(); real cards not mentioned are left
    alone (this project has never touched their DeckCount, so there's
    nothing to reset back)."""
    resolved = {(NAME_TO_WYL_ID.get(name, name)): count for name, count in cards.items()}

    by_default_count: dict[int, list[str]] = {}
    for name, wyl_id in NAME_TO_WYL_ID.items():
        if wyl_id in resolved:
            continue
        by_default_count.setdefault(DEFAULT_DECK_COUNTS[name], []).append(wyl_id)
    for default_count, wyl_ids in by_default_count.items():
        _run_setdeckcounts(wyl_ids, default_count)

    for card_id, count in resolved.items():
        _run_setdeckcounts([card_id], count)
    print(f"Installed: {resolved} stacked; all other live OUR cards reset to their ship defaults.")


def reset_all_to_defaults() -> None:
    """Reset every live card's DeckCount back to its real ship default - no
    card left stacked. Same Armello-must-be-closed precondition as
    stack_deck(). Useful between test phases (e.g. before Follower testing,
    which doesn't stack anything, so we don't want to leave a stray 5000
    from the last non-Follower card tested)."""
    by_default_count: dict[int, list[str]] = {}
    for name, wyl_id in NAME_TO_WYL_ID.items():
        by_default_count.setdefault(DEFAULT_DECK_COUNTS[name], []).append(wyl_id)

    for default_count, wyl_ids in by_default_count.items():
        _run_setdeckcounts(wyl_ids, default_count)
    print("All live cards reset to their ship default DeckCounts.")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print('Usage: python3 stack_deck.py "Card Name" [deck_count]')
        sys.exit(1)
    name = sys.argv[1]
    count = int(sys.argv[2]) if len(sys.argv) > 2 else DEFAULT_DECK_COUNT
    stack_deck(name, count)
