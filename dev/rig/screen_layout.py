"""Shared screen coordinates and exceptions for the testing rig.

Everything here comes from rig.config.json (your own measurements)."""
from pathlib import Path

from rig_config import cfg

ARMELLO_SCREEN = cfg.screen
CARD_VIEW_REGION = cfg.region("card_view")        # the zoomed card, edge to edge
ART_SUB_REGION = cfg.region("card_art")           # the card's artwork inside it
PASS_THRESHOLD = cfg.tolerance("art_match_pass")  # art match score that counts as "this is the card"
DEFAULT_OUTPUT_DIR = Path(__file__).resolve().parent.parent / "captures"

# Hero inventory "Party" panel: one name-banner region per Follower slot, the
# click column (middle of their shared x-range) and the dismiss point.
FOLLOWER_SLOT_REGIONS = cfg.regions("follower_slots")
CLICK_X = (FOLLOWER_SLOT_REGIONS[0][0] + FOLLOWER_SLOT_REGIONS[0][2]) // 2
DISMISS_ZOOM_POINT = cfg.point("dismiss_zoomed_follower")


class HeroCardNotFound(Exception):
    """The named Follower isn't in any of the 3 visible Party slots."""
    def __init__(self, hero_name: str):
        self.hero_name = hero_name
        super().__init__(f"Follower '{hero_name}' not found in the Party slots")
