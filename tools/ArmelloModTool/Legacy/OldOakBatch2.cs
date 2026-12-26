using AssetsTools.NET;
using AssetsTools.NET.Extra;

// Batch-builds the 20 remaining "Old Oak" expansion cards (the ones from
// static/old-oak-fell/cards.json's full 45-card spec that were never built
// into the live game - see [[project-armello-old-oak-batch-build]] memory
// and the 2026-09-02 session that found only 25/45 were actually live).
// Same pattern as OldOakBatch.cs (kept separate rather than appended to it -
// that file is the historical record of the first 25-card batch already
// deployed; this is its own auditable record for the second batch).
//
// Every donor below was found live via `findbyeffecttype`/`dumpcard`
// against the real gamedatabase.unity3d, not guessed - see each entry's own
// comment. All 20 needed effect types turned out to already have a real
// proven donor (either an actual shipped card, or a TEST* card built during
// the original 45-card mechanics audit) - none needed new custom code.
//
// Card ID assignment: WYL26-WYL45, in static/old-oak-fell/cards.json's own
// order (next free slots after WYL01-25).
static class OldOakBatch2
{
    public class CardSpec
    {
        public string Id = "";
        public string DebugName = "";
        public string DonorId = "";
        public string SaveKey = "";
        public int DeckCount;               // testing-phase value (500, matching batch 1's own convention) - not the real ship count (see cards.json / stack_deck.py's DEFAULT_DECK_COUNTS, updated separately)
        public int? CostType, CostStatsType, CostValue;
        public int? CardTypeOverride;        // null = leave donor's CardData.Type untouched
        public Action<AssetTypeValueField>? Override;
        public string Name = "", Description = "", TargetText = "", FlavorText = "", FlavorTextAuthor = "";
    }

    // CreatureStatsType (from OldOakBatch.cs's own recovered enum, unchanged):
    // Fight=1 Health=2 Body=3 Wits=4 Spirit=5 Magic=6 Rot=7 Gold=8 SpiritStones=9
    // Prestige=10 RefillActionPoints=11 ActionPoints=12
    // TileType (recovered this batch via `dumpenum TileType` against the
    // real Assembly-CSharp interop DLL - Il2CppInterop regenerates real
    // managed enums from IL2CPP metadata): Plains=1 Swamp=2 Forest=3
    // Mountains=4 StoneCircle=5 Settlement=6 Dungeon=7
    // ForcedTeleportTargetType (same technique): Nearest=0 Furthest=1

    public static readonly List<CardSpec> Cards = new()
    {
        new CardSpec {
            // Donor ITM16 (Battle Axe) - same permanent Fight-dice-buff shape
            // already proven live via WYL25 Wormbone Dirk. Only Cost changes
            // (donor's own Fight+1/Gold-1 already matches this card exactly).
            // Spec's targetText said "Play to Hero" despite itemSubtype
            // Equippable (inconsistent with every other Equippable in the
            // spec, which all say "Equip to Hero") - treated as a spec typo
            // and corrected to match the other 8 Equippables.
            Id = "WYL26", DebugName = "Bramble Mail", DonorId = "ITM16", SaveKey = "826", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 1; // Fight
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Bramble Mail", Description = "+1 Fight while equipped.", TargetText = "Equip to Hero",
            FlavorText = "It bites the wearer once, so it remembers whom to guard.",
            FlavorTextAuthor = "~ Smith-song of the Thornworks",
        },
        new CardSpec {
            // Donor MAG01 (Haste) - real self-target temporary-StatusEffect
            // Spell shape (already proven live via WYL15 Deepwood Reverie's
            // reuse of this same donor for its TARGETING shape). Its own
            // StatChange/Expiry structure is reused as-is (CharacterStats,
            // Expiry Type=2/Duration=2 already means "next 2 turns" exactly -
            // no override needed there), only StatsType changes
            // (RefillActionPoints -> Wits) and Cost/CardData.Type are
            // overridden to match this card being an Item, not a Spell.
            Id = "WYL27", DebugName = "Wayfinder's Bark-Map", DonorId = "MAG01", SaveKey = "827", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 1, // Gold/1
            CardTypeOverride = 1, // Item (donor MAG01 is Type=3/Spell)
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 4; // Wits
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Wayfinder's Bark-Map", Description = "+1 Wits for next 2 turns.", TargetText = "Play to Hero",
            FlavorText = "The roads move now. Buy the map that moves with them.",
            FlavorTextAuthor = "~ Deepwood charm-seller",
        },
        new CardSpec {
            // Donor CON01 (Wyld Weed) - real shipped self-target Instant Item,
            // same shape already proven via WYL17 Marchers' Ration.
            Id = "WYL28", DebugName = "Wyldstone Cache", DonorId = "CON01", SaveKey = "828", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["InstantStatsType"].AsInt = 9; // SpiritStones
                eff["InstantStatsChangeAmount"].AsInt = 1;
            },
            Name = "Wyldstone Cache", Description = "+1 Spirit Stone.", TargetText = "Play to Hero",
            FlavorText = "The stones sing loudest where the Oak fell.",
            FlavorTextAuthor = "~ Pilgrim's field-notes",
        },
        new CardSpec {
            Id = "WYL29", DebugName = "Offering Bowl", DonorId = "CON01", SaveKey = "829", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 5, // Gold/5
            Override = eff => {
                eff["InstantStatsType"].AsInt = 10; // Prestige
                eff["InstantStatsChangeAmount"].AsInt = 2;
            },
            Name = "Offering Bowl", Description = "+2 Prestige.", TargetText = "Play to Hero",
            FlavorText = "Every coin she owned went into the bowl. The village ate that winter, and the songs still name her.",
            FlavorTextAuthor = "~ Songs of the First Forest",
        },
        new CardSpec {
            // Donor WYL05 (Wyldwind Passage) - our OWN already-live card,
            // exact real ForcedTeleport/Play-to-Creature shape (Cost Magic/3
            // already matches this card too). Only the destination tile type
            // changes (Forest -> Swamp).
            Id = "WYL30", DebugName = "Mirefall", DonorId = "WYL05", SaveKey = "830", DeckCount = 500,
            CostType = 1, CostStatsType = 6, CostValue = 3, // Magic/3
            Override = eff => {
                eff["ForcedTeleportTargetType"].AsInt = 0; // Nearest
                eff["ForcedTeleportTileType"].AsInt = 2; // Swamp
            },
            Name = "Mirefall", Description = "Teleport target Creature to the nearest Swamp tile.", TargetText = "Play to Creature",
            FlavorText = "The mire is patient. The mire is closer than you think.",
            FlavorTextAuthor = "~ Creed of the Blighted",
        },
        new CardSpec {
            // Donor MAG01 (Haste) again - reused for its self-target Spell
            // TARGETING shape only (TargetType/CreatureTarget/Action), same
            // technique as WYL15 Deepwood Reverie. The effect itself is
            // completely replaced with ForcedTeleport (real mechanism,
            // confirmed via WYL05/MAG12/TRK32 - see TileType enum comment
            // above), clearing the donor's own StatusEffectConfig/StatChanges/
            // ExpiryConditions the same way WYL11's rebuild (OldOakBatch.cs)
            // cleared TESTWITHER's leftover fields when switching effect type.
            Id = "WYL31", DebugName = "Roots Remember", DonorId = "MAG01", SaveKey = "831", DeckCount = 500,
            CostType = 1, CostStatsType = 6, CostValue = 2, // Magic/2
            Override = eff => {
                eff["_type"].AsString = "ForcedTeleport";
                eff["ForcedTeleportTargetType"].AsInt = 0; // Nearest
                eff["ForcedTeleportTileType"].AsInt = 5; // StoneCircle
                eff["StatusEffectConfig"]["_type"].AsString = "";
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
                eff["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();
            },
            Name = "Roots Remember", Description = "Teleport to the nearest Stone Circle.", TargetText = "Play to Hero",
            FlavorText = "Every circle of stones was a seed, once. The roots still know the way home.",
            FlavorTextAuthor = "~ Stonesinger's teaching",
        },
        new CardSpec {
            // Donor TESTRT (Test: Rout) - proven test card from the original
            // mechanics audit, cloned wholesale (Rout has no extra params).
            Id = "WYL32", DebugName = "Terror of the Treeline", DonorId = "TESTRT", SaveKey = "832", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 3, // Gold/3
            Name = "Terror of the Treeline", Description = "Drive target Creature off its tile. No effect on a Creature in combat.", TargetText = "Play to Creature",
            FlavorText = "No shame in running from the Wyldwood. The shame is thinking you chose to.",
            FlavorTextAuthor = "~ Traveller's warning",
        },
        new CardSpec {
            // Donor TESTSI (Test: StealEquippedItems) - proven test card;
            // its own CardsToLose=5 default becomes 1 per this card's spec
            // ("Steal 1 equipped Item").
            Id = "WYL33", DebugName = "Fingers of the Mire", DonorId = "TESTSI", SaveKey = "833", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 4, // Gold/4
            Override = eff => { eff["CardsToLose"].AsInt = 1; },
            Name = "Fingers of the Mire", Description = "Steal 1 equipped Item from target player.", TargetText = "Play to Creature",
            FlavorText = "The bog returns nothing. Polly, however, offers a finder's fee.",
            FlavorTextAuthor = "~ Polly the Trickster",
        },
        new CardSpec {
            // Donor TESTLF (Test: LoseEquippedFollowers) - proven test card;
            // CardsToLose 5 -> 1 ("loses 1 equipped Follower").
            Id = "WYL34", DebugName = "Fled at First Howl", DonorId = "TESTLF", SaveKey = "834", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 3, // Gold/3
            Override = eff => { eff["CardsToLose"].AsInt = 1; },
            Name = "Fled at First Howl", Description = "Target loses 1 equipped Follower.", TargetText = "Play to Creature",
            FlavorText = "Loyalty is a fair-weather coin, and the weather has turned.",
            FlavorTextAuthor = "~ Night-watch saying",
        },
        new CardSpec {
            // Donor ITM19 (Royal Banner) - real shipped equip item, the
            // clean single-effect CharacterStats/permanent-Expiry shape
            // (unlike ITM16's DiceBuff config, which real cards only ever
            // use for Fight - see dumpenum/dumpcard sampling this session
            // across ITM01-30). Used for every permanent non-Fight stat
            // bonus item below. Royal Banner is itself Type=2/Cost Gold-0
            // (a special zero-cost reward item, unlike our normal
            // purchasable gear) - CardTypeOverride=1 puts these back on the
            // same Type value as every other purchasable Item in this batch
            // (ITM16/CON01-derived cards) rather than silently inheriting
            // Royal Banner's own special-item category.
            Id = "WYL35", DebugName = "Heartwood Buckler", DonorId = "ITM19", SaveKey = "835", DeckCount = 500,
            CardTypeOverride = 1,
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 3; // Body
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Heartwood Buckler", Description = "+1 Body while equipped.", TargetText = "Equip to Hero",
            FlavorText = "Cut from a branch that fell before you were born, and it will outlast your grandchildren.",
            FlavorTextAuthor = "~ Smith-song of the Thornworks",
        },
        new CardSpec {
            Id = "WYL36", DebugName = "Fallen Oak Aegis", DonorId = "ITM19", SaveKey = "836", DeckCount = 500,
            CardTypeOverride = 1, // see WYL35's comment on why
            CostType = 1, CostStatsType = 8, CostValue = 4, // Gold/4
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 3; // Body
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 2;
            },
            Name = "Fallen Oak Aegis", Description = "+2 Body while equipped.", TargetText = "Equip to Hero",
            FlavorText = "The wardens gave the trunk to no one. The trunk, it seems, disagreed.",
            FlavorTextAuthor = "~ Songs of the First Forest",
        },
        new CardSpec {
            Id = "WYL37", DebugName = "Circlet of the New Canopy", DonorId = "ITM19", SaveKey = "837", DeckCount = 500,
            CardTypeOverride = 1, // see WYL35's comment on why
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 6; // Magic
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Circlet of the New Canopy", Description = "+1 Magic while equipped.", TargetText = "Equip to Hero",
            FlavorText = "Green wood, still growing. It drinks the light, and shares.",
            FlavorTextAuthor = "~ Dreambook of the Deep Court",
        },
        new CardSpec {
            Id = "WYL38", DebugName = "Wyldheart Talisman", DonorId = "ITM19", SaveKey = "838", DeckCount = 500,
            CardTypeOverride = 1, // see WYL35's comment on why
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 2; // Health
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Wyldheart Talisman", Description = "+1 Health while equipped.", TargetText = "Equip to Hero",
            FlavorText = "A seed in amber. It beats, if you listen.",
            FlavorTextAuthor = "~ Pilgrim's field-notes",
        },
        new CardSpec {
            // Donor ITM16 (Battle Axe) - Fight bonus, same as Bramble Mail,
            // but with a Gain/Rot cost (same Cost re-encoding pattern as
            // WYL25 Wormbone Dirk).
            Id = "WYL39", DebugName = "Blightbrand", DonorId = "ITM16", SaveKey = "839", DeckCount = 500,
            CostType = 2, CostStatsType = 7, CostValue = 1, // Gain/Rot/1
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 1; // Fight
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 2;
            },
            Name = "Blightbrand", Description = "+2 Fight while equipped. Gain 1 Rot.", TargetText = "Equip to Hero",
            FlavorText = "It asks nothing at the counter. It collects at the door.",
            FlavorTextAuthor = "~ Warnings of the Wyld Guardians",
        },
        new CardSpec {
            Id = "WYL40", DebugName = "Lantern of the Old Roads", DonorId = "ITM19", SaveKey = "840", DeckCount = 500,
            CardTypeOverride = 1, // see WYL35's comment on why
            CostType = 1, CostStatsType = 8, CostValue = 1, // Gold/1
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 4; // Wits
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = 1;
            },
            Name = "Lantern of the Old Roads", Description = "+1 Wits while equipped.", TargetText = "Equip to Hero",
            FlavorText = "Light enough to read a map. Dim enough that the roads don't notice you reading.",
            FlavorTextAuthor = "~ Wayhouse keeper's advice",
        },
        new CardSpec {
            Id = "WYL41", DebugName = "Sprig of the First Forest", DonorId = "ITM19", SaveKey = "841", DeckCount = 500,
            CardTypeOverride = 1, // see WYL35's comment on why
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 7; // Rot
                eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsAmount"].AsInt = -1;
            },
            Name = "Sprig of the First Forest", Description = "-1 Rot while equipped.", TargetText = "Equip to Hero",
            FlavorText = "Pin it over the heart. The old green argues with the dark on your behalf.",
            FlavorTextAuthor = "~ Songs of the First Forest",
        },
        new CardSpec {
            Id = "WYL42", DebugName = "Hollowash Tincture", DonorId = "CON01", SaveKey = "842", DeckCount = 500,
            CostType = 2, CostStatsType = 7, CostValue = 1, // Gain/Rot/1
            Override = eff => {
                eff["InstantStatsType"].AsInt = 2; // Health
                eff["InstantStatsChangeAmount"].AsInt = 3;
            },
            Name = "Hollowash Tincture", Description = "+3 Health. Gain 1 Rot.", TargetText = "Play to Hero",
            FlavorText = "It cures what ails you. It is also, itself, what will ail you.",
            FlavorTextAuthor = "~ Warnings of the Wyld Guardians",
        },
        new CardSpec {
            Id = "WYL43", DebugName = "Stonesung Draught", DonorId = "CON01", SaveKey = "843", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 2, // Gold/2
            Override = eff => {
                eff["InstantStatsType"].AsInt = 6; // Magic
                eff["InstantStatsChangeAmount"].AsInt = 2;
            },
            Name = "Stonesung Draught", Description = "+2 Magic.", TargetText = "Play to Hero",
            FlavorText = "Water that slept a year in a singing stone's shadow.",
            FlavorTextAuthor = "~ Stonesinger's teaching",
        },
        new CardSpec {
            Id = "WYL44", DebugName = "Emberwine", DonorId = "CON01", SaveKey = "844", DeckCount = 500,
            CostType = 1, CostStatsType = 8, CostValue = 3, // Gold/3
            Override = eff => {
                eff["InstantStatsType"].AsInt = 5; // Spirit
                eff["InstantStatsChangeAmount"].AsInt = 1;
            },
            Name = "Emberwine", Description = "+1 Spirit.", TargetText = "Play to Hero",
            FlavorText = "Bottled the night the walls held. Uncork it when yours are about to.",
            FlavorTextAuthor = "~ Chronicle of the Siege of Brackenmoor",
        },
        new CardSpec {
            // Donor TESTCOURIER (proven live Dawn->StatTick shape, same
            // donor already used for WYL16 Grandmother Vole and WYL21 The
            // Vanished Courier) - only the target stat changes, Wits(4) ->
            // Gold(8), amount already matches (+1). Cost Gold/0 already
            // matches the donor's own default - no Cost override needed.
            Id = "WYL45", DebugName = "The Charm-Seller", DonorId = "TESTCOURIER", SaveKey = "845", DeckCount = 500,
            Override = eff => {
                eff["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 8; // Gold
            },
            Name = "The Charm-Seller", Description = "At Dawn, gain 1 Gold.", TargetText = "Equip to Hero",
            FlavorText = "Every charm is genuine. The prices, less so.",
            FlavorTextAuthor = "~ Deepwood market talk",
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

    // Same TheWyldBunch artist id as batch 1 (OldOakBatch.cs) - the registry
    // entry already exists live, reused by every card since.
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
        long nextId = 850000000101; // batch 1 (OldOakBatch.cs) starts at ...001 - offset by 100 so the two batches never collide even if run against the same base file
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
            if (spec.CardTypeOverride.HasValue)
            {
                f["CardData"]["Type"].AsInt = spec.CardTypeOverride.Value;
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
            // Real bug found live 2026-09-02: our replacement art (see
            // build_card_texture.py) is ALWAYS the full 32-frame animated
            // flipbook sheet, regardless of donor - but a donor whose OWN
            // real card is non-animated (confirmed: ITM19 Royal Banner has
            // _isAnimated=0) clones that false value wholesale, and the
            // engine then reads our sheet as if it were a single static
            // frame - producing a scrambled/wrong-looking result (visually
            // indistinguishable from a totally different card's art,
            // confirmed via live screenshot: 6 cards cloned from ITM19 all
            // showed the identical wrong image, while 2 cards cloned from
            // ITM16 - which has _isAnimated=1 - showed correct art). Force
            // true unconditionally for every card here, since our art is
            // always built in the animated-sheet shape.
            f["_isAnimated"].AsBool = true;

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

        // WYL04 (Heart of the Old Oak) fix, found while building this batch's
        // art: unlike every other live card, its AtlasName was still
        // "Card_MOC001" (a generic placeholder, the same one TESTRT/TESTSI/
        // TESTLF use) - never actually registered with its own real art at
        // all, not merely stale. Confirmed via dumpcard against the live
        // gamedatabase.unity3d before this fix. Correcting it here since
        // this card also needs a fresh atlas-bundle/resource-manager
        // registration (same as the 20 new cards above, not a simple file
        // overwrite) - see addatlasresourcebundlebatch/addresourcemanagerentrybatch
        // calls, which include "Card_WYL04~2048x1536" alongside WYL26-45.
        if (byName.TryGetValue("WYL04", out var wyl04Info))
        {
            var wyl04Field = am.GetBaseField(afile, wyl04Info);
            wyl04Field["_animationConfig"]["AtlasName"].AsString = "Card_WYL04";
            wyl04Info.SetNewData(wyl04Field);
            Console.WriteLine("Fixed WYL04 (Heart of the Old Oak): AtlasName Card_MOC001 -> Card_WYL04");
        }
        else
        {
            Console.WriteLine("WARNING: WYL04 not found - AtlasName fix NOT applied.");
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
