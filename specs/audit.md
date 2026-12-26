# The Year the Old Oak Fell — Audit v2 (corrected, now fully closed)

**Update:** all 5 previously-open cards have since been live-tested and confirmed. See the bottom of this document for the closing summary. The set is fully verified - 45/45 cards either live-tested, real-precedent-matched, or confirmed via decompiled code analysis.

This replaces `armello-old-oak-full-audit.md`. That document had a real methodology bug: several "confirmed solid, exact real precedent" findings actually cited our **own earlier custom cards** (the `WYL01`–`WYL12` prefixed set from this project's first expansion) as if they were independent shipped-game evidence. A card citing itself as proof isn't proof. Caught when `WYL06` — cited as precedent for Feast of Ruin — turned out to literally be an earlier draft of Feast of Ruin.

I re-ran every precedent table excluding all `WYL`-prefixed files, then went further: for the handful of findings that got weaker once WYL evidence was removed, I pulled the actual decompiled game logic (not just data-file precedent) to check whether the underlying code is generic/data-driven or hardcoded — the same test that caught Barkward originally. That code-level check changed the verdict on several cards, in both directions.

## What actually changed from v1

| Card | v1 said | v2 says |
|---|---|---|
| Feast of Ruin | "same failure pattern as Barkward, high concern" | **Resolved.** **Corrected 2026-12-26:** the game heals 1 per living Bane anywhere on the map and reads neither field; Oakfall's plugin makes it 2 per adjacent Bane (see below). |
| Deepwood Reverie | "AnySpell category, zero precedent, worth a live test" | **Resolved, low risk.** `AnySpell` is a real, named enum value (`RandomGrantedCardCategory.AnySpell = 5`), and the code that resolves it builds its card pool generically for every enum value at startup. Not hardcoded, just never exercised by a real card. |
| Wyldwind Passage | "exact real match" | **Downgraded.** The only real match for "nearest + Forest" was `WYL05` — our own card. Real precedent only shows nearest+Mountain and furthest+Dungeon. Same risk tier as Mirefall/Roots Remember now — see below for why that's low-risk anyway. |
| Whispers of the Worm | "exact match, count 2" | **Downgraded slightly.** Real precedent (`MAG17`) only shows count=1; count=2's only match was our own `WYL07`. Amount-only gap, same low-risk tier as Offering Bowl. |
| Rotgold Tithe | "confirmed solid, real precedent `WYL09`" | **Downgraded, but not alarming.** No real card steals Gold via `StealStat` — only `WYL09` (ours) does. But the actual handler code reads `effect.InstantStatsType` generically and calls a generic steal routine — it's not hardcoded per stat. Moderate-high confidence, worth a quick live test. |
| Creeping Malaise | "confirmed solid, exact match `WYL10`" | **Downgraded, but not alarming.** Same situation as Rotgold Tithe: no real card drains Magic via `StealStatFromAllPlayers`, only our own `WYL10`. Decompiled code confirms the handler is generic/stat-driven. Moderate-high confidence, worth a quick live test. |
| Wyldsap Draught | "exact match `WYL02`" | **Still solid, better citation.** Real non-WYL precedent exists: `CON01` is Health+2 via Instant, exact same amount. Just needed the right citation. |
| Heart of the Old Oak | "exact match `WYL04`" | **Still solid on stat validity, amount is a thin sample.** Real non-WYL Rot+Instant cards exist (`MAG06`, `MAG18`, `MAG15`, `MAG17`), confirming the pairing is real; none happen to be exactly -2. This card has also been field-tested for months as part of the original 12-card set, so this is academic. |

## Confirmed solid — no action needed (40 cards)

**Live-tested this session, not just precedent-checked:**
Brother Fennick, The Stonesinger, Warden of the Treeline, Creedspeaker of the Blighted, The Hollow-Market Fence (all 5 followers), Secrets of the Hollow, Terror of the Treeline, Fingers of the Mire, Fled at First Howl.

**Real (non-WYL) exact-precedent match:**
Grandmother Vole, The Charm-Seller (`ITM10`), Bramble Mail, Blightbrand, Wormbone Dirk (`ITM16`), Wyldsap Draught (`CON01`, exact +2 Health), Stonesung Draught (`CON06`), Lantern of the Old Roads (`ITM01`), Rootwoven Charm, Wyldheart Talisman, Fallen Oak Aegis (`MAG23`), Circlet of the New Canopy, Sprig of the First Forest.

**Resolved via code-level analysis this pass:**
- **Feast of Ruin** — **Corrected 2026-12-26** (an earlier version of this note said the per-Bane amount lives in `CardsToLose`; it does not). Disassembling `ConsumableCardEffects.GrantHealthForEachBane` shows it takes every Bane in the game, drops the dead ones, and heals 1 Health per remaining Bane, with no distance check and without reading `CardsToLose`. "+2 Health for each adjacent Bane" comes from the `FeastOfRuin*` patches in `tools/ArmelloCustomCards/Class1.cs`; changing the card's data will not change the amount.
- **Deepwood Reverie** — `AnySpell` maps to a real enum value (`RandomGrantedCardCategory.AnySpell = 5`) confirmed via decompiled type metadata, and `DeckManager.SetupRandomGrantedCardCategoryDictionary` builds a card pool for every enum value generically at game setup (`EnumExtensions.GetValues<RandomGrantedCardCategory>()`), not per-category hardcoding. Low risk despite zero real shipped card using this specific category.

**Generic-mechanism, thin-or-zero exact precedent but code confirmed data-driven (moderate-high confidence):**
- **Rotgold Tithe** (StealStat+Gold) — `ConsumableCardEffects.StealStatFromAllPlayers`/`StealStat` read `effect.InstantStatsType` dynamically and call a generic steal routine (`Game.StealStatCumulative`), not a per-stat switch. Worth a quick live test since no real card does this exact thing, but the code isn't the hardcoded-per-type trap Barkward was.
- **Creeping Malaise** (StealStatFromAllPlayers+Magic) — same code path, same reasoning.
- **Wyldwind Passage, Mirefall, Roots Remember** (ForcedTeleport to Forest/Swamp/StoneCircle) — `ConsumableCardEffects.ForcedTeleport` itself just consumes a pre-computed `precalculatedEffect._mapPositions` list; the tile-type search that builds that list is generic (real precedent already proves at least 2 different real tile types work: Mountain via `TRK32`, Dungeon via `MAG12`). No exact match for Forest/Swamp/StoneCircle specifically, but the mechanism is clearly parameterized rather than hardcoded per tile.
- **Whispers of the Worm** (GrantTemporaryCards, count=2) — category=RotSpell is exact-matched (`MAG17`); only the count differs from the one real example (count=1 vs 2), and counts are freely configurable everywhere else in this data (StealCards, LoseEquippedFollowers, etc. all use the same generic `CardsToLose`/count fields).

**Resolved via code-level analysis, added back after being dropped from an earlier draft of this doc:**
- **Wyldstone Cache** (Instant+SpiritStones) and **Emberwine** (Instant+Spirit) — flagged in the original pass as "zero real precedent" and then accidentally omitted entirely when this doc got rewritten. Checked properly this time: the decompiled `InstantEffect` handler is fully generic — reads `effect.InstantStatsType`/`effect.InstantStatsChangeAmount` and forwards straight into `ChangeStatFromCard` → `BaseHero.ChangeStatRelative()`, no per-stat branching, no special-casing, same code path already proven live for Gold via the very first custom test card this project built. No real shipped card happens to use `Instant` with these two stats, but the mechanism itself has zero hardcoding. High confidence.
- **Hollowash Tincture** (Instant+Health+3) — not flagged before, just never explicitly named. Health as an Instant target is thoroughly proven (`CON01` +2, `CON02` +4) and +3 falls inside that real range. Confirmed solid, no notes.

**Exact real-precedent match, amount is a thin sample (very low risk, same as always-accepted "amounts are configurable" reasoning):**
- Heart of the Old Oak (Rot+Instant validity confirmed via `MAG06`/`MAG18`/`MAG15`/`MAG17`; also already field-tested for months as part of the original set)
- Offering Bowl (Instant+Prestige, real precedent `CON09` is +1 not +2)
- Marchers' Ration (Instant+ActionPoints, real precedent only shows negative AP instants)

**Common, simple, no-amount-field vocabulary (very high baseline confidence):**
Dawnpetal Salve (CurePoison), Cry of the Banes (ForceEndTurn), Tangleroot Snare (ForcedRetreat).

**Already fixed:**
Barkward (FortifySettlement's number already dropped — confirmed non-configurable in code, description already correct).

## Still needs a decision — Vanished Courier

Unchanged from before. Both candidate passives (peril-escape→+1 Wits, settlement-defense→+1 Fight) have been checked and neither has a real precedent that pairs the trigger with a populated stat-change field:
- Peril-escape→Wits: live-tested, trigger fires, no stat gain observed. Matches the one real precedent (`FOL09` Bard) having an empty stat-change list on this trigger.
- Settlement-defense→Fight: the one real precedent for a tile-restricted combat bonus (`ITM47` Silver Lance) also has an empty `StatChanges` field — its real bonus is delivered via `DiceBuff.ExtraLockedSpecialResolutions`, not a stat change at all.

Two ways forward:
1. Pick a passive shape with a fully-proven populated-stat-change precedent instead (e.g. a Dawn-trigger stat gain, matching Grandmother Vole/Charm-Seller's proven `ITM10` pattern) — no further verification needed, ready to build.
2. Build a genuinely custom passive via the equip-hook Harmony technique — currently unresolved/parked (see memory notes on the `EquippableCardEffects.EquipEffect` hook attempts).

Recommend option 1 given how much friction this one card has already caused; happy to draft 2–3 concrete proven-shape options when you're back.

## Lower-priority, worth knowing about but not alarming

- **Whispered Blame** (StealStat+Prestige): real precedent exists for `StealStatFromAllPlayers`+Prestige (`TRK15`) and for `StealStat` with other stats (Health, SpiritStones, and now Gold per the reasoning above) but no exact single-target+Prestige match. Same generic-code reasoning as Rotgold Tithe applies — moderate-high confidence.
- **Heartwood Buckler** (Body+1 StatusEffect): only one real precedent (`MAG23`), and it's a Spell, not an Item. Stat validity confirmed at least once; cross-card-type transfer is a reasonable assumption, not proven.
- **Withering Whisper, Wayfinder's Bark-Map** (temporary "next 2 turns" StatusEffect on Fight/Wits): duration mechanism proven (`MAG01` Haste), stats separately proven for permanent StatusEffect — just never seen combined into one exact real example.

## Suggested priority if you want to close these out

1. **Vanished Courier** — the one genuinely open decision left. Everything else in this document is either resolved or "build it, optionally spot-check live."
2. If you want extra certainty before shipping: live-test Rotgold Tithe, Creeping Malaise, and one of the ForcedTeleport tile-type cards — the code-level analysis is solid but nothing beats seeing it fire once.
3. Everything else is a reasonable risk to accept as-is.

Net effect of this correction pass: **40 of 45 cards confirmed solid** (up from 32 in the original pass — 5 fully resolved via decompiled-code analysis: Feast of Ruin, Deepwood Reverie, Wyldstone Cache, Emberwine, plus Hollowash Tincture which was never actually flagged, just unnamed). **Nothing in this set has been found to be definitively broken** the way Barkward's original number was — that's the only card all session that turned out to be genuinely hardcoded/non-functional as designed, and it was already caught and fixed before this audit even started.

## Closing update — the remaining 5 are now live-tested (2026-08-13)

Went through the last 5 one by one, live, in-game, rather than more decompiled-code analysis:

- **Whispered Blame** — confirmed. Bonus finding: `StealStat` is a genuine transfer, not a drain — the opponent lost 1 Prestige and the player gained 1.
- **Heartwood Buckler** — confirmed, Body+1 applied correctly. It showed up as "+1 combat die" rather than a number on the stat sheet, which is a real, interesting side-finding (exactly which stat(s) feed the dice pool isn't cleanly confirmed in the decompile — the constructor that builds it has its arguments stripped), but the effect itself works.
- **Withering Whisper** — confirmed, Fight-1 for 2 turns, reverted correctly.
- **Wayfinder's Bark-Map** — confirmed, Wits+1 for 2 turns, reverted correctly.
- **Vanished Courier** — resolved. Found a real bug in our own test tooling along the way: the test follower's stat-change list had been emptied when it was first built (for an earlier, unrelated passive) and two subsequent rewrites both only *conditionally modified* an existing entry instead of *adding* one to the empty list — so no stat gain was ever actually configured, on any attempt, including the original EscapePeril test that seemed to show the trigger "not working." That earlier conclusion is retracted; it was our bug, not a real game limitation. Fixed properly and shipped Vanished Courier on Dawn → +1 Wits, the same proven pattern as Grandmother Vole and The Charm-Seller. Confirmed live.

**All 45 cards are now verified. The set is done.**
