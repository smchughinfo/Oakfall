using AssetsTools.NET;
using AssetsTools.NET.Extra;

// Batch-builds the 12 remaining "Old Oak" expansion cards (armello-old-oak-expansion-v9.json)
// into a live gamedatabase.unity3d, plus rebuilds Cry of the Banes' (WYL11) mechanic per the
// same v9 spec update. This is the single, auditable record of exactly which donor and field
// overrides went into each card - see the DebugName/comment on every entry for the reasoning.
//
// Card ID assignment: next free WYL slots after the existing WYL01-12+WYL22, in spec order:
// WYL13 Brother Fennick, WYL14 Creedspeaker of the Blighted, WYL15 Deepwood Reverie,
// WYL16 Grandmother Vole, WYL17 Marchers' Ration, WYL18 Secrets of the Hollow,
// WYL19 The Hollow-Market Fence, WYL20 The Stonesinger, WYL21 The Vanished Courier,
// WYL23 Warden of the Treeline, WYL24 Withering Whisper, WYL25 Wormbone Dirk.
// (WYL22 already taken by Whispered Blame, so the run skips over it.)
static class OldOakBatch
{
    public class CardSpec
    {
        public string Id = "";              // new WYL id, e.g. "WYL13"
        public string DebugName = "";       // internal DebugName (not shown to player)
        public string DonorId = "";         // CardData object to clone wholesale
        public string SaveKey = "";         // "8"+two-digit number, matching existing WYL convention
        public int DeckCount;               // testing-phase value (500 per standing instruction), not the spec's final ship count
        public int? CostType, CostStatsType, CostValue;  // null = leave donor's Cost untouched
        public Action<AssetTypeValueField>? Override;    // applied to Effects[0] (and siblings) after clone, before identity/loc/deckcount
        public string Name = "", Description = "", TargetText = "", FlavorText = "", FlavorTextAuthor = "";
    }

    public static readonly List<CardSpec> Cards = new()
    {
        new CardSpec {
            // Exact proven encoding, cloned wholesale - no mechanic changed at all.
            Id = "WYL13", DebugName = "Brother Fennick", DonorId = "TESTFENNICK", SaveKey = "813", DeckCount = 500,
            Name = "Brother Fennick", Description = "Cannot be Poisoned.", TargetText = "Equip to Hero",
            FlavorText = "He wrote it all down, so you wouldn't have to learn it the hard way.",
            FlavorTextAuthor = "~ marginal note, Herbal of the Low Meadows",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL14", DebugName = "Creedspeaker of the Blighted", DonorId = "TESTCREED", SaveKey = "814", DeckCount = 500,
            Name = "Creedspeaker of the Blighted", Description = "When you Wound an opponent in Battle, steal 1 Health.", TargetText = "Equip to Hero",
            FlavorText = "Hunger is holy, says the creed. It does not say whose.",
            FlavorTextAuthor = "~ Creed of the Blighted",
        },
        new CardSpec {
            // Donor MAG01 (Haste) - real shipped card, exact self-target Spell shape needed
            // (TargetType=1/CreatureTarget=1/Action=1). Its own effect gets fully replaced with
            // GrantTemporaryCards (real mechanism confirmed via MAG17 "Dark Influence", which uses
            // the same CardEffectType directly - GrantedCardCategory enum value 5=AnySpell recovered
            // from decompiled RandomGrantedCardCategory metadata, built generically for every
            // category at startup so an unexercised category value is low-risk, not undefined).
            Id = "WYL15", DebugName = "Deepwood Reverie", DonorId = "MAG01", SaveKey = "815", DeckCount = 500,
            CostType = 1, CostStatsType = 6, CostValue = 1, // Magic/1
            Override = eff => {
                eff["_type"].AsString = "GrantTemporaryCards";
                eff["GrantedCardCount"].AsInt = 1;
                eff["GrantedCardCategory"].AsInt = 5; // AnySpell
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
                eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();
            },
            Name = "Deepwood Reverie", Description = "Gain 1 temporary Spell.", TargetText = "Play to Hero",
            FlavorText = "She slept beneath the new canopy, and woke knowing things.",
            FlavorTextAuthor = "~ Dreambook of the Deep Court",
        },
        new CardSpec {
            // Donor TESTCOURIER (proven live Dawn->StatTick shape) - only the target stat changes,
            // Wits(4) -> Health(2), everything else (DawnEffect trigger, generic StatTick mechanism) untouched.
            Id = "WYL16", DebugName = "Grandmother Vole", DonorId = "TESTCOURIER", SaveKey = "816", DeckCount = 500,
            Override = eff => {
                eff["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 2; // Health
            },
            Name = "Grandmother Vole", Description = "At Dawn, restore 1 Health.", TargetText = "Equip to Hero",
            FlavorText = "Her hands smell of dawnpetal, and her patience is older than the war.",
            FlavorTextAuthor = "~ Herbal of the Low Meadows",
        },
        new CardSpec {
            // Donor CON01 (Wyld Weed) - real shipped self-target Instant Item. Its own effect
            // (heal 2 Health for 1 Gold) becomes +1 Action Point for 2 Gold - same Instant
            // mechanism, just a different InstantStatsType (ActionPoints=12).
            Id = "WYL17", DebugName = "Marchers' Ration", DonorId = "CON01", SaveKey = "817", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["InstantStatsType"].AsInt = 12; // ActionPoints
                eff["InstantStatsChangeAmount"].AsInt = 1;
            },
            Name = "Marchers' Ration", Description = "+1 Action Point.", TargetText = "Play to Hero",
            FlavorText = "An army moves on bread. A kingdom survives on it.",
            FlavorTextAuthor = "~ Quartermaster's ledger",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL18", DebugName = "Secrets of the Hollow", DonorId = "TESTSC", SaveKey = "818", DeckCount = 500,
            Name = "Secrets of the Hollow", Description = "Steal 1 card from target player's hand.", TargetText = "Play to Creature",
            FlavorText = "What the Worm hears, its agents sell.",
            FlavorTextAuthor = "~ Ledger of the Hollow Market",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL19", DebugName = "The Hollow-Market Fence", DonorId = "TESTFENCE", SaveKey = "819", DeckCount = 500,
            Name = "The Hollow-Market Fence", Description = "Whenever you lose Prestige, gain a Consumable Item.", TargetText = "Equip to Hero",
            FlavorText = "No questions in the Hollow Market. Answers cost extra.",
            FlavorTextAuthor = "~ Ledger of the Hollow Market",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL20", DebugName = "The Stonesinger", DonorId = "TESTSTONE", SaveKey = "820", DeckCount = 500,
            Name = "The Stonesinger", Description = "After completing a Quest, gain 1 Spirit Stone.", TargetText = "Equip to Hero",
            FlavorText = "She hums, and the old stones answer in a language the Rot never learned.",
            FlavorTextAuthor = "~ Stonesinger's teaching",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale - matches v9 spec exactly (Dawn trigger,
            // reverted from Fable's "on escaping a peril" draft per the earlier spec patch).
            Id = "WYL21", DebugName = "The Vanished Courier", DonorId = "TESTCOURIER", SaveKey = "821", DeckCount = 500,
            Name = "The Vanished Courier", Description = "At Dawn, gain 1 Wits.", TargetText = "Equip to Hero",
            FlavorText = "They found his satchel. They never found him. Letters still arrive.",
            FlavorTextAuthor = "~ Account of the Vanished Courier",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL23", DebugName = "Warden of the Treeline", DonorId = "TESTWARDEN", SaveKey = "823", DeckCount = 500,
            Name = "Warden of the Treeline", Description = "On Kill, +1 Prestige.", TargetText = "Equip to Hero",
            FlavorText = "The treeline holds because someone stands on it.",
            FlavorTextAuthor = "~ Warden's proverb",
        },
        new CardSpec {
            // Exact proven encoding, cloned wholesale.
            Id = "WYL24", DebugName = "Withering Whisper", DonorId = "TESTWITHER", SaveKey = "824", DeckCount = 500,
            Name = "Withering Whisper", Description = "-1 Fight for next 2 turns.", TargetText = "Play to Creature",
            FlavorText = "One word in the right ear, and the sword grows heavy.",
            FlavorTextAuthor = "~ Whisper recorded at the Hollow",
        },
        new CardSpec {
            // Donor ITM16 (Battle Axe) - real shipped equip item, same flat-permanent-DiceBuff
            // shape already proven live via TESTBUCKLER. Only StatChange.StatsAmount (Fight
            // +1->+3) and Cost (Gold/1 -> Gain Rot/2, per the v9 "plain data, no custom code"
            // re-encoding) change.
            Id = "WYL25", DebugName = "Wormbone Dirk", DonorId = "ITM16", SaveKey = "825", DeckCount = 500,
            CostType = 2, CostStatsType = 7, CostValue = 2, // Gain/Rot/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 3;
            },
            Name = "Wormbone Dirk", Description = "+3 Fight while equipped. Gain 2 Rot.", TargetText = "Equip to Hero",
            FlavorText = "Old bone, new edge. It remembers being hungry.",
            FlavorTextAuthor = "~ Whisper recorded at the Hollow",
        },
    };

    public static Dictionary<string, string> LocEntries()
    {
        var d = new Dictionary<string, string>();
        foreach (var c in Cards)
        {
            d[$"CARD_{c.Id}_NAME"] = c.Name;
            d[$"CARD_{c.Id}_DESCRIPTION"] = c.Description;
            d[$"CARD_{c.Id}_TARGETTEXT"] = c.TargetText;
            d[$"CARD_{c.Id}_FLAVORTEXT"] = c.FlavorText;
            d[$"CARD_{c.Id}_FLAVORTEXTAUTHOR"] = c.FlavorTextAuthor;
        }
        return d;
    }

    // TheWyldBunch's hash, established in ArmelloModTool's setartistcredit/addartistcredit work
    // (GameDatabaseAssetId.GenerateHashCode("TheWyldBunch"), verified bit-exact against real
    // AdamDuncan/ArmelloArtTeam hashes). The ArtistAsset registry entry itself already exists
    // live (added once, reused by every card since).
    const int TheWyldBunchArtistId = -528812267;

    public static void BuildCardData(string gamedatabasePath, string outputPath)
    {
        var am = new AssetsManager();
        var bun = am.LoadBundleFile(gamedatabasePath);
        var afile = am.LoadAssetsFileFromBundle(bun, 0);

        AssetFileInfo? bundleInfo = null;
        var byName = new Dictionary<string, AssetFileInfo>();
        foreach (var info in afile.file.AssetInfos)
        {
            if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfo = info; continue; }
            if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
            var bf = am.GetBaseField(afile, info);
            if (bf.IsDummy) continue;
            var nm = bf["m_Name"];
            if (!nm.IsDummy) byName[nm.AsString] = info;
        }
        var bundleField = am.GetBaseField(afile, bundleInfo!);
        var containerArray = bundleField["m_Container"]["Array"];

        // Use CON08's own container entry as the template for path-string shape (same pattern
        // as every other build* command in this project).
        var con08Info = byName["CON08"];
        AssetTypeValueField? con08Entry = null;
        foreach (var e in containerArray.Children)
        {
            if (e["second"]["asset"]["m_PathID"].AsLong == con08Info.PathId) { con08Entry = e; break; }
        }

        var existingIds = new HashSet<long>();
        var existingSaveKeys = new HashSet<string>();
        foreach (var info in afile.file.AssetInfos)
        {
            existingIds.Add(info.PathId);
            if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
            var bf = am.GetBaseField(afile, info);
            var sgk = bf["SaveGameKey"];
            if (!sgk.IsDummy) existingSaveKeys.Add(sgk.AsString);
        }
        long nextId = 850000000001;
        long NextId() { while (existingIds.Contains(nextId)) nextId++; long id = nextId++; existingIds.Add(id); return id; }

        foreach (var spec in Cards)
        {
            if (byName.ContainsKey(spec.Id))
            {
                Console.WriteLine($"{spec.Id} already exists - skipping (not adding a duplicate).");
                continue;
            }
            if (existingSaveKeys.Contains(spec.SaveKey))
            {
                Console.WriteLine($"WARNING: SaveKey {spec.SaveKey} already in use - skipping {spec.Id}.");
                continue;
            }

            var donorInfo = byName[spec.DonorId];
            var donorField = am.GetBaseField(afile, donorInfo);
            var f = donorField.Clone();

            var eff0 = f["CardData"]["Effects"]["Array"].Children[0];
            spec.Override?.Invoke(eff0);

            if (spec.CostType.HasValue)
            {
                f["CardData"]["Cost"]["Type"].AsInt = spec.CostType.Value;
                f["CardData"]["Cost"]["StatsType"].AsInt = spec.CostStatsType!.Value;
                f["CardData"]["Cost"]["Value"].AsInt = spec.CostValue!.Value;
            }

            f["CardData"]["DeckCount"].AsInt = spec.DeckCount;
            f["m_Name"].AsString = spec.Id;
            f["CardData"]["AssetIdString"].AsString = spec.Id;
            f["CardData"]["DebugName"].AsString = spec.DebugName;
            f["SaveGameKey"].AsString = spec.SaveKey;
            f["_name"].AsString = $"CARD_{spec.Id}_NAME";
            f["Description"].AsString = $"CARD_{spec.Id}_DESCRIPTION";
            f["TargetText"].AsString = $"CARD_{spec.Id}_TARGETTEXT";
            f["_flavorText"].AsString = $"CARD_{spec.Id}_FLAVORTEXT";
            f["_flavorTextAuthor"].AsString = $"CARD_{spec.Id}_FLAVORTEXTAUTHOR";
            f["_statusFeedPlayedToCreature"].AsString = $"CARD_{spec.Id}_STATUSFEEDPLAYEDTOCREATURE";
            f["_statusFeedPlayedToTile"].AsString = $"CARD_{spec.Id}_STATUSFEEDPLAYEDTOTILE";
            f["_animationConfig"]["AtlasName"].AsString = $"Card_{spec.Id}";
            f["ArtistAssetId"]["_id"].AsInt = TheWyldBunchArtistId;

            long newId = NextId();
            var newInfo = AssetFileInfo.Create(afile.file, newId, con08Info.TypeId, con08Info.ScriptTypeIndex, null, false);
            newInfo.TypeIdOrIndex = con08Info.TypeIdOrIndex;
            newInfo.SetNewData(f);
            afile.file.Metadata.AddAssetInfo(newInfo);

            var newEntry = con08Entry!.Clone();
            newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{spec.Id.ToLowerInvariant()}.asset";
            newEntry["second"]["asset"]["m_PathID"].AsLong = newId;
            containerArray.Children.Add(newEntry);

            byName[spec.Id] = newInfo;
            Console.WriteLine($"Built {spec.Id} ({spec.DebugName}) - PathId={newId} SaveKey={spec.SaveKey} donor={spec.DonorId} DeckCount={spec.DeckCount}");
        }

        // Cry of the Banes (WYL11) mechanic rebuild, per v9 spec: ForceEndTurn -> StatusEffect
        // -1 Action Point on target's next turn, Cost Gold 4->3. Identity/loc/art/artist-credit/
        // DeckCount all untouched (already correct and already deployed) - only the effect
        // encoding and cost change. WYL11's own StatChanges list is empty (ForceEndTurn never
        // used it), so per the established "don't conditionally modify index 0, clone a real
        // populated entry and Add()" pattern, clone TESTWITHER's own StatChange entry rather
        // than trying to edit a nonexistent one.
        if (byName.TryGetValue("WYL11", out var wyl11Info))
        {
            var wyl11Field = am.GetBaseField(afile, wyl11Info);
            var wyl11Eff = wyl11Field["CardData"]["Effects"]["Array"].Children[0];
            wyl11Eff["_type"].AsString = "StatusEffect";
            wyl11Eff["StatusEffectConfig"]["_type"].AsString = "CharacterStats";

            var witherInfo = byName["TESTWITHER"];
            var witherField = am.GetBaseField(afile, witherInfo);
            var witherStatChange = witherField["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0].Clone();
            witherStatChange["StatsType"].AsInt = 12; // ActionPoints
            witherStatChange["StatsAmount"].AsInt = -1;
            wyl11Eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
            wyl11Eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Add(witherStatChange);

            var witherExpiry = witherField["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0].Clone();
            witherExpiry["Duration"].AsInt = 1; // "until end of target's next turn" - one turn, not TESTWITHER's two
            wyl11Eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();
            wyl11Eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Add(witherExpiry);

            wyl11Field["CardData"]["Cost"]["Value"].AsInt = 3;
            wyl11Info.SetNewData(wyl11Field);
            Console.WriteLine("Rebuilt WYL11 (Cry of the Banes): ForceEndTurn -> StatusEffect ActionPoints-1 (1 turn), Cost Gold 4->3");
        }
        else
        {
            Console.WriteLine("WARNING: WYL11 not found - Cry of the Banes mechanic NOT rebuilt.");
        }

        bundleInfo!.SetNewData(bundleField);
        bun.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afile.file);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        using (var writer = new AssetsFileWriter(outputPath))
        {
            bun.file.Write(writer);
        }
        Console.WriteLine($"Wrote {outputPath}. Total objects: {afile.file.AssetInfos.Count}");
    }
}
