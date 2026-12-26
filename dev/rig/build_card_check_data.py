#!/usr/bin/env python3
"""
Builds the single JSON file the card-check review page (static/card-check.html)
fetches - one flattened row per our 45 Old Oak cards, for numeric/mechanic
comparison against the 174 real base-game cards (real-armello-cards.json,
built via ArmelloModTool's dumpallcardsjson - see project-armello-card-modding-technique
memory).

**Single source of truth, three separate small files, this script just
merges them - never hand-edit the generated output:**
  1. armello-old-oak-expansion-v9.json       - our card VALUES (unchanged by review)
  2. armello-old-oak-expansion-v9-delta.json - proposed CHANGES found during review,
                                                 keyed by card slug, merged into v10 later
  3. card-check-review-state.json            - review WORKFLOW state (status, similar
                                                 cards found) per card slug - the only
                                                 file the review process itself edits

Re-run this any time any of the 3 source files change - it's a pure function
of them, safe to regenerate from scratch every time.

Flattened "spec" columns per card (Sean's idea, 2026-09-02: "let's put all
the things a card can do as a column"): one int column per real
CreatureStatsType (fight/health/body/wits/spirit/magic/rot/gold/
spiritStones/prestige/actionPoints), a duration, and a catch-all `mechanic`
+ `mechanicNote` pair for anything that isn't a stat delta (steal/teleport/
rout/etc - trying to give EVERY real Armello mechanic its own column would
make the table sprawling and mostly empty; see project-armello-card-modding-technique
memory for why a hybrid was chosen over a fully exhaustive schema).

CLI usage: python3 build_card_check_data.py
"""

from __future__ import annotations

import json
import re
from pathlib import Path

from site_paths import site_dir
SPECS_DIR = Path(__file__).resolve().parents[2] / "specs"
V9_PATH = SPECS_DIR / "card-spec.json"
DELTA_PATH = SPECS_DIR / "card-spec-changes.json"
REVIEW_STATE_PATH = SPECS_DIR / "card-review-log.json"
STATIC_OOF_DIR = site_dir()
OUTPUT_PATH = STATIC_OOF_DIR / "card-check-data.json"
REAL_CARDS_PATH = STATIC_OOF_DIR / "real-armello-cards.json"
# Combined ours+real output, flattened to the SAME row shape, for
# cards-db-view.html only - card-check.html (the curated review page)
# keeps reading OUTPUT_PATH unchanged, just our 45 cards, so adding the
# real ones here never affects that page.
DB_VIEW_OUTPUT_PATH = STATIC_OOF_DIR / "cards-db-view-data.json"

STAT_KEYS = ["Fight", "Health", "Body", "Wits", "Spirit", "Magic", "Rot", "Gold", "SpiritStones", "Prestige", "ActionPoints", "RefillActionPoints"]

# Matches "+1 Fight", "-2 Health", "+1 Spirit Stone" (singular in prose vs
# "SpiritStones" as a field name), "+1 Action Point" etc inside a free-text
# description - used as a SUPPLEMENT to the structured stat/amount fields
# (which only exist for StatusEffect/Instant cards), so Follower passives
# and anything else with only prose still gets its stat delta parsed from
# the same human-readable text a player actually reads (the real
# single-source-of-truth wording, not a second hand-maintained encoding).
STAT_TEXT_PATTERN = re.compile(
    r"([+-]\d+)\s+(Fight|Health|Body|Wits|Spirit(?!\s+Stone)|Magic|Rot|Gold|Spirit Stones?|Prestige|Action Points?)",
    re.IGNORECASE,
)
STAT_TEXT_TO_KEY = {
    "fight": "Fight", "health": "Health", "body": "Body", "wits": "Wits", "spirit": "Spirit",
    "magic": "Magic", "rot": "Rot", "gold": "Gold", "spirit stone": "SpiritStones", "spirit stones": "SpiritStones",
    "prestige": "Prestige", "action point": "ActionPoints", "action points": "ActionPoints",
}


def _slug(name: str) -> str:
    # Apostrophes are STRIPPED, not hyphenated (matches the real filenames
    # already on disk under static/old-oak-fell/cards/ - confirmed real bug
    # 2026-09-03: the naive version turned "Wayfinder's Bark-Map" into
    # "wayfinder-s-bark-map", which doesn't exist, breaking that row's
    # thumbnail - the actual file is "wayfinders-bark-map.jpg").
    return re.sub(r"[^a-z0-9]+", "-", name.lower().replace("'", "")).strip("-")


def _parse_stats_from_text(text: str) -> dict[str, int]:
    stats: dict[str, int] = {}
    for amount_str, stat_str in STAT_TEXT_PATTERN.findall(text or ""):
        key = STAT_TEXT_TO_KEY.get(stat_str.lower())
        if key:
            stats[key] = stats.get(key, 0) + int(amount_str)
    return stats


def _card_to_row(card: dict) -> dict:
    """Flatten one v9 card into the spec-column shape. Prefers the
    structured stat/amount field (StatusEffect/Instant) when present, adds
    anything else found via text-parsing the description (covers Follower
    passives and catches a StatusEffect/Instant card that ALSO mentions a
    second stat in prose, e.g. a cost side-effect)."""
    stats: dict[str, int] = {}
    if "stat" in card and "amount" in card:
        try:
            stats[card["stat"]] = int(str(card["amount"]).replace("+", ""))
        except ValueError:
            pass
    passive_effect_text = card.get("passive", {}).get("effect", "") if "passive" in card else ""
    for key, val in _parse_stats_from_text(f"{card.get('description', '')} {passive_effect_text}").items():
        stats.setdefault(key, val)

    effect_type = card.get("effectType") or card.get("type")
    is_stat_only = effect_type in ("StatusEffect", "Instant") and not card.get("effectParams")
    mechanic = None if (is_stat_only and stats) else effect_type
    if card.get("passive"):
        mechanic = f"passive:{card['passive'].get('trigger', '')}"

    row = {
        "id": card.get("slug") or _slug(card["name"]),
        "name": card["name"],
        "type": card.get("type"),
        "deckCount": card.get("deckCount"),
        "cost": card.get("cost"),
        "duration": card.get("duration") or ("permanent" if card.get("passive") else None),
        "mechanic": mechanic,
        "mechanicNote": card.get("description"),
        "targetText": card.get("targetText"),
        "flavorText": card.get("flavorText"),
        "flavorTextAuthor": card.get("flavorTextAuthor"),
        "image": f"cards/{card.get('slug') or _slug(card['name'])}.jpg",
        "source": "ours",
    }
    for key in STAT_KEYS:
        row[key] = stats.get(key, 0)
    return row


STAT_CHANGE_STRING_PATTERN = re.compile(r"^(\w+)\s+([+-]\d+)")  # e.g. "Fight +1", "Prestige +3 (permanent)" -> stops at the paren


def _real_card_to_row(card: dict) -> dict:
    """Flatten one real-armello-cards.json entry (already-structured, from
    ArmelloModTool's dumpallcardsjson - see that command's own comment in
    Program.cs for the field shapes) into the SAME row shape _card_to_row
    produces for our own cards, so both can sit in one sortable table.
    Real cards can have MULTIPLE effects (e.g. a StatTick + a DiceBuff on
    one item) - stats accumulate across all of them, same as a card that
    mentions two stats in its own description would."""
    stats: dict[str, int] = {}
    mechanics: list[str] = []
    duration = None
    for eff in card.get("effects", []):
        captured_a_stat = False  # did THIS effect actually add anything to `stats` - not just "was the field present" (e.g. real card data has literal "None +0" entries that parse to nothing usable)

        if eff.get("instantStat"):
            stats[eff["instantStat"]] = stats.get(eff["instantStat"], 0) + eff.get("instantAmount", 0)
            # InstantStatsType/InstantStatsChangeAmount (surfaced here as
            # instantStat/instantAmount) is NOT exclusive to type=Instant -
            # the game engine reuses it as the base amount for other effect
            # shapes too (confirmed 2026-09-03: ITM21 War Horn is
            # _type=StatusEffect/DiceBuff with Expiry permanent, but still
            # populates InstantStatsChangeAmount=1 - it's the per-unit dice
            # bonus, not a one-time stat change). Only infer "instant"
            # duration when the effect itself is truly typed Instant;
            # otherwise let the expiry-field branch below set duration.
            if eff.get("type") == "Instant":
                duration = duration or "instant"
            captured_a_stat = True
        for field in ("statChange", "periodicStatChange"):
            m = STAT_CHANGE_STRING_PATTERN.match(eff.get(field) or "")
            if m and m.group(1) in STAT_KEYS:
                stats[m.group(1)] = stats.get(m.group(1), 0) + int(m.group(2))
                captured_a_stat = True
                if field == "periodicStatChange":
                    duration = duration or "periodic"
        if eff.get("expiry"):
            duration = duration or eff["expiry"]

        if eff.get("simpleEffect"):
            mechanics.append(f"SimpleEffect:{eff['simpleEffect']}")
        elif eff.get("teleportTarget") or eff.get("cardsToLose") or eff.get("grantedCardCount"):
            mechanics.append(eff.get("type", ""))
        elif not captured_a_stat or eff.get("statusEffectType") not in (None, "CharacterStats"):
            # Tag with the most specific real name we have whenever either
            # (a) nothing numeric came out of this effect, so the row isn't
            # silently blank, OR (b) a stat WAS captured but the sub-type
            # isn't the plain flat "CharacterStats" shape - e.g. DiceBuff
            # reuses the same instantStat/instantAmount fields as a
            # per-unit base amount, not a flat always-on delta (confirmed
            # 2026-09-03: ITM21 War Horn, "+1 Die per Recruited Follower",
            # was being displayed identically to a flat +1 Fight card
            # before this fix - the mechanic tag is what actually signals
            # "this isn't a simple flat stat bonus").
            mechanics.append(eff.get("statusEffectType") or eff.get("type", ""))

    return {
        "id": card["id"],
        "name": card["name"],
        "type": card.get("type"),
        "deckCount": card.get("deckCount"),
        "cost": {"type": card.get("costType"), "stat": card.get("costStat"), "amount": card.get("costAmount")},
        "duration": duration,
        "mechanic": ", ".join(dict.fromkeys(m for m in mechanics if m)) or None,
        "mechanicNote": card.get("description"),
        "targetText": card.get("targetText"),
        "flavorText": card.get("flavorText"),
        "flavorTextAuthor": card.get("flavorTextAuthor"),
        "image": None,
        **{key: stats.get(key, 0) for key in STAT_KEYS},
        "status": None,
        "similarCards": [],
        "notes": None,
        "delta": None,
        "source": "real",
    }


def _final(v):
    """A change record keeps history as {"from": ..., "to": ...}; a row needs the CURRENT value."""
    return v["to"] if isinstance(v, dict) and "to" in v else v


def _apply_changes(card: dict, changes: dict) -> dict:
    """Overlay a card's change records on its spec values, taking each record's final ("to") value
    (before 2026-12-25 the {from,to} dicts were copied in as-is, so the DB page showed
    "[object Object]" for them and parsed stats out of the old text)."""
    merged = dict(card)
    for key, val in changes.items():
        if key == "cost" and isinstance(val, dict):
            cost = dict(merged.get("cost") or {})
            if "from" in val and "to" in val:           # {from, to, note}: the amount changed
                cost["amount"] = val["to"]
            else:                                         # {amount: {from,to}, stat: ..., ...}
                for sub, subval in val.items():
                    cost[sub] = _final(subval)
            merged["cost"] = cost
        else:
            merged[key] = _final(val)
    return merged


def build() -> None:
    v9 = json.loads(V9_PATH.read_text())
    delta = json.loads(DELTA_PATH.read_text()) if DELTA_PATH.exists() else {}
    review_state = json.loads(REVIEW_STATE_PATH.read_text()) if REVIEW_STATE_PATH.exists() else {}

    rows = []
    for card in v9["cards"]:
        slug = card.get("slug") or _slug(card["name"])
        merged_card = _apply_changes(card, delta.get(slug, {}).get("changes", {}))
        merged_card["slug"] = slug   # keep the id/image path stable even if the change record renames the card
        row = _card_to_row(merged_card)
        state = review_state.get(row["id"], {})
        row["status"] = state.get("status", "not-reviewed")
        row["similarCards"] = state.get("similarCards", [])
        row["notes"] = state.get("notes", "")
        # Embedded directly (not a separate fetch) since the delta file's
        # canonical home is armello/, outside static/ - the deployed site
        # only serves static/, so this is the one copy the page can see.
        row["delta"] = delta.get(row["id"])
        rows.append(row)

    OUTPUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT_PATH.write_text(json.dumps(rows, indent=2))
    print(f"Wrote {len(rows)} card(s) to {OUTPUT_PATH}")

    real_cards = json.loads(REAL_CARDS_PATH.read_text()) if REAL_CARDS_PATH.exists() else []
    real_rows = [_real_card_to_row(c) for c in real_cards]
    combined = rows + real_rows
    DB_VIEW_OUTPUT_PATH.write_text(json.dumps(combined, indent=2))
    print(f"Wrote {len(combined)} card(s) ({len(rows)} ours + {len(real_rows)} real) to {DB_VIEW_OUTPUT_PATH}")


if __name__ == "__main__":
    build()
