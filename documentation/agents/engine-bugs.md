# Two bugs in Armello itself

**Short version:** two of our cards used triggers no shipped card had ever used, and both turned out to be quietly broken
in the game. We stopped fighting and grant the effect directly from the plugin.

Both have the identical shape: native dispatch enters correctly, with the
right creature and the right trigger type, then silently fails internally
with no decompiled method body available anywhere to explain why. Both
only ever surfaced because these were the first cards in the engine's
whole shipped history to exercise these specific trigger types.

**1. Warden of the Treeline (WYL23, "On Kill, +1 Prestige").**
`BaseCreatureStatusEffectManager.OnCombatEnd` correctly self-ticks
`KillCombatEffect` (trigger 12) onto the real killer, but for
`KilledCombatOpponentEffect` (trigger 13) it calls
`StatusEffectManager.ApplyStatChangeTicksToCreature` with the **dead
opponent** as the target creature instead of the killer — near-certainly a
copy-paste mistake passing `opponent` instead of `me`. Confirmed via
direct log trace. Redirecting that one argument back to the real killer
fixes the
*targeting*, but a second, deeper bug remains even then: `StatChangeTick`
fires with the right creature and the right effect card, yet the
`Prestige` stat never actually changes — it doesn't appear to route
through `BaseCreatureStats.ChangeStatRelative` the normal way for this
trigger type, and there's no shipped precedent to compare against to go
further. **Real fix shipped:** `WardenDirectGrantPatch` grants the
Prestige directly, bypassing native dispatch for this trigger entirely,
gated the same way the native path is (opponent actually killed, opponent
not a King) plus our own equipped-Follower check. A sibling patch,
`WardenSpellKillGrantPatch`, extends the same "+1 Prestige for a kill" to
non-combat kills (e.g. a lethal spell card) by hooking
`ConsumableCardEffects.ApplyAllEffects` and checking whether the played
card's target ended up dead — there's no single native "something died"
method actually exercised by this game version for a non-combat kill
(`BaseCreature.ProcessKillerEffects` and `.Kill()` were both investigated
and ruled out as dead ends).

**2. The Hollow-Market Fence (WYL19, "Whenever you lose Prestige, gain a
Consumable Item").** `BaseCreatureStatusEffectManager.OnLosePrestige` and
`GrantTemporaryCards` both fire correctly (confirmed via trace: right
creature, right `GrantCardPersistentEffectType`), but the chain never
reaches `DeckManager.GetRandomGrantedCardFromCategory` or
`CreateTemporaryCard` afterward — a silent native failure, same shape as
Warden's. **Real fix shipped:** `HollowMarketFenceDirectGrantPatch` grants
the card directly — calling the same real APIs the native path almost
certainly uses internally (`GetRandomGrantedCardFromCategory` to pick a
card, `CreateTemporaryCard` to materialize it), then `Player.OnAddCard`
(confirmed public via reflection — the real "put this card in a player's
hand" entry point, distinct from the Follower-equipping path this project
already used elsewhere) to place it.

**The general lesson, if you hit a custom card that "should" work by the
data but silently doesn't:** don't assume it's your own data or mod code.
Trace the real native dispatch chain with Harmony prefix/postfix patches
(cheap, safe, `return`-value-preserving) before concluding anything. If
the trace shows correct entry with no correct effect, and there's no
shipped card to compare against, stop chasing the native internals with no
decompiled source to read — grant the effect directly via whatever real,
confirmed-public API the native path would have used. This is now a
three-for-three pattern in this project (Stonesinger's quest-reward
timing bug, Warden, Hollow-Market Fence all needed this).
