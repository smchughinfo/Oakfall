# Queued fixes

Started 2026-12-04. Items below marked [x] were applied live 2026-12-04
while Sean was out (none needed a retest per his own call - pure data/text
fixes). Full reasoning for each lives in `armello-old-oak-expansion-v9-delta.json`
and `tools/card-check-review-state.json`, not just this file.

- [x] **Fingers of the Mire / "Sticky Fingers" (WYL33)**: cost raised Gold/1 -> Gold/4
  via `setcardvalue`. No retest needed (pure number, effect shape already
  confirmed working). Card-compendium recapture folded into the full 45-card
  recapture below (see status at the bottom of this file).

- [x] **Bramble Mail (WYL26) wording**: "+1 Fight while equipped." -> "In Battle,
  +1 Die." via `setloc` (matches Battle Axe/ITM16, the closest same-type real
  precedent). Text-only.

- [x] **Artist credit tooltip box oversized on ALL 45 cards**: fixed via a new
  `collapsecredit` batch run (gamedatabase.unity3d, all 45 WYL ids) - sets
  `AnimatorAssetId._id` equal to `ArtistAssetId._id` and `ArtistSameAsAnimator`
  to 1, collapsing to a single accurate "ART & ANIMATION" credit (confirmed:
  `ArtistSameAsAnimator` is the real field the tooltip checks, not just ID
  equality - some cards already had it at 1 with a mismatched ID of 0).
  Backup: `gamedatabase.unity3d.pre-artistcredit-batch-backup`.

- [x] **Oakfall site (`static/oakfall.html`) display-name bug, backwards**: removed
  the `DISPLAY_NAME_FIX` map entirely (was reversing two deliberate final
  renames - "Rootpull" and "Sticky Fingers" - back to their old pre-rename
  names). `displayName()` is now a plain identity passthrough. Pure static-site
  change, not yet pushed to git (holding for one coherent commit with
  everything else from today).

- [x] **Redundant "Gain N Rot." text on 4 cards**: dropped the trailing
  restated-cost sentence from all 4 descriptions via `setloc`:
  - Whispers of the Worm (WYL07) -> "Gain 2 temporary Rot Spells."
  - Blightbrand (WYL39) -> "In Battle, +2 Dice."
  - Wormbone Dirk (WYL25) -> "In Battle, +3 Dice."
  - Hollowash Tincture (WYL42) -> "+3 Health."
  Text-only.

- [x] **Creedspeaker of the Blighted (WYL14) text fixed**: "Poisons any Hero who
  ends their turn adjacent to you" -> "At the end of your turn, poisons any
  adjacent Hero or King's Guard." via `setloc`. Text-only, mechanic unchanged
  (confirmed the field already fires on the wearer's own end-of-turn, and
  that it already hits King's Guards too).

- [x] **Full 45-card raw recapture**: `vanity_check.py` run 2026-12-04, 45/45
  captured clean (took several `--resume` passes to clear up the 8 Followers -
  first batch failed because the dev-testing hook they depend on had been
  re-disabled after the Courier smoke test; after re-enabling it, the
  remaining strays were just the already-known intermittent "not found in
  Party slot" flakiness, each `--resume` pass picked up 1-3 more). Dev hook
  re-disabled again afterward, plugin rebuilt+redeployed clean. Fresh
  screenshots (new animated art + all the text/price edits above) are in
  `tools/card_captures/`.
  **Not yet done**: regenerating the actual site-facing masked images
  (`static/oakfall/cards-large/`, `cards-thumb/`) from the fresh captures -
  unlike the raw recapture, there's no known script that produced the
  CURRENT versions of those two folders (only the old pre-animation v1/v2
  pipeline, `apply_card_mask.py` + `card_mask_template.png`, is wired to
  anything, and it's superseded - see `project-armello-card-capture-masking`
  memory). `derive_outer_mask.py` (the proven v3 exact-diff technique, signed
  off by Sean) and `derive_inner_mask.py` (built but never validated against
  real data) still aren't integrated into a real pipeline that reproduces
  `cards-large`/`cards-thumb`'s exact crop/resize/format. Didn't want to
  guess at that blind and risk visibly degrading the live public site with
  no one around to eyeball the result - flagging as genuinely needing Sean's
  eyes, not a "redo it myself" gap.

- [x] **The Vanished Courier (WYL21) auto-vanish** - CLOSED 2026-12-12, status
  disputed, Sean's call to stop here. Native +1 Wits/Dawn tick is unchanged;
  built `VanishedCourierExpiryPatch` to auto-unequip the Courier after a
  random 2-3 Dawns (tuned down from an initial 3-6 per Sean, live). First
  version was hooked on the wrong native method
  (`BaseCreatureStatusEffectManager.ApplyStatChangeTicksToSelf` - a real,
  patchable method that reports as successfully patched at boot but never
  actually fires for this tick) - confirmed broken via a live 3-way
  diagnostic race against 2 other candidates found by reflection. Real call
  site is `StatusEffectManager.ApplyStatChangeTicksToCreature` (fires
  cleanly once per creature per real Dawn) - the patch was rewritten to
  hook that instead, builds clean, but **was never redeployed/retested**
  (would've required killing Sean's live game again, and he'd already seen
  what he believed was the Courier vanishing twice using the OLD/broken
  build - no entries for it anywhere in BepInEx's LogOutput.log, confirmed
  three ways it was the right, live, current log file).
  **Where this actually stands**: Claude is confident the feature was
  genuinely untested end-to-end (the only version that ran, live, never
  logged an unequip) - Sean believes it probably worked anyway and doesn't
  want to keep chasing it. Recording both positions rather than picking a
  winner. The corrected version (hooked on the right method) is sitting in
  `Class1.cs`, built, not yet deployed - if this ever needs picking back up,
  start there rather than redoing the method-discovery work.

## Notes, not action items (recorded for context, no fix needed)

- **Mirefall "already on a swamp, teleports to a different swamp"**: likely
  NOT a bug - probably the generic "nearest UNOCCUPIED tile of type X"
  mechanism treating the target's own current tile as occupied (by
  themselves). Not yet confirmed via decompile for this specific card's call
  site (Wyldwind Passage's own GetClosestTile tie-break question WAS
  confirmed this way). Worth confirming if it ever matters, not urgent.
- **Secrets of the Hollow "no card stolen from Brun"**: assumed for now to be
  a genuinely empty hand, not a bug - underlying mechanic is the same
  well-trodden native "steal from hand" effect real TRK26 Wandering Circus
  uses, not a novel trigger type like the two real engine bugs found earlier
  this project.

- [x] **Terror of the Treeline (WYL32) (2026-12-20):** description "Drive target Creature
  off its tile." (dropped the wrong "No effect on a Creature in combat" line). Targeting
  `CreatureTarget` 4 -> 28 (other Heroes + Banes + King's Guards; it is a flag set: Hero 1,
  Self 2, HeroNotSelf 4, Bane 8, KingsGuard 16). The card's teleport particle was cleared
  (`setcardvfx ... WYL32 - 0`). The plugin's `RoutSafetyPatch` now walks the target to the
  safe tile with the game's own `BaseCreature.PushbackSync` (movement type Move) instead of
  `Teleport`, falling back to the teleport if the pushback throws or returns false.
  Confirmed live on a King's Guard and on a Bane.
- [x] **Feast of Ruin (WYL06) (2026-12-26):** now "+2 Health for each adjacent Bane." (was
  "+1 Health for each nearby Bane.", which in fact counted every Bane on the map). Done in the
  plugin's `FeastOfRuin*` patches; Syphon is unchanged. Confirmed live: one adjacent Bane
  healed 2, distant Banes healed 0. Two or more adjacent Banes not tested live.
- [x] **Rootpull (WYL12) (2026-12-26):** deck count 4 -> 3. Feast of Ruin stays at 3.
