using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using LeagueOfGeeks.ArmelloEngine;
using LeagueOfGeeks.Serialization;
using LeagueOfGeeks.Common;
using LeagueOfGeeks.ArmelloUnity;

namespace ArmelloCustomCards
{
    [BepInPlugin("com.claude.armellocustomcards", "Armello Custom Cards", "1.0.0")]
    public class Plugin : BasePlugin
    {
        public static Plugin? Instance;

        public override void Load()
        {
            Instance = this;
            new Harmony("com.claude.armellocustomcards").PatchAll();
            Log.LogInfo("ArmelloCustomCards loaded.");
        }
    }

#if DEV
    // Grants + equips all 7 real WYL Follower cards (Brother Fennick,
    // Creedspeaker of the Blighted, Grandmother Vole, The Hollow-Market
    // Fence, The Stonesinger, The Vanished Courier, Warden of the
    // Treeline) whenever a trigger file appears, instead of relying on
    // AutoEquipTestGearPatch's original hook (a Harmony Postfix on
    // ConsumableCardEffects.ApplyAllEffects, which only fires once a real
    // card is actually PLAYED - unusable for testing Followers on demand,
    // since not every game state has a playable card in hand). Followers
    // specifically can't be surfaced via DeckCount stacking at all (see
    // stack_deck.py's own docstring) - they're granted through a separate
    // quest/reward mechanism the automation can't otherwise control, so
    // this is the actual solution, not a workaround.
    //
    // Deliberately NOT a Harmony patch on some other real game method -
    // this project has already hit two real hangs from novel game-method
    // patches (see AutoEquipTestGearPatch v1's own comment, and the IL2CPP
    // constructor-patch dead end above). A BepInEx IL2CPP plugin can
    // register its own MonoBehaviour via ClassInjector.RegisterTypeInIl2Cpp
    // + GameObject.AddComponent - once attached, Unity calls its Update()
    // every frame automatically, completely independent of anything the
    // player does. That's the standard, well-documented BepInEx.IL2CPP
    // pattern for "run code on our own schedule" - untested in THIS
    // codebase before now, but not a novel/exotic technique.
    //
    // Python drives it by creating a plain trigger file
    // ($env:TEMP\armello_grant_followers.trigger) at whatever moment it
    // wants the grant to happen (e.g. right after the END TURN banner
    // settle in armello_test_flow.py) - Update() polls for it a few times
    // a second, and deletes it immediately on seeing it so it only fires
    // once per file creation, however many times Python recreates it
    // across separate game launches.
    public class FollowerGrantPoller : MonoBehaviour
    {
        public FollowerGrantPoller(IntPtr ptr) : base(ptr)
        {
            // Confirmed 2026-09-02: even after making Update() public, zero
            // heartbeat logs fired over a full minute+ of real playtime -
            // narrowing down whether Unity ever calls back into a genuinely
            // live component at all (as opposed to AddComponent<T>() simply
            // not throwing, which isn't proof of that on its own).
            Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: FollowerGrantPoller constructor ran.");
        }

        public static readonly string TriggerPath = Path.Combine(Path.GetTempPath(), "armello_grant_followers.trigger");
        static readonly string[] FollowerAssetIds = { "WYL13", "WYL14", "WYL16", "WYL19", "WYL20", "WYL21", "WYL23", "WYL45" };

        int _frameCounter;

        public void Awake() => Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: FollowerGrantPoller.Awake() ran.");
        public void Start() => Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: FollowerGrantPoller.Start() ran.");

        // Confirmed 2026-09-02: MUST be public. Zero heartbeat logs fired
        // for well over a minute of real playtime with this declared
        // `private` (the default for no access modifier) - Il2CppInterop's
        // injected-type lifecycle-method wiring appears to require public,
        // unlike normal Mono/Unity MonoBehaviours where SendMessage-based
        // dispatch finds private Update() fine.
        public void Update()
        {
            _frameCounter++;
            // Heartbeat: confirms Update() is genuinely being called at all,
            // separate from whether the trigger-file logic itself works -
            // added 2026-09-02 after the first real test sat for 7+ seconds
            // with no effect, to find out WHICH half was broken instead of
            // guessing further.
            if (_frameCounter % 300 == 0)
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FollowerGrantPoller heartbeat, frame={_frameCounter}, watching {TriggerPath}");
            }
            if (_frameCounter % 30 != 0) return; // poll a few times a second, not every frame - cheap, plenty responsive
            if (!File.Exists(TriggerPath)) return;

            try { File.Delete(TriggerPath); }
            catch { return; } // still being written by Python - try again next poll

            GrantAllFollowers();
        }

        void GrantAllFollowers()
        {
            try
            {
                var game = Game.Instance;
                if (game == null || game.DeckManager == null || game.Players == null)
                {
                    Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: FollowerGrantPoller triggered but Game.Instance not ready.");
                    return;
                }

                foreach (var player in game.Players)
                {
                    var creature = player.Creature;
                    if (creature == null) continue;
                    foreach (var assetIdString in FollowerAssetIds)
                    {
                        GrantAndEquip(creature, game, assetIdString);
                    }
                }
                Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: FollowerGrantPoller granted all 7 real WYL Followers.");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: FollowerGrantPoller failed: {ex}");
            }
        }

        static void GrantAndEquip(Creature creature, Game game, string assetIdString)
        {
            try
            {
                var assetId = new GameDatabaseAssetId(assetIdString);
                var instanceId = game.GenerateInstanceId();
                var card = game.DeckManager.CreateTemporaryCard(assetId, instanceId);
                if (card == null)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: FollowerGrantPoller - CreateTemporaryCard returned null for {assetIdString}");
                    return;
                }

                var effects = card.Effects;
                var precalculated = new PrecalculatedEffect[effects.Length];
                for (int i = 0; i < effects.Length; i++)
                {
                    precalculated[i] = new PrecalculatedEffect(effects[i]);
                }

                creature.EquipCard(card, null, precalculated);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FollowerGrantPoller equipped {assetIdString}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: FollowerGrantPoller - failed to grant {assetIdString}: {ex}");
            }
        }
    }
#endif

#if DEV
    // ATTEMPT 1 (reflection-forwarding to a real private handler via
    // MethodInfo.Invoke, registered by patching the ConsumableCardEffects
    // constructor to inject into its _cardEffectMap dictionary) hung the
    // game twice with zero exception. ATTEMPT 2 (same registration approach,
    // but the delegate itself makes one direct strongly-typed call instead
    // of reflection) didn't hang, but never fired either - and Harmony's own
    // GetPatchedMethods() diagnostic proved why: the boot warning "Failed to
    // init IL2CPP patch backend for ConsumableCardEffects::.ctor ... using
    // normal patch handlers" means constructors on IL2CPP types don't get
    // the real native patch backend here. Harmony *reports* the ctor patch
    // as applied, but the fallback only intercepts managed-side call sites -
    // and the game constructs ConsumableCardEffects entirely from native
    // code, so the postfix never actually runs. Meanwhole our trace patches
    // on ORDINARY instance methods (ApplyAllEffects etc.) fire reliably
    // every time - regular methods get the proper native backend, only
    // constructors don't. So: stop trying to register into the game's own
    // dispatch dictionary at all. Instead, Prefix the proven-reliable
    // ApplyAllEffects directly, key off the card's own AssetIdString (not a
    // possibly-colliding CardEffectType value), run custom logic, and
    // `return false` to skip the original for just that one card. Real cards
    // fall through untouched.
    // DISABLED for the shipped expansion - CUSTOMTEST isn't a real card in
    // this set, this was only ever a proof-of-concept for the dispatch
    // technique itself. Left in place as a documented, reusable pattern -
    // see documentation/agents/.
    // [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class CustomCardDispatchPatch
    {
        const string CustomTestCardAssetId = "CUSTOMTEST";

        static bool Prefix(PlayedCardData playedCardData)
        {
            var card = playedCardData?.Card;
            if (card == null || card.AssetIdString != CustomTestCardAssetId)
            {
                return true; // not our card - let the real dispatch run normally
            }

            Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: CUSTOM DISPATCH FIRED (ApplyAllEffects prefix, direct stat call)");
            try
            {
                // Opponent-targeting test: grant gold to whoever was actually
                // targeted, not always the player who played the card. Falls
                // back to the source creature only if there's genuinely no
                // target (e.g. a self-play).
                var creature = playedCardData.TargetBaseCreature ?? playedCardData.SourceBaseCreature;
                var stats = creature.BaseCreatureStats;
                stats.ChangeStatRelative(
                    CreatureStatsType.Gold,
                    100,
                    CreatureHealthChangeSource.None,
                    CreatureResourceChangeSource.CardEffect,
                    null,
                    card,
                    true);
                Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: direct stat call completed without exception");

                // Duration-effect test: BaseCreature.AddStatusEffect(StatusEffectConfig)
                // applies a real temporary buff/debuff, a completely different
                // code path from the instant ChangeStatRelative above. We don't
                // hand-construct a StatusEffectConfig (complex nested type) -
                // we borrow a real one off a temporary ITM11 (Trusty Shield)
                // card, which we already confirmed has a real DiceBuff status
                // effect. The APPLICATION (target, timing, decision to apply
                // at all) is still our own custom code - only the effect
                // shape itself is borrowed for convenience.
                // Swapped donor from ITM11 (Trusty Shield) to MAG01 (Haste):
                // ITM11's buff expires on Unequip, which our code never
                // triggers since we never actually equip anything - it just
                // sticks around forever. MAG01 is a real spell with a
                // genuinely timed expiry (StatusEffectExpiryType.EndOfTurn,
                // Duration=2) - +1 RefillActionPoints for 2 turns.
                var game = Game.Instance;
                if (game != null && game.DeckManager != null)
                {
                    var magAssetId = new GameDatabaseAssetId("MAG01");
                    var magInstanceId = game.GenerateInstanceId();
                    var magCard = game.DeckManager.CreateTemporaryCard(magAssetId, magInstanceId);
                    var statusConfig = magCard?.Effects?.Length > 0 ? magCard.Effects[0].StatusEffectConfig : null;
                    if (statusConfig != null)
                    {
                        creature.AddStatusEffect(statusConfig);
                        Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: applied borrowed StatusEffectConfig (Haste, EndOfTurn/Duration=2) via AddStatusEffect");
                    }
                    else
                    {
                        Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: could not obtain a StatusEffectConfig to test AddStatusEffect");
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: direct stat call threw: {ex}");
            }

            return false; // skip the original - it would KeyNotFoundException on our bogus effect type
        }
    }
#endif

#if DEV
    // AutoEquipTestGearPatch v1 (forcing a Follower+Item via Creature.EquipCard
    // from a Harmony postfix on EquipStartingLoadoutItems) hung the game
    // twice: that hook sits inside a completion-gated loading step, and
    // injecting extra work into it broke whatever completion signal the
    // loading sequence was waiting on. v2 below reuses ApplyAllEffects
    // instead - a method with zero completion-gate semantics of its own that
    // has fired cleanly, every single time, all night (proven by the trace
    // log). Deck-flooding real Follower/Item cards (TESTFOL/TESTITM) turned
    // out not to help either: FollowerDeck/ItemDeck aren't drawn from during
    // normal per-turn play the way Trickery/Spell are - they're granted via
    // a separate RandomGrantedCardCategory mechanism (quests/rewards), so
    // flooding their deck counts doesn't increase how often anyone actually
    // gets one. Hence: just equip directly, once per creature, the first
    // time any card is played after boot.
    // DISABLED for the shipped expansion - this force-equips TESTWARDEN/
    // TESTCREED/TESTCOURIER/ITM11/TESTBUCKLER on every creature the first
    // time anyone plays a card. It was a testing convenience during card
    // development (see documentation/agents/'s "auto-equip pattern"), not
    // something a player installing this expansion should get - it would
    // silently hand out free gear that has nothing to do with the real
    // 45-card set. Re-enable only for your own dev testing.
    // [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class AutoEquipTestGearPatch
    {
        static readonly HashSet<IntPtr> _alreadyEquipped = new HashSet<IntPtr>();

        static void Postfix()
        {
            try
            {
                var game = Game.Instance;
                if (game == null || game.DeckManager == null || game.Players == null) return;

                foreach (var player in game.Players)
                {
                    var creature = player.Creature;
                    if (creature == null) continue;

                    var ptr = creature.Pointer;
                    if (_alreadyEquipped.Contains(ptr)) continue;
                    _alreadyEquipped.Add(ptr);

                    // WORMBONE dropped 2026-08-12 after 4 failed live attempts
                    // (hangs, see WormboneDirkDispatchPatch below and memory
                    // notes). Remaining 3 test followers all safe to test
                    // together - all Followers (not drawn from normal play,
                    // no deck-count contamination risk like WORMBONE had).
                    // TESTFENNICK swapped out temporarily (already confirmed)
                    // to make room for TESTCOURIER - now testing
                    // EscapePerilEffect->Wits+1 per Fable's design call.
                    GrantAndEquip(creature, game, "TESTWARDEN", "Follower (KilledCombatOpponent->Prestige)");
                    GrantAndEquip(creature, game, "TESTCREED", "Follower (CombatWoundInflicted->StealHealth)");
                    GrantAndEquip(creature, game, "TESTCOURIER", "Follower (EscapePeril->Wits)");
                    GrantAndEquip(creature, game, "ITM11", "Item (Trusty Shield)");
                    GrantAndEquip(creature, game, "TESTBUCKLER", "Item (StatusEffect Body+1, Heartwood Buckler audit)");
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: AutoEquipTestGear failed: {ex}");
            }
        }

        static void GrantAndEquip(Creature creature, Game game, string assetIdString, string label)
        {
            try
            {
                var assetId = new GameDatabaseAssetId(assetIdString);
                var instanceId = game.GenerateInstanceId();
                var card = game.DeckManager.CreateTemporaryCard(assetId, instanceId);
                if (card == null)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: AutoEquipTestGear - CreateTemporaryCard returned null for {assetIdString} ({label})");
                    return;
                }

                var effects = card.Effects;
                var precalculated = new PrecalculatedEffect[effects.Length];
                for (int i = 0; i < effects.Length; i++)
                {
                    precalculated[i] = new PrecalculatedEffect(effects[i]);
                }

                creature.EquipCard(card, null, precalculated);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: auto-equipped test {label} ({assetIdString}) on creature");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: AutoEquipTestGear - failed to grant {assetIdString} ({label}): {ex}");
            }
        }
    }
#endif

    // Offering Bowl (WYL29) redesign, 2026-09-03: "Costs all remaining
    // Gold. Gain 1 Prestige per 2 Gold spent" - Sean's replacement for the
    // original flat Gold/5 -> +2 Prestige (which priced out badly against
    // real CON09 Bubble Tea's 1:1 Gold:Prestige rate). Real precedent for
    // the SHAPE (ConsumeAll cost + effect that scales off the amount
    // actually paid) is MAG07 Spirit Strike ("-1 Health per Magic spent") -
    // but Spirit Strike's own effect (_type=SpiritStrike) is fully
    // hardcoded engine code with zero configurable fields (confirmed via
    // dumpcard: every InstantStatsType/StatusEffectConfig field is empty),
    // not a generic data-driven template we could just relabel with
    // different stats. So this needs real custom dispatch, same proven
    // Prefix-on-ApplyAllEffects/AssetIdString/return-false pattern as
    // CustomCardDispatchPatch above.
    //
    // The generic piece that makes this safe to build at all:
    // PlayedCardData.StatPaidInfo (a StatChangeInfo: Type/Change/
    // UnclampedChange) is populated for ANY card's cost payment, not just
    // SpiritStrike-specific - confirmed empirically via Diag_StatPaidInfo
    // below, played against the real, untouched MAG07 with 6 Magic on
    // hand: "Type=Magic Change=-6 UnclampedChange=-6". Change is negative,
    // magnitude = actual amount spent. Offering Bowl's own Cost.Type is set
    // to ConsumeAll/Gold via ArmelloModTool's setcosttype command (pure
    // data, same as any other card's cost) - this patch only needs to read
    // StatPaidInfo.Change and apply the scaled Prestige gain; the cost
    // deduction itself already happened generically before ApplyAllEffects
    // ever fires (same as it does for Spirit Strike).
    [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class OfferingBowlDispatchPatch
    {
        const string OfferingBowlAssetId = "WYL29";
        const int GoldPerPrestige = 2;

        static bool Prefix(PlayedCardData playedCardData)
        {
            var card = playedCardData?.Card;
            if (card == null || card.AssetIdString != OfferingBowlAssetId)
            {
                return true; // not our card - let the real dispatch run normally
            }

            try
            {
                var paid = playedCardData.StatPaidInfo;
                int goldSpent = paid != null ? -paid.Change : 0; // Change is negative (a payment)
                if (goldSpent < 0) goldSpent = 0; // defensive - a Gain-type mispay should never happen for this card, but never grant a negative Prestige change
                int prestigeGain = goldSpent / GoldPerPrestige;

                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: OFFERING BOWL DISPATCH FIRED - goldSpent={goldSpent} prestigeGain={prestigeGain}");

                if (prestigeGain > 0)
                {
                    var creature = playedCardData.SourceBaseCreature;
                    creature.BaseCreatureStats.ChangeStatRelative(
                        CreatureStatsType.Prestige,
                        prestigeGain,
                        CreatureHealthChangeSource.None,
                        CreatureResourceChangeSource.CardEffect,
                        null,
                        card,
                        true);
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Offering Bowl dispatch failed: {ex}");
            }

            return false; // skip the original - our card's own Effects[0] shape is left as a placeholder, not a real dispatchable type
        }
    }

#if COMBAT_TRACE
    // Log-only combat dice tracing (maintainer build, -p:DefineConstants="...%3BCOMBAT_TRACE"). Used 2026-12-25 to find
    // where a Corrupted hero's Rot dice get their explosions so Brother Fennick can cancel them.
    public static class CombatTraceLog
    {
        public static string Who(BaseDiceRollConfig cfg)
        {
            try { return cfg?.BaseCreature?.AssetIdString ?? "?"; } catch { return "?"; }
        }
    }

    [HarmonyPatch(typeof(BaseDiceRollConfig), "ResolveDie")]
    public static class TraceResolveDie
    {
        static void Postfix(BaseDiceRollConfig __instance, bool isExplodeDie, DiceSymbol symbol, SymbolResolutionData __result) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CTRACE ResolveDie roller={CombatTraceLog.Who(__instance)} symbol={symbol} isExplodeDie={isExplodeDie} -> resolution={__result?.Resolution} resolveType={__result?.ResolveType}");
    }

    [HarmonyPatch(typeof(BaseDiceRollConfig), "ResolveExplodes")]
    public static class TraceResolveExplodes
    {
        static void Prefix(BaseDiceRollConfig __instance, SymbolResolutionData symbolResolutionData) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CTRACE > ResolveExplodes roller={CombatTraceLog.Who(__instance)} symbol={symbolResolutionData?.Symbol} resolution={symbolResolutionData?.Resolution} pending={__instance._pendingExplodeCount} pool={__instance._explodePoolCount} infinite={__instance._infiniteExplodePool}");
        static void Postfix(BaseDiceRollConfig __instance) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CTRACE < ResolveExplodes roller={CombatTraceLog.Who(__instance)} pending={__instance._pendingExplodeCount} pool={__instance._explodePoolCount}");
    }

    [HarmonyPatch(typeof(DiceRollResolver), "ResolveExplode")]
    public static class TraceResolverResolveExplode
    {
        static void Postfix(SymbolResolutionData symbolResolutionData, int __result) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CTRACE DiceRollResolver.ResolveExplode symbol={symbolResolutionData?.Symbol} resolution={symbolResolutionData?.Resolution} -> explodes={__result}");
    }

    [HarmonyPatch(typeof(BaseDiceRollConfig), "AddRotDice")]
    public static class TraceAddRotDice
    {
        static void Prefix(BaseDiceRollConfig __instance, CombatantType sourceCombatant, int primaryCombatantRot, int secondaryCombatantRot) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CTRACE AddRotDice roller={CombatTraceLog.Who(__instance)} sourceCombatant={sourceCombatant} primaryRot={primaryCombatantRot} secondaryRot={secondaryCombatantRot}");
    }
#endif

    // Feast of Ruin (WYL06): "+2 Health for each adjacent Bane."
    // The card uses the base game's GrantHealthForEachBane (as Syphon does). From its
    // disassembly (2026-12-26): it copies ALL Banes, removes those its filter returns TRUE
    // for (the filter is "is dead"), then heals 1 per remaining Bane. It does not read
    // CardsToLose. So while WYL06 resolves we (1) also remove non-adjacent Banes from that
    // copy and (2) double the Health it grants. Syphon is unchanged.
    [HarmonyPatch(typeof(ConsumableCardEffects), "GrantHealthForEachBane")]
    public static class FeastOfRuinScopePatch
    {
        public const int HealthPerBane = 2;
        public static BaseCreature? Caster; // non-null only while Feast of Ruin resolves

        static void Prefix(PlayedCardData playedCardData)
        {
            Caster = playedCardData?.Card?.AssetIdString == "WYL06" ? playedCardData.SourceBaseCreature : null;
        }

        static void Finalizer()
        {
            Caster = null;
        }
    }

    [HarmonyPatch(typeof(ConsumableCardEffects.__c), "_GrantHealthForEachBane_b__48_0")]
    public static class FeastOfRuinAdjacentBanePatch
    {
        // __result == true means "leave this Bane out".
        static void Postfix(Bane __0, ref bool __result)
        {
            var caster = FeastOfRuinScopePatch.Caster;
            if (caster == null || __0 == null) return;

            int distance = Pos.HexDistance(caster._mapPos, __0._mapPos);
            __result = __result || distance != 1;
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FEAST OF RUIN - Bane at {__0._mapPos}, caster at {caster._mapPos}, distance={distance}, counted={!__result}");
        }
    }

    [HarmonyPatch(typeof(BaseCreatureStats), "ChangeStatRelative")]
    public static class FeastOfRuinHealthPatch
    {
        static void Prefix(CreatureStatsType __0, ref int __1)
        {
            if (FeastOfRuinScopePatch.Caster == null || __0 != CreatureStatsType.Health) return;

            FeastOfRuinScopePatch.Caster = null; // the card's one heal; nothing after it is ours
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FEAST OF RUIN - {__1} adjacent Bane(s), healing {__1 * FeastOfRuinScopePatch.HealthPerBane}");
            __1 *= FeastOfRuinScopePatch.HealthPerBane;
        }
    }

    // Cry of the Banes (WYL11): "-2 Action Points on target Hero's next turn,
    // or +2 if the target is Corrupted (Rot >= 5)". The engine has no
    // Rot-conditional effect, so this patch only decides the AMOUNT: it sets
    // StatChanges[0].StatsAmount on the card's own status effect (a native
    // CharacterStats / RefillActionPoints(11) / EndOfTurn effect, same shape
    // as MAG01 Haste) right before the normal ApplyAllEffects runs, then
    // returns true so the real code applies it. Corrupted threshold
    // GameConfig.CorruptedRot = 5 (also the wiki's definition).
    [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class CryOfTheBanesAmountPatch
    {
        const string CryAssetId = "WYL11";
        const int CorruptedRot = 5;
        const int ApAmount = 2;

        static bool Prefix(PlayedCardData playedCardData)
        {
            var card = playedCardData?.Card;
            if (card == null || card.AssetIdString != CryAssetId)
            {
                return true; // not our card
            }

            try
            {
                var target = playedCardData.TargetBaseCreature;
                if (target == null)
                {
                    Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: Cry of the Banes - no TargetBaseCreature, leaving the card's default amount");
                    return true;
                }
                int rot = target.BaseCreatureStats.Rot;
                bool corrupted = rot >= CorruptedRot;
                int amount = corrupted ? ApAmount : -ApAmount;

                var cfg = card.Effects[0].StatusEffectConfig;
                cfg.StatChanges[0].StatsAmount = amount;

                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CRY OF THE BANES - target rot={rot} corrupted={corrupted} -> RefillActionPoints {amount:+#;-#}");

                // The refill change only takes effect at the START of the target's next turn. When the
                // caster targets THEMSELVES the engine already docks current AP right away for the
                // penalty (confirmed in play), so mirror that for the bonus: a corrupted caster also
                // gets the +2 on this turn's current AP. (On another hero it is not their turn, and
                // their refill at turn start already carries the bonus.)
                var source = playedCardData.SourceBaseCreature;
                if (corrupted && source != null && source.Pointer == target.Pointer)
                {
                    target.BaseCreatureStats.ChangeStatRelative(
                        CreatureStatsType.ActionPoints,
                        ApAmount,
                        CreatureHealthChangeSource.None,
                        CreatureResourceChangeSource.CardEffect,
                        null,
                        card,
                        true);
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: CRY OF THE BANES - self-cast while corrupted: also +{ApAmount} current ActionPoints this turn");
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Cry of the Banes amount patch failed: {ex}");
            }

            return true; // always let the real effect run with whatever amount is set
        }
    }

    // Brother Fennick (WYL13): "In Battle, your opponent's Rot symbols don't explode."
    // Found with the CTRACE build 2026-12-25: a Corrupted hero's or a Bane's Rot symbol
    // resolves as a Hit and DiceRollResolver.ResolveExplode returns 1 for it (everyone
    // else's Rot is a Miss and their Wyld-tree symbol explodes instead). This patch zeroes
    // that explode count when the symbol is Rot AND the roller's combat opponent has
    // Brother Fennick equipped. The Rot hit itself still counts - only the bonus roll is
    // cancelled. Applies against Banes as well as Corrupted heroes.
    [HarmonyPatch(typeof(DiceRollResolver), "ResolveExplode")]
    public static class BrotherFennickNoRotExplodePatch
    {
        const string FennickAssetId = "WYL13";

        static bool HasFennick(BaseCreature creature)
        {
            if (creature?.EquippedFollowers == null) return false;
            foreach (var followerCard in creature.EquippedFollowers)
            {
                if (followerCard != null && followerCard.AssetIdString == FennickAssetId) return true;
            }
            return false;
        }

        static void Postfix(DiceRollResolver __instance, SymbolResolutionData symbolResolutionData, ref int __result)
        {
            if (__result <= 0) return;
            try
            {
                if (symbolResolutionData == null || symbolResolutionData.Symbol != DiceSymbol.Rot) return;
                var opponent = __instance?.CombatConfig?.Opponent;
                if (opponent == null || !HasFennick(opponent)) return;

                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: BROTHER FENNICK - cancelled a Rot-symbol explosion (roller={__instance.CombatConfig?.BaseCreature?.AssetIdString}, opponent={opponent.AssetIdString})");
                __result = 0;
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Brother Fennick explode patch failed: {ex}");
            }
        }
    }

    // Fingers of the Mire (WYL33) conditional-target gate - REMOVED 2026-11-28.
    // Originally added 2026-11-27 to fake a "target must be on a Swamp tile"
    // check for a direct Play-to-Creature version of this card (no native
    // data field for that exists - CardEffectRequirementType only has
    // None/StatThreshold/NotSanctified). Sean converted the card to a real
    // tile-target trap instead (TargetType=Tile, TileTarget=Swamp-only,
    // CreatureTarget=None, matching real TRK30 Hidden Trap's shape) after
    // live testing showed the direct-target+gate version was too rarely
    // playable (opponent must already be standing on a Swamp AND in range).
    // The native TileTarget restriction now enforces Swamp-only placement
    // directly - no custom gate code needed, and this patch would have been
    // actively wrong to keep: it unconditionally checked
    // playedCardData.TargetBaseCreature for ANY play of WYL33, which doesn't
    // apply the same way once the card targets a tile instead of a creature.

    // +Body equipment: taking it off takes back the Health that putting it on gave.
    // The game adds Health whenever Body goes up, but when Body goes down it only
    // trims Health to the new maximum. A wounded hero could therefore gain 1 Health
    // per unequip/re-equip. At 1 Health, unequipping now kills (intended).
    // Patches Creature, not BaseCreature, so AI simulations are left alone.
    [HarmonyPatch(typeof(Creature), nameof(Creature.UnequipCard))]
    public static class BodyGearUnequipPatch
    {
        // Heartwood Buckler, Fallen Oak Aegis, Wyldheart Talisman
        static readonly HashSet<string> BodyGear = new HashSet<string> { "WYL35", "WYL36", "WYL38" };

        static void Prefix(Creature __instance, Card __0, out (int Body, int Health)? __state)
        {
            __state = null;
            var stats = __instance?.BaseCreatureStats;
            if (__0 == null || stats == null || !BodyGear.Contains(__0.AssetIdString) || stats.IsDead) return;
            __state = (stats.Body, stats.Health);
        }

        static void Postfix(Creature __instance, Card __0, (int Body, int Health)? __state)
        {
            if (__state == null) return;
            try
            {
                var stats = __instance.BaseCreatureStats;
                int bodyLost = __state.Value.Body - stats.Body;
                // The game may already have trimmed Health to the new Body; only take the rest.
                int delta = __state.Value.Health - bodyLost - stats.Health;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: {__0.AssetIdString} unequipped from {__instance.AssetIdString} - Body {__state.Value.Body}->{stats.Body}, Health {__state.Value.Health}->{stats.Health}, adjusting by {Math.Min(delta, 0)}");
                if (bodyLost > 0 && delta < 0)
                    stats.ChangeStatRelative(CreatureStatsType.Health, delta, CreatureHealthChangeSource.BodyChange, CreatureResourceChangeSource.CardEffect, null, __0, true);
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: BodyGearUnequipPatch failed: {ex}");
            }
        }
    }

    // REAL FIX for Terror of the Treeline's Rout-safety bug (2026-11-27).
    // Confirmed live, TWICE independently (a creature routed into a castle
    // tile; separately, routed off the edge of the map into invalid
    // "Frontier" territory - both resulted in death), that
    // ConsumableCardEffects.Rout's own destination-picking is completely
    // unfiltered - it just grabs raw TileManager.GetAdjacentPositions()
    // with no safety check at all, unlike real combat retreat
    // (CombatResult/BaseCreature's retreat logic), which runs candidates
    // through BOTH a tile-type exclusion AND a
    // PassiveMoveValidator.Validate() check via
    // BaseCreature.GetBestMatchRetreatPositions - confirmed via decompile.
    // This likely explains why ZERO real shipped cards ever use Rout - the
    // devs probably only ever used it for internal "lost combat badly"
    // logic where this risk doesn't apply the same way, never exposed to
    // players directly.
    //
    // Validated BEFORE this version shipped: an earlier pure-observation
    // version of this same patch (no `return false`, original Rout still
    // ran) logged what BaseCreature.GetRetreatPos(Pos.InvalidPos, random)
    // would have returned in the exact live moment Sean reproduced the
    // map-edge death - it suggested a safe, valid Plains tile instead of
    // the fatal off-map destination the original code actually used. Only
    // switched to the mutating (`return false`) version below after that
    // confirmation.
    //
    // Fix: compute the safe destination ourselves via the SAME method real
    // combat retreat relies on (GetRetreatPos, which wraps
    // GetBestMatchRetreatPositions), then Teleport the creature there
    // directly - skipping Rout's own unsafe destination logic entirely.
    // If no safe position exists at all (Pos.InvalidPos returned - fully
    // boxed in), treat it as a safe no-op rather than falling back to the
    // original unsafe path.
    [HarmonyPatch(typeof(ConsumableCardEffects), "Rout")]
    public static class RoutSafetyPatch
    {
        static bool Prefix(ConsumableCardEffects __instance, PlayedCardData playedCardData)
        {
            try
            {
                var creature = playedCardData?.TargetBaseCreature;
                if (creature == null)
                {
                    Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: Rout safety patch - no TargetBaseCreature, skipping (safe no-op)");
                    return false;
                }
                var currentPos = creature._mapPos;
                var random = new Random(); // LeagueOfGeeks.Common.Random, not System.Random - the game's own wrapper type, already in scope via this file's `using LeagueOfGeeks.Common;`
                var safePos = creature.GetRetreatPos(Pos.InvalidPos, random);

                if (safePos == Pos.InvalidPos)
                {
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: Rout safety patch - no safe position found for creature at {currentPos}, safe no-op");
                    return false;
                }

                var tileManager = Game.Instance?.TileManager;
                var safeTile = tileManager?.GetTile(safePos);
                if (safeTile == null)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: Rout safety patch - GetRetreatPos returned {safePos} but GetTile failed, safe no-op");
                    return false;
                }

                // Walk the creature back with the game's own pushback movement (what a
                // combat retreat uses). If that fails, fall back to the teleport.
                bool pushed = false;
                try
                {
                    var positions = new Il2CppSystem.Collections.Generic.List<Pos>();
                    positions.Add(safePos);
                    pushed = creature.PushbackSync(positions, safePos, CreatureMoveType.Move, null, false);
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: Rout - PushbackSync from {currentPos} to {safePos} returned {pushed}");
                }
                catch (Exception pex)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: Rout - PushbackSync threw, falling back to teleport: {pex.Message}");
                }
                if (!pushed)
                {
                    creature.Teleport(safeTile);
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: Rout safety patch - creature at {currentPos} teleported to {safePos} (tile type={safeTile.Type})");
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Rout safety patch failed: {ex}");
            }

            return false; // always skip the original unsafe Rout - we've either safely relocated the creature above, or deliberately no-op'd
        }
    }

#if DEV
    // Pure observation, zero behavior change: Prefix/Postfix pairs that only
    // log, never skip/alter the original method (no `return false`, no field
    // writes). Every CardEffectType value 1-55 turned out to be claimed by
    // one of three separate dispatch tables (ConsumableCardEffects,
    // TileCardEffects, EquippableCardEffects) - DEBUGSpawnKingsGuard(55) is
    // real, wired to a network-event-sending handler in TileCardEffects, not
    // actually free. Something in the precalculation/dispatch pipeline choked
    // on that collision and hung with zero exception and zero sign our own
    // dispatch delegate ever ran. This instrumentation traces the real
    // pipeline's entry/exit for every method along that path, so playing ANY
    // card - even a normal vanilla one, completely safe, no custom dispatch
    // involved - tells us the exact real call sequence. Safe to deploy and
    // test on its own before touching custom dispatch again.
    public static class PipelineTraceLog
    {
        public static void In(string tag, string cardId) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE > {tag} card={cardId}");

        public static void Out(string tag, string cardId) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE < {tag} card={cardId}");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, part of the preserved
    // diagnostics toolkit (see WardenCombatEndTracePatch's own comment for
    // the full "why disable, not delete" story). This traced EVERY card's
    // dispatch pipeline unconditionally - pure log noise for a shipped
    // install, not something a player needs. Re-enable by uncommenting the
    // attribute if this pipeline needs investigating again.
    // [HarmonyPatch(typeof(ConsumableCardEffects), nameof(ConsumableCardEffects.PrecalculateCardEffects))]
    public static class Trace_PrecalculateCardEffects
    {
        static void Prefix(Card card) => PipelineTraceLog.In("PrecalculateCardEffects", card?.AssetIdString ?? "?");
        static void Postfix(Card card) => PipelineTraceLog.Out("PrecalculateCardEffects", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(ConsumableCardEffects), nameof(ConsumableCardEffects.CreatePrecalculatedEffect))]
    public static class Trace_CreatePrecalculatedEffect
    {
        static void Prefix(CardEffect cardEffect, Card card) => PipelineTraceLog.In($"CreatePrecalculatedEffect type={cardEffect?.Type}", card?.AssetIdString ?? "?");
        static void Postfix(CardEffect cardEffect, Card card) => PipelineTraceLog.Out($"CreatePrecalculatedEffect type={cardEffect?.Type}", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(ConsumableCardEffects), nameof(ConsumableCardEffects.ApplyEffect))]
    public static class Trace_ApplyEffect
    {
        static void Prefix(Card card) => PipelineTraceLog.In("ApplyEffect", card?.AssetIdString ?? "?");
        static void Postfix(Card card) => PipelineTraceLog.Out("ApplyEffect", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class Trace_ApplyAllEffects
    {
        static void Prefix(PlayedCardData playedCardData) => PipelineTraceLog.In("ApplyAllEffects", playedCardData?.Card?.AssetIdString ?? "?");
        static void Postfix(PlayedCardData playedCardData) => PipelineTraceLog.Out("ApplyAllEffects", playedCardData?.Card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffectsInstant")]
    public static class Trace_ApplyAllEffectsInstant
    {
        static void Prefix(PlayedCardData playedCardData) => PipelineTraceLog.In("ApplyAllEffectsInstant", playedCardData?.Card?.AssetIdString ?? "?");
        static void Postfix(PlayedCardData playedCardData) => PipelineTraceLog.Out("ApplyAllEffectsInstant", playedCardData?.Card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // Diagnostic for the Offering Bowl redesign (2026-09-03): confirm
    // PlayedCardData.StatPaidInfo (Type/Change/UnclampedChange) actually
    // holds the real amount paid for a ConsumeAll-cost card BEFORE writing
    // any mutating custom dispatch that depends on it. Found via reflection
    // over Assembly-CSharp.dll (not guessed) - StatPaidInfo is a generic
    // field on PlayedCardData, populated for ANY card regardless of cost
    // type, which is presumably what the real MAG07 Spirit Strike ("-1
    // Health per Magic spent") reads to scale its own effect. Pure
    // observation, no `return false`, no field writes - safe to deploy and
    // test against the real, untouched Spirit Strike before building
    // anything that depends on the answer.
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class Diag_StatPaidInfo
    {
        static void Prefix(PlayedCardData playedCardData)
        {
            var card = playedCardData?.Card;
            if (card == null || card.Cost?.Type != CardCostType.ConsumeAll) return;
            var paid = playedCardData.StatPaidInfo;
            if (paid == null)
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: DIAG StatPaidInfo card={card.AssetIdString} StatPaidInfo=NULL");
                return;
            }
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: DIAG StatPaidInfo card={card.AssetIdString} Type={paid.Type} Change={paid.Change} UnclampedChange={paid.UnclampedChange}");
        }
    }
#endif

#if DEV
    // Same trace pattern, now for EquippableCardEffects - a completely
    // separate dispatch system from ConsumableCardEffects (own
    // _cardEquipEffectMap, own EquipEffect loop) that our proven custom
    // dispatch technique has never touched. Deploying trace-only first,
    // same discipline as before: see the real healthy call sequence before
    // trying to skip/replace any of it.
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(EquippableCardEffects), nameof(EquippableCardEffects.PrecalculateCardEffects))]
    public static class Trace_EquipPrecalculateCardEffects
    {
        static void Prefix(Card card) => PipelineTraceLog.In("Equip.PrecalculateCardEffects", card?.AssetIdString ?? "?");
        static void Postfix(Card card) => PipelineTraceLog.Out("Equip.PrecalculateCardEffects", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(EquippableCardEffects), nameof(EquippableCardEffects.CreatePrecalculatedEffect))]
    public static class Trace_EquipCreatePrecalculatedEffect
    {
        static void Prefix(CardEffect cardEffect, Card card) => PipelineTraceLog.In($"Equip.CreatePrecalculatedEffect type={cardEffect?.Type}", card?.AssetIdString ?? "?");
        static void Postfix(CardEffect cardEffect, Card card) => PipelineTraceLog.Out($"Equip.CreatePrecalculatedEffect type={cardEffect?.Type}", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(EquippableCardEffects), nameof(EquippableCardEffects.EquipEffect))]
    public static class Trace_EquipEffect
    {
        static void Prefix(Card card) => PipelineTraceLog.In("EquipEffect", card?.AssetIdString ?? "?");
        static void Postfix(Card card) => PipelineTraceLog.Out("EquipEffect", card?.AssetIdString ?? "?");
    }
#endif

#if DEV
    // Wormbone Dirk: the set's one Tier-2 card, "+3 Fight while equipped AND
    // +1 Rot permanent on equip". Same proven pattern as CustomCardDispatchPatch
    // (Prefix on the real dispatch loop, keyed on AssetIdString, return false
    // to skip original), just targeting EquippableCardEffects.EquipEffect
    // instead of ConsumableCardEffects.ApplyAllEffects - genuinely new/
    // untested hook point, unlike everything else in this file. The
    // "while equipped" Fight buff is a real StatusEffectConfig borrowed from
    // ITM16 (Battle Axe, Fight+1/Unequip-expiry) rather than hand-built -
    // used as-is (not rescaled to +3) for this first confidence pass; the
    // Rot change uses our already-proven instant ChangeStatRelative pattern.
    // DISABLED 2026-08-12 after 4 failed live attempts (3 hangs, 1 new
    // exception) - see the "UNRESOLVED: equip-triggered custom code" memory
    // note for the full history and a promising lead for picking this back
    // up later. The hook itself (EquippableCardEffects.EquipEffect) fires
    // reliably; only the borrowed-StatusEffectConfig application via
    // AddStatusEffect was ever broken.
    // [HarmonyPatch(typeof(EquippableCardEffects), nameof(EquippableCardEffects.EquipEffect))]
    public static class WormboneDirkDispatchPatch
    {
        const string WormboneDirkAssetId = "WORMBONE";

        // _creature is declared `private readonly BaseCreature _creature` in
        // the stub, but Il2CppInterop often exposes private fields as
        // properties instead (the exact lesson that bit us earlier with
        // ConsumableCardEffects._cardEffectMap) - try property first with
        // broad flags, fall back to field, resolved once at static init so a
        // lookup failure logs clearly instead of NullReferenceException-ing
        // deep in a hot path.
        static readonly PropertyInfo? CreatureProperty = typeof(EquippableCardEffects).GetProperty(
            "_creature", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        static readonly FieldInfo? CreatureField = typeof(EquippableCardEffects).GetField(
            "_creature", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

        static bool Prefix(EquippableCardEffects __instance, Card card, StatChangeInfo statPaidInfo, PrecalculatedEffect[] precalculatedEffects)
        {
            if (card == null || card.AssetIdString != WormboneDirkAssetId)
            {
                return true; // not our card - let the real equip dispatch run normally
            }

            Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: WORMBONE DIRK DISPATCH FIRED (EquipEffect prefix)");
            try
            {
                object? creatureObj = CreatureProperty != null
                    ? CreatureProperty.GetValue(__instance)
                    : CreatureField?.GetValue(__instance);
                if (creatureObj == null)
                {
                    Plugin.Instance?.Log.LogError("ArmelloCustomCards: Wormbone Dirk - could not resolve _creature (neither property nor field lookup found it)");
                    return false;
                }
                var creature = (BaseCreature)creatureObj;

                // Attempts 2 and 3 (real PlayedCardData; +real
                // StatusEffectOptionalData) both still hung. New theory: the
                // real EquipEffect's FIRST action, before any dispatch, is
                // sending a UI notification (IMessage<ApplyEffect,
                // PlayedCardData>.Instance.Send(playedCardData)) - since we
                // `return false` and skip the entire original method, that
                // notification never fires. Every hang this session has
                // followed the same shape: skipping a message/completion
                // signal something else was waiting on. Send it ourselves,
                // matching the real method's exact first step, before doing
                // anything else.
                var playedCardData = new PlayedCardData(creature, card, creature, null, statPaidInfo, precalculatedEffects, null, null, -1);
                try
                {
                    IMessage<EquippableCardEffects.Message.ApplyEffect, PlayedCardData>.Send(playedCardData);
                    Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: Wormbone Dirk - sent EquippableCardEffects.Message.ApplyEffect (matching real EquipEffect's first step)");
                }
                catch (Exception msgEx)
                {
                    Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Wormbone Dirk - IMessage.Send failed: {msgEx}");
                }

                var game = Game.Instance;
                if (game != null && game.DeckManager != null)
                {
                    var itmAssetId = new GameDatabaseAssetId("ITM16");
                    var itmInstanceId = game.GenerateInstanceId();
                    var itmCard = game.DeckManager.CreateTemporaryCard(itmAssetId, itmInstanceId);
                    var statusConfig = itmCard?.Effects?.Length > 0 ? itmCard.Effects[0].StatusEffectConfig : null;
                    if (statusConfig != null)
                    {
                        var optionalData = new StatusEffectOptionalData { RandomSeed = new System.Random().Next() };
                        creature.AddStatusEffect(statusConfig, playedCardData, optionalData);
                        Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: Wormbone Dirk - applied borrowed Fight buff (ITM16 shape) via AddStatusEffect w/ real PlayedCardData + StatusEffectOptionalData");
                    }
                    else
                    {
                        Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: Wormbone Dirk - could not obtain a StatusEffectConfig for the Fight buff");
                    }
                }

                var stats = creature.BaseCreatureStats;
                stats.ChangeStatRelative(
                    CreatureStatsType.Rot,
                    1,
                    CreatureHealthChangeSource.None,
                    CreatureResourceChangeSource.CardEffect,
                    null,
                    card,
                    true);
                Plugin.Instance?.Log.LogInfo("ArmelloCustomCards: Wormbone Dirk - applied +1 Rot instant change");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Wormbone Dirk dispatch failed: {ex}");
            }

            return false; // skip the original - it would KeyNotFoundException on our bogus effect type
        }
    }
#endif

#if DEV
    // WYL22 (Whispered Blame) shows an unidentified "helm" image regardless
    // of AtlasName - confirmed by pointing it at Card_MOC001 (a known-good,
    // already-registered atlas) and getting the exact same unchanged
    // result. That rules out AtlasName resolution / ResourceBundle
    // registration as the cause, since changing the *value* changed
    // nothing. Static decompiled-source tracing has been exhausted; this
    // is real runtime tracing of the two most relevant methods found so
    // far - CardAsset.GetAtlasName (does it even get called for this card,
    // and with what result) and ResourceBundles.LookupResourceBundle
    // (what names actually get looked up, and whether the lookup
    // succeeds) - to see what's really happening instead of continuing to
    // guess from static analysis.
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // Trace_PrecalculateCardEffects above - diagnostics toolkit, preserved
    // not deleted.
    // [HarmonyPatch(typeof(CardAsset), nameof(CardAsset.GetAtlasName))]
    public static class Trace_GetAtlasName
    {
        static void Prefix(CardAsset __instance, int skinIndex) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE > CardAsset.GetAtlasName card={__instance?.AssetIdString ?? "?"} skinIndex={skinIndex}");

        static void Postfix(CardAsset __instance, int skinIndex, string __result) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE < CardAsset.GetAtlasName card={__instance?.AssetIdString ?? "?"} skinIndex={skinIndex} result='{__result}'");
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29, re-enabled 2026-11-30 for follower-capture
    // automation, RE-DISABLED 2026-12-04 now that capture work is on pause
    // and Sean wants to play a normal, uncheated game. This is the single
    // reliable hook driving three pure dev-testing conveniences -
    // FollowerGrantTriggerPatch (grant any Follower on demand via a trigger
    // file), BoostStartingStatsPatch (boost the local player's starting
    // stats for easier live testing), and StatSetTriggerPatch (set any one
    // stat to an exact value on demand) - none of which belong in a real
    // game session (BoostStartingStatsPatch especially - it would silently
    // hand the local player a huge stat cheat the moment ANY card tooltip
    // got looked up, completely unprompted). Re-enable (uncomment the
    // attribute) again next time Follower capture/testing automation is
    // needed - remember a second Harmony patch stacked on THIS SAME METHOD
    // was confirmed unreliable in this environment (see the dead comment
    // below), so keep driving all three from this one patch, don't add a
    // second patch on ResourceBundles.LookupResourceBundle.
#if STATSET_ONLY
    // Temporary maintainer build (-p:DefineConstants="DEV%3BSTATSET_ONLY"): hook ON, but ONLY the
    // stat-set trigger is driven - no follower grants, no starting-stat boost cheat.
    [HarmonyPatch(typeof(ResourceBundles), nameof(ResourceBundles.LookupResourceBundle))]
#else
    // [HarmonyPatch(typeof(ResourceBundles), nameof(ResourceBundles.LookupResourceBundle))]
#endif
    public static class Trace_LookupResourceBundle
    {
        static void Prefix(string name) =>
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE > ResourceBundles.LookupResourceBundle name='{name}'");

        static void Postfix(string name, ResourceBundle __result)
        {
            Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE < ResourceBundles.LookupResourceBundle name='{name}' found={(__result != null)}");

            // Confirmed 2026-09-02: a SEPARATE Harmony Postfix patch
            // (FollowerGrantTriggerPatch) on this exact same method fired
            // reliably for its first ~220 calls, then permanently stopped -
            // while THIS patch kept firing the entire time, unbroken, both
            // before and after two real in-game character moves meant to
            // force fresh activity. Real two-Harmony-patches-on-one-method
            // instability specific to this environment, not a bug in the
            // other patch's own logic. Fix: don't stack a second patch on
            // this method at all - call the check directly from the one
            // patch already proven 100% reliable here, all session.
#if !STATSET_ONLY
            FollowerGrantTriggerPatch.CheckAndGrant();
            BoostStartingStatsPatch.CheckAndBoost();
#elif WITH_FOLLOWERS
            FollowerGrantTriggerPatch.CheckAndGrant();
#endif
            StatSetTriggerPatch.CheckAndSet();
        }
    }
#endif

#if DEV
    // Sets a single stat directly to a target value on the local human
    // player's own creature, on demand - a testing convenience added
    // 2026-11-29 to test Rot-threshold-gated mechanics (e.g. Creedspeaker
    // of the Blighted's RotDamageImmunity, which only manifests once Rot
    // reaches GameConfig.CorruptedRot=5) without grinding Rot up through
    // real play. Same proven trigger-file pattern as
    // FollowerGrantTriggerPatch - called from the one Harmony patch on
    // ResourceBundles.LookupResourceBundle already proven 100% reliable
    // (see that patch's own comment on why a second stacked patch on this
    // method is unsafe here).
    //
    // Trigger file content format: "<CreatureStatsType name>,<target value>"
    // e.g. "Rot,5". Generic by design (not hardcoded to Rot) so this is
    // reusable for any future stat-threshold testing need.
    public static class StatSetTriggerPatch
    {
        static readonly string TriggerPath = Path.Combine(Path.GetTempPath(), "armello_set_stat.trigger");
        const int ThrottleMilliseconds = 500;
        static int _lastCheckTick = 0;

        public static void CheckAndSet()
        {
            int now = Environment.TickCount;
            if (now - _lastCheckTick < ThrottleMilliseconds) return;
            _lastCheckTick = now;

            if (!File.Exists(TriggerPath)) return;

            if (!TrySetStat()) return;

            try { File.Delete(TriggerPath); }
            catch (Exception ex) { Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: StatSetTriggerPatch set successfully but failed to delete trigger file: {ex}"); }
        }

        static bool TrySetStat()
        {
            try
            {
                var game = Game.Instance;
                if (game == null || game.Players == null)
                {
                    Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: StatSetTriggerPatch triggered but Game.Instance not ready - will retry.");
                    return false;
                }

                string content = File.ReadAllText(TriggerPath).Trim();
                var parts = content.Split(',');
                // optional 3rd token "all" = apply to EVERY hero, not just the local human (added 2026-12-25)
                bool allPlayers = parts.Length == 3 && parts[2].Trim().Equals("all", StringComparison.OrdinalIgnoreCase);
                if ((parts.Length != 2 && !allPlayers) || !Enum.TryParse<CreatureStatsType>(parts[0].Trim(), true, out var statType) || !int.TryParse(parts[1].Trim(), out var targetValue))
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: StatSetTriggerPatch - couldn't parse trigger content '{content}' as '<StatType>,<value>' - consuming trigger file anyway to avoid a retry loop.");
                    return true;
                }

                foreach (var player in game.Players)
                {
                    if (!allPlayers && !player.IsLocalHumanPlayer) continue;
                    var creature = player.Creature;
                    if (creature == null) continue;
                    var stats = creature.BaseCreatureStats;
                    if (stats == null) continue;

                    // Direct property reads, NOT reflection - IL2CPP-wrapped
                    // types have repeatedly proven unreliable with
                    // reflection/LINQ-style generic access in this project
                    // (see EquippedFollowers's own LINQ .Any() gotcha).
                    int current = statType switch
                    {
                        CreatureStatsType.Fight => stats.Fight,
                        CreatureStatsType.Body => stats.Body,
                        CreatureStatsType.Wits => stats.Wits,
                        CreatureStatsType.Spirit => stats.Spirit,
                        CreatureStatsType.Health => stats.Health,
                        CreatureStatsType.Gold => stats.Gold,
                        CreatureStatsType.Magic => stats.Magic,
                        CreatureStatsType.Prestige => stats.Prestige,
                        CreatureStatsType.Rot => stats.Rot,
                        CreatureStatsType.SpiritStones => stats.SpiritStones,
                        CreatureStatsType.ActionPoints => stats.ActionPoints,
                        CreatureStatsType.RefillActionPoints => stats.RefillActionPoints,
                        _ => throw new NotSupportedException($"StatSetTriggerPatch doesn't know how to read {statType} directly - add it to the switch.")
                    };
                    int delta = targetValue - current;
                    if (delta != 0)
                    {
                        stats.ChangeStatRelative(statType, delta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);
                    }
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: StatSetTriggerPatch - set {creature.AssetIdString}'s {statType} to {targetValue} (was {current})");
                }
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: StatSetTriggerPatch failed: {ex}");
                return false;
            }
        }
    }
#endif

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - added 2026-11-29 to investigate
    // The Hollow-Market Fence (WYL19, "Whenever you lose Prestige, gain a
    // Consumable Item", StatusEffectConfig._type=DrawCardEffect /
    // _grantedCardEffectType=OnLosePrestigeEffect / GrantedCardCategory=3
    // ConsumableItem / GrantedCardCount=1 - all confirmed correct via
    // dumptree). Live test (Sean killed a King's Guard, confirmed real
    // Prestige loss via the "Amber has lost prestige for killing a King's
    // Guard" banner) produced NO card grant at all. Tracing the two real
    // candidate dispatch methods found via reflection -
    // BaseCreatureStatusEffectManager.OnLosePrestige() (does it even fire
    // on this specific kind of Prestige loss) and GrantTemporaryCards
    // (GrantCardPersistentEffectType) (the method matching our card's own
    // _grantedCardEffectType field, as opposed to the similarly-named but
    // DIFFERENT _drawCardEffectType field/DrawCards() method) - before
    // guessing at a fix.
    // PRE-SHIP CLEANUP 2026-11-29: disabled, part of the preserved
    // diagnostics toolkit (see WardenCombatEndTracePatch's comment above for
    // the full story) - this was investigation scaffolding for The
    // Hollow-Market Fence's bug, superseded by HollowMarketFenceDirectGrantPatch
    // below, which is fully self-contained and doesn't depend on this trace.
    // [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.OnLosePrestige))]
    public static class OnLosePrestigeTracePatch
    {
        static void Prefix(BaseCreatureStatusEffectManager __instance)
        {
            try
            {
                var me = __instance?._baseCreature;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE OnLosePrestige - me={me?.AssetIdString}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: OnLosePrestigeTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // OnLosePrestigeTracePatch above.
    // [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.GrantTemporaryCards))]
    public static class GrantTemporaryCardsTracePatch
    {
        static void Prefix(BaseCreatureStatusEffectManager __instance, GrantCardPersistentEffectType grantCardEffectType)
        {
            try
            {
                var me = __instance?._baseCreature;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE GrantTemporaryCards - me={me?.AssetIdString} grantCardEffectType={grantCardEffectType}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: GrantTemporaryCardsTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - continuing The Hollow-Market
    // Fence investigation. GrantTemporaryCards is confirmed firing with the
    // right creature and the right GrantCardPersistentEffectType, yet no
    // card ever shows up in hand. Found via reflection the likely real
    // internal call chain: DeckManager.GetRandomGrantedCardFromCategory
    // (picks WHICH card, given our card's own GrantedCardCategory=3
    // ConsumableItem) then presumably DeckManager.CreateTemporaryCard (the
    // same method our OWN FollowerGrantTriggerPatch/etc. already use to
    // create cards) actually makes it. Tracing both to see how far the
    // real dispatch actually gets.
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // OnLosePrestigeTracePatch above.
    // [HarmonyPatch(typeof(DeckManager), nameof(DeckManager.GetRandomGrantedCardFromCategory))]
    public static class GetRandomGrantedCardFromCategoryTracePatch
    {
        static void Postfix(RandomGrantedCardCategory category, GameDatabaseAssetId __result)
        {
            try
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE GetRandomGrantedCardFromCategory - category={category} result={__result.ToString()}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: GetRandomGrantedCardFromCategoryTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // PRE-SHIP CLEANUP 2026-11-29: disabled, same reasoning as
    // OnLosePrestigeTracePatch above.
    // [HarmonyPatch(typeof(DeckManager), nameof(DeckManager.CreateTemporaryCard))]
    public static class CreateTemporaryCardTracePatch
    {
        static void Postfix(GameDatabaseAssetId cardAssetId, Card __result)
        {
            try
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE CreateTemporaryCard - cardAssetId={cardAssetId.ToString()} result={(__result != null ? __result.AssetIdString : "null")}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: CreateTemporaryCardTracePatch failed: {ex}");
            }
        }
    }
#endif

    // The Hollow-Market Fence's REAL fix, 2026-11-29. Confirmed via live
    // trace that the native GrantTemporaryCards(GrantCardPersistentEffectType)
    // dispatch fires correctly (right creature, right
    // OnLosePrestigeEffect type) after a real Prestige loss (Sean killed a
    // King's Guard, confirmed via the real "lost prestige" banner), but
    // NEVER reaches DeckManager.GetRandomGrantedCardFromCategory or
    // CreateTemporaryCard afterward - a silent native failure, same shape
    // as Warden of the Treeline's own bug earlier this session (dispatch
    // enters correctly, something inside silently doesn't complete).
    //
    // Real fix: same pragmatic pattern as Warden/Stonesinger - don't keep
    // chasing the native failure with no decompiled method bodies to
    // actually read. Grant the card ourselves directly: same real APIs
    // the native path almost certainly uses internally
    // (DeckManager.GetRandomGrantedCardFromCategory to pick a real
    // ConsumableItem, CreateTemporaryCard to materialize it), then
    // Player.OnAddCard (confirmed public, the real "put this card in a
    // player's hand" entry point - found via reflection, distinct from
    // Follower-equipping which this project already handles elsewhere) to
    // actually place it in the hero's hand.
    [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.OnLosePrestige))]
    public static class HollowMarketFenceDirectGrantPatch
    {
        const string FenceCardId = "WYL19";
        static readonly Random _random = new Random();

        static void Postfix(BaseCreatureStatusEffectManager __instance)
        {
            try
            {
                var me = __instance?._baseCreature;
                if (me == null) return;

                bool hasFence = false;
                if (me.EquippedFollowers != null)
                {
                    foreach (var followerCard in me.EquippedFollowers)
                    {
                        if (followerCard != null && followerCard.AssetIdString == FenceCardId)
                        {
                            hasFence = true;
                            break;
                        }
                    }
                }
                if (!hasFence) return;

                var game = Game.Instance;
                if (game == null || game.DeckManager == null || game.Players == null) return;

                Player? owner = null;
                foreach (var player in game.Players)
                {
                    if (player.BaseCreature == me) { owner = player; break; }
                }
                if (owner == null) return;

                var assetId = game.DeckManager.GetRandomGrantedCardFromCategory(RandomGrantedCardCategory.ConsumableItem, _random, null);
                var instanceId = game.GenerateInstanceId();
                var card = game.DeckManager.CreateTemporaryCard(assetId, instanceId);
                if (card == null)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: HollowMarketFenceDirectGrantPatch - CreateTemporaryCard returned null for {assetId}");
                    return;
                }

                owner.OnAddCard(card, CardSource.Card, CardDisplayState.Idle);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: HollowMarketFenceDirectGrantPatch - granted {card.AssetIdString} to {me.AssetIdString}'s hand (native GrantTemporaryCards dispatch confirmed non-functional)");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: HollowMarketFenceDirectGrantPatch failed: {ex}");
            }
        }
    }

    // The Vanished Courier (WYL21) permanently ticks +1 Wits every Dawn via
    // the engine's own native DawnEffect StatTick mechanism - that half is
    // pure data (StatTickEffect/PeriodicStatChange, see this card's own
    // entry in armello-old-oak-expansion-v9-delta.json) and is UNCHANGED
    // here, no code needed for the Wits gain itself. Sean's 2026-12-04
    // live-playtest balance call: the Wits gain is uncapped and snowballs
    // harder than any real Follower (no real Follower grants flat Wits at
    // all, and a full check of every real Wits-touching card found zero
    // precedent for permanent Wits growth - unlike e.g. Wyldfyre Staff's
    // +2 Magic/Dawn, every real example is flat-while-equipped or expires
    // next turn). Rather than cap or remove the Wits gain (which would
    // just make the card boring), keep the mechanic exciting but add a
    // built-in expiry: the Courier "vanishes" (auto-unequips, flavor-
    // appropriate for a card about someone who disappears) after a random
    // 3-6 Dawns spent equipped.
    //
    // Hooked on StatusEffectManager.ApplyStatChangeTicksToCreature - the
    // REAL dispatch call site, confirmed live 2026-12-12 via a 3-way
    // diagnostic race (see git history for the ruled-out candidates):
    // fires exactly once per creature per real Dawn, cleanly. The original
    // guess, BaseCreatureStatusEffectManager.ApplyStatChangeTicksToSelf,
    // never fired at all despite being a real, patchable, correctly-named
    // method and reporting as successfully patched at boot - a reminder
    // that "Harmony reports patched" only proves the method CAN be
    // patched, not that it's actually the one that runs (same lesson as
    // the IL2CPP-constructor dead end elsewhere in this file). This method
    // takes the creature directly as a parameter rather than via
    // `__instance`, which is the StatusEffectManager itself here, not the
    // creature - don't reach for `__instance._baseCreature` on this one.
    //
    // Postfix, so the method body (the Wits+1 for this Dawn) has already
    // run by the time we check/unequip - the Courier still delivers on
    // the Dawn he vanishes, he just doesn't stick around after.
    [HarmonyPatch(typeof(StatusEffectManager), nameof(StatusEffectManager.ApplyStatChangeTicksToCreature))]
    public static class VanishedCourierExpiryPatch
    {
        const string CourierCardId = "WYL21";
        const int MinDawns = 2;
        const int MaxDawns = 3; // inclusive
        static readonly Random _random = new Random();

        // Keyed by the equipped Card's OWN pointer, not the creature's -
        // so a fresh Courier equipped after a previous one vanished starts
        // a brand new random countdown, and two different creatures each
        // equipping their own Courier instance never share state.
        static readonly Dictionary<IntPtr, int> _dawnsRemaining = new Dictionary<IntPtr, int>();

        static void Postfix(StatTickPersistentEffectType statTickEffectType, BaseCreature creature)
        {
            try
            {
                if (statTickEffectType != StatTickPersistentEffectType.DawnEffect) return;

                var me = creature;
                if (me?.EquippedFollowers == null) return;

                Card? courier = null;
                foreach (var followerCard in me.EquippedFollowers)
                {
                    if (followerCard != null && followerCard.AssetIdString == CourierCardId)
                    {
                        courier = followerCard;
                        break;
                    }
                }
                if (courier == null) return;

                var ptr = courier.Pointer;
                if (!_dawnsRemaining.TryGetValue(ptr, out int remaining))
                {
                    remaining = _random.Next(MinDawns, MaxDawns + 1);
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: VanishedCourierExpiryPatch - new Courier instance on {me.AssetIdString}, will vanish after {remaining} Dawn(s)");
                }

                remaining--;
                if (remaining <= 0)
                {
                    _dawnsRemaining.Remove(ptr);
                    me.UnequipCard(courier, UnequippedCardDestination.Discarded, null);
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: VanishedCourierExpiryPatch - Courier vanished from {me.AssetIdString}'s party (countdown reached 0)");
                }
                else
                {
                    _dawnsRemaining[ptr] = remaining;
                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: VanishedCourierExpiryPatch - {me.AssetIdString}'s Courier has {remaining} Dawn(s) left");
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: VanishedCourierExpiryPatch failed: {ex}");
            }
        }
    }

#if DEV
    // Standing testing convenience, added 2026-11-29 per Sean: start every
    // game with Fight=12 and Health=12 (Body raised to 12 as well, so
    // Health isn't immediately clamped back down to a lower max) on his own
    // creature, so live combat testing (Warden of the Treeline etc.)
    // doesn't need manual stat-grinding first. Fully automatic, no trigger
    // file and no cycle_turn() needed - LookupResourceBundle fires plenty
    // just from ordinary board/UI activity once a match is loaded, so
    // riding the one Harmony patch already proven 100% reliable here (see
    // FollowerGrantTriggerPatch's own comment on why a SECOND patch
    // stacked on this method is unsafe - this is a plain method call, not
    // its own patch) gets this applied within a second or two of the match
    // starting, with no extra automation step required.
    //
    // Only the local human player's own creature - boosting every AI
    // opponent identically would defeat the purpose (combat stays "fair"
    // either way, just at a higher number). Guarded by a per-creature
    // HashSet so it only ever fires once per creature per game session.
    public static class BoostStartingStatsPatch
    {
        const int TargetFight = 30;
        const int TargetBody = 12;
        const int TargetHealth = 12;
        const int TargetGold = 50;
        const int TargetMagic = 50;
        const int TargetSpirit = 50;
        // Action-points boost to 12 REVERTED 2026-11-29 - confirmed live it
        // tanks the game to ~0.5fps. Action Points drives the move-range
        // flood-fill (how many tiles out from the creature get evaluated
        // for pathing/highlighting/AI valuation each turn) - going from a
        // normal ~2-3 to 12 blows that search area up by roughly (12/3)^2
        // ~ 16x or worse, every single turn, for every system that walks
        // reachable tiles. Not safe to just crank up like Fight/Body/Health
        // (plain stat numbers with no corresponding per-tile computation).
        // If a higher-AP test is ever needed again, do it in small steps
        // (e.g. +1 or +2 over baseline) and watch framerate before going
        // further, rather than jumping straight to the same round number
        // used for the other stats.

        static readonly HashSet<IntPtr> _alreadyBoosted = new HashSet<IntPtr>();

        public static void CheckAndBoost()
        {
            try
            {
                var game = Game.Instance;
                if (game == null || game.Players == null) return;

                foreach (var player in game.Players)
                {
                    if (!player.IsLocalHumanPlayer) continue;

                    var creature = player.Creature;
                    if (creature == null) continue;

                    var ptr = creature.Pointer;
                    if (_alreadyBoosted.Contains(ptr)) continue;

                    var stats = creature.BaseCreatureStats;
                    if (stats == null) continue;

                    _alreadyBoosted.Add(ptr);

                    int fightDelta = TargetFight - stats.Fight;
                    if (fightDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Fight, fightDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    // Body before Health - Health is clamped to Body's
                    // value, so raising Body first means the Health bump
                    // right after it actually sticks instead of being
                    // clamped back down to the old (lower) max.
                    int bodyDelta = TargetBody - stats.Body;
                    if (bodyDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Body, bodyDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    int healthDelta = TargetHealth - stats.Health;
                    if (healthDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Health, healthDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    int goldDelta = TargetGold - stats.Gold;
                    if (goldDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Gold, goldDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    int magicDelta = TargetMagic - stats.Magic;
                    if (magicDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Magic, magicDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    int spiritDelta = TargetSpirit - stats.Spirit;
                    if (spiritDelta != 0)
                        stats.ChangeStatRelative(CreatureStatsType.Spirit, spiritDelta, CreatureHealthChangeSource.None, CreatureResourceChangeSource.CardEffect, null, null, true);

                    Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: BoostStartingStatsPatch - boosted {creature.AssetIdString} to Fight={stats.Fight} Body={stats.Body} Health={stats.Health} Gold={stats.Gold} Magic={stats.Magic} Spirit={stats.Spirit}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: BoostStartingStatsPatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // Grants + equips all 7 real WYL Follower cards (Brother Fennick,
    // Creedspeaker of the Blighted, Grandmother Vole, The Hollow-Market
    // Fence, The Stonesinger, The Vanished Courier, Warden of the
    // Treeline) whenever a trigger file appears - the working replacement
    // for FollowerGrantPoller (see that class's own comment for the full
    // dead-end story: constructor/Awake() fired, Start()/Update() never
    // did, root cause unresolved).
    //
    // NOT its own Harmony patch (see Trace_LookupResourceBundle.Postfix's
    // own comment) - a standalone Postfix patch on
    // ResourceBundles.LookupResourceBundle fired reliably for its first
    // ~220 calls then permanently stopped, while a SEPARATE existing patch
    // on the exact same method kept firing the entire time (confirmed
    // across two real in-game character moves meant to force fresh
    // activity). Genuine two-patches-on-one-method instability in this
    // environment. Fix: CheckAndGrant() below is a plain method, called
    // directly from Trace_LookupResourceBundle.Postfix - the one patch on
    // this method already proven 100% reliable all session - instead of
    // being a second patch stacked on top of it.
    //
    // Followers specifically can't be surfaced via DeckCount stacking at
    // all (see stack_deck.py's own docstring) - they're granted through a
    // separate quest/reward mechanism the automation can't otherwise
    // control, so this is the actual solution, not a workaround.
    //
    // Python drives it by creating a plain trigger file
    // ($env:TEMP\armello_grant_followers.trigger) at whatever moment it
    // wants the grant to happen (e.g. right after the END TURN banner
    // settle in armello_test_flow.py). Throttled to at most once every
    // ~500ms (LookupResourceBundle fires far more often than that) via a
    // timestamp check. Deletes the trigger file immediately on a
    // successful grant so it only fires once per file creation, however
    // many times Python recreates it across separate game launches.
    public static class FollowerGrantTriggerPatch
    {
        static readonly string TriggerPath = Path.Combine(Path.GetTempPath(), "armello_grant_followers.trigger");
        static readonly string[] FollowerAssetIds = { "WYL13", "WYL14", "WYL16", "WYL19", "WYL20", "WYL21", "WYL23", "WYL45" };
        const int ThrottleMilliseconds = 500;

        static int _lastCheckTick = 0;

        static int _callCount = 0;

        public static void CheckAndGrant()
        {
            _callCount++;
            if (_callCount % 20 == 0)
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FollowerGrantTriggerPatch.CheckAndGrant call #{_callCount}, watching {TriggerPath}");
            }

            int now = Environment.TickCount;
            if (now - _lastCheckTick < ThrottleMilliseconds) return;
            _lastCheckTick = now;

            if (!File.Exists(TriggerPath)) return;

            // Confirmed 2026-09-02: DON'T delete the trigger file up front.
            // The very first real test hit Game.Instance not being ready at
            // the exact moment a particular LookupResourceBundle call fired
            // (this method runs during plenty of early/UI-only lookups, not
            // just ones tied to an active match) - deleting the trigger
            // before confirming the grant actually happened wasted that
            // attempt with no retry. Only consumed now on real success, so
            // an early false start just tries again on the next call
            // (every <=500ms while LookupResourceBundle keeps firing).
            if (!TryGrantAllFollowers()) return;

            try { File.Delete(TriggerPath); }
            catch (Exception ex) { Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: FollowerGrantTriggerPatch granted successfully but failed to delete trigger file: {ex}"); }
        }

        static bool TryGrantAllFollowers()
        {
            try
            {
                var game = Game.Instance;
                if (game == null || game.DeckManager == null || game.Players == null)
                {
                    Plugin.Instance?.Log.LogWarning("ArmelloCustomCards: FollowerGrantTriggerPatch triggered but Game.Instance not ready - will retry.");
                    return false;
                }

                // Added 2026-09-02: the trigger file's own CONTENT can name
                // a specific comma-separated subset of WYL ids to grant
                // (e.g. "WYL13,WYL14,WYL16") - needed because a hero can
                // only hold 3 equipped Followers at once (confirmed live:
                // granting all 8 in one call only ever leaves 3 actually
                // equipped, not a bug in this granting code but a real
                // hero equip-slot limit), so testing all 8 means granting
                // them in batches across separate fresh launches. An
                // empty/missing content (the original, still-supported
                // call shape) falls back to the full hardcoded list.
                string[] idsToGrant = FollowerAssetIds;
                try
                {
                    string content = File.ReadAllText(TriggerPath).Trim();
                    if (!string.IsNullOrEmpty(content))
                    {
                        idsToGrant = content.Split(',')
                            .Select(s => s.Trim())
                            .Where(s => s.Length > 0)
                            .ToArray();
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: FollowerGrantTriggerPatch failed to read trigger file content, granting the default full list: {ex}");
                }

                foreach (var player in game.Players)
                {
                    var creature = player.Creature;
                    if (creature == null) continue;
                    foreach (var assetIdString in idsToGrant)
                    {
                        GrantAndEquip(creature, game, assetIdString);
                    }
                }
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FollowerGrantTriggerPatch granted {idsToGrant.Length} Follower(s): {string.Join(",", idsToGrant)}.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: FollowerGrantTriggerPatch failed: {ex}");
                return false;
            }
        }

        static void GrantAndEquip(Creature creature, Game game, string assetIdString)
        {
            try
            {
                var assetId = new GameDatabaseAssetId(assetIdString);
                var instanceId = game.GenerateInstanceId();
                var card = game.DeckManager.CreateTemporaryCard(assetId, instanceId);
                if (card == null)
                {
                    Plugin.Instance?.Log.LogWarning($"ArmelloCustomCards: FollowerGrantTriggerPatch - CreateTemporaryCard returned null for {assetIdString}");
                    return;
                }

                var effects = card.Effects;
                var precalculated = new PrecalculatedEffect[effects.Length];
                for (int i = 0; i < effects.Length; i++)
                {
                    precalculated[i] = new PrecalculatedEffect(effects[i]);
                }

                creature.EquipCard(card, null, precalculated);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: FollowerGrantTriggerPatch equipped {assetIdString}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: FollowerGrantTriggerPatch - failed to grant {assetIdString}: {ex}");
            }
        }
    }
#endif

    // The Stonesinger (WYL20) - "After completing a Quest, gain 1 Spirit
    // Stone." Originally built data-only (StatTickEffect/QuestCompletedEffect,
    // PeriodicStatChange SpiritStones+1 - see card-check delta notes), which
    // fires on EVERY quest completion regardless of what that quest itself
    // rewards. Sean flagged (2026-11-28) that this is a real risk given
    // Spirit Stones are the scarcest resource in the game (4 = outright win)
    // and most quests don't reward one at all - reworked per his choice to
    // ONLY grant the bonus when the completed quest's own reward was already
    // a Spirit Stone.
    //
    // FIRST ATTEMPT (superseded, kept here for the record): patched
    // BaseCreatureStatusEffectManager.OnQuestComplete, checking
    // quest.QuestInfo.TestStat == CreatureStatsType.SpiritStones. Confirmed
    // live across 8 ordinary quests (Wits/Fight/Body rewards all correctly
    // logged and correctly skipped) - but completely silent (no log line at
    // all, success or skip) on a "gamble"-type quest (one with a dice-roll
    // test/stake) that DID reward a real Spirit Stone. Root cause: gamble
    // quests resolve through a different code path
    // (Quest.SelectOutcomeAsAuthority -> Quest.ResolveQuestOutcome, which
    // grants the stake's own TestRewardInfo directly) that apparently never
    // fires BaseCreatureStatusEffectManager.OnQuestComplete at all - that
    // hook only covers the ordinary reward-list path, not quest-gamble
    // outcomes.
    //
    // REAL FIX: patch Quest.ResolveReward(QuestRewardInfo reward,
    // InstanceId rewardCardInstanceId, bool isOutcome) instead - the actual
    // single choke point both paths funnel through (confirmed via
    // reflection against Assembly-CSharp.dll: Quest.ResolveRewards' normal
    // per-reward loop AND the gamble/isOutcome success path both ultimately
    // call this one method to apply one concrete QuestRewardInfo). Checking
    // the REWARD OBJECT ITSELF (reward.Type==Stat &&
    // reward.StatType==SpiritStones) rather than a quest-level field means
    // this no longer needs to know or care which path produced the reward.
    [HarmonyPatch(typeof(Quest), nameof(Quest.ResolveReward))]
    public static class StonesingerQuestRewardPatch
    {
        const string StonesingerCardId = "WYL20";

        static void Postfix(Quest __instance, QuestRewardInfo reward, InstanceId rewardCardInstanceId, bool isOutcome)
        {
            try
            {
                if (reward == null) return;
                if (reward.Type != QuestRewardType.Stat || reward.StatType != CreatureStatsType.SpiritStones) return;

                var player = __instance.Player;
                var creature = player?.BaseCreature;
                if (creature == null) return;

                bool hasStonesinger = false;
                if (creature.EquippedFollowers != null)
                {
                    foreach (var followerCard in creature.EquippedFollowers)
                    {
                        if (followerCard != null && followerCard.AssetIdString == StonesingerCardId)
                        {
                            hasStonesinger = true;
                            break;
                        }
                    }
                }
                if (!hasStonesinger) return;

                creature.BaseCreatureStats.ChangeStatRelative(
                    CreatureStatsType.SpiritStones,
                    1,
                    CreatureHealthChangeSource.None,
                    CreatureResourceChangeSource.CardEffect,
                    null,
                    null,
                    true);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: Stonesinger - ResolveReward granted a Spirit Stone (isOutcome={isOutcome}), granted +1 bonus Spirit Stone.");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: Stonesinger ResolveReward patch failed: {ex}");
            }
        }
    }

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - added 2026-11-29 to investigate
    // why Warden of the Treeline (WYL23, "On Kill, +1 Prestige",
    // StatTickEffect/KilledCombatOpponentEffect) didn't appear to fire when
    // Sean killed another Hero (Amber) in combat. Hypothesis: a Hero
    // combat "loss" resolves to CombatResult.Result.Lose/Defeat/Routed/
    // PushedBack, NOT a true "kill" (CombatResult.Result.BothDead or
    // similar) the way a Bane/KingsGuard death does - meaning
    // CombatResult.WasCreatureKilled(opponent) may simply return false for
    // an ordinary Hero defeat, so BaseCreatureStatusEffectManager.
    // OnCombatEnd's entire "was the opponent actually killed" gate (which
    // both KillCombatEffect(12) and KilledCombatOpponentEffect(13) sit
    // behind) never opens at all for Hero-vs-Hero combat. This patch logs
    // the real Result + WasCreatureKilled values for every combat to
    // confirm or refute that, before deciding on any fix.
    // DIAGNOSTICS TOOLKIT - disabled 2026-11-29 after the Warden
    // investigation concluded (see WardenDirectGrantPatch below for the
    // real, active fix - it's fully self-contained and does NOT depend on
    // anything in this class, including the LastConfirmedKiller stash
    // below, which is now dead code kept only for this toolkit's sake).
    // Preserved on purpose, not deleted - Sean wants this exact
    // combat/stat-tick trace machinery available again later as the basis
    // for a real "diagnostic logging" feature at ship time (so a player's
    // bug report can be diagnosed from a log instead of guesswork). To
    // re-enable for investigation OR to build that logging feature:
    // uncomment this attribute (and the five other patches marked the same
    // way in this file: WardenKillTargetFixPatch, StatTickDispatchTracePatch,
    // StatChangeTickTracePatch, ApplyStatChangeTicksToCreatureTracePatch,
    // PrestigeChangeTracePatch). Together they trace: every real Prestige
    // stat change anywhere in the game (source + amount), every combat
    // resolution's attacker/defender/kill outcome, and every single
    // StatTick dispatch call (trigger type + target creature + which
    // equipped card's effect fired) - this is genuinely the right toolset
    // for diagnosing "a custom card's effect isn't firing" bugs again in
    // the future, not just for Warden specifically.
    // RE-DISABLED 2026-11-29 - was temporarily re-enabled for the
    // spell-kill investigation (confirmed ProcessKillerEffects never fires
    // for melee combat either, so no overlap risk - see
    // ProcessKillerEffectsTracePatch and KillTracePatch's own comments
    // below for the full dead-end story and the real fix that resulted,
    // WardenSpellKillGrantPatch).
    // [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.OnCombatEnd))]
    public static class WardenCombatEndTracePatch
    {
        static void Prefix(BaseCreatureStatusEffectManager __instance, CombatResult combatResult)
        {
            try
            {
                var me = __instance._baseCreature;
                if (me == null || !combatResult.WasInCombat(me)) return;

                var opponent = combatResult.Opponent(me);
                bool wasKilled = combatResult.WasCreatureKilled(opponent);
                var isAttacker = combatResult.Attacker == me;
                var myResult = isAttacker ? "attacker" : "defender";

                bool meSurvived = !combatResult.WasCreatureKilled(me);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE OnCombatEnd - me={me.AssetIdString} role={myResult} meSurvived={meSurvived} opponentType={opponent?.Type} opponentAssetId={opponent?.AssetIdString} WasCreatureKilled(opponent)={wasKilled}");

                // Stash the confirmed killer so WardenKillTargetFixPatch
                // (below) can redirect the engine's own mis-targeted
                // KilledCombatOpponentEffect tick back to them - see that
                // patch's comment for the full bug writeup.
                if (wasKilled)
                {
                    WardenKillTargetFixPatch.LastConfirmedKiller = me;
                }
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: WardenCombatEndTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // REAL FIX for a genuine vanilla Armello engine bug, confirmed via live
    // trace 2026-11-29 (full writeup in project-armello-custom-effects
    // memory - also worth bragging about, per Sean, since this is a
    // previously-unknown bug in the real shipped game, not something we
    // broke). BaseCreatureStatusEffectManager.OnCombatEnd correctly
    // self-ticks KillCombatEffect(12) onto the real killer, but for
    // KilledCombatOpponentEffect(13) it calls
    // StatusEffectManager.ApplyStatChangeTicksToCreature with the DEAD
    // OPPONENT as the target creature instead of the killer - confirmed via
    // direct log proof:
    //   ApplyStatChangeTicksToCreature - creature=Rabbit01 statTickEffectType=KillCombatEffect          (correct)
    //   ApplyStatChangeTicksToCreature - creature=Bear01   statTickEffectType=KilledCombatOpponentEffect (BUG - ticks the corpse)
    // Near-certainly a copy-paste mistake (passing `opponent` instead of
    // `me`/the killer for this one trigger type) - invisible until now
    // because zero real shipped cards use this trigger, so nothing ever
    // exercised the broken path before Warden of the Treeline.
    //
    // Fix: redirect the `creature` argument back to the real killer,
    // stashed by WardenCombatEndTracePatch's own Prefix above, right
    // before the original method runs. Harmony lets a Prefix write back a
    // parameter that ISN'T declared `ref` on the original method by simply
    // declaring it `ref` here - no transpiler needed. Scoped narrowly (only
    // this one trigger type, only when we've already confirmed who the
    // real killer was for the combat currently resolving) so it can't
    // affect anything else in the game.
    // DISABLED 2026-11-29 (see WardenCombatEndTracePatch's own comment,
    // right above, for the full "diagnostics toolkit preserved for later"
    // story). This redirect is a real, confirmed vanilla-Armello bug fix
    // (see project-armello-custom-effects memory) - but it's currently
    // INERT for Warden's own function: confirmed via live log that even
    // after this correctly redirects the tick to the real killer, the
    // deeper StatChangeTick bug still stops the actual Prestige change
    // from ever applying (WardenDirectGrantPatch below is what actually
    // makes the card work, fully independent of this patch). Disabled
    // rather than left running for zero current benefit, since it patches
    // StatusEffectManager.ApplyStatChangeTicksToCreature - a very hot,
    // shared method called for EVERY stat tick in the entire game
    // (confirmed via trace: DeathEffect, OverkillEffect,
    // CombatWoundInflictedEffect, EnterTileEffect, etc. all go through it),
    // not something scoped narrowly to begin with.
    // [HarmonyPatch(typeof(StatusEffectManager), nameof(StatusEffectManager.ApplyStatChangeTicksToCreature))]
    public static class WardenKillTargetFixPatch
    {
        public static BaseCreature? LastConfirmedKiller;

        static void Prefix(StatTickPersistentEffectType statTickEffectType, ref BaseCreature creature, int multiplier)
        {
            try
            {
                if (statTickEffectType != StatTickPersistentEffectType.KilledCombatOpponentEffect) return;
                if (LastConfirmedKiller == null) return;
                if (creature == LastConfirmedKiller) return; // already correct, nothing to fix

                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: WardenKillTargetFixPatch - redirecting KilledCombatOpponentEffect tick from {creature?.AssetIdString} (dead opponent) to real killer {LastConfirmedKiller.AssetIdString}");
                creature = LastConfirmedKiller;
                LastConfirmedKiller = null; // consume - don't let it leak into some unrelated later call
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: WardenKillTargetFixPatch failed: {ex}");
            }
        }
    }
#endif

    // Warden of the Treeline's REAL fix, 2026-11-29. WardenKillTargetFixPatch
    // (above) fixed one confirmed native bug (KilledCombatOpponentEffect
    // ticking the dead opponent instead of the killer) - but even after
    // that redirect, a live re-test (River kill, Fight 30 boost game)
    // showed `StatusEffect.StatChangeTick` correctly firing with the right
    // creature and effectCard=WYL23, yet Prestige still only showed the
    // native +1 baseline, not +2. So there's a SECOND, deeper bug in how
    // StatChangeTick actually applies its PeriodicStatChange for this
    // trigger type specifically (it evidently doesn't go through
    // BaseCreatureStats.ChangeStatRelative, since PrestigeChangeTracePatch
    // never saw a second call either) - diminishing returns to keep
    // reverse-engineering a native code path this deep with no shipped
    // precedent to compare against.
    //
    // Pragmatic real fix instead: grant Warden's +1 Prestige directly, same
    // proven shape as The Stonesinger's own fix (see that patch above) -
    // bypass the native StatTick dispatch for this trigger type entirely
    // rather than depend on it. Gated the same way the native dispatch
    // itself is (opponent actually killed, opponent not a King - matching
    // BaseCreatureStatusEffectManager.OnCombatEnd's own exclusion) plus our
    // own EquippedFollowers check (same pattern as Stonesinger) so this
    // only fires for a creature that actually has Warden equipped.
    //
    // NOTE if the deeper StatChangeTick bug ever gets fixed/understood
    // later: this patch would then double-grant (native path + this direct
    // grant both firing). Not a concern now since the native path is
    // confirmed inert for this trigger, but worth remembering before ever
    // "fixing" that deeper path too.
    [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.OnCombatEnd))]
    public static class WardenDirectGrantPatch
    {
        const string WardenCardId = "WYL23";

        static void Prefix(BaseCreatureStatusEffectManager __instance, CombatResult combatResult)
        {
            try
            {
                var me = __instance._baseCreature;
                if (me == null || !combatResult.WasInCombat(me)) return;
                if (!combatResult.WasCreatureKilled(combatResult.Opponent(me))) return;

                var opponent = combatResult.Opponent(me);
                if (opponent == null || opponent.Type == CreatureType.King) return;

                bool hasWarden = false;
                if (me.EquippedFollowers != null)
                {
                    foreach (var followerCard in me.EquippedFollowers)
                    {
                        if (followerCard != null && followerCard.AssetIdString == WardenCardId)
                        {
                            hasWarden = true;
                            break;
                        }
                    }
                }
                if (!hasWarden) return;

                me.BaseCreatureStats.ChangeStatRelative(
                    CreatureStatsType.Prestige,
                    1,
                    CreatureHealthChangeSource.None,
                    CreatureResourceChangeSource.CardEffect,
                    null,
                    null,
                    true);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: WardenDirectGrantPatch - granted +1 Prestige directly to {me.AssetIdString} (bypassing the still-unreliable native KilledCombatOpponentEffect application)");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: WardenDirectGrantPatch failed: {ex}");
            }
        }
    }

#if DEV
    // CONFIRMED DEAD END, disabled 2026-11-29. Investigated as a candidate
    // universal "something killed me" hook to extend Warden of the
    // Treeline to spell-card kills (confirmed separately that a spell kill
    // produces ZERO BaseCreatureStatusEffectManager.OnCombatEnd calls, so
    // melee-only WardenDirectGrantPatch can't cover it). Live-tested twice
    // (one ordinary melee kill, one Immolation/MAG05 spell kill on River) -
    // ProcessKillerEffects fired ZERO times in either case. Either dead
    // code in this game version or gated on some condition neither test
    // satisfied - not worth pursuing further. The real fix that resulted
    // from this investigation is WardenSpellKillGrantPatch, below.
    // [HarmonyPatch(typeof(BaseCreature), nameof(BaseCreature.ProcessKillerEffects))]
    public static class ProcessKillerEffectsTracePatch
    {
        static void Prefix(BaseCreature __instance, BaseCreature killer)
        {
            try
            {
                var healthChangeSource = __instance?.BaseCreatureStats?.HealthChangeSource;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE ProcessKillerEffects - victim={__instance?.AssetIdString} killer={killer?.AssetIdString} victimHealthChangeSource={healthChangeSource}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: ProcessKillerEffectsTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // ALSO A CONFIRMED DEAD END, disabled 2026-11-29.
    // BaseCreature.Kill(CreatureHealthChangeSource) looked like the generic
    // "mark this creature dead" entry point regardless of cause - zero
    // hits across the ENTIRE session's log, covering both the melee kill
    // and the Immolation/MAG05 spell kill on Brun. Either dead code in
    // this game version, or death resolves through a route that never
    // calls this method at all (most likely: just a plain Health stat
    // change happening to hit 0, with no single dedicated "you died" method
    // actually exercised). The real fix is WardenSpellKillGrantPatch below
    // - instead of chasing native death-resolution machinery further, it
    // hooks the same proven ConsumableCardEffects.ApplyAllEffects dispatch
    // point this whole project already relies on for custom card effects,
    // and simply checks whether the played card's target ended up dead.
    // [HarmonyPatch(typeof(BaseCreature), nameof(BaseCreature.Kill))]
    public static class KillTracePatch
    {
        static void Prefix(BaseCreature __instance, CreatureHealthChangeSource healthChangeSource)
        {
            try
            {
                var stats = __instance?.BaseCreatureStats;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE Kill - victim={__instance?.AssetIdString} healthChangeSource={healthChangeSource} BaseKiller={stats?.BaseKiller?.AssetIdString ?? "null"} KillingCard={stats?.KillingCard?.AssetIdString ?? "null"}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: KillTracePatch failed: {ex}");
            }
        }
    }
#endif

    // Warden of the Treeline's spell-kill extension, 2026-11-29. Sean:
    // the real baseline "+1 Prestige for killing a hero" ALSO applies to a
    // spell-card kill (e.g. Immolation), not just melee combat - so
    // Warden's own "On Kill" bonus should too, or the card's mechanic is
    // only half-built. Three separate native hooks investigated and ruled
    // out (see ProcessKillerEffectsTracePatch and KillTracePatch's own
    // comments above) - there's no single native "something died" method
    // actually exercised by this game version for a non-combat kill, just
    // a plain Health stat change happening to hit 0.
    //
    // Real fix: don't chase native death-resolution machinery any further -
    // hook the same proven ConsumableCardEffects.ApplyAllEffects dispatch
    // point this whole project already relies on for custom card effects
    // (Offering Bowl, the original CustomCardDispatchPatch proof-of-concept,
    // etc.), and simply check whether the played card's own target ended up
    // dead right after its effect resolved. If so, that card just killed
    // its target, however the damage was actually dealt - no need to care
    // whether it's Immolation specifically or any other damage-dealing
    // card now or in the future.
    //
    // Cannot double-grant with WardenDirectGrantPatch (the melee-combat
    // fix): combat resolves entirely through CombatResult/OnCombatEnd, not
    // through PlayedCardData/ApplyAllEffects at all - these are two
    // disjoint code paths with no overlap, confirmed by this whole
    // investigation (a spell kill produces zero OnCombatEnd calls, and a
    // melee kill doesn't go through ApplyAllEffects with a damage-dealing
    // card in play).
    [HarmonyPatch(typeof(ConsumableCardEffects), "ApplyAllEffects")]
    public static class WardenSpellKillGrantPatch
    {
        const string WardenCardId = "WYL23";

        static void Postfix(PlayedCardData playedCardData)
        {
            try
            {
                var source = playedCardData?.SourceBaseCreature;
                var target = playedCardData?.TargetBaseCreature;
                if (source == null || target == null || source == target) return;

                var targetStats = target.BaseCreatureStats;
                bool targetDied = targetStats != null && (targetStats.IsDead || targetStats.Health <= 0);
                if (!targetDied) return;
                if (target.Type == CreatureType.King) return;

                bool hasWarden = false;
                if (source.EquippedFollowers != null)
                {
                    foreach (var followerCard in source.EquippedFollowers)
                    {
                        if (followerCard != null && followerCard.AssetIdString == WardenCardId)
                        {
                            hasWarden = true;
                            break;
                        }
                    }
                }
                if (!hasWarden) return;

                source.BaseCreatureStats.ChangeStatRelative(
                    CreatureStatsType.Prestige,
                    1,
                    CreatureHealthChangeSource.None,
                    CreatureResourceChangeSource.CardEffect,
                    null,
                    null,
                    true);
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: WardenSpellKillGrantPatch - granted +1 Prestige to {source.AssetIdString} for killing {target.AssetIdString} via card {playedCardData?.Card?.AssetIdString}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: WardenSpellKillGrantPatch failed: {ex}");
            }
        }
    }

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - added 2026-11-29, third pass.
    // Live test (River killed cleanly in melee, Warden confirmed equipped)
    // showed exactly ONE Prestige-change event - the game's own native
    // baseline (+1 for killing a Hero, resourceChangeSource=KillingHero,
    // card=null) - and NOTHING from Warden's own KilledCombatOpponentEffect
    // StatTick. Before concluding the card data itself is wrong, ruling out
    // the equip/grant mechanism: Stonesinger's OWN StatTick effect
    // (QuestCompletedEffect, trigger type 11) was already confirmed firing
    // correctly across 8 real quests, granted through this exact same
    // FollowerGrantTriggerPatch equip path - so the generic "equip wires up
    // an active StatTick StatusEffect" mechanism is already proven to work.
    // That points at something specific to the KilledCombatOpponentEffect
    // trigger (13) itself, or to OnCombatEnd's own gating logic for it -
    // zero real shipped cards use this trigger type, so this plausibly a
    // genuinely untested/buggy native code path, not something our mod
    // broke.
    //
    // Confirmed via reflection: BaseCreatureStatusEffectManager.
    // ApplyStatChangeTicksToSelf(StatTickPersistentEffectType, int
    // multiplier) is the one method in the whole assembly that takes a
    // StatTickPersistentEffectType directly - the likely real dispatch
    // point OnCombatEnd calls into for BOTH KillCombatEffect(12) and
    // KilledCombatOpponentEffect(13) (self-applied ticks gated on combat
    // outcome, as distinct from OnQuestComplete's presumably separate call
    // for QuestCompletedEffect(11)). Tracing every call to this method
    // tells us directly whether OnCombatEnd ever actually reaches type=13
    // for the killer at all - if it never does, the bug is in OnCombatEnd's
    // own gating condition (not our card, not our equip code); if it DOES
    // get called with type=13 and Prestige still doesn't change, the bug is
    // further downstream inside this method's own effect-matching logic.
    // DISABLED 2026-11-29 - part of the diagnostics toolkit, see
    // WardenCombatEndTracePatch's comment above for the "preserved for a
    // future logging feature" story and the full list of sibling patches.
    // [HarmonyPatch(typeof(BaseCreatureStatusEffectManager), nameof(BaseCreatureStatusEffectManager.ApplyStatChangeTicksToSelf))]
    public static class StatTickDispatchTracePatch
    {
        static void Prefix(BaseCreatureStatusEffectManager __instance, StatTickPersistentEffectType statTickEffectType, int multiplier)
        {
            try
            {
                var me = __instance._baseCreature;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE ApplyStatChangeTicksToSelf - me={me?.AssetIdString} statTickEffectType={statTickEffectType} multiplier={multiplier}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: StatTickDispatchTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - added 2026-11-29, fourth pass.
    // ApplyStatChangeTicksToSelf (above) never fired even ONCE across an
    // entire combat-filled log (not for the River kill, not for an
    // unrelated KingsGuard/Bane bounce, not for a Wolf-vs-Wolf bounce) -
    // confirms that hypothesis was simply wrong, not just unlucky timing.
    // Two more candidates found via reflection, both taking
    // StatTickPersistentEffectType directly: StatusEffect.StatChangeTick
    // (looks like the real per-effect leaf - "apply this one tick to this
    // one creature") and StatusEffectManager.ApplyStatChangeTicksToCreature
    // (a DIFFERENT class from BaseCreatureStatusEffectManager - possibly
    // the real top-level dispatcher OnCombatEnd actually calls into,
    // explaining why the BaseCreatureStatusEffectManager-local method never
    // saw a hit). Tracing both casts a much wider net before concluding
    // anything about where combat-kill StatTicks really get dispatched
    // from.
    // DISABLED 2026-11-29 - part of the diagnostics toolkit, see
    // WardenCombatEndTracePatch's comment above.
    // [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.StatChangeTick))]
    public static class StatChangeTickTracePatch
    {
        static void Prefix(StatusEffect __instance, StatTickPersistentEffectType statTickEffectType, BaseCreature creature, int multiplier)
        {
            try
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE StatusEffect.StatChangeTick - creature={creature?.AssetIdString} statTickEffectType={statTickEffectType} multiplier={multiplier} effectCard={__instance?.Card?.AssetIdString ?? "null"}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: StatChangeTickTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // DISABLED 2026-11-29 - part of the diagnostics toolkit, see
    // WardenCombatEndTracePatch's comment above.
    // [HarmonyPatch(typeof(StatusEffectManager), nameof(StatusEffectManager.ApplyStatChangeTicksToCreature))]
    public static class ApplyStatChangeTicksToCreatureTracePatch
    {
        static void Prefix(StatTickPersistentEffectType statTickEffectType, BaseCreature creature, int multiplier)
        {
            try
            {
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE StatusEffectManager.ApplyStatChangeTicksToCreature - creature={creature?.AssetIdString} statTickEffectType={statTickEffectType} multiplier={multiplier}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: ApplyStatChangeTicksToCreatureTracePatch failed: {ex}");
            }
        }
    }
#endif

#if DEV
    // DIAGNOSTIC ONLY, no behavior change - added 2026-11-29, second pass.
    // Sean confirmed (and a web search of the Armello fan wiki backs up)
    // that there IS a real baseline mechanic independent of both Warden and
    // the native Bounty system: any Hero that kills another Hero (or Bane)
    // in combat gets a flat +1 Prestige. That means a clean Hero-kills-Hero
    // combat with Warden of the Treeline equipped SHOULD show +2 Prestige
    // total (baseline +1, Warden's own KilledCombatOpponentEffect StatTick
    // +1) - the one data point we have so far (Thane kills Sana, net +1)
    // is actually fairly strong evidence Warden's own bonus ISN'T firing,
    // since the baseline alone would already explain the whole +1.
    //
    // Rather than infer this indirectly, log every single real Prestige
    // change anywhere in the game, at the actual source
    // (BaseCreatureStats.ChangeStatRelative, confirmed via reflection to be
    // the one non-overridden method both BaseCreatureStats and CreatureStats
    // funnel through - CreatureStats has no override of its own). One real
    // kill should produce either ONE log line (baseline only - Warden truly
    // isn't contributing) or TWO (both fired - the bug, if any, is
    // elsewhere, e.g. in how/whether the net result gets displayed).
    // DISABLED 2026-11-29 - part of the diagnostics toolkit, see
    // WardenCombatEndTracePatch's comment above.
    // [HarmonyPatch(typeof(BaseCreatureStats), nameof(BaseCreatureStats.ChangeStatRelative))]
    public static class PrestigeChangeTracePatch
    {
        static void Postfix(BaseCreatureStats __instance, CreatureStatsType statsType, int value, CreatureHealthChangeSource healthChangeSource, CreatureResourceChangeSource resourceChangeSource, BaseCreatureStats effecterStats, Card card, bool triggerDeath)
        {
            try
            {
                if (statsType != CreatureStatsType.Prestige) return;
                var who = __instance.BaseCreature;
                Plugin.Instance?.Log.LogInfo($"ArmelloCustomCards: TRACE PrestigeChange - who={who?.AssetIdString} value={value} resourceChangeSource={resourceChangeSource} healthChangeSource={healthChangeSource} card={card?.AssetIdString ?? "null"} effecterStats={(effecterStats?.BaseCreature)?.AssetIdString ?? "null"} triggerDeath={triggerDeath}");
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogError($"ArmelloCustomCards: PrestigeChangeTracePatch failed: {ex}");
            }
        }
    }
#endif
}
