# Armello Custom Card Design Brief — v6 (Capabilities Update)

Big update since v4/v5: everything below is **confirmed live in-game**, not theoretical. v5 was a hedged draft ("pending one final check") written before we'd actually tested any of this — v6 replaces it with the real, tested picture. Nothing here relaxes v4's conventions (number bands, cost format, targeting fields, duration strings) — this document only adds capability on top.

## What changed, in one paragraph

We can now: (1) safely use four effect types that were previously walked back as "unproven" — they're real and fully confirmed; (2) run genuinely custom code for a card's effect, not just the game's built-in effect types, including targeting an opponent and applying temporary buffs with a real expiry; (3) create new **Items** and **Followers**, not just Trickery/Spell cards; (4) give a new Follower a real passive ability (like a shipped Follower has) using a large built-in vocabulary — also pure data, no custom code needed.

---

## Tier 0: the full real-effect vocabulary (revised)

All the effect types from v4 still apply. These four are no longer restricted — they're real, wired, shipped mechanics, confirmed working:

- **`StealCards`** — steal N cards from a target's hand. Confirmed: if the target's hand happens to be empty when played, it's a safe no-op (nothing to steal), not an error.
- **`LoseEquippedFollowers`** — target loses N equipped Followers. Confirmed removing everything equipped, not just one.
- **`StealEquippedItems`** — steal N equipped Items from a target. Confirmed removing everything equipped, single-target (doesn't spill onto other players).
- **`Rout`** — forces a creature off its current tile. **Important caveat, unlike what the name suggests:** this does NOT work as an in-combat interrupt — playing it on a creature actively in combat is a silent no-op. It only works on a creature that is NOT currently fighting (real animation, physically pushed off-tile). Design it as "forcibly relocate this creature," not "force them to flee a fight."

For all three "steal/lose N" effects: `count` (or whatever field carries it) is a **real number fed into random selection**, not a flag. Setting it to a number ≥ 3 reliably means "take/remove everything equipped or in hand" — confirmed, not inferred. Setting it to 0 is a silent no-op (nothing selected) — don't leave it at a default 0 by accident.

---

## Tier 1/2: custom code effects — confirmed capabilities

Beyond the real effect types above, we can now write and ship genuinely custom logic for a specific card's effect (not recombining existing effects — actual new code). Confirmed, live-tested:

- **Any stat change**, in either direction, any amount: Fight, Health, Body, Wits, Spirit, Magic, Rot, Gold, SpiritStones, Prestige, Action Points.
- **Targets either the player who played it, or an opponent** — both confirmed working correctly.
- **Instant (permanent) or duration-based (temporary, with a real expiry)** — both confirmed. A duration effect can genuinely expire after N turns, not just cosmetically.
- **Works identically whether a human or an AI bot plays the card** — confirmed.

Practically: if a design needs something with no equivalent in Tier 0 — a bespoke combo, an unusual stat interaction, a temporary effect shaped differently than anything that ships — propose it and we'll build it. Don't self-censor to Tier-0 vocabulary out of caution anymore; that caution is what led to some designs getting walked back last round that didn't need to be (see "This round's ask" below).

One thing this does NOT unlock: brand-new numeric ranges or pacing outside v4's number bands. Custom code doesn't mean custom balance — same bands apply.

---

## New card type: Followers

Followers are equip-and-hold cards, structurally similar to Items but their own `Type`. Key differences from Trickery/Spell/Item when designing:

- **Self-equip only.** No opponent targeting — a Follower always equips onto the player who plays it (`targetType`/`targetScope` should reflect "self," matching how Items equip).
- **Acquisition is different in real play:** Followers are granted through quest completion (and likely other reward paths), not regular per-turn card draws. Design with this in mind — a Follower shouldn't be central to a strategy that depends on drawing it reliably; it's more of an occasional bonus a player might pick up mid-game.
- **Max 3 equipped at once** (follower slots are capped at 3, confirmed from real game data).
- **Passive abilities are a real, data-driven vocabulary** — this is the big new thing. A Follower can have an ongoing passive that triggers on game events, not just an on-equip effect. Confirmed categories worth designing against:
  - **Timed/triggered stat effects** — triggers include: start of turn, dawn, dusk, after combat (win or lose), on kill, on escaping a peril, on completing a quest, on having excess unused Action Points (this is Coin Master's real ability — converts leftover AP into Gold each turn), and more. Pair any of these with a stat change.
  - **Simple persistent traits** — passive flags like immunity to poison/rot damage, never being forced to retreat, extra dice explodes, bonus settlement income, and similar always-on modifiers.
  - **Steal-on-event effects** — e.g., steal a stat specifically when you inflict a combat wound, or when you capture a settlement.
  - **Card-granting effects** — e.g., gain a card when a settlement stops being terrorized, or when you lose Prestige.
  
  Propose the *concept* ("triggers when X, does Y") and we'll match it to the real vocabulary or confirm it needs custom code — most reasonable "triggers on a game event, does a stat thing" ideas should map to something that already exists.

---

## New sub-distinction for Items: Equippable vs. Consumable

Both are `Type: Item` mechanically, but design them differently:

- **Equippable** (armor, weapons, shields, tools) — typically a passive `StatusEffect` (dice buff, ongoing stat modifier) that lasts until unequipped. Stays in an item slot (max 3 equipped at once) until swapped out or lost.
- **Consumable** (potions, drinks, throwables) — typically an `Instant` or short-duration effect, used once and gone. Still occupies an item slot until played/consumed, unlike a one-shot Trickery card.

Both use the same cost/deckCount conventions as before.

---

## This round's ask

**1. Revert three cards to their original (pre-v3-followup) designs**, now that their effect types are fully confirmed:

- **Secrets of the Hollow**: back to `StealCards` (steal 1 card from target's hand) — the walked-back version (`StealStat`/Wits) can be dropped.
- **Terror of the Treeline**: back to `Rout` — but reframe the description. It can't be "force retreat from combat" (that doesn't work, see caveat above) — it needs to read as something like "forcibly drive this creature off their ground," used *outside* combat.
- **Fingers of the Mire**: back to `StealEquippedItems` (steal 1 equipped Item) — the walked-back version (`StealStatFromAllPlayers`) can be dropped.

**2. Your call on Fled at First Howl vs. Whispered Blame**: the original v3 card (`LoseEquippedFollowers`, target loses a Follower) was fully cut in v4 and replaced by a new card, Whispered Blame (steal 1 Prestige). Both are good cards now that we can build either — do you want Fled at First Howl back as a 25th card alongside Whispered Blame, or a straight swap back to it instead?

**3. 12 new Items**: 8 Equippable, 4 Consumable.

**4. 8 new Followers**, including passive abilities using the vocabulary above where it fits the concept.

No pressure to use Tier 1/2 custom code for any of these unless a design genuinely calls for it — Tier 0 (now fully open) covers most of what a normal Item/Follower/Trickery/Spell card needs. Tier 1/2 is there when an idea doesn't fit the existing vocabulary, for any card type, not reserved for any particular category.

---

## Still true from v4 (unchanged)

Cost format, number-per-stat bands, `deckCount` (1–4) conventions, `targetType`/`targetScope` fields, the four duration strings (`instant`, `until end of target's next turn`, `next 2 turns`, `permanent`), and `effectParams` for ForcedTeleport/GrantTemporaryCards all still apply exactly as in v4. See that spec for the full reference tables and calibration examples.
