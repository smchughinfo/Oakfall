using System.Linq;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

// Builds all 24 "Whispers of the Wyld" (v4) cards from a clean gamedatabase backup.
// Every donor card and every field touched was reverse-engineered from a real
// shipped card via dump_card_essentials.py - nothing here is guessed data,
// though some CardData-level targeting shapes (TargetType/CreatureTarget) are
// judgment calls when no real card demonstrates the exact type+target combo.
static class WyldCardBuilder
{
    public static void Build(AssetsManager am, AssetsFileInstance afile, AssetFileInfo bundleInfo,
        AssetTypeValueField bundleField, AssetTypeValueField containerArray,
        HashSet<long> existingIds, HashSet<string> existingSaveKeys)
    {
        long nextPathId = 800000000001;
        long NextId()
        {
            while (existingIds.Contains(nextPathId)) nextPathId++;
            long id = nextPathId++;
            existingIds.Add(id);
            return id;
        }

        string SaveKey(string k)
        {
            while (existingSaveKeys.Contains(k)) k = "X" + k;
            existingSaveKeys.Add(k);
            return k;
        }

        var donorInfo = new Dictionary<string, AssetFileInfo>();
        var donorField = new Dictionary<string, AssetTypeValueField>();
        string[] donorIds = { "MAG18", "CON01", "CON02", "CON08", "MAG12", "MAG06", "MAG17", "TRK46", "TRK11", "TRK15", "TRK32", "MAG21" };
        foreach (var info in afile.file.AssetInfos)
        {
            if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
            var bf = am.GetBaseField(afile, info);
            var nm = bf["m_Name"].AsString;
            if (donorIds.Contains(nm) && !donorField.ContainsKey(nm))
            {
                donorInfo[nm] = info;
                donorField[nm] = bf;
            }
        }
        foreach (var id in donorIds)
        {
            if (!donorField.ContainsKey(id)) throw new Exception($"Donor {id} not found");
        }

        AssetTypeValueField? con08ContainerEntry = null;
        long con08PathId = donorInfo["CON08"].PathId;
        foreach (var e in containerArray.Children)
        {
            if (e["second"]["asset"]["m_PathID"].AsLong == con08PathId) { con08ContainerEntry = e; break; }
        }
        int con08PreloadIndex = con08ContainerEntry!["second"]["preloadIndex"].AsInt;
        int con08PreloadSize = con08ContainerEntry["second"]["preloadSize"].AsInt;

        void RegisterNewCard(AssetTypeValueField newField, long pathId, string assetId)
        {
            var newInfo = AssetFileInfo.Create(afile.file, pathId, donorInfo["CON08"].TypeId, donorInfo["CON08"].ScriptTypeIndex, null, false);
            newInfo.TypeIdOrIndex = donorInfo["CON08"].TypeIdOrIndex;
            newInfo.SetNewData(newField);
            afile.file.Metadata.AddAssetInfo(newInfo);

            var newEntry = con08ContainerEntry.Clone();
            newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
            newEntry["second"]["asset"]["m_PathID"].AsLong = pathId;
            newEntry["second"]["preloadIndex"].AsInt = con08PreloadIndex;
            newEntry["second"]["preloadSize"].AsInt = con08PreloadSize;
            containerArray.Children.Add(newEntry);
        }

        void SetIdentity(AssetTypeValueField f, string assetId, string debugName, string saveKey, string atlasName)
        {
            f["m_Name"].AsString = assetId;
            f["CardData"]["AssetIdString"].AsString = assetId;
            f["CardData"]["DebugName"].AsString = debugName;
            f["SaveGameKey"].AsString = SaveKey(saveKey);
            f["_name"].AsString = $"CARD_{assetId}_NAME";
            f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
            f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
            f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
            f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";
            f["_statusFeedPlayedToCreature"].AsString = $"CARD_{assetId}_STATUSFEEDPLAYEDTOCREATURE";
            f["_statusFeedPlayedToTile"].AsString = $"CARD_{assetId}_STATUSFEEDPLAYEDTOTILE";
            f["_animationConfig"]["AtlasName"].AsString = atlasName;
        }

        void SetCost(AssetTypeValueField f, int type, int statsType, int value)
        {
            f["CardData"]["Cost"]["Type"].AsInt = type;
            f["CardData"]["Cost"]["StatsType"].AsInt = statsType;
            f["CardData"]["Cost"]["Value"].AsInt = value;
        }

        void KeepOnlyEffect(AssetTypeValueField f, int indexToKeep)
        {
            var arr = f["CardData"]["Effects"]["Array"];
            var keep = arr.Children[indexToKeep];
            arr.Children.Clear();
            arr.Children.Add(keep);
        }

        void ReplaceEffectWith(AssetTypeValueField f, int indexToReplace, AssetTypeValueField newEffect)
        {
            var arr = f["CardData"]["Effects"]["Array"];
            arr.Children[indexToReplace] = newEffect;
        }

        void SetSelfCastShape(AssetTypeValueField f)
        {
            // Convention established from MAG06 (Syphon) - a self-targeted, non-offensive spell.
            f["CardData"]["TargetType"].AsInt = 1;
            f["CardData"]["CreatureTarget"].AsInt = 2;
            f["CardData"]["TileTarget"].AsInt = 0;
            f["CardData"]["GrantsBountyOnKingsGuard"].AsInt = 0;
            f["CardData"]["BreaksStealth"].AsInt = 0;
            f["CardData"]["Action"].AsInt = 1;
        }

        void SetOtherCreatureShape(AssetTypeValueField f)
        {
            // Convention established from TRK11 (Grand Heist) - target exactly one other creature.
            f["CardData"]["TargetType"].AsInt = 1;
            f["CardData"]["CreatureTarget"].AsInt = 4;
            f["CardData"]["TileTarget"].AsInt = 0;
            f["CardData"]["Action"].AsInt = 1;
        }

        // ============================== ITEMS (8) ==============================

        { // 1. Dawnpetal Salve - CurePoison, self. Shape=CON01, effect=MAG18[0]... wait MAG18's CurePoison is Effects[1]
            var f = donorField["CON01"].Clone();
            var curePoisonEffect = donorField["MAG18"]["CardData"]["Effects"]["Array"].Children.Count > 1
                ? donorField["MAG18"]["CardData"]["Effects"]["Array"].Children[1].Clone()
                : donorField["MAG18"]["CardData"]["Effects"]["Array"].Children[0].Clone();
            ReplaceEffectWith(f, 0, curePoisonEffect);
            f["CardData"]["DeckCount"].AsInt = 4;
            SetCost(f, 1, 8, 1);
            SetIdentity(f, "WYL01", "Dawnpetal Salve", "801", "Card_WYL01");
            RegisterNewCard(f, NextId(), "WYL01");
        }

        { // 2. Wyldsap Draught - Instant +2 Health, self
            var f = donorField["CON01"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 4;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL02", "Wyldsap Draught", "802", "Card_WYL02");
            RegisterNewCard(f, NextId(), "WYL02");
        }

        { // 3. Rootwoven Charm - StatusEffect +1 Spirit, 2 turns, self
            var f = donorField["CON08"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 5;
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0]["Duration"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL03", "Rootwoven Charm", "803", "Card_WYL03");
            RegisterNewCard(f, NextId(), "WYL03");
        }

        { // 4. Heart of the Old Oak - Instant -2 Rot, permanent, self, rare
            var f = donorField["CON02"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 7;
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = -2;
            f["CardData"]["DeckCount"].AsInt = 1;
            SetCost(f, 1, 8, 4);
            SetIdentity(f, "WYL04", "Heart of the Old Oak", "804", "Card_MOC001"); // existing art bundle
            RegisterNewCard(f, NextId(), "WYL04");
        }

        { // 5. Bramble Mail - StatusEffect +1 Fight, 2 turns, self
            var f = donorField["CON08"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 1; // Fight
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0]["Duration"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL13", "Bramble Mail", "813", "Card_WYL13");
            RegisterNewCard(f, NextId(), "WYL13");
        }

        { // 6. Wayfinder's Bark-Map - StatusEffect +1 Wits, 2 turns, self
            var f = donorField["CON08"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 4; // Wits
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0]["Duration"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 8, 1);
            SetIdentity(f, "WYL14", "Wayfinder's Bark-Map", "814", "Card_WYL14");
            RegisterNewCard(f, NextId(), "WYL14");
        }

        { // 7. Wyldstone Cache - Instant +1 SpiritStones, self
            var f = donorField["CON01"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 9; // SpiritStones
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 1;
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL15", "Wyldstone Cache", "815", "Card_WYL15");
            RegisterNewCard(f, NextId(), "WYL15");
        }

        { // 8. Offering Bowl - Instant +2 Prestige, self, cost 5 Gold flat
            var f = donorField["CON01"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 10; // Prestige
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 1;
            SetCost(f, 1, 8, 5);
            SetIdentity(f, "WYL16", "Offering Bowl", "816", "Card_WYL16");
            RegisterNewCard(f, NextId(), "WYL16");
        }

        // ============================== SPELLS (8) ==============================

        { // 9. Wyldwind Passage - ForcedTeleport nearest Forest, AnyCreature
            var f = donorField["MAG12"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["ForcedTeleportTargetType"].AsInt = 0;
            eff["ForcedTeleportTileType"].AsInt = 3; // Forest
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 6, 3);
            SetIdentity(f, "WYL05", "Wyldwind Passage", "805", "Card_WYL05");
            RegisterNewCard(f, NextId(), "WYL05");
        }

        { // 10. Feast of Ruin - GrantHealthForEachBane +1, self
            var f = donorField["MAG06"].Clone();
            KeepOnlyEffect(f, 0);
            f["CardData"]["Effects"]["Array"].Children[0]["CardsToLose"].AsInt = 0;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 6, 2);
            SetIdentity(f, "WYL06", "Feast of Ruin", "806", "Card_WYL06");
            RegisterNewCard(f, NextId(), "WYL06");
        }

        { // 11. Whispers of the Worm - GrantTemporaryCards x2 RotSpell, self, Cost=Gain 1 Rot
            var f = donorField["MAG17"].Clone();
            KeepOnlyEffect(f, 1);
            f["CardData"]["Effects"]["Array"].Children[0]["GrantedCardCount"].AsInt = 2;
            f["CardData"]["Effects"]["Array"].Children[0]["GrantedCardCategory"].AsInt = 0; // RotSpell
            SetSelfCastShape(f);
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 2, 7, 1); // Gain 1 Rot
            SetIdentity(f, "WYL07", "Whispers of the Worm", "807", "Card_WYL07");
            RegisterNewCard(f, NextId(), "WYL07");
        }

        { // 12. Barkward - FortifySettlement (flat, no amount field exists on real cards)
            var f = donorField["TRK46"].Clone();
            f["CardData"]["Type"].AsInt = 3; // Spell
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 6, 2);
            SetIdentity(f, "WYL08", "Barkward", "808", "Card_WYL08");
            RegisterNewCard(f, NextId(), "WYL08");
        }

        { // 13. Mirefall - ForcedTeleport nearest Swamp, OtherCreature
            var f = donorField["MAG12"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["ForcedTeleportTargetType"].AsInt = 0;
            eff["ForcedTeleportTileType"].AsInt = 2; // Swamp
            f["CardData"]["CreatureTarget"].AsInt = 4; // other creature, not self/any
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 1, 6, 3);
            SetIdentity(f, "WYL17", "Mirefall", "817", "Card_WYL17");
            RegisterNewCard(f, NextId(), "WYL17");
        }

        { // 14. Withering Whisper - StatusEffect -1 Fight, 2 turns, OtherCreature
            var f = donorField["CON08"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 1; // Fight
            eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = -1;
            eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0]["Duration"].AsInt = 2;
            f["CardData"]["Type"].AsInt = 3; // Spell (donor is Item)
            SetOtherCreatureShape(f);
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 6, 2);
            SetIdentity(f, "WYL18", "Withering Whisper", "818", "Card_WYL18");
            RegisterNewCard(f, NextId(), "WYL18");
        }

        { // 15. Deepwood Reverie - GrantTemporaryCards x1 AnySpell, self, plain cost
            var f = donorField["MAG17"].Clone();
            KeepOnlyEffect(f, 1);
            f["CardData"]["Effects"]["Array"].Children[0]["GrantedCardCount"].AsInt = 1;
            f["CardData"]["Effects"]["Array"].Children[0]["GrantedCardCategory"].AsInt = 5; // AnySpell
            SetSelfCastShape(f);
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 6, 1);
            SetIdentity(f, "WYL19", "Deepwood Reverie", "819", "Card_WYL19");
            RegisterNewCard(f, NextId(), "WYL19");
        }

        { // 16. Roots Remember - ForcedTeleport nearest StoneCircle, self
            var f = donorField["MAG12"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["ForcedTeleportTargetType"].AsInt = 0;
            eff["ForcedTeleportTileType"].AsInt = 5; // StoneCircle
            SetSelfCastShape(f);
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 1, 6, 2);
            SetIdentity(f, "WYL20", "Roots Remember", "820", "Card_WYL20");
            RegisterNewCard(f, NextId(), "WYL20");
        }

        // ============================== TRICKERY (8) ==============================

        { // 17. Rotgold Tithe - StealStat Gold 3, OtherCreature
            var f = donorField["TRK11"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["InstantStatsType"].AsInt = 8;
            eff["InstantStatsChangeAmount"].AsInt = 3;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 8, 1);
            SetIdentity(f, "WYL09", "Rotgold Tithe", "809", "Card_WYL09");
            RegisterNewCard(f, NextId(), "WYL09");
        }

        { // 18. Creeping Malaise - StealStatFromAllPlayers Magic 1, self
            var f = donorField["TRK15"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 6;
            f["CardData"]["DeckCount"].AsInt = 1;
            SetCost(f, 1, 8, 3);
            SetIdentity(f, "WYL10", "Creeping Malaise", "810", "Card_WYL10");
            RegisterNewCard(f, NextId(), "WYL10");
        }

        { // 19. Cry of the Banes - ForceEndTurn, OtherCreature
            var f = donorField["TRK32"].Clone();
            KeepOnlyEffect(f, 1);
            SetOtherCreatureShape(f);
            f["CardData"]["DeckCount"].AsInt = 1;
            SetCost(f, 1, 8, 4);
            SetIdentity(f, "WYL11", "Cry of the Banes", "811", "Card_WYL11");
            RegisterNewCard(f, NextId(), "WYL11");
        }

        { // 20. Tangleroot Snare - ForcedRetreat, OtherCreature
            var f = donorField["MAG21"].Clone();
            KeepOnlyEffect(f, 1);
            f["CardData"]["Type"].AsInt = 4; // Trickery (donor is Spell)
            SetOtherCreatureShape(f);
            f["CardData"]["DeckCount"].AsInt = 4;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL12", "Tangleroot Snare", "812", "Card_WYL12");
            RegisterNewCard(f, NextId(), "WYL12");
        }

        { // 21. Secrets of the Hollow - StealStat Wits 1, OtherCreature
            var f = donorField["TRK11"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["InstantStatsType"].AsInt = 4; // Wits
            eff["InstantStatsChangeAmount"].AsInt = 1;
            f["CardData"]["DeckCount"].AsInt = 3;
            SetCost(f, 1, 8, 2);
            SetIdentity(f, "WYL21", "Secrets of the Hollow", "821", "Card_WYL21");
            RegisterNewCard(f, NextId(), "WYL21");
        }

        { // 22. Whispered Blame - StealStat Prestige 1, OtherCreature
            var f = donorField["TRK11"].Clone();
            var eff = f["CardData"]["Effects"]["Array"].Children[0];
            eff["InstantStatsType"].AsInt = 10; // Prestige
            eff["InstantStatsChangeAmount"].AsInt = 1;
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 1, 8, 3);
            SetIdentity(f, "WYL22", "Whispered Blame", "822", "Card_WYL22");
            RegisterNewCard(f, NextId(), "WYL22");
        }

        { // 23. Terror of the Treeline - ForcedTeleport nearest Plains, OtherCreature. Donor=TRK32 (Trickery ForcedTeleport)
            var f = donorField["TRK32"].Clone();
            KeepOnlyEffect(f, 0);
            f["CardData"]["Effects"]["Array"].Children[0]["ForcedTeleportTileType"].AsInt = 1; // Plains
            f["CardData"]["DeckCount"].AsInt = 2;
            SetCost(f, 1, 8, 3);
            SetIdentity(f, "WYL23", "Terror of the Treeline", "823", "Card_WYL23");
            RegisterNewCard(f, NextId(), "WYL23");
        }

        { // 24. Fingers of the Mire - StealStatFromAllPlayers Gold 2, self, rare
            var f = donorField["TRK15"].Clone();
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 8; // Gold
            f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 2;
            f["CardData"]["DeckCount"].AsInt = 1;
            SetCost(f, 1, 8, 4);
            SetIdentity(f, "WYL24", "Fingers of the Mire", "824", "Card_WYL24");
            RegisterNewCard(f, NextId(), "WYL24");
        }

        bundleInfo.SetNewData(bundleField);
    }
}
