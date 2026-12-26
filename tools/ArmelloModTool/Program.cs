using System.Linq;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;

string bundlePath = Environment.GetEnvironmentVariable("ARMELLO_DATA_DIR") is string dd ? dd + "/StreamingAssets/ResourceBundles/gamedatabase.unity3d.original-backup" : "";

if (args.Length > 0 && args[0] == "findname")
{
    // args: findname <bundlePath> <substring>
    // Read-only diagnostic. Lists every MonoBehaviour/Texture2D m_Name
    // containing the given substring (case-insensitive) - for working out
    // the real per-card object naming convention inside a large bundle
    // like cards.unity3d before writing a batch command against it.
    string bpathFn = args[1];
    string subFn = args[2];
    var amFn = new AssetsManager();
    var bunFn = amFn.LoadBundleFile(bpathFn);
    var afileFn = amFn.LoadAssetsFileFromBundle(bunFn, 0);
    int countFn = 0;
    foreach (var info in afileFn.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour && info.TypeId != (int)AssetClassID.Texture2D) continue;
        var bfFn = amFn.GetBaseField(afileFn, info);
        var nmFn = bfFn["m_Name"].AsString;
        if (string.IsNullOrEmpty(nmFn)) continue;
        if (!nmFn.Contains(subFn, StringComparison.OrdinalIgnoreCase)) continue;
        Console.WriteLine($"  PathId={info.PathId} Type={(AssetClassID)info.TypeId} name={nmFn}");
        countFn++;
    }
    Console.WriteLine($"{countFn} match(es).");
    return;
}

if (args.Length > 3)
{
    switch (args[0])
    {
        case "packmod": ModPack.Pack(args[1], args[2], args[3], args.Length > 4 ? args[4] : null); return;
        case "applymod": ModPack.Apply(args[1], args[2], args[3]); return;
        case "packtext": ModPack.PackText(args[1], args[2], args[3]); return;
        case "applytext": ModPack.ApplyText(args[1], args[2], args[3]); return;
    }
}

if (args.Length > 0 && args[0] == "listassetinfos")
{
    // args: listassetinfos <assetsFilePath> <outputCsvPath>
    // Read-only diagnostic. Dumps every top-level object in a plain
    // SerializedFile (resources.assets, not a bundle) as
    // PathId,TypeId,m_Name(if resolvable),ByteSize - for diffing two
    // versions of the same file to see which objects changed size/offset
    // after an edit that was only supposed to touch one TextAsset.
    string pathLa = args[1];
    string outLa = args[2];
    var amLa = new AssetsManager();
    amLa.LoadClassPackage(ToolPaths.ClassPackage);
    var afileLa = amLa.LoadAssetsFile(pathLa, true);
    amLa.LoadClassDatabaseFromPackage(afileLa.file.Metadata.UnityVersion);

    using var swLa = new StreamWriter(outLa);
    swLa.WriteLine("PathId,TypeId,Name,ByteSize");
    foreach (var info in afileLa.file.AssetInfos)
    {
        string nameLa = "";
        try
        {
            var bfLa = amLa.GetBaseField(afileLa, info);
            nameLa = bfLa["m_Name"].AsString;
        }
        catch { }
        swLa.WriteLine($"{info.PathId},{info.TypeId},{nameLa},{info.ByteSize}");
    }
    Console.WriteLine($"Wrote {outLa}");
    return;
}

if (args.Length > 0 && args[0] == "checkcard")
{
    // args: checkcard <assetId> - sanity check that we can load+read a real card
    var am = new AssetsManager();
    var bun = am.LoadBundleFile(bundlePath);
    var afile = am.LoadAssetsFileFromBundle(bun, 0);
    foreach (var info in afile.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = am.GetBaseField(afile, info);
        if (bf["m_Name"].AsString != args[1]) continue;
        Console.WriteLine($"Found {args[1]}: DebugName={bf["CardData"]["DebugName"].AsString} Type={bf["CardData"]["Type"].AsInt}");
        return;
    }
    Console.WriteLine("not found");
    return;
}

if (args.Length > 0 && args[0] == "buildwyld")
{
    // args: buildwyld <sourceGamedatabasePath> <outputPath>
    string srcPath = args[1];
    string outPathW = args[2];

    var amW = new AssetsManager();
    var bunW = amW.LoadBundleFile(srcPath);
    var afileW = amW.LoadAssetsFileFromBundle(bunW, 0);

    AssetFileInfo? bundleInfoW = null;
    foreach (var info in afileW.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoW = info; break; }
    }
    var bundleFieldW = amW.GetBaseField(afileW, bundleInfoW!);
    var containerArrayW = bundleFieldW["m_Container"]["Array"];

    var existingIdsW = new HashSet<long>();
    var existingSaveKeysW = new HashSet<string>();
    foreach (var info in afileW.file.AssetInfos)
    {
        existingIdsW.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amW.GetBaseField(afileW, info);
        var sgk = bf["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysW.Add(sgk.AsString);
    }

    WyldCardBuilder.Build(amW, afileW, bundleInfoW!, bundleFieldW, containerArrayW, existingIdsW, existingSaveKeysW);

    bunW.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileW.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathW)!);
    using (var writer = new AssetsFileWriter(outPathW))
    {
        bunW.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathW}. Total objects: {afileW.file.AssetInfos.Count}");
    return;
}

if (args.Length > 0 && args[0] == "buildart")
{
    // args: buildart <donorCardId> <sheetPngPath> <newCardId> <outputBundlePath>
    CardArtBuilder.Build(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length > 0 && args[0] == "wyldloc")
{
    // args: wyldloc <sourceResourcesPath> <outputPath>
    RenameCard.AppendLocEntries(args[1], args[2], WyldLocData.NewEntries);
    return;
}

if (args.Length > 0 && args[0] == "testloc")
{
    // args: testloc <sourceResourcesPath> <outputPath>
    var entries = new Dictionary<string, string>
    {
        ["CARD_CUSTOMTEST_NAME"] = "Custom Dispatch Test",
        ["CARD_CUSTOMTEST_DESCRIPTION"] = "Test card: +50 Gold via injected dispatch.",
        ["CARD_CUSTOMTEST_TARGETTEXT"] = "Play to Hero",
        ["CARD_CUSTOMTEST_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_CUSTOMTEST_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTSC_NAME"] = "Test: StealCards",
        ["CARD_TESTSC_DESCRIPTION"] = "Test card: steal 1 card from target player.",
        ["CARD_TESTSC_TARGETTEXT"] = "Play to Creature",
        ["CARD_TESTSC_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTSC_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTLF_NAME"] = "Test: LoseEquippedFollowers",
        ["CARD_TESTLF_DESCRIPTION"] = "Test card: target loses equipped Follower(s).",
        ["CARD_TESTLF_TARGETTEXT"] = "Play to Creature",
        ["CARD_TESTLF_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTLF_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTSI_NAME"] = "Test: StealEquippedItems",
        ["CARD_TESTSI_DESCRIPTION"] = "Test card: steal target's equipped Item(s).",
        ["CARD_TESTSI_TARGETTEXT"] = "Play to Creature",
        ["CARD_TESTSI_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTSI_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTRT_NAME"] = "Test: Rout",
        ["CARD_TESTRT_DESCRIPTION"] = "Test card: force target to retreat from combat.",
        ["CARD_TESTRT_TARGETTEXT"] = "Play to Creature",
        ["CARD_TESTRT_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTRT_FLAVORTEXTAUTHOR"] = "~ Claude",
    };
    RenameCard.AppendLocEntries(args[1], args[2], entries);
    return;
}

if (args.Length > 0 && args[0] == "equiptestloc")
{
    // args: equiptestloc <sourceResourcesPath> <outputPath>
    var entries = new Dictionary<string, string>
    {
        ["CARD_TESTFOL_NAME"] = "Test: Follower Flood",
        ["CARD_TESTFOL_DESCRIPTION"] = "Test card: clone of a real Follower, flooded into the deck to test equip-targeting cards.",
        ["CARD_TESTFOL_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTFOL_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTFOL_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTITM_NAME"] = "Test: Item Flood",
        ["CARD_TESTITM_DESCRIPTION"] = "Test card: clone of a real Item, flooded into the deck to test equip-targeting cards.",
        ["CARD_TESTITM_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTITM_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTITM_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTCOIN_NAME"] = "Test: Follower Passive (Coin Master clone)",
        ["CARD_TESTCOIN_DESCRIPTION"] = "Test card: exact clone of Coin Master's passive (converts excess Action Points into +2 Gold each turn).",
        ["CARD_TESTCOIN_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTCOIN_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTCOIN_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTSTONE_NAME"] = "Test: Follower Passive (QuestCompleted->SpiritStones)",
        ["CARD_TESTSTONE_DESCRIPTION"] = "Test card: gain 1 Spirit Stone on completing a Quest.",
        ["CARD_TESTSTONE_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTSTONE_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTSTONE_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTCHARM_NAME"] = "Test: Follower Passive (SettlementGoldBoost)",
        ["CARD_TESTCHARM_DESCRIPTION"] = "Test card: +1 Gold from Settlement income.",
        ["CARD_TESTCHARM_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTCHARM_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTCHARM_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTFENCE_NAME"] = "Test: Follower Passive (OnLosePrestige->GrantCard)",
        ["CARD_TESTFENCE_DESCRIPTION"] = "Test card: gain a Consumable Item when you lose Prestige.",
        ["CARD_TESTFENCE_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTFENCE_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTFENCE_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTPRESTIGE_NAME"] = "Test: Spend Prestige Trigger",
        ["CARD_TESTPRESTIGE_DESCRIPTION"] = "Test card: costs 1 Prestige, grants +1 Gold. Play on demand to trigger Prestige-loss passives.",
        ["CARD_TESTPRESTIGE_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTPRESTIGE_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTPRESTIGE_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTCOURIER_NAME"] = "Test: Follower Passive (NeverRetreat)",
        ["CARD_TESTCOURIER_DESCRIPTION"] = "Test card: cannot be forced to retreat.",
        ["CARD_TESTCOURIER_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTCOURIER_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTCOURIER_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTWARDEN_NAME"] = "Test: Follower Passive (KilledCombatOpponent->Prestige)",
        ["CARD_TESTWARDEN_DESCRIPTION"] = "Test card: +1 Prestige on killing a combat opponent.",
        ["CARD_TESTWARDEN_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTWARDEN_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTWARDEN_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTCREED_NAME"] = "Test: Follower Passive (CombatWoundInflicted->StealHealth)",
        ["CARD_TESTCREED_DESCRIPTION"] = "Test card: steal 1 Health when you inflict a combat wound.",
        ["CARD_TESTCREED_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTCREED_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTCREED_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_WORMBONE_NAME"] = "Test: Wormbone Dirk (Tier-2 equip)",
        ["CARD_WORMBONE_DESCRIPTION"] = "Test card: +1 Fight while equipped (borrowed shape) and +1 Rot on equip, via custom equip-triggered dispatch.",
        ["CARD_WORMBONE_TARGETTEXT"] = "Equip to Hero",
        ["CARD_WORMBONE_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_WORMBONE_FLAVORTEXTAUTHOR"] = "~ Claude",

        ["CARD_TESTFENNICK_NAME"] = "Test: Follower Passive (PoisonImmunity)",
        ["CARD_TESTFENNICK_DESCRIPTION"] = "Test card: cannot be Poisoned.",
        ["CARD_TESTFENNICK_TARGETTEXT"] = "Play to Hero",
        ["CARD_TESTFENNICK_FLAVORTEXT"] = "Testing, testing.",
        ["CARD_TESTFENNICK_FLAVORTEXTAUTHOR"] = "~ Claude",
    };
    RenameCard.AppendLocEntries(args[1], args[2], entries);
    return;
}

if (args.Length > 0 && args[0] == "buildcustomtest")
{
    // args: buildcustomtest <sourceGamedatabasePath> <outputPath>
    // Adds ONE test card on top of whatever's already in the source file,
    // using CardEffectType.DEBUGSpawnKingsGuard as the custom-dispatch trigger.
    string srcPath = args[1];
    string outPathT = args[2];

    var amT = new AssetsManager();
    var bunT = amT.LoadBundleFile(srcPath);
    var afileT = amT.LoadAssetsFileFromBundle(bunT, 0);

    AssetFileInfo? bundleInfoT = null;
    AssetFileInfo? con08InfoT = null;
    foreach (var info in afileT.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoT = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amT.GetBaseField(afileT, info);
            if (bf0["m_Name"].AsString == "CON08") con08InfoT = info;
        }
    }
    var bundleFieldT = amT.GetBaseField(afileT, bundleInfoT!);
    var containerArrayT = bundleFieldT["m_Container"]["Array"];

    AssetTypeValueField? con08EntryT = null;
    foreach (var e in containerArrayT.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == con08InfoT!.PathId) { con08EntryT = e; break; }
    }

    var existingIdsT = new HashSet<long>();
    var existingSaveKeysT = new HashSet<string>();
    foreach (var info in afileT.file.AssetInfos)
    {
        existingIdsT.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amT.GetBaseField(afileT, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysT.Add(sgk.AsString);
    }

    var srcFieldT = amT.GetBaseField(afileT, con08InfoT!);
    var newFieldT = srcFieldT.Clone();

    // Custom effect: DEBUGSpawnKingsGuard, forwarded (by the plugin) to the
    // game's own real InstantEffect handler. Fields below match what a normal
    // Instant effect needs: +50 Gold, an extreme value so it's unmistakable.
    newFieldT["CardData"]["Effects"]["Array"].Children[0]["_type"].AsString = "DEBUGSpawnKingsGuard";
    newFieldT["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 8; // Gold
    newFieldT["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 50;
    // Clear the StatusEffectConfig/StatChanges CON08 had, so nothing extra fires.
    newFieldT["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
    newFieldT["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();

    newFieldT["CardData"]["DeckCount"].AsInt = 8;
    newFieldT["CardData"]["Cost"]["Type"].AsInt = 1;
    newFieldT["CardData"]["Cost"]["StatsType"].AsInt = 8;
    newFieldT["CardData"]["Cost"]["Value"].AsInt = 1;

    long newIdT = 900000000001;
    while (existingIdsT.Contains(newIdT)) newIdT++;
    string saveKeyT = "901";
    while (existingSaveKeysT.Contains(saveKeyT)) saveKeyT = "X" + saveKeyT;

    newFieldT["m_Name"].AsString = "CUSTOMTEST";
    newFieldT["CardData"]["AssetIdString"].AsString = "CUSTOMTEST";
    newFieldT["CardData"]["DebugName"].AsString = "Custom Dispatch Test";
    newFieldT["SaveGameKey"].AsString = saveKeyT;
    newFieldT["_name"].AsString = "CARD_CUSTOMTEST_NAME";
    newFieldT["Description"].AsString = "CARD_CUSTOMTEST_DESCRIPTION";
    newFieldT["TargetText"].AsString = "CARD_CUSTOMTEST_TARGETTEXT";
    newFieldT["_flavorText"].AsString = "CARD_CUSTOMTEST_FLAVORTEXT";
    newFieldT["_flavorTextAuthor"].AsString = "CARD_CUSTOMTEST_FLAVORTEXTAUTHOR";
    newFieldT["_animationConfig"]["AtlasName"].AsString = "Card_MOC001"; // reuse existing test art

    var newInfoT = AssetFileInfo.Create(afileT.file, newIdT, con08InfoT!.TypeId, con08InfoT.ScriptTypeIndex, null, false);
    newInfoT.TypeIdOrIndex = con08InfoT.TypeIdOrIndex;
    newInfoT.SetNewData(newFieldT);
    afileT.file.Metadata.AddAssetInfo(newInfoT);

    var newEntryT = con08EntryT!.Clone();
    newEntryT["first"].AsString = "assets/resourcebundles/gamedatabase/cards/customtest.asset";
    newEntryT["second"]["asset"]["m_PathID"].AsLong = newIdT;
    containerArrayT.Children.Add(newEntryT);

    bundleInfoT!.SetNewData(bundleFieldT);
    bunT.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileT.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathT)!);
    using (var writer = new AssetsFileWriter(outPathT))
    {
        bunT.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathT}. Total objects: {afileT.file.AssetInfos.Count}. Test card PathId={newIdT} SaveKey={saveKeyT}");
    return;
}

if (args.Length > 0 && args[0] == "buildconfidencetests")
{
    // args: buildconfidencetests <sourceGamedatabasePath> <outputPath>
    // Adds 5 test cards on top of whatever's already in the source file:
    // 4 pure-data tests for effect types that ARE mapped in the game's real
    // dispatch table (just never used by shipped card data), plus the 1
    // Harmony-forwarding custom dispatch test.
    string srcPath = args[1];
    string outPathC = args[2];

    var amC = new AssetsManager();
    var bunC = amC.LoadBundleFile(srcPath);
    var afileC = amC.LoadAssetsFileFromBundle(bunC, 0);

    AssetFileInfo? bundleInfoC = null;
    AssetFileInfo? con08InfoC = null;
    foreach (var info in afileC.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoC = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amC.GetBaseField(afileC, info);
            if (bf0["m_Name"].AsString == "CON08") con08InfoC = info;
        }
    }
    var bundleFieldC = amC.GetBaseField(afileC, bundleInfoC!);
    var containerArrayC = bundleFieldC["m_Container"]["Array"];

    AssetTypeValueField? con08EntryC = null;
    foreach (var e in containerArrayC.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == con08InfoC!.PathId) { con08EntryC = e; break; }
    }

    var existingIdsC = new HashSet<long>();
    var existingSaveKeysC = new HashSet<string>();
    foreach (var info in afileC.file.AssetInfos)
    {
        existingIdsC.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amC.GetBaseField(afileC, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysC.Add(sgk.AsString);
    }

    var con08FieldC = amC.GetBaseField(afileC, con08InfoC!);

    long nextIdC = 900000000010;
    long NextIdC()
    {
        while (existingIdsC.Contains(nextIdC)) nextIdC++;
        return nextIdC++;
    }

    void BuildTestCard(string assetId, string debugName, string effectTypeName, int cardsToLose, int deckCount, string saveKeyBase)
    {
        var f = con08FieldC.Clone();
        f["CardData"]["Effects"]["Array"].Children[0]["_type"].AsString = effectTypeName;
        f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 0;
        f["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 0;
        f["CardData"]["Effects"]["Array"].Children[0]["CardsToLose"].AsInt = cardsToLose;
        f["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
        f["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();

        f["CardData"]["Type"].AsInt = 4; // Trickery
        f["CardData"]["TargetType"].AsInt = 1;
        f["CardData"]["CreatureTarget"].AsInt = 4; // other creature convention
        f["CardData"]["TileTarget"].AsInt = 0;
        f["CardData"]["Action"].AsInt = 1;
        f["CardData"]["DeckCount"].AsInt = deckCount;
        f["CardData"]["Cost"]["Type"].AsInt = 1;
        f["CardData"]["Cost"]["StatsType"].AsInt = 8; // Gold
        f["CardData"]["Cost"]["Value"].AsInt = 1;

        string saveKeyC = saveKeyBase;
        while (existingSaveKeysC.Contains(saveKeyC)) saveKeyC = "X" + saveKeyC;
        existingSaveKeysC.Add(saveKeyC);

        f["m_Name"].AsString = assetId;
        f["CardData"]["AssetIdString"].AsString = assetId;
        f["CardData"]["DebugName"].AsString = debugName;
        f["SaveGameKey"].AsString = saveKeyC;
        f["_name"].AsString = $"CARD_{assetId}_NAME";
        f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
        f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
        f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
        f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";
        f["_animationConfig"]["AtlasName"].AsString = "Card_MOC001";

        long id = NextIdC();
        var newInfo = AssetFileInfo.Create(afileC.file, id, con08InfoC!.TypeId, con08InfoC.ScriptTypeIndex, null, false);
        newInfo.TypeIdOrIndex = con08InfoC.TypeIdOrIndex;
        newInfo.SetNewData(f);
        afileC.file.Metadata.AddAssetInfo(newInfo);

        var newEntry = con08EntryC!.Clone();
        newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
        newEntry["second"]["asset"]["m_PathID"].AsLong = id;
        containerArrayC.Children.Add(newEntry);

        Console.WriteLine($"Built {assetId} ({debugName}): _type={effectTypeName} PathId={id} SaveKey={saveKeyC}");
    }

    BuildTestCard("TESTSC", "Test: StealCards", "StealCards", 1, 6, "911");
    BuildTestCard("TESTLF", "Test: LoseEquippedFollowers", "LoseEquippedFollowers", 0, 6, "912");
    BuildTestCard("TESTSI", "Test: StealEquippedItems", "StealEquippedItems", 0, 6, "913");
    BuildTestCard("TESTRT", "Test: Rout", "Rout", 0, 6, "914");

    bundleInfoC!.SetNewData(bundleFieldC);
    bunC.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileC.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathC)!);
    using (var writer = new AssetsFileWriter(outPathC))
    {
        bunC.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathC}. Total objects: {afileC.file.AssetInfos.Count}");
    return;
}

if (args.Length > 0 && args[0] == "buildequiptests")
{
    // args: buildequiptests <bundlePath>
    // Clones FOL01 (Alchemist, a real Follower) and ITM11 (Trusty Shield, a
    // real Item) into new custom cards TESTFOL/TESTITM with the same
    // self-equip targeting/action/cost as the donor (TargetType=0,
    // CreatureTarget=0 - "play it, it equips on you", no opponent
    // targeting), just a much higher DeckCount so they flood everyone's
    // hand (human and AI) and get equipped through completely normal play -
    // no engine hooks needed. In-place edit of a live gamedatabase.unity3d;
    // game must be closed (file lock) before running; writes to a sibling
    // .tmp path, caller moves it into place after this process exits.
    string bpathE = args[1];

    var amE = new AssetsManager();
    var bunE = amE.LoadBundleFile(bpathE);
    var afileE = amE.LoadAssetsFileFromBundle(bunE, 0);

    AssetFileInfo? bundleInfoE = null;
    AssetFileInfo? fol01InfoE = null;
    AssetFileInfo? itm11InfoE = null;
    foreach (var info in afileE.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoE = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amE.GetBaseField(afileE, info);
            var n = bf0["m_Name"].AsString;
            if (n == "FOL01") fol01InfoE = info;
            if (n == "ITM11") itm11InfoE = info;
        }
    }
    var bundleFieldE = amE.GetBaseField(afileE, bundleInfoE!);
    var containerArrayE = bundleFieldE["m_Container"]["Array"];

    var existingIdsE = new HashSet<long>();
    var existingSaveKeysE = new HashSet<string>();
    foreach (var info in afileE.file.AssetInfos)
    {
        existingIdsE.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amE.GetBaseField(afileE, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysE.Add(sgk.AsString);
    }

    long nextIdE = 900000000100;
    long NextIdE()
    {
        while (existingIdsE.Contains(nextIdE)) nextIdE++;
        return nextIdE++;
    }

    void BuildEquipTestCard(AssetFileInfo donorInfo, string assetId, string debugName, int deckCount, string saveKeyBase)
    {
        AssetTypeValueField? donorEntry = null;
        foreach (var e in containerArrayE.Children)
        {
            if (e["second"]["asset"]["m_PathID"].AsLong == donorInfo.PathId) { donorEntry = e; break; }
        }
        var donorField = amE.GetBaseField(afileE, donorInfo);
        var f = donorField.Clone();

        // Deliberately leave Type/TargetType/CreatureTarget/Action/Cost/
        // Effects untouched - copy the donor's real self-equip behavior
        // exactly, only change identity + deck count.
        f["CardData"]["DeckCount"].AsInt = deckCount;

        string saveKeyE = saveKeyBase;
        while (existingSaveKeysE.Contains(saveKeyE)) saveKeyE = "X" + saveKeyE;
        existingSaveKeysE.Add(saveKeyE);

        f["m_Name"].AsString = assetId;
        f["CardData"]["AssetIdString"].AsString = assetId;
        f["CardData"]["DebugName"].AsString = debugName;
        f["SaveGameKey"].AsString = saveKeyE;
        f["_name"].AsString = $"CARD_{assetId}_NAME";
        f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
        f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
        f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
        f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";
        // Keep the donor's own AtlasName - reuses its real art, no new art
        // bundle needed for this test.

        long id = NextIdE();
        var newInfo = AssetFileInfo.Create(afileE.file, id, donorInfo.TypeId, donorInfo.ScriptTypeIndex, null, false);
        newInfo.TypeIdOrIndex = donorInfo.TypeIdOrIndex;
        newInfo.SetNewData(f);
        afileE.file.Metadata.AddAssetInfo(newInfo);

        var newEntry = donorEntry!.Clone();
        newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
        newEntry["second"]["asset"]["m_PathID"].AsLong = id;
        containerArrayE.Children.Add(newEntry);

        Console.WriteLine($"Built {assetId} ({debugName}) from donor {donorInfo.PathId}: PathId={id} SaveKey={saveKeyE} DeckCount={deckCount}");
    }

    BuildEquipTestCard(fol01InfoE!, "TESTFOL", "Test: Follower Flood", 300, "921");
    BuildEquipTestCard(itm11InfoE!, "TESTITM", "Test: Item Flood", 300, "922");

    bundleInfoE!.SetNewData(bundleFieldE);
    bunE.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileE.file);
    string tmpPathE = bpathE + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathE))
    {
        bunE.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathE}. Move it over {bpathE} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildfollowerpassivetest")
{
    // args: buildfollowerpassivetest <bundlePath>
    // Clones FOL17 (Coin Master, a real Follower whose passive - "convert
    // excess Action Points into +2 Gold" - is pure data: StatusEffectConfig
    // with _type=StatTickEffect, _statTickEffectType=ExcessActionPointEffect,
    // PeriodicStatChanges=[Gold +2]) into a new custom card TESTCOIN. Tests
    // whether a follower-style passive trigger (not just simple instant/
    // duration effects) fires correctly when re-homed onto a brand new card
    // entity, same as every other clone test this session. In-place edit;
    // game must be closed (file lock) before running; writes to a sibling
    // .tmp path, caller moves it into place after this process exits.
    string bpathF = args[1];

    var amF = new AssetsManager();
    var bunF = amF.LoadBundleFile(bpathF);
    var afileF = amF.LoadAssetsFileFromBundle(bunF, 0);

    AssetFileInfo? bundleInfoF = null;
    AssetFileInfo? fol17InfoF = null;
    foreach (var info in afileF.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoF = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amF.GetBaseField(afileF, info);
            if (bf0["m_Name"].AsString == "FOL17") fol17InfoF = info;
        }
    }
    var bundleFieldF = amF.GetBaseField(afileF, bundleInfoF!);
    var containerArrayF = bundleFieldF["m_Container"]["Array"];

    AssetTypeValueField? fol17EntryF = null;
    foreach (var e in containerArrayF.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == fol17InfoF!.PathId) { fol17EntryF = e; break; }
    }

    var existingIdsF = new HashSet<long>();
    var existingSaveKeysF = new HashSet<string>();
    foreach (var info in afileF.file.AssetInfos)
    {
        existingIdsF.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amF.GetBaseField(afileF, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysF.Add(sgk.AsString);
    }

    long nextIdF = 900000000200;
    while (existingIdsF.Contains(nextIdF)) nextIdF++;

    var fol17FieldF = amF.GetBaseField(afileF, fol17InfoF!);
    var f2 = fol17FieldF.Clone();

    // Deliberately leave Type/TargetType/CreatureTarget/Action/Cost/Effects
    // (including the full StatusEffectConfig with the StatTickEffect passive)
    // untouched - only change identity + deck count.
    f2["CardData"]["DeckCount"].AsInt = 300;

    string saveKeyF = "923";
    while (existingSaveKeysF.Contains(saveKeyF)) saveKeyF = "X" + saveKeyF;

    f2["m_Name"].AsString = "TESTCOIN";
    f2["CardData"]["AssetIdString"].AsString = "TESTCOIN";
    f2["CardData"]["DebugName"].AsString = "Test: Follower Passive (Coin Master clone)";
    f2["SaveGameKey"].AsString = saveKeyF;
    f2["_name"].AsString = "CARD_TESTCOIN_NAME";
    f2["Description"].AsString = "CARD_TESTCOIN_DESCRIPTION";
    f2["TargetText"].AsString = "CARD_TESTCOIN_TARGETTEXT";
    f2["_flavorText"].AsString = "CARD_TESTCOIN_FLAVORTEXT";
    f2["_flavorTextAuthor"].AsString = "CARD_TESTCOIN_FLAVORTEXTAUTHOR";
    // Keep donor's AtlasName - reuses Coin Master's real art.

    var newInfoF = AssetFileInfo.Create(afileF.file, nextIdF, fol17InfoF!.TypeId, fol17InfoF.ScriptTypeIndex, null, false);
    newInfoF.TypeIdOrIndex = fol17InfoF.TypeIdOrIndex;
    newInfoF.SetNewData(f2);
    afileF.file.Metadata.AddAssetInfo(newInfoF);

    var newEntryF = fol17EntryF!.Clone();
    newEntryF["first"].AsString = "assets/resourcebundles/gamedatabase/cards/testcoin.asset";
    newEntryF["second"]["asset"]["m_PathID"].AsLong = nextIdF;
    containerArrayF.Children.Add(newEntryF);

    Console.WriteLine($"Built TESTCOIN (Test: Follower Passive) from donor FOL17: PathId={nextIdF} SaveKey={saveKeyF} DeckCount=300");

    bundleInfoF!.SetNewData(bundleFieldF);
    bunF.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileF.file);
    string tmpPathF = bpathF + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathF))
    {
        bunF.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathF}. Move it over {bpathF} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildfollowerpassivetests2")
{
    // args: buildfollowerpassivetests2 <bundlePath>
    // Three follower passives that either have zero real shipped precedent
    // (QuestCompletedEffect, SettlementGoldBoost) or a wrong-category
    // mismatch we're correcting (OnLosePrestigeEffect is a card-grant
    // trigger, not a stat-gain one - so TESTFENCE grants a card, not gold).
    // Same clone-FOL17-and-edit-StatusEffectConfig technique as
    // buildfollowerpassivetest, generalized to configure different
    // PersistentEffectType shapes per card. In-place edit; game must be
    // closed (file lock) before running; writes to a sibling .tmp path,
    // caller moves it into place after this process exits.
    string bpathG = args[1];

    var amG = new AssetsManager();
    var bunG = amG.LoadBundleFile(bpathG);
    var afileG = amG.LoadAssetsFileFromBundle(bunG, 0);

    AssetFileInfo? bundleInfoG = null;
    AssetFileInfo? fol17InfoG = null;
    foreach (var info in afileG.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoG = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amG.GetBaseField(afileG, info);
            if (bf0["m_Name"].AsString == "FOL17") fol17InfoG = info;
        }
    }
    var bundleFieldG = amG.GetBaseField(afileG, bundleInfoG!);
    var containerArrayG = bundleFieldG["m_Container"]["Array"];

    AssetTypeValueField? fol17EntryG = null;
    foreach (var e in containerArrayG.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == fol17InfoG!.PathId) { fol17EntryG = e; break; }
    }

    var existingIdsG = new HashSet<long>();
    var existingSaveKeysG = new HashSet<string>();
    foreach (var info in afileG.file.AssetInfos)
    {
        existingIdsG.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amG.GetBaseField(afileG, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysG.Add(sgk.AsString);
    }

    long nextIdG = 900000000300;
    long NextIdG()
    {
        while (existingIdsG.Contains(nextIdG)) nextIdG++;
        return nextIdG++;
    }

    var fol17FieldG = amG.GetBaseField(afileG, fol17InfoG!);

    void BuildFollowerTest(string assetId, string debugName, int deckCount, string saveKeyBase, Action<AssetTypeValueField> configure)
    {
        var f = fol17FieldG.Clone();
        var statusConfig = f["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        configure(statusConfig);

        f["CardData"]["DeckCount"].AsInt = deckCount;

        string saveKey = saveKeyBase;
        while (existingSaveKeysG.Contains(saveKey)) saveKey = "X" + saveKey;
        existingSaveKeysG.Add(saveKey);

        f["m_Name"].AsString = assetId;
        f["CardData"]["AssetIdString"].AsString = assetId;
        f["CardData"]["DebugName"].AsString = debugName;
        f["SaveGameKey"].AsString = saveKey;
        f["_name"].AsString = $"CARD_{assetId}_NAME";
        f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
        f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
        f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
        f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";

        long id = NextIdG();
        var newInfo = AssetFileInfo.Create(afileG.file, id, fol17InfoG!.TypeId, fol17InfoG.ScriptTypeIndex, null, false);
        newInfo.TypeIdOrIndex = fol17InfoG.TypeIdOrIndex;
        newInfo.SetNewData(f);
        afileG.file.Metadata.AddAssetInfo(newInfo);

        var newEntry = fol17EntryG!.Clone();
        newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
        newEntry["second"]["asset"]["m_PathID"].AsLong = id;
        containerArrayG.Children.Add(newEntry);

        Console.WriteLine($"Built {assetId} ({debugName}): PathId={id} SaveKey={saveKey} DeckCount={deckCount}");
    }

    BuildFollowerTest("TESTSTONE", "Test: Follower Passive (QuestCompleted->SpiritStones)", 300, "924", cfg =>
    {
        cfg["_type"].AsString = "StatTickEffect";
        cfg["_statTickEffectType"].AsString = "QuestCompletedEffect";
        cfg["_simpleEffectType"].AsString = "";
        cfg["_grantedCardEffectType"].AsString = "";
        var periodic = cfg["PeriodicStatChanges"]["_list"]["Array"];
        if (periodic.Children.Count > 0)
        {
            periodic.Children[0]["StatsType"].AsInt = 9; // SpiritStones
            periodic.Children[0]["StatsAmount"].AsInt = 1;
        }
    });

    // "SettlementGoldBoost" (21) turned out to be dead code - zero real
    // code path checks for it. The real settlement income/prestige boost
    // trait is "BonusGoldAndPrestigeIncome" (23), confirmed via
    // Tile.get_SettlementBonusIncome/get_SettlementBonusPrestige both
    // calling DoesGrantSimplePersistentEffect(23).
    BuildFollowerTest("TESTCHARM", "Test: Follower Passive (BonusGoldAndPrestigeIncome)", 300, "925", cfg =>
    {
        cfg["_type"].AsString = "SimpleEffect";
        cfg["_simpleEffectType"].AsString = "BonusGoldAndPrestigeIncome";
        cfg["_statTickEffectType"].AsString = "";
        cfg["_grantedCardEffectType"].AsString = "";
        cfg["PeriodicStatChanges"]["_list"]["Array"].Children.Clear();
    });

    BuildFollowerTest("TESTFENCE", "Test: Follower Passive (OnLosePrestige->GrantCard)", 300, "926", cfg =>
    {
        cfg["_type"].AsString = "DrawCardEffect";
        cfg["_grantedCardEffectType"].AsString = "OnLosePrestigeEffect";
        cfg["_statTickEffectType"].AsString = "";
        cfg["_simpleEffectType"].AsString = "";
        cfg["PeriodicStatChanges"]["_list"]["Array"].Children.Clear();
        cfg["GrantedCardCategory"].AsInt = 3; // ConsumableItem
        cfg["GrantedCardCount"].AsInt = 1;
    });

    bundleInfoG!.SetNewData(bundleFieldG);
    bunG.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileG.file);
    string tmpPathG = bpathG + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathG))
    {
        bunG.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathG}. Move it over {bpathG} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildfollowerpassivetests4")
{
    // args: buildfollowerpassivetests4 <bundlePath>
    // Three more follower passives, all with real shipped precedent but
    // never personally fired by us: NeverRetreat (ITM36/KING01 - same
    // SimplePersistentEffectType category as the two dead traits we just
    // found, elevated risk despite precedent), KilledCombatOpponentEffect
    // (ITM32 - +1 Prestige on kill), CombatWoundInflictedStealEffect (TRK35
    // - steals a stat on inflicting a combat wound; real precedent steals
    // Gold, we're testing Health). Same clone-FOL17 technique as before.
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process
    // exits.
    string bpathH = args[1];

    var amH = new AssetsManager();
    var bunH = amH.LoadBundleFile(bpathH);
    var afileH = amH.LoadAssetsFileFromBundle(bunH, 0);

    AssetFileInfo? bundleInfoH = null;
    AssetFileInfo? fol17InfoH = null;
    foreach (var info in afileH.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoH = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amH.GetBaseField(afileH, info);
            if (bf0["m_Name"].AsString == "FOL17") fol17InfoH = info;
        }
    }
    var bundleFieldH = amH.GetBaseField(afileH, bundleInfoH!);
    var containerArrayH = bundleFieldH["m_Container"]["Array"];

    AssetTypeValueField? fol17EntryH = null;
    foreach (var e in containerArrayH.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == fol17InfoH!.PathId) { fol17EntryH = e; break; }
    }

    var existingIdsH = new HashSet<long>();
    var existingSaveKeysH = new HashSet<string>();
    foreach (var info in afileH.file.AssetInfos)
    {
        existingIdsH.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amH.GetBaseField(afileH, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysH.Add(sgk.AsString);
    }

    long nextIdH = 900000000500;
    long NextIdH()
    {
        while (existingIdsH.Contains(nextIdH)) nextIdH++;
        return nextIdH++;
    }

    var fol17FieldH = amH.GetBaseField(afileH, fol17InfoH!);

    void BuildFollowerTestH(string assetId, string debugName, int deckCount, string saveKeyBase, Action<AssetTypeValueField> configure)
    {
        var f = fol17FieldH.Clone();
        var statusConfig = f["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        configure(statusConfig);

        f["CardData"]["DeckCount"].AsInt = deckCount;

        string saveKey = saveKeyBase;
        while (existingSaveKeysH.Contains(saveKey)) saveKey = "X" + saveKey;
        existingSaveKeysH.Add(saveKey);

        f["m_Name"].AsString = assetId;
        f["CardData"]["AssetIdString"].AsString = assetId;
        f["CardData"]["DebugName"].AsString = debugName;
        f["SaveGameKey"].AsString = saveKey;
        f["_name"].AsString = $"CARD_{assetId}_NAME";
        f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
        f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
        f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
        f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";

        long id = NextIdH();
        var newInfo = AssetFileInfo.Create(afileH.file, id, fol17InfoH!.TypeId, fol17InfoH.ScriptTypeIndex, null, false);
        newInfo.TypeIdOrIndex = fol17InfoH.TypeIdOrIndex;
        newInfo.SetNewData(f);
        afileH.file.Metadata.AddAssetInfo(newInfo);

        var newEntry = fol17EntryH!.Clone();
        newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
        newEntry["second"]["asset"]["m_PathID"].AsLong = id;
        containerArrayH.Children.Add(newEntry);

        Console.WriteLine($"Built {assetId} ({debugName}): PathId={id} SaveKey={saveKey} DeckCount={deckCount}");
    }

    BuildFollowerTestH("TESTCOURIER", "Test: Follower Passive (NeverRetreat)", 300, "928", cfg =>
    {
        cfg["_type"].AsString = "SimpleEffect";
        cfg["_simpleEffectType"].AsString = "NeverRetreat";
        cfg["_statTickEffectType"].AsString = "";
        cfg["_grantedCardEffectType"].AsString = "";
        cfg["PeriodicStatChanges"]["_list"]["Array"].Children.Clear();
    });

    BuildFollowerTestH("TESTWARDEN", "Test: Follower Passive (KilledCombatOpponent->Prestige)", 300, "929", cfg =>
    {
        cfg["_type"].AsString = "StatTickEffect";
        cfg["_statTickEffectType"].AsString = "KilledCombatOpponentEffect";
        cfg["_simpleEffectType"].AsString = "";
        cfg["_grantedCardEffectType"].AsString = "";
        var periodic = cfg["PeriodicStatChanges"]["_list"]["Array"];
        if (periodic.Children.Count > 0)
        {
            periodic.Children[0]["StatsType"].AsInt = 10; // Prestige
            periodic.Children[0]["StatsAmount"].AsInt = 1;
        }
    });

    BuildFollowerTestH("TESTCREED", "Test: Follower Passive (CombatWoundInflicted->StealHealth)", 300, "930", cfg =>
    {
        cfg["_type"].AsString = "StatStealEffect";
        cfg["_statStealEffectType"].AsString = "CombatWoundInflictedStealEffect";
        cfg["_simpleEffectType"].AsString = "";
        cfg["_statTickEffectType"].AsString = "";
        cfg["_grantedCardEffectType"].AsString = "";
        var periodic = cfg["PeriodicStatChanges"]["_list"]["Array"];
        if (periodic.Children.Count > 0)
        {
            periodic.Children[0]["StatsType"].AsInt = 2; // Health
            periodic.Children[0]["StatsAmount"].AsInt = 1;
        }
    });

    bundleInfoH!.SetNewData(bundleFieldH);
    bunH.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileH.file);
    string tmpPathH = bpathH + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathH))
    {
        bunH.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathH}. Move it over {bpathH} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildprestigetrigger")
{
    // args: buildprestigetrigger <bundlePath>
    // A single on-demand test card: costs exactly 1 Prestige to play (real
    // Cost type=1/Prestige), trivial +1 Gold effect. Lets the user trigger
    // "just lost Prestige" deterministically to test TESTFENCE's
    // OnLosePrestigeEffect passive, instead of waiting on bad combat luck.
    // Clones CON08 (Mountain Moss) for structure, same pattern as the
    // original confidence-test cards. In-place edit; game must be closed
    // (file lock) before running; writes to a sibling .tmp path, caller
    // moves it into place after this process exits.
    string bpathP = args[1];

    var amP = new AssetsManager();
    var bunP = amP.LoadBundleFile(bpathP);
    var afileP = amP.LoadAssetsFileFromBundle(bunP, 0);

    AssetFileInfo? bundleInfoP = null;
    AssetFileInfo? con08InfoP = null;
    foreach (var info in afileP.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoP = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amP.GetBaseField(afileP, info);
            if (bf0["m_Name"].AsString == "CON08") con08InfoP = info;
        }
    }
    var bundleFieldP = amP.GetBaseField(afileP, bundleInfoP!);
    var containerArrayP = bundleFieldP["m_Container"]["Array"];

    AssetTypeValueField? con08EntryP = null;
    foreach (var e in containerArrayP.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == con08InfoP!.PathId) { con08EntryP = e; break; }
    }

    var existingIdsP = new HashSet<long>();
    var existingSaveKeysP = new HashSet<string>();
    foreach (var info in afileP.file.AssetInfos)
    {
        existingIdsP.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amP.GetBaseField(afileP, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysP.Add(sgk.AsString);
    }

    long nextIdP = 900000000400;
    while (existingIdsP.Contains(nextIdP)) nextIdP++;

    var con08FieldP = amP.GetBaseField(afileP, con08InfoP!);
    var f3 = con08FieldP.Clone();

    f3["CardData"]["Effects"]["Array"].Children[0]["_type"].AsString = "Instant";
    f3["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 8; // Gold
    f3["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 1;
    f3["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
    f3["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();

    f3["CardData"]["Type"].AsInt = 4; // Trickery
    // TargetType=0/CreatureTarget=0 is NOT "no target needed" - it's
    // unplayable ("can't play that here"). Real self-play Instant cards
    // (e.g. CON01 Wyld Weed) use TargetType=1 (Creature), CreatureTarget=25
    // (Hero+Bane+KingsGuard flags) same as CUSTOMTEST - keep the donor's
    // (CON08's) native values instead of zeroing them out.
    f3["CardData"]["Action"].AsInt = 1;
    f3["CardData"]["DeckCount"].AsInt = 300;
    f3["CardData"]["Cost"]["Type"].AsInt = 1; // Cost
    f3["CardData"]["Cost"]["StatsType"].AsInt = 10; // Prestige
    f3["CardData"]["Cost"]["Value"].AsInt = 1;

    string saveKeyP = "927";
    while (existingSaveKeysP.Contains(saveKeyP)) saveKeyP = "X" + saveKeyP;

    f3["m_Name"].AsString = "TESTPRESTIGE";
    f3["CardData"]["AssetIdString"].AsString = "TESTPRESTIGE";
    f3["CardData"]["DebugName"].AsString = "Test: Spend Prestige Trigger";
    f3["SaveGameKey"].AsString = saveKeyP;
    f3["_name"].AsString = "CARD_TESTPRESTIGE_NAME";
    f3["Description"].AsString = "CARD_TESTPRESTIGE_DESCRIPTION";
    f3["TargetText"].AsString = "CARD_TESTPRESTIGE_TARGETTEXT";
    f3["_flavorText"].AsString = "CARD_TESTPRESTIGE_FLAVORTEXT";
    f3["_flavorTextAuthor"].AsString = "CARD_TESTPRESTIGE_FLAVORTEXTAUTHOR";
    f3["_animationConfig"]["AtlasName"].AsString = "Card_MOC001";

    var newInfoP = AssetFileInfo.Create(afileP.file, nextIdP, con08InfoP!.TypeId, con08InfoP.ScriptTypeIndex, null, false);
    newInfoP.TypeIdOrIndex = con08InfoP.TypeIdOrIndex;
    newInfoP.SetNewData(f3);
    afileP.file.Metadata.AddAssetInfo(newInfoP);

    var newEntryP = con08EntryP!.Clone();
    newEntryP["first"].AsString = "assets/resourcebundles/gamedatabase/cards/testprestige.asset";
    newEntryP["second"]["asset"]["m_PathID"].AsLong = nextIdP;
    containerArrayP.Children.Add(newEntryP);

    Console.WriteLine($"Built TESTPRESTIGE: PathId={nextIdP} SaveKey={saveKeyP} DeckCount=300");

    bundleInfoP!.SetNewData(bundleFieldP);
    bunP.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileP.file);
    string tmpPathP = bpathP + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathP))
    {
        bunP.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathP}. Move it over {bpathP} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildwormbonetest")
{
    // args: buildwormbonetest <bundlePath>
    // Wormbone Dirk test card (AssetIdString "WORMBONE"): a real Equippable
    // Item (Type=1, Action=3), TargetType=0/CreatureTarget=0 (correct for
    // Equip actions - confirmed real via ITM11/ITM16, unlike the Instant-
    // card TargetType bug found earlier). Effect _type uses the same
    // DEBUGSpawnKingsGuard placeholder as CUSTOMTEST (confirmed safe through
    // precalculation) since WormboneDirkDispatchPatch intercepts before the
    // real dispatch ever reads it. In-place edit; game must be closed (file
    // lock) before running; writes to a sibling .tmp path, caller moves it
    // into place after this process exits.
    string bpathW = args[1];

    var amW = new AssetsManager();
    var bunW = amW.LoadBundleFile(bpathW);
    var afileW = amW.LoadAssetsFileFromBundle(bunW, 0);

    AssetFileInfo? bundleInfoW = null;
    AssetFileInfo? con08InfoW = null;
    foreach (var info in afileW.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoW = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amW.GetBaseField(afileW, info);
            if (bf0["m_Name"].AsString == "CON08") con08InfoW = info;
        }
    }
    var bundleFieldW = amW.GetBaseField(afileW, bundleInfoW!);
    var containerArrayW = bundleFieldW["m_Container"]["Array"];

    AssetTypeValueField? con08EntryW = null;
    foreach (var e in containerArrayW.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == con08InfoW!.PathId) { con08EntryW = e; break; }
    }

    var existingIdsW = new HashSet<long>();
    var existingSaveKeysW = new HashSet<string>();
    foreach (var info in afileW.file.AssetInfos)
    {
        existingIdsW.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amW.GetBaseField(afileW, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysW.Add(sgk.AsString);
    }

    long nextIdW = 900000000600;
    while (existingIdsW.Contains(nextIdW)) nextIdW++;

    var con08FieldW = amW.GetBaseField(afileW, con08InfoW!);
    var f4 = con08FieldW.Clone();

    f4["CardData"]["Effects"]["Array"].Children[0]["_type"].AsString = "DEBUGSpawnKingsGuard";
    f4["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 0;
    f4["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 0;
    f4["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
    f4["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();

    f4["CardData"]["Type"].AsInt = 1; // Item
    f4["CardData"]["TargetType"].AsInt = 0;
    f4["CardData"]["CreatureTarget"].AsInt = 0;
    f4["CardData"]["Action"].AsInt = 3; // Equip
    f4["CardData"]["DeckCount"].AsInt = 300;
    f4["CardData"]["Cost"]["Type"].AsInt = 1;
    f4["CardData"]["Cost"]["StatsType"].AsInt = 8; // Gold
    f4["CardData"]["Cost"]["Value"].AsInt = 3;

    string saveKeyW = "931";
    while (existingSaveKeysW.Contains(saveKeyW)) saveKeyW = "X" + saveKeyW;

    f4["m_Name"].AsString = "WORMBONE";
    f4["CardData"]["AssetIdString"].AsString = "WORMBONE";
    f4["CardData"]["DebugName"].AsString = "Test: Wormbone Dirk (Tier-2 equip)";
    f4["SaveGameKey"].AsString = saveKeyW;
    f4["_name"].AsString = "CARD_WORMBONE_NAME";
    f4["Description"].AsString = "CARD_WORMBONE_DESCRIPTION";
    f4["TargetText"].AsString = "CARD_WORMBONE_TARGETTEXT";
    f4["_flavorText"].AsString = "CARD_WORMBONE_FLAVORTEXT";
    f4["_flavorTextAuthor"].AsString = "CARD_WORMBONE_FLAVORTEXTAUTHOR";
    f4["_animationConfig"]["AtlasName"].AsString = "Card_MOC001";

    var newInfoW = AssetFileInfo.Create(afileW.file, nextIdW, con08InfoW!.TypeId, con08InfoW.ScriptTypeIndex, null, false);
    newInfoW.TypeIdOrIndex = con08InfoW.TypeIdOrIndex;
    newInfoW.SetNewData(f4);
    afileW.file.Metadata.AddAssetInfo(newInfoW);

    var newEntryW = con08EntryW!.Clone();
    newEntryW["first"].AsString = "assets/resourcebundles/gamedatabase/cards/wormbone.asset";
    newEntryW["second"]["asset"]["m_PathID"].AsLong = nextIdW;
    containerArrayW.Children.Add(newEntryW);

    Console.WriteLine($"Built WORMBONE: PathId={nextIdW} SaveKey={saveKeyW} DeckCount=300");

    bundleInfoW!.SetNewData(bundleFieldW);
    bunW.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileW.file);
    string tmpPathW = bpathW + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathW))
    {
        bunW.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathW}. Move it over {bpathW} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildpoisonimmunitytest")
{
    // args: buildpoisonimmunitytest <bundlePath>
    // Standalone (not part of buildfollowerpassivetests4, which already ran
    // once - re-running it would duplicate TESTCOURIER/TESTWARDEN/TESTCREED)
    // single-card build for TESTFENNICK: PoisonImmunity, real Follower-level
    // precedent (FOL10 Poison Taster) but never independently fired by us.
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process
    // exits.
    string bpathPi = args[1];

    var amPi = new AssetsManager();
    var bunPi = amPi.LoadBundleFile(bpathPi);
    var afilePi = amPi.LoadAssetsFileFromBundle(bunPi, 0);

    AssetFileInfo? bundleInfoPi = null;
    AssetFileInfo? fol17InfoPi = null;
    foreach (var info in afilePi.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoPi = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amPi.GetBaseField(afilePi, info);
            if (bf0["m_Name"].AsString == "FOL17") fol17InfoPi = info;
        }
    }
    var bundleFieldPi = amPi.GetBaseField(afilePi, bundleInfoPi!);
    var containerArrayPi = bundleFieldPi["m_Container"]["Array"];

    AssetTypeValueField? fol17EntryPi = null;
    foreach (var e in containerArrayPi.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == fol17InfoPi!.PathId) { fol17EntryPi = e; break; }
    }

    var existingIdsPi = new HashSet<long>();
    var existingSaveKeysPi = new HashSet<string>();
    foreach (var info in afilePi.file.AssetInfos)
    {
        existingIdsPi.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amPi.GetBaseField(afilePi, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysPi.Add(sgk.AsString);
    }

    long nextIdPi = 900000000700;
    while (existingIdsPi.Contains(nextIdPi)) nextIdPi++;

    var fol17FieldPi = amPi.GetBaseField(afilePi, fol17InfoPi!);
    var f5 = fol17FieldPi.Clone();
    var statusConfigPi = f5["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
    statusConfigPi["_type"].AsString = "SimpleEffect";
    statusConfigPi["_simpleEffectType"].AsString = "PoisonImmunity";
    statusConfigPi["_statTickEffectType"].AsString = "";
    statusConfigPi["_grantedCardEffectType"].AsString = "";
    statusConfigPi["PeriodicStatChanges"]["_list"]["Array"].Children.Clear();

    f5["CardData"]["DeckCount"].AsInt = 300;

    string saveKeyPi = "932";
    while (existingSaveKeysPi.Contains(saveKeyPi)) saveKeyPi = "X" + saveKeyPi;

    f5["m_Name"].AsString = "TESTFENNICK";
    f5["CardData"]["AssetIdString"].AsString = "TESTFENNICK";
    f5["CardData"]["DebugName"].AsString = "Test: Follower Passive (PoisonImmunity)";
    f5["SaveGameKey"].AsString = saveKeyPi;
    f5["_name"].AsString = "CARD_TESTFENNICK_NAME";
    f5["Description"].AsString = "CARD_TESTFENNICK_DESCRIPTION";
    f5["TargetText"].AsString = "CARD_TESTFENNICK_TARGETTEXT";
    f5["_flavorText"].AsString = "CARD_TESTFENNICK_FLAVORTEXT";
    f5["_flavorTextAuthor"].AsString = "CARD_TESTFENNICK_FLAVORTEXTAUTHOR";

    var newInfoPi = AssetFileInfo.Create(afilePi.file, nextIdPi, fol17InfoPi!.TypeId, fol17InfoPi.ScriptTypeIndex, null, false);
    newInfoPi.TypeIdOrIndex = fol17InfoPi.TypeIdOrIndex;
    newInfoPi.SetNewData(f5);
    afilePi.file.Metadata.AddAssetInfo(newInfoPi);

    var newEntryPi = fol17EntryPi!.Clone();
    newEntryPi["first"].AsString = "assets/resourcebundles/gamedatabase/cards/testfennick.asset";
    newEntryPi["second"]["asset"]["m_PathID"].AsLong = nextIdPi;
    containerArrayPi.Children.Add(newEntryPi);

    Console.WriteLine($"Built TESTFENNICK: PathId={nextIdPi} SaveKey={saveKeyPi} DeckCount=300");

    bundleInfoPi!.SetNewData(bundleFieldPi);
    bunPi.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afilePi.file);
    string tmpPathPi = bpathPi + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathPi))
    {
        bunPi.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathPi}. Move it over {bpathPi} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildremainingtests")
{
    // args: buildremainingtests <bundlePath>
    // Builds live test cards for the 4 mechanically-open cards from the
    // audit (everything except Vanished Courier, handled separately):
    //   TESTBLAME   - Whispered Blame: StealStat, Prestige, amount 1
    //   TESTBUCKLER - Heartwood Buckler: StatusEffect, Body+1, permanent equip
    //                 (cloned verbatim from ITM16, only StatsType changed
    //                 1->3, so every other real field - Phase/TileContext/
    //                 Context/ExpiryConditions/Action/TargetType - is exactly
    //                 the proven donor's)
    //   TESTWITHER  - Withering Whisper: StatusEffect, Fight-1, next 2 turns,
    //                 other-creature target (cloned from MAG24, which
    //                 already has a real Fight StatChanges entry at index 0 -
    //                 only the amount and ExpiryConditions.Duration change)
    //   TESTMAP     - Wayfinder's Bark-Map: StatusEffect, Wits+1, next 2
    //                 turns, self target (cloned from MAG01 Haste, the same
    //                 real "next 2 turns" duration precedent CUSTOMTEST
    //                 already borrowed at the code level - only StatChanges
    //                 changes from RefillAP+1 to Wits+1)
    // In-place edit of a live gamedatabase.unity3d; game must be closed
    // (file lock) before running; writes to a sibling .tmp path, caller
    // moves it into place after this process exits.
    string bpathR = args[1];

    var amR = new AssetsManager();
    var bunR = amR.LoadBundleFile(bpathR);
    var afileR = amR.LoadAssetsFileFromBundle(bunR, 0);

    AssetFileInfo? bundleInfoR = null;
    AssetFileInfo? con08InfoR = null;
    AssetFileInfo? itm16InfoR = null;
    AssetFileInfo? mag24InfoR = null;
    AssetFileInfo? mag01InfoR = null;
    foreach (var info in afileR.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoR = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amR.GetBaseField(afileR, info);
            var n = bf0["m_Name"].AsString;
            if (n == "CON08") con08InfoR = info;
            if (n == "ITM16") itm16InfoR = info;
            if (n == "MAG24") mag24InfoR = info;
            if (n == "MAG01") mag01InfoR = info;
        }
    }
    var bundleFieldR = amR.GetBaseField(afileR, bundleInfoR!);
    var containerArrayR = bundleFieldR["m_Container"]["Array"];

    AssetTypeValueField FindEntryR(AssetFileInfo donorInfo)
    {
        foreach (var e in containerArrayR.Children)
        {
            if (e["second"]["asset"]["m_PathID"].AsLong == donorInfo.PathId) return e;
        }
        throw new Exception("donor entry not found");
    }

    var existingIdsR = new HashSet<long>();
    var existingSaveKeysR = new HashSet<string>();
    foreach (var info in afileR.file.AssetInfos)
    {
        existingIdsR.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amR.GetBaseField(afileR, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysR.Add(sgk.AsString);
    }

    long nextIdR = 900000000800;
    long NextIdR()
    {
        while (existingIdsR.Contains(nextIdR)) nextIdR++;
        return nextIdR++;
    }

    void SetIdentityR(AssetTypeValueField f, string assetId, string debugName)
    {
        string saveKeyR = assetId;
        while (existingSaveKeysR.Contains(saveKeyR)) saveKeyR = "X" + saveKeyR;
        existingSaveKeysR.Add(saveKeyR);

        f["m_Name"].AsString = assetId;
        f["CardData"]["AssetIdString"].AsString = assetId;
        f["CardData"]["DebugName"].AsString = debugName;
        f["SaveGameKey"].AsString = saveKeyR;
        f["_name"].AsString = $"CARD_{assetId}_NAME";
        f["Description"].AsString = $"CARD_{assetId}_DESCRIPTION";
        f["TargetText"].AsString = $"CARD_{assetId}_TARGETTEXT";
        f["_flavorText"].AsString = $"CARD_{assetId}_FLAVORTEXT";
        f["_flavorTextAuthor"].AsString = $"CARD_{assetId}_FLAVORTEXTAUTHOR";
    }

    void AddCardR(AssetFileInfo donorInfo, AssetTypeValueField f, string assetId)
    {
        long id = NextIdR();
        var newInfo = AssetFileInfo.Create(afileR.file, id, donorInfo.TypeId, donorInfo.ScriptTypeIndex, null, false);
        newInfo.TypeIdOrIndex = donorInfo.TypeIdOrIndex;
        newInfo.SetNewData(f);
        afileR.file.Metadata.AddAssetInfo(newInfo);

        var newEntry = FindEntryR(donorInfo).Clone();
        newEntry["first"].AsString = $"assets/resourcebundles/gamedatabase/cards/{assetId.ToLower()}.asset";
        newEntry["second"]["asset"]["m_PathID"].AsLong = id;
        containerArrayR.Children.Add(newEntry);

        Console.WriteLine($"Built {assetId}: PathId={id}");
    }

    // TESTBLAME: StealStat, Prestige(10), amount 1, other-creature target
    var fBlame = amR.GetBaseField(afileR, con08InfoR!).Clone();
    fBlame["CardData"]["Effects"]["Array"].Children[0]["_type"].AsString = "StealStat";
    fBlame["CardData"]["Effects"]["Array"].Children[0]["InstantStatsType"].AsInt = 10; // Prestige
    fBlame["CardData"]["Effects"]["Array"].Children[0]["InstantStatsChangeAmount"].AsInt = 1;
    fBlame["CardData"]["Effects"]["Array"].Children[0]["CardsToLose"].AsInt = 0;
    fBlame["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children.Clear();
    fBlame["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children.Clear();
    fBlame["CardData"]["DeckCount"].AsInt = 6;
    SetIdentityR(fBlame, "TESTBLAME", "Test: StealStat (Prestige)");
    AddCardR(con08InfoR!, fBlame, "TESTBLAME");

    // TESTBUCKLER: clone ITM16 (real equip Fight+1 Item) verbatim, just
    // retarget the stat from Fight(1) to Body(3). Every other field -
    // Action=3, TargetType=0/CreatureTarget=0 equip-shape, Phase/
    // TileContext/Context, permanent ExpiryConditions - stays donor-real.
    var fBuckler = amR.GetBaseField(afileR, itm16InfoR!).Clone();
    fBuckler["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 3; // Body
    fBuckler["CardData"]["DeckCount"].AsInt = 4;
    SetIdentityR(fBuckler, "TESTBUCKLER", "Test: StatusEffect Body+1 (equip)");
    AddCardR(itm16InfoR!, fBuckler, "TESTBUCKLER");

    // TESTWITHER: clone MAG24 (real other-creature-targeted, duration
    // StatusEffect Spell whose own StatChanges[0] is already Fight-typed)
    // verbatim, just change the amount to -1 and Duration to 2 (matching
    // MAG01 Haste's real "next 2 turns" value) and drop MAG24's second
    // (Wits) stat change since Withering Whisper is Fight-only.
    var fWither = amR.GetBaseField(afileR, mag24InfoR!).Clone();
    var witherChanges = fWither["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"];
    witherChanges.Children[0]["StatsAmount"].AsInt = -1; // Fight -1
    while (witherChanges.Children.Count > 1) witherChanges.Children.RemoveAt(witherChanges.Children.Count - 1);
    fWither["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"].Children[0]["Duration"].AsInt = 2;
    fWither["CardData"]["DeckCount"].AsInt = 6;
    SetIdentityR(fWither, "TESTWITHER", "Test: StatusEffect Fight-1, next 2 turns");
    AddCardR(mag24InfoR!, fWither, "TESTWITHER");

    // TESTMAP: clone MAG01 (real self-target, "next 2 turns" duration
    // StatusEffect Spell - the exact same precedent CUSTOMTEST already
    // borrowed at the code level) verbatim, just retarget the stat from
    // RefillAP(11) to Wits(4). Duration is already 2 on the donor.
    var fMap = amR.GetBaseField(afileR, mag01InfoR!).Clone();
    fMap["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["StatChanges"]["_list"]["Array"].Children[0]["StatsType"].AsInt = 4; // Wits
    fMap["CardData"]["DeckCount"].AsInt = 6;
    SetIdentityR(fMap, "TESTMAP", "Test: StatusEffect Wits+1, next 2 turns");
    AddCardR(mag01InfoR!, fMap, "TESTMAP");

    bundleInfoR!.SetNewData(bundleFieldR);
    bunR.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileR.file);
    string tmpPathR = bpathR + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathR))
    {
        bunR.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathR}. Move it over {bpathR} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "dumpcard")
{
    // args: dumpcard <bundlePath> <assetId>
    string bpath = args[1];
    string wantId = args[2];
    var amD = new AssetsManager();
    var bunD = amD.LoadBundleFile(bpath);
    var afileD = amD.LoadAssetsFileFromBundle(bunD, 0);
    foreach (var info in afileD.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amD.GetBaseField(afileD, info);
        if (bf["m_Name"].AsString != wantId) continue;
        Console.WriteLine($"m_Name={bf["m_Name"].AsString} SaveGameKey={bf["SaveGameKey"].AsString} _name={bf["_name"].AsString}");
        Console.WriteLine($"AtlasName={bf["_animationConfig"]["AtlasName"].AsString}");
        var cd = bf["CardData"];
        Console.WriteLine($"AssetIdString={cd["AssetIdString"].AsString} DebugName={cd["DebugName"].AsString} Type={cd["Type"].AsInt} DeckCount={cd["DeckCount"].AsInt}");
        Console.WriteLine($"Cost: Type={cd["Cost"]["Type"].AsInt} StatsType={cd["Cost"]["StatsType"].AsInt} Value={cd["Cost"]["Value"].AsInt}");
        Console.WriteLine($"TargetType={cd["TargetType"].AsInt} CreatureTarget={cd["CreatureTarget"].AsInt} TileTarget={cd["TileTarget"].AsInt} Action={cd["Action"].AsInt}");
        var effArr = cd["Effects"]["Array"];
        Console.WriteLine($"Effects count={effArr.Children.Count}");
        foreach (var eff in effArr.Children)
        {
            Console.WriteLine($"  _type={eff["_type"].AsString} InstantStatsType={eff["InstantStatsType"].AsInt} InstantStatsChangeAmount={eff["InstantStatsChangeAmount"].AsInt} ForcedTeleportTargetType={eff["ForcedTeleportTargetType"].AsInt} ForcedTeleportTileType={eff["ForcedTeleportTileType"].AsInt} GrantedCardCount={eff["GrantedCardCount"].AsInt} GrantedCardCategory={eff["GrantedCardCategory"].AsInt} CardsToLose={eff["CardsToLose"].AsInt}");
            var sec0 = eff["StatusEffectConfig"];
            Console.WriteLine($"    StatusEffectConfig: _type={sec0["_type"].AsString} _simpleEffectType={sec0["_simpleEffectType"].AsString} _statTickEffectType={sec0["_statTickEffectType"].AsString} _statStealEffectType={sec0["_statStealEffectType"].AsString} _grantedCardEffectType={sec0["_grantedCardEffectType"].AsString}");
            var periodic0 = sec0["PeriodicStatChanges"]["_list"]["Array"];
            foreach (var pc in periodic0.Children)
            {
                Console.WriteLine($"    PeriodicStatChange: StatsType={pc["StatsType"].AsInt} StatsAmount={pc["StatsAmount"].AsInt}");
            }
            var statChanges = eff["StatusEffectConfig"]["StatChanges"]["_list"]["Array"];
            foreach (var sc in statChanges.Children)
            {
                Console.WriteLine($"    StatChange: StatsType={sc["StatsType"].AsInt} StatsAmount={sc["StatsAmount"].AsInt}");
            }
            var expiry = eff["StatusEffectConfig"]["ExpiryConditions"]["Array"];
            foreach (var ex in expiry.Children)
            {
                Console.WriteLine($"    Expiry: Type={ex["Type"].AsInt} Duration={ex["Duration"].AsInt}");
            }
        }
        return;
    }
    Console.WriteLine($"{wantId} not found");
    return;
}

if (args.Length > 0 && args[0] == "setcardstolose")
{
    // args: setcardstolose <bundlePath> <newValue> <assetId1> [assetId2 ...]
    // CardsToLose on Effects[0] is a COUNT (how many cards GetRandomCardIds
    // selects from the target list during precalculation), not a flag -
    // 0 or less makes the precalc step skip selecting anything at all,
    // silently turning LoseEquippedFollowers/StealEquippedItems into a
    // no-op even against a target that has the relevant cards. In-place
    // edit; game must be closed (file lock) before running.
    string bpathCL = args[1];
    int newValCL = int.Parse(args[2]);
    var wantIdsCL = args.Skip(3).ToHashSet();

    var amCL = new AssetsManager();
    var bunCL = amCL.LoadBundleFile(bpathCL);
    var afileCL = amCL.LoadAssetsFileFromBundle(bunCL, 0);

    var foundCL = new HashSet<string>();
    foreach (var info in afileCL.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCL.GetBaseField(afileCL, info);
        var name = bf["m_Name"].AsString;
        if (!wantIdsCL.Contains(name)) continue;

        var eff0 = bf["CardData"]["Effects"]["Array"].Children[0];
        int oldVal = eff0["CardsToLose"].AsInt;
        eff0["CardsToLose"].AsInt = newValCL;
        info.SetNewData(bf);
        foundCL.Add(name);
        Console.WriteLine($"{name}: CardsToLose {oldVal} -> {newValCL}");
    }

    foreach (var missing in wantIdsCL.Except(foundCL))
    {
        Console.WriteLine($"WARNING: {missing} not found, not modified");
    }

    bunCL.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCL.file);
    string tmpPathCL = bpathCL + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathCL))
    {
        bunCL.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathCL}. Move it over {bpathCL} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setgrantedcardcount")
{
    // args: setgrantedcardcount <bundlePath> <newValue> <assetId1> [assetId2 ...]
    // Sibling to setcardstolose - sets Effects[0].GrantedCardCount directly,
    // for GrantTemporaryCards-type cards where the review changes how many
    // cards get granted (e.g. Deepwood Reverie 1->2, 2026-11-28: Sean's
    // concern that "play a Spell to get a Spell" feels like a wash at
    // count=1 - bumping to 2 with a matching cost increase makes it a net
    // card-advantage play instead).
    string bpathGc = args[1];
    int newValGc = int.Parse(args[2]);
    var wantIdsGc = args.Skip(3).ToHashSet();

    var amGc = new AssetsManager();
    var bunGc = amGc.LoadBundleFile(bpathGc);
    var afileGc = amGc.LoadAssetsFileFromBundle(bunGc, 0);

    var foundGc = new HashSet<string>();
    foreach (var info in afileGc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amGc.GetBaseField(afileGc, info);
        var name = bf["m_Name"].AsString;
        if (!wantIdsGc.Contains(name)) continue;

        var eff0 = bf["CardData"]["Effects"]["Array"].Children[0];
        int oldVal = eff0["GrantedCardCount"].AsInt;
        eff0["GrantedCardCount"].AsInt = newValGc;
        info.SetNewData(bf);
        foundGc.Add(name);
        Console.WriteLine($"{name}: GrantedCardCount {oldVal} -> {newValGc}");
    }

    foreach (var missing in wantIdsGc.Except(foundGc))
    {
        Console.WriteLine($"WARNING: {missing} not found, not modified");
    }

    bunGc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileGc.file);
    string tmpPathGc = bpathGc + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathGc))
    {
        bunGc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathGc}. Move it over {bpathGc} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setstatchangetype")
{
    // args: setstatchangetype <bundlePath> <newStatsType> <assetId1> [assetId2 ...]
    // Sets Effects[0].StatusEffectConfig.StatChanges[0].StatsType directly -
    // for a StatusEffect/CharacterStats card whose StatChange targets the
    // wrong CreatureStatsType entirely (not just the wrong amount, which
    // setcardvalue already covers). Found 2026-11-28 on Cry of the Banes
    // (WYL11): its StatChange targeted ActionPoints (12, the LIVE per-turn
    // pool) instead of RefillActionPoints (11, the per-turn refill base) -
    // BaseCreatureStats.ResetActionPoints() SETS ActionPoints FROM
    // RefillActionPoints at the start of each creature's own turn, so a
    // debuff applied to ActionPoints while it ISN'T the target's turn gets
    // silently overwritten/erased the moment their turn actually starts -
    // confirmed live (Sean: target "didn't lose any ap"). The one real
    // precedent for a persistent AP debuff (ITM18 Heavy Plate Armour)
    // targets RefillActionPoints for exactly this reason.
    string bpathSct = args[1];
    int newStatsTypeSct = int.Parse(args[2]);
    var wantIdsSct = args.Skip(3).ToHashSet();

    var amSct = new AssetsManager();
    var bunSct = amSct.LoadBundleFile(bpathSct);
    var afileSct = amSct.LoadAssetsFileFromBundle(bunSct, 0);

    var foundSct = new HashSet<string>();
    foreach (var info in afileSct.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSct.GetBaseField(afileSct, info);
        var name = bf["m_Name"].AsString;
        if (!wantIdsSct.Contains(name)) continue;

        var eff0 = bf["CardData"]["Effects"]["Array"].Children[0];
        var statChanges = eff0["StatusEffectConfig"]["StatChanges"]["_list"]["Array"];
        int oldVal = statChanges.Children[0]["StatsType"].AsInt;
        statChanges.Children[0]["StatsType"].AsInt = newStatsTypeSct;
        info.SetNewData(bf);
        foundSct.Add(name);
        Console.WriteLine($"{name}: StatChanges[0].StatsType {oldVal} -> {newStatsTypeSct}");
    }

    foreach (var missing in wantIdsSct.Except(foundSct))
    {
        Console.WriteLine($"WARNING: {missing} not found, not modified");
    }

    bunSct.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSct.file);
    string tmpPathSct = bpathSct + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathSct))
    {
        bunSct.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathSct}. Move it over {bpathSct} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "seteffecttype")
{
    // args: seteffecttype <bundlePath> <outputPath> <assetId> <effectIndex> <newPersistentTypeName>
    // Sets Effects[effectIndex].StatusEffectConfig._type (the string-
    // serialized PersistentEffectType, e.g. "SimpleEffect"/"StatTickEffect"
    // /"StatStealEffect"/"EndTurnAdjacentOpponentEffect") directly, by
    // explicit effect index - the generic sibling to seteffectsimpletype/
    // seteffectperiodicstat/seteffectadjacent, needed when a cloned
    // donor's OWN _type doesn't match what the new slot is being
    // retargeted to (e.g. cloning a StatStealEffect-shaped donor to make
    // a new SimpleEffect slot - seteffectsimpletype alone only touches
    // _simpleEffectType, leaving the outer _type wrong).
    string bpathSt = args[1];
    string outPathSt = args[2];
    string cardIdSt = args[3];
    int effectIndexSt = int.Parse(args[4]);
    string newTypeSt = args[5];

    var amSt = new AssetsManager();
    var bunSt = amSt.LoadBundleFile(bpathSt);
    var afileSt = amSt.LoadAssetsFileFromBundle(bunSt, 0);

    bool foundSt = false;
    foreach (var info in afileSt.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSt.GetBaseField(afileSt, info);
        if (bf["m_Name"].AsString != cardIdSt) continue;

        var effectsSt = bf["CardData"]["Effects"]["Array"];
        if (effectIndexSt < 0 || effectIndexSt >= effectsSt.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdSt} only has {effectsSt.Children.Count} effect(s), index {effectIndexSt} out of range - not modified.");
            return;
        }
        var typeField = effectsSt.Children[effectIndexSt]["StatusEffectConfig"]["_type"];
        string oldTypeSt = typeField.AsString;
        typeField.AsString = newTypeSt;
        info.SetNewData(bf);
        foundSt = true;
        Console.WriteLine($"{cardIdSt}: Effects[{effectIndexSt}].StatusEffectConfig._type '{oldTypeSt}' -> '{newTypeSt}'");
        break;
    }
    if (!foundSt) { Console.WriteLine($"WARNING: {cardIdSt} not found, not modified"); return; }

    bunSt.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSt.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSt)!);
    using (var writer = new AssetsFileWriter(outPathSt))
    {
        bunSt.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSt}. Move it over {bpathSt} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "seteffectsimpletype")
{
    // args: seteffectsimpletype <bundlePath> <outputPath> <assetId> <effectIndex> <newSimpleEffectTypeName>
    // Sets Effects[effectIndex].StatusEffectConfig._simpleEffectType by
    // explicit array index - needed once a card has 2+ effects, since every
    // array element's dotted field path looks identical ("Array.data...",
    // an AssetTypeValueField quirk) and can't be disambiguated by a plain
    // string path the way setfield/setintfield do. Added 2026-11-28 for
    // Brother Fennick: self-cloned its own single PoisonImmunity effect to
    // get a second slot with the right shape, then needed to retarget just
    // that second copy's _simpleEffectType to RotDamageImmunity without
    // touching the first (still PoisonImmunity).
    string bpathEst = args[1];
    string outPathEst = args[2];
    string cardIdEst = args[3];
    int effectIndexEst = int.Parse(args[4]);
    string newTypeEst = args[5];

    var amEst = new AssetsManager();
    var bunEst = amEst.LoadBundleFile(bpathEst);
    var afileEst = amEst.LoadAssetsFileFromBundle(bunEst, 0);

    bool foundEst = false;
    foreach (var info in afileEst.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amEst.GetBaseField(afileEst, info);
        if (bf["m_Name"].AsString != cardIdEst) continue;

        var effectsEst = bf["CardData"]["Effects"]["Array"];
        if (effectIndexEst < 0 || effectIndexEst >= effectsEst.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdEst} only has {effectsEst.Children.Count} effect(s), index {effectIndexEst} out of range - not modified.");
            return;
        }
        var simpleTypeField = effectsEst.Children[effectIndexEst]["StatusEffectConfig"]["_simpleEffectType"];
        string oldTypeEst = simpleTypeField.AsString;
        simpleTypeField.AsString = newTypeEst;
        info.SetNewData(bf);
        foundEst = true;
        Console.WriteLine($"{cardIdEst}: Effects[{effectIndexEst}].StatusEffectConfig._simpleEffectType '{oldTypeEst}' -> '{newTypeEst}'");
        break;
    }
    if (!foundEst) { Console.WriteLine($"WARNING: {cardIdEst} not found, not modified"); return; }

    bunEst.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileEst.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathEst)!);
    using (var writer = new AssetsFileWriter(outPathEst))
    {
        bunEst.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathEst}. Move it over {bpathEst} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "seteffectperiodicstat")
{
    // args: seteffectperiodicstat <bundlePath> <outputPath> <assetId> <effectIndex> <newStatsType> <newStatsAmount>
    // Sets Effects[effectIndex].StatusEffectConfig.PeriodicStatChanges[0]
    // .StatsType AND .StatsAmount together, by explicit array index - the
    // periodic-effect sibling to seteffectsimpletype (needed once a card
    // has 2+ effects, since array elements can't be disambiguated by a
    // plain dotted field path). Added 2026-11-28 for Brother Fennick:
    // retargeting his second effect from RotDamageImmunity (SimpleEffect)
    // to a clean, unconditional Dawn-triggered -1 Rot/turn, cloned from the
    // real Lord's Scepter (ITM22)'s own DawnEffect/Gold+1 effect at index 1
    // via replaceeffectfromdonor first, then this command retargets both
    // the stat and the amount in one call.
    string bpathEps = args[1];
    string outPathEps = args[2];
    string cardIdEps = args[3];
    int effectIndexEps = int.Parse(args[4]);
    int newStatsTypeEps = int.Parse(args[5]);
    int newStatsAmountEps = int.Parse(args[6]);

    var amEps = new AssetsManager();
    var bunEps = amEps.LoadBundleFile(bpathEps);
    var afileEps = amEps.LoadAssetsFileFromBundle(bunEps, 0);

    bool foundEps = false;
    foreach (var info in afileEps.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amEps.GetBaseField(afileEps, info);
        if (bf["m_Name"].AsString != cardIdEps) continue;

        var effectsEps = bf["CardData"]["Effects"]["Array"];
        if (effectIndexEps < 0 || effectIndexEps >= effectsEps.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdEps} only has {effectsEps.Children.Count} effect(s), index {effectIndexEps} out of range - not modified.");
            return;
        }
        var periodicEps = effectsEps.Children[effectIndexEps]["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"];
        if (periodicEps.Children.Count == 0)
        {
            Console.WriteLine($"WARNING: {cardIdEps} Effects[{effectIndexEps}] has no PeriodicStatChanges entries - not modified.");
            return;
        }
        int oldTypeEps = periodicEps.Children[0]["StatsType"].AsInt;
        int oldAmountEps = periodicEps.Children[0]["StatsAmount"].AsInt;
        periodicEps.Children[0]["StatsType"].AsInt = newStatsTypeEps;
        periodicEps.Children[0]["StatsAmount"].AsInt = newStatsAmountEps;
        info.SetNewData(bf);
        foundEps = true;
        Console.WriteLine($"{cardIdEps}: Effects[{effectIndexEps}].PeriodicStatChanges[0] StatsType {oldTypeEps} -> {newStatsTypeEps}, StatsAmount {oldAmountEps} -> {newStatsAmountEps}");
        break;
    }
    if (!foundEps) { Console.WriteLine($"WARNING: {cardIdEps} not found, not modified"); return; }

    bunEps.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileEps.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathEps)!);
    using (var writer = new AssetsFileWriter(outPathEps))
    {
        bunEps.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathEps}. Move it over {bpathEps} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "seteffectadjacent")
{
    // args: seteffectadjacent <bundlePath> <outputPath> <assetId> <effectIndex> <newPersistentTypeName> <adjacentEffectTypeInt> <specialStatusTypeInt>
    // Sets Effects[effectIndex].StatusEffectConfig._type (string, e.g.
    // "EndTurnAdjacentOpponentEffect" = PersistentEffectType 24) AND the
    // sibling EndTurnAdjacentOpponentEffectType/
    // EndTurnAdjacentOpponentSpecialStatusType fields (plain Int32s, NOT
    // string-serialized like _type/_simpleEffectType/etc. - confirmed via
    // a full-game scanfield scan: every single real card has both at
    // literal "0", never a readable enum name, unlike the string-backed
    // _type family). Added 2026-11-29 for Creedspeaker of the Blighted's
    // "poisons anyone who ends their turn adjacent" mechanic - the FIRST
    // card in the whole 45-card set (and, per that same scan, the first
    // card in the ENTIRE game including all 219 real cards) to ever set
    // EndTurnAdjacentOpponentEffectType to a non-zero value, so there was
    // no real donor to clone this specific configuration from - add/clone
    // a plain effect slot for shape first (addeffectfromdonor/
    // replaceeffectfromdonor), then set its real values here.
    string bpathSa = args[1];
    string outPathSa = args[2];
    string cardIdSa = args[3];
    int effectIndexSa = int.Parse(args[4]);
    string newTypeSa = args[5];
    int adjacentEffectTypeSa = int.Parse(args[6]);
    int specialStatusTypeSa = int.Parse(args[7]);

    var amSa = new AssetsManager();
    var bunSa = amSa.LoadBundleFile(bpathSa);
    var afileSa = amSa.LoadAssetsFileFromBundle(bunSa, 0);

    bool foundSa = false;
    foreach (var info in afileSa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSa.GetBaseField(afileSa, info);
        if (bf["m_Name"].AsString != cardIdSa) continue;

        var effectsSa = bf["CardData"]["Effects"]["Array"];
        if (effectIndexSa < 0 || effectIndexSa >= effectsSa.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdSa} only has {effectsSa.Children.Count} effect(s), index {effectIndexSa} out of range - not modified.");
            return;
        }
        var sec = effectsSa.Children[effectIndexSa]["StatusEffectConfig"];
        string oldTypeSa = sec["_type"].AsString;
        int oldAdjSa = sec["EndTurnAdjacentOpponentEffectType"].AsInt;
        int oldStatusSa = sec["EndTurnAdjacentOpponentSpecialStatusType"].AsInt;
        sec["_type"].AsString = newTypeSa;
        sec["EndTurnAdjacentOpponentEffectType"].AsInt = adjacentEffectTypeSa;
        sec["EndTurnAdjacentOpponentSpecialStatusType"].AsInt = specialStatusTypeSa;
        info.SetNewData(bf);
        foundSa = true;
        Console.WriteLine($"{cardIdSa}: Effects[{effectIndexSa}].StatusEffectConfig._type '{oldTypeSa}' -> '{newTypeSa}', EndTurnAdjacentOpponentEffectType {oldAdjSa} -> {adjacentEffectTypeSa}, EndTurnAdjacentOpponentSpecialStatusType {oldStatusSa} -> {specialStatusTypeSa}");
        break;
    }
    if (!foundSa) { Console.WriteLine($"WARNING: {cardIdSa} not found, not modified"); return; }

    bunSa.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSa.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSa)!);
    using (var writer = new AssetsFileWriter(outPathSa))
    {
        bunSa.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSa}. Move it over {bpathSa} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "seteffecttilecontext")
{
    // args: seteffecttilecontext <bundlePath> <outputPath> <assetId> <effectIndex> <newTileContextFlags>
    // Sets Effects[effectIndex].StatusEffectConfig.TileContext - the
    // TileTypeFlags BITMASK (not plain TileType!) that gates whether a
    // StatTickEffect/EnterTileEffect or a tile-scoped DiceBuff is
    // currently active, confirmed real via the shipped FOL15 Miner
    // ("In Mountains, gain +1 Gold and +1 Shield": both its Effects[]
    // entries carry TileContext=4=Mountains) and via decompile
    // (StatusEffect.IsActive() calls TileManager.TileTypeMatchesTileFlags
    // (DetermineCurrentTile().Type, this._tileContext) to decide whether
    // the effect currently applies). Added 2026-11-28 for The Charm-Seller.
    string bpathTc = args[1];
    string outPathTc = args[2];
    string cardIdTc = args[3];
    int effectIndexTc = int.Parse(args[4]);
    int newTileContextTc = int.Parse(args[5]);

    var amTc = new AssetsManager();
    var bunTc = amTc.LoadBundleFile(bpathTc);
    var afileTc = amTc.LoadAssetsFileFromBundle(bunTc, 0);

    bool foundTc = false;
    foreach (var info in afileTc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amTc.GetBaseField(afileTc, info);
        if (bf["m_Name"].AsString != cardIdTc) continue;

        var effectsTc = bf["CardData"]["Effects"]["Array"];
        if (effectIndexTc < 0 || effectIndexTc >= effectsTc.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdTc} only has {effectsTc.Children.Count} effect(s), index {effectIndexTc} out of range - not modified.");
            return;
        }
        var cfgTc = effectsTc.Children[effectIndexTc]["StatusEffectConfig"];
        int oldTc = cfgTc["TileContext"].AsInt;
        cfgTc["TileContext"].AsInt = newTileContextTc;
        info.SetNewData(bf);
        foundTc = true;
        Console.WriteLine($"{cardIdTc}: Effects[{effectIndexTc}].StatusEffectConfig.TileContext {oldTc} -> {newTileContextTc}");
        break;
    }
    if (!foundTc) { Console.WriteLine($"WARNING: {cardIdTc} not found, not modified"); return; }

    bunTc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileTc.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathTc)!);
    using (var writer = new AssetsFileWriter(outPathTc))
    {
        bunTc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathTc}. Move it over {bpathTc} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setperiodicstattype")
{
    // args: setperiodicstattype <bundlePath> <outputPath> <newStatsType> <assetId1> [assetId2 ...]
    // Sibling to setstatchangetype, but for Effects[0].StatusEffectConfig.
    // PeriodicStatChanges[0].StatsType (StatTickEffect cards, a per-turn
    // recurring gain, rather than StatChanges[0] which is a one-time/
    // persistent CharacterStats delta). Added 2026-11-28 for Circlet of the
    // New Canopy: no real card anywhere uses a flat one-time permanent
    // CharacterStats Magic bonus - every real Magic-granting item
    // (e.g. Wyldfyre Staff) uses this StatTickEffect/PeriodicStatChanges
    // shape instead (a recurring per-turn gain, not a one-time bump).
    // Cloned the real Torch (ITM40, a plain Gold/1 Item granting +1 Gold
    // per turn via this exact shape) onto the target via
    // replaceeffectfromdonor first, then this command retargets
    // PeriodicStatChanges[0].StatsType from Gold to whatever stat the card
    // actually wants (StatsAmount itself usually needs no change if it
    // already matches, e.g. Torch's +1 is also our +1).
    string bpathPt = args[1];
    string outPathPt = args[2];
    int newStatsTypePt = int.Parse(args[3]);
    var wantIdsPt = args.Skip(4).ToHashSet();

    var amPt = new AssetsManager();
    var bunPt = amPt.LoadBundleFile(bpathPt);
    var afilePt = amPt.LoadAssetsFileFromBundle(bunPt, 0);

    var foundPt = new HashSet<string>();
    foreach (var info in afilePt.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amPt.GetBaseField(afilePt, info);
        var name = bf["m_Name"].AsString;
        if (!wantIdsPt.Contains(name)) continue;

        var eff0 = bf["CardData"]["Effects"]["Array"].Children[0];
        var periodicChanges = eff0["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"];
        int oldVal = periodicChanges.Children[0]["StatsType"].AsInt;
        periodicChanges.Children[0]["StatsType"].AsInt = newStatsTypePt;
        info.SetNewData(bf);
        foundPt.Add(name);
        Console.WriteLine($"{name}: PeriodicStatChanges[0].StatsType {oldVal} -> {newStatsTypePt}");
    }

    foreach (var missing in wantIdsPt.Except(foundPt))
    {
        Console.WriteLine($"WARNING: {missing} not found, not modified");
    }

    bunPt.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afilePt.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathPt)!);
    using (var writer = new AssetsFileWriter(outPathPt))
    {
        bunPt.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathPt}. Move it over {bpathPt} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "fixsimpleeffect")
{
    // args: fixsimpleeffect <bundlePath> <assetId> <newSimpleEffectTypeName>
    // One-off fix for a follower test card's _simpleEffectType string.
    // TESTCHARM was built with "SettlementGoldBoost" (SimplePersistentEffectType=21)
    // which is dead code - zero references anywhere in the decompiled game,
    // never actually checked by the settlement-income calculation. The real
    // trait that boosts settlement Gold+Prestige income is
    // "BonusGoldAndPrestigeIncome" (23), confirmed via Tile.get_SettlementBonusIncome/
    // get_SettlementBonusPrestige both calling DoesGrantSimplePersistentEffect(23).
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process exits.
    string bpathFx = args[1];
    string wantIdFx = args[2];
    string newEffectFx = args[3];

    var amFx = new AssetsManager();
    var bunFx = amFx.LoadBundleFile(bpathFx);
    var afileFx = amFx.LoadAssetsFileFromBundle(bunFx, 0);

    bool foundFx = false;
    foreach (var info in afileFx.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amFx.GetBaseField(afileFx, info);
        if (bf["m_Name"].AsString != wantIdFx) continue;

        var statusConfig = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        string oldVal = statusConfig["_simpleEffectType"].AsString;
        statusConfig["_simpleEffectType"].AsString = newEffectFx;
        info.SetNewData(bf);
        foundFx = true;
        Console.WriteLine($"{wantIdFx}: _simpleEffectType '{oldVal}' -> '{newEffectFx}'");
        break;
    }
    if (!foundFx) Console.WriteLine($"WARNING: {wantIdFx} not found, not modified");

    bunFx.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileFx.file);
    string tmpPathFx = bpathFx + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathFx))
    {
        bunFx.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathFx}. Move it over {bpathFx} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "fixcourierpassive")
{
    // args: fixcourierpassive <bundlePath>
    // Rewrites the existing TESTCOURIER card's passive from the old
    // (confirmed-harmful) NeverRetreat to EscapePerilEffect + Wits+1, per
    // Fable's design call. Trigger confirmed real (FOL09 Bard uses it), but
    // FOL09 pairs it with an EMPTY stat-change list - this is the actual
    // thing being tested: does a stat gain even fire on this trigger.
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process
    // exits.
    string bpathCo = args[1];

    var amCo = new AssetsManager();
    var bunCo = amCo.LoadBundleFile(bpathCo);
    var afileCo = amCo.LoadAssetsFileFromBundle(bunCo, 0);

    bool foundCo = false;
    foreach (var info in afileCo.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCo.GetBaseField(afileCo, info);
        if (bf["m_Name"].AsString != "TESTCOURIER") continue;

        bf["CardData"]["DebugName"].AsString = "Test: Follower Passive (EscapePeril->Wits)";
        var statusConfig = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        statusConfig["_type"].AsString = "StatTickEffect";
        statusConfig["_statTickEffectType"].AsString = "EscapePerilEffect";
        statusConfig["_simpleEffectType"].AsString = "";
        statusConfig["_grantedCardEffectType"].AsString = "";
        var periodic = statusConfig["PeriodicStatChanges"]["_list"]["Array"];
        if (periodic.Children.Count > 0)
        {
            periodic.Children[0]["StatsType"].AsInt = 4; // Wits
            periodic.Children[0]["StatsAmount"].AsInt = 1;
        }
        info.SetNewData(bf);
        foundCo = true;
        Console.WriteLine("TESTCOURIER: rewritten to EscapePerilEffect -> Wits+1");
        break;
    }
    if (!foundCo) Console.WriteLine("WARNING: TESTCOURIER not found, not modified");

    bunCo.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCo.file);
    string tmpPathCo = bpathCo + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathCo))
    {
        bunCo.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathCo}. Move it over {bpathCo} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "fixcourierpassive3")
{
    // args: fixcourierpassive3 <bundlePath>
    // Real bug found: TESTCOURIER's PeriodicStatChanges list was Children.Clear()'d
    // when it was first built (correct at the time - NeverRetreat is a
    // SimpleEffect, doesn't use that list). Both fixcourierpassive and
    // fixcourierpassive2 since then only conditionally modified an EXISTING
    // entry (if periodic.Children.Count > 0) - which was never true here,
    // so neither fix ever actually added a stat change. The trigger swap
    // worked both times; the reward never did. This is also why the
    // EscapePeril->Wits test showed no stat gain - not a real game
    // limitation, just this same bug, so that earlier finding is retracted
    // pending a real test. This version clones a real populated entry from
    // TESTWARDEN (which has one, since its FOL17 donor had one) and Adds it
    // rather than conditionally modifying, so it works regardless of
    // starting list length. Also sets _simpleEffectType to the real "None"
    // enum member instead of empty string, in case an unparseable empty
    // string was causing a fallback/stale display somewhere.
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process
    // exits.
    string bpathCo3 = args[1];

    var amCo3 = new AssetsManager();
    var bunCo3 = amCo3.LoadBundleFile(bpathCo3);
    var afileCo3 = amCo3.LoadAssetsFileFromBundle(bunCo3, 0);

    AssetTypeValueField? donorPeriodicEntry = null;
    foreach (var info in afileCo3.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCo3.GetBaseField(afileCo3, info);
        if (bf["m_Name"].AsString != "TESTWARDEN") continue;
        var donorPeriodic = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"];
        if (donorPeriodic.Children.Count > 0) donorPeriodicEntry = donorPeriodic.Children[0].Clone();
        break;
    }
    if (donorPeriodicEntry == null)
    {
        Console.WriteLine("ERROR: could not find a populated PeriodicStatChanges entry on TESTWARDEN to clone from");
        return;
    }

    bool foundCo3 = false;
    foreach (var info in afileCo3.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCo3.GetBaseField(afileCo3, info);
        if (bf["m_Name"].AsString != "TESTCOURIER") continue;

        bf["CardData"]["DebugName"].AsString = "Test: Follower Passive (Dawn->Wits+1, fixed)";
        var statusConfig = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        statusConfig["_type"].AsString = "StatTickEffect";
        statusConfig["_statTickEffectType"].AsString = "DawnEffect";
        statusConfig["_simpleEffectType"].AsString = "None";
        statusConfig["_statStealEffectType"].AsString = "None";
        statusConfig["_grantedCardEffectType"].AsString = "None";
        var periodic = statusConfig["PeriodicStatChanges"]["_list"]["Array"];
        periodic.Children.Clear();
        var newEntry = donorPeriodicEntry.Clone();
        newEntry["StatsType"].AsInt = 4; // Wits
        newEntry["StatsAmount"].AsInt = 1;
        periodic.Children.Add(newEntry);

        info.SetNewData(bf);
        foundCo3 = true;
        Console.WriteLine($"TESTCOURIER: rewritten to DawnEffect -> Wits+1, PeriodicStatChanges now has {periodic.Children.Count} entr(y/ies)");
        break;
    }
    if (!foundCo3) Console.WriteLine("WARNING: TESTCOURIER not found, not modified");

    bunCo3.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCo3.file);
    string tmpPathCo3 = bpathCo3 + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathCo3))
    {
        bunCo3.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathCo3}. Move it over {bpathCo3} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "fixcourierpassive2")
{
    // args: fixcourierpassive2 <bundlePath>
    // 3rd candidate for Vanished Courier's passive: both EscapePeril->Wits
    // (live-tested, no stat gain fired) and settlement-defense->Fight
    // (precedent turned out to be DiceBuff-based, not StatChanges) failed.
    // This rewrites TESTCOURIER to the same "DawnEffect" StatTick trigger +
    // populated PeriodicStatChanges pairing already proven twice this
    // session (real precedent ITM10, live-tested via The Charm-Seller) -
    // just Wits+1 instead of Gold+1, to keep the two followers distinct.
    // In-place edit; game must be closed (file lock) before running; writes
    // to a sibling .tmp path, caller moves it into place after this process
    // exits.
    string bpathCo2 = args[1];

    var amCo2 = new AssetsManager();
    var bunCo2 = amCo2.LoadBundleFile(bpathCo2);
    var afileCo2 = amCo2.LoadAssetsFileFromBundle(bunCo2, 0);

    bool foundCo2 = false;
    foreach (var info in afileCo2.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCo2.GetBaseField(afileCo2, info);
        if (bf["m_Name"].AsString != "TESTCOURIER") continue;

        bf["CardData"]["DebugName"].AsString = "Test: Follower Passive (Dawn->Wits+1)";
        var statusConfig = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        statusConfig["_type"].AsString = "StatTickEffect";
        statusConfig["_statTickEffectType"].AsString = "DawnEffect";
        statusConfig["_simpleEffectType"].AsString = "";
        statusConfig["_grantedCardEffectType"].AsString = "";
        var periodic = statusConfig["PeriodicStatChanges"]["_list"]["Array"];
        if (periodic.Children.Count > 0)
        {
            periodic.Children[0]["StatsType"].AsInt = 4; // Wits
            periodic.Children[0]["StatsAmount"].AsInt = 1;
        }
        info.SetNewData(bf);
        foundCo2 = true;
        Console.WriteLine("TESTCOURIER: rewritten to DawnEffect -> Wits+1");
        break;
    }
    if (!foundCo2) Console.WriteLine("WARNING: TESTCOURIER not found, not modified");

    bunCo2.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCo2.file);
    string tmpPathCo2 = bpathCo2 + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathCo2))
    {
        bunCo2.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathCo2}. Move it over {bpathCo2} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "settargeting")
{
    // args: settargeting <bundlePath> <assetId> <targetType> <creatureTarget>
    // One-off fix for cards built with the wrong TargetType/CreatureTarget
    // (TargetType=0/CreatureTarget=0 is NOT "no target needed" - it's
    // unplayable, "can't play that here"). In-place edit; game must be
    // closed (file lock) before running; writes to a sibling .tmp path,
    // caller moves it into place after this process exits.
    string bpathTg = args[1];
    string wantIdTg = args[2];
    int targetTypeTg = int.Parse(args[3]);
    int creatureTargetTg = int.Parse(args[4]);

    var amTg = new AssetsManager();
    var bunTg = amTg.LoadBundleFile(bpathTg);
    var afileTg = amTg.LoadAssetsFileFromBundle(bunTg, 0);

    bool foundTg = false;
    foreach (var info in afileTg.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amTg.GetBaseField(afileTg, info);
        if (bf["m_Name"].AsString != wantIdTg) continue;

        bf["CardData"]["TargetType"].AsInt = targetTypeTg;
        bf["CardData"]["CreatureTarget"].AsInt = creatureTargetTg;
        info.SetNewData(bf);
        foundTg = true;
        Console.WriteLine($"{wantIdTg}: TargetType/CreatureTarget -> {targetTypeTg}/{creatureTargetTg}");
        break;
    }
    if (!foundTg) Console.WriteLine($"WARNING: {wantIdTg} not found, not modified");

    bunTg.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileTg.file);
    string tmpPathTg = bpathTg + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathTg))
    {
        bunTg.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathTg}. Move it over {bpathTg} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setdeckcounts")
{
    // args: setdeckcounts <bundlePath> <newCount> <assetId1> [assetId2 ...]
    // In-place edit of a live gamedatabase.unity3d - bumps DeckCount for the
    // given cards so they show up almost immediately instead of waiting on
    // real shuffle odds. Game must be closed (file lock) before running.
    string bpathS = args[1];
    int newCount = int.Parse(args[2]);
    var wantIds = args.Skip(3).ToHashSet();

    var amS = new AssetsManager();
    var bunS = amS.LoadBundleFile(bpathS);
    var afileS = amS.LoadAssetsFileFromBundle(bunS, 0);

    var found = new HashSet<string>();
    foreach (var info in afileS.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amS.GetBaseField(afileS, info);
        var name = bf["m_Name"].AsString;
        if (!wantIds.Contains(name)) continue;

        int oldCount = bf["CardData"]["DeckCount"].AsInt;
        bf["CardData"]["DeckCount"].AsInt = newCount;
        info.SetNewData(bf);
        found.Add(name);
        Console.WriteLine($"{name}: DeckCount {oldCount} -> {newCount}");
    }

    foreach (var missing in wantIds.Except(found))
    {
        Console.WriteLine($"WARNING: {missing} not found, not modified");
    }

    bunS.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileS.file);
    // Can't write back to bpathS directly - AssetsManager keeps a read
    // handle open on it for the lifetime of this process, so opening a
    // second (write) handle to the same path self-conflicts. Write to a
    // sibling temp path instead; caller moves it into place after this
    // process exits and releases the handle.
    string tmpPathS = bpathS + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathS))
    {
        bunS.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathS}. Move it over {bpathS} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "buildwyl22")
{
    // args: buildwyl22 <bundlePath> <deckCount>
    // WYL22 (Whispered Blame) exists in WyldCardBuilder.cs's source but was
    // never actually registered into the live gamedatabase.unity3d - only
    // WYL01-12 are deployed there (confirmed via setdeckcounts warnings on
    // WYL13-24, all "not found"). Running the full buildwyld batch against
    // the live db would re-register WYL01-12 as duplicates, so this adds
    // just WYL22, using the exact same donor/recipe as WyldCardBuilder.cs's
    // own WYL22 block (donor=TRK11, StealStat Prestige+1, Cost
    // Gold/3, SaveKey 822, AtlasName Card_WYL22) - just with DeckCount set
    // directly from the command line instead of the original's 2, so it's
    // effectively guaranteed to be drawn for testing. In-place edit; game
    // must be closed (file lock) before running; writes to a sibling .tmp
    // path, caller moves it into place after this process exits.
    string bpathW22 = args[1];
    int deckCountW22 = int.Parse(args[2]);

    var amW22 = new AssetsManager();
    var bunW22 = amW22.LoadBundleFile(bpathW22);
    var afileW22 = amW22.LoadAssetsFileFromBundle(bunW22, 0);

    AssetFileInfo? bundleInfoW22 = null;
    AssetFileInfo? trk11InfoW22 = null;
    AssetFileInfo? con08InfoW22 = null;
    foreach (var info in afileW22.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoW22 = info; }
        if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            var bf0 = amW22.GetBaseField(afileW22, info);
            var nm = bf0["m_Name"].AsString;
            if (nm == "TRK11") trk11InfoW22 = info;
            if (nm == "CON08") con08InfoW22 = info;
            if (nm == "WYL22")
            {
                Console.WriteLine("WYL22 already exists in this database - not adding a duplicate.");
                return;
            }
        }
    }
    if (trk11InfoW22 == null) throw new Exception("Donor TRK11 not found");
    if (con08InfoW22 == null) throw new Exception("CON08 (type/container template) not found");

    var bundleFieldW22 = amW22.GetBaseField(afileW22, bundleInfoW22!);
    var containerArrayW22 = bundleFieldW22["m_Container"]["Array"];

    AssetTypeValueField? con08EntryW22 = null;
    foreach (var e in containerArrayW22.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == con08InfoW22.PathId) { con08EntryW22 = e; break; }
    }

    var existingIdsW22 = new HashSet<long>();
    var existingSaveKeysW22 = new HashSet<string>();
    foreach (var info in afileW22.file.AssetInfos)
    {
        existingIdsW22.Add(info.PathId);
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf1 = amW22.GetBaseField(afileW22, info);
        var sgk = bf1["SaveGameKey"];
        if (!sgk.IsDummy) existingSaveKeysW22.Add(sgk.AsString);
    }

    long newIdW22 = 800000000022;
    while (existingIdsW22.Contains(newIdW22)) newIdW22++;
    string saveKeyW22 = "822";
    while (existingSaveKeysW22.Contains(saveKeyW22)) saveKeyW22 = "X" + saveKeyW22;

    // Same recipe as WyldCardBuilder.cs's own WYL22 block: clone TRK11's
    // field data (StealStat effect shape), set the Prestige/1 pairing,
    // cost, and identity - only DeckCount differs (command-line value
    // instead of the original design's 2).
    var trk11FieldW22 = amW22.GetBaseField(afileW22, trk11InfoW22);
    var fW22 = trk11FieldW22.Clone();
    var effW22 = fW22["CardData"]["Effects"]["Array"].Children[0];
    effW22["InstantStatsType"].AsInt = 10; // Prestige
    effW22["InstantStatsChangeAmount"].AsInt = 1;
    fW22["CardData"]["DeckCount"].AsInt = deckCountW22;
    fW22["CardData"]["Cost"]["Type"].AsInt = 1;
    fW22["CardData"]["Cost"]["StatsType"].AsInt = 8; // Gold
    fW22["CardData"]["Cost"]["Value"].AsInt = 3;

    fW22["m_Name"].AsString = "WYL22";
    fW22["CardData"]["AssetIdString"].AsString = "WYL22";
    fW22["CardData"]["DebugName"].AsString = "Whispered Blame";
    fW22["SaveGameKey"].AsString = saveKeyW22;
    fW22["_name"].AsString = "CARD_WYL22_NAME";
    fW22["Description"].AsString = "CARD_WYL22_DESCRIPTION";
    fW22["TargetText"].AsString = "CARD_WYL22_TARGETTEXT";
    fW22["_flavorText"].AsString = "CARD_WYL22_FLAVORTEXT";
    fW22["_flavorTextAuthor"].AsString = "CARD_WYL22_FLAVORTEXTAUTHOR";
    fW22["_statusFeedPlayedToCreature"].AsString = "CARD_WYL22_STATUSFEEDPLAYEDTOCREATURE";
    fW22["_statusFeedPlayedToTile"].AsString = "CARD_WYL22_STATUSFEEDPLAYEDTOTILE";
    fW22["_animationConfig"]["AtlasName"].AsString = "Card_WYL22";

    var newInfoW22 = AssetFileInfo.Create(afileW22.file, newIdW22, con08InfoW22.TypeId, con08InfoW22.ScriptTypeIndex, null, false);
    newInfoW22.TypeIdOrIndex = con08InfoW22.TypeIdOrIndex;
    newInfoW22.SetNewData(fW22);
    afileW22.file.Metadata.AddAssetInfo(newInfoW22);

    var newEntryW22 = con08EntryW22!.Clone();
    newEntryW22["first"].AsString = "assets/resourcebundles/gamedatabase/cards/wyl22.asset";
    newEntryW22["second"]["asset"]["m_PathID"].AsLong = newIdW22;
    containerArrayW22.Children.Add(newEntryW22);

    Console.WriteLine($"Built WYL22 (Whispered Blame): PathId={newIdW22} SaveKey={saveKeyW22} DeckCount={deckCountW22}");

    bundleInfoW22!.SetNewData(bundleFieldW22);
    bunW22.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileW22.file);
    string tmpPathW22 = bpathW22 + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathW22))
    {
        bunW22.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathW22}. Move it over {bpathW22} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "listcards")
{
    // args: listcards <bundlePath> [namePrefix]
    // Read-only. Lists every MonoBehaviour card (optionally filtered by a
    // case-insensitive m_Name prefix) with its DeckCount, sorted highest
    // DeckCount first - built to answer "how polluted is this deck" after
    // a long testing session accumulated many high-DeckCount throwaway
    // TEST* cards that could be drowning out whatever's actually being
    // tested right now.
    string bpathL = args[1];
    string? prefixL = args.Length > 2 ? args[2] : null;

    var amL = new AssetsManager();
    var bunL = amL.LoadBundleFile(bpathL);
    var afileL = amL.LoadAssetsFileFromBundle(bunL, 0);

    var rows = new List<(string name, string debugName, int type, int deckCount)>();
    foreach (var info in afileL.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amL.GetBaseField(afileL, info);
        var nm = bf["m_Name"].AsString;
        if (string.IsNullOrEmpty(nm)) continue;
        if (prefixL != null && !nm.StartsWith(prefixL, StringComparison.OrdinalIgnoreCase)) continue;
        var cd = bf["CardData"];
        if (cd.IsDummy) continue;
        rows.Add((nm, cd["DebugName"].AsString, cd["Type"].AsInt, cd["DeckCount"].AsInt));
    }

    foreach (var r in rows.OrderByDescending(r => r.deckCount))
    {
        Console.WriteLine($"{r.name,-16} DeckCount={r.deckCount,-6} Type={r.type,-2} {r.debugName}");
    }
    Console.WriteLine($"\n{rows.Count} card(s) listed. Total DeckCount sum: {rows.Sum(r => r.deckCount)}");
    return;
}

if (args.Length > 0 && args[0] == "dumpallcardsjson")
{
    // args: dumpallcardsjson <gamedatabasePath> <resourcesAssetsPath> <outputJsonPath> [excludePrefix1,excludePrefix2,...]
    // Read-only. Exports every card's full data (name/description/flavor
    // text resolved from the English loc table, cost/stat/tile enums
    // resolved to readable names, not raw ints) as one JSON array - built
    // 2026-09-03 so real base-game card values can be diffed against our
    // own v9 spec cards without touching any external wiki/scrape: this
    // project already has full read access to the exact shipped data.
    // Default exclude prefixes (WYL,TEST) filter out our own cards, so the
    // output is just the real ~176 base-game ones - pass "" explicitly to
    // include everything instead.
    string gdbPathDa = args[1];
    string resPathDa = args[2];
    string outPathDa = args[3];
    var excludePrefixesDa = (args.Length > 4 ? args[4] : "WYL,TEST")
        .Split(',', StringSplitOptions.RemoveEmptyEntries);

    // Load the English string table from resources.assets first (same
    // TextAsset RenameCard.AppendLocEntries writes to), parse its CSV
    // (key,"value" per line - values may contain escaped "" for a literal
    // quote) into a lookup dict.
    var amDa = new AssetsManager();
    amDa.LoadClassPackage(ToolPaths.ClassPackage);
    var afileResDa = amDa.LoadAssetsFile(resPathDa, true);
    amDa.LoadClassDatabaseFromPackage(afileResDa.file.Metadata.UnityVersion);

    AssetFileInfo? englishInfoDa = null;
    foreach (var info in afileResDa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.TextAsset) continue;
        var bf = amDa.GetBaseField(afileResDa, info);
        if (bf["m_Name"].AsString == "English") { englishInfoDa = info; break; }
    }
    if (englishInfoDa == null) { Console.WriteLine("English string table TextAsset not found!"); return; }
    string csvDa = amDa.GetBaseField(afileResDa, englishInfoDa)["m_Script"].AsString;

    var locDa = new Dictionary<string, string>();
    foreach (var line in csvDa.Split('\n'))
    {
        if (line.Length == 0) continue;
        int comma = line.IndexOf(',');
        if (comma < 0) continue;
        string key = line[..comma];
        string val = line[(comma + 1)..].Trim();
        if (val.StartsWith('"') && val.EndsWith('"') && val.Length >= 2)
            val = val[1..^1].Replace("\"\"", "\"");
        locDa[key] = val;
    }
    string Loc(string key) => locDa.TryGetValue(key, out var v) ? v : "";

    // Enums recovered this project (see project-armello-card-modding-technique
    // memory for the full derivation) - resolved here purely for human
    // readability in the JSON output, not used for any write operation.
    string StatName(int v) => v switch {
        0 => "None", 1 => "Fight", 2 => "Health", 3 => "Body", 4 => "Wits", 5 => "Spirit",
        6 => "Magic", 7 => "Rot", 8 => "Gold", 9 => "SpiritStones", 10 => "Prestige",
        11 => "RefillActionPoints", 12 => "ActionPoints", 13 => "OneTimeActionPoints", 14 => "Max",
        _ => $"Unknown({v})"
    };
    string CostTypeName(int v) => v switch { 0 => "None", 1 => "Cost", 2 => "Gain", 3 => "ConsumeAll", _ => $"Unknown({v})" };
    string TileTypeName(int v) => v switch {
        0 => "None", 1 => "Plains", 2 => "Swamp", 3 => "Forest", 4 => "Mountains", 5 => "StoneCircle",
        6 => "Settlement", 7 => "Dungeon", 8 => "ClanCastle", 9 => "KingsPalaceNorth",
        10 => "KingsPalaceEast", 11 => "KingsPalaceSouth", 12 => "KingsPalaceWest", 13 => "King",
        _ => $"Unknown({v})"
    };
    string TeleportTargetName(int v) => v switch { 0 => "Nearest", 1 => "Furthest", _ => $"Unknown({v})" };
    string CardTypeName(int v) => v switch { 0 => "Follower", 1 => "Item", 2 => "ItemSpecial", 3 => "Spell", 4 => "Trickery", _ => $"Unknown({v})" };

    var amGdb = new AssetsManager();
    var bunGdb = amGdb.LoadBundleFile(gdbPathDa);
    var afileGdb = amGdb.LoadAssetsFileFromBundle(bunGdb, 0);

    var cardsOutDa = new List<Dictionary<string, object?>>();
    foreach (var info in afileGdb.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amGdb.GetBaseField(afileGdb, info);
        string idDa = bf["m_Name"].AsString;
        if (string.IsNullOrEmpty(idDa)) continue;
        if (excludePrefixesDa.Any(p => idDa.StartsWith(p, StringComparison.OrdinalIgnoreCase))) continue;
        var cdDa = bf["CardData"];
        if (cdDa.IsDummy) continue;

        var effectsOutDa = new List<Dictionary<string, object?>>();
        foreach (var eff in cdDa["Effects"]["Array"].Children)
        {
            var effRow = new Dictionary<string, object?> { ["type"] = eff["_type"].AsString };
            if (eff["InstantStatsType"].AsInt != 0 || eff["InstantStatsChangeAmount"].AsInt != 0)
            {
                effRow["instantStat"] = StatName(eff["InstantStatsType"].AsInt);
                effRow["instantAmount"] = eff["InstantStatsChangeAmount"].AsInt;
            }
            if (eff["_type"].AsString.Contains("Teleport"))
            {
                effRow["teleportTarget"] = TeleportTargetName(eff["ForcedTeleportTargetType"].AsInt);
                effRow["teleportTile"] = TileTypeName(eff["ForcedTeleportTileType"].AsInt);
            }
            if (eff["CardsToLose"].AsInt != 0) effRow["cardsToLose"] = eff["CardsToLose"].AsInt;
            if (eff["GrantedCardCount"].AsInt != 0)
            {
                effRow["grantedCardCount"] = eff["GrantedCardCount"].AsInt;
                effRow["grantedCardCategory"] = eff["GrantedCardCategory"].AsInt;
            }
            var secDa = eff["StatusEffectConfig"];
            string secTypeDa = secDa["_type"].AsString;
            if (!string.IsNullOrEmpty(secTypeDa)) effRow["statusEffectType"] = secTypeDa;
            string simpleDa = secDa["_simpleEffectType"].AsString;
            if (!string.IsNullOrEmpty(simpleDa) && simpleDa != "None") effRow["simpleEffect"] = simpleDa;
            var statChangesDa = secDa["StatChanges"]["_list"]["Array"];
            if (statChangesDa.Children.Count > 0)
            {
                var sc = statChangesDa.Children[0];
                effRow["statChange"] = $"{StatName(sc["StatsType"].AsInt)} {sc["StatsAmount"].AsInt:+0;-0}";
            }
            var periodicDa = secDa["PeriodicStatChanges"]["_list"]["Array"];
            if (periodicDa.Children.Count > 0)
            {
                var pc = periodicDa.Children[0];
                effRow["periodicStatChange"] = $"{StatName(pc["StatsType"].AsInt)} {pc["StatsAmount"].AsInt:+0;-0}";
            }
            var expiryDa = secDa["ExpiryConditions"]["Array"];
            if (expiryDa.Children.Count > 0)
            {
                var ex = expiryDa.Children[0];
                effRow["expiry"] = ex["Type"].AsInt == 4 ? "permanent" : $"type={ex["Type"].AsInt} duration={ex["Duration"].AsInt}";
            }
            effectsOutDa.Add(effRow);
        }

        cardsOutDa.Add(new Dictionary<string, object?> {
            ["id"] = idDa,
            ["name"] = Loc(bf["_name"].AsString),
            ["debugName"] = cdDa["DebugName"].AsString,
            ["type"] = CardTypeName(cdDa["Type"].AsInt),
            ["deckCount"] = cdDa["DeckCount"].AsInt,
            ["costType"] = CostTypeName(cdDa["Cost"]["Type"].AsInt),
            ["costStat"] = StatName(cdDa["Cost"]["StatsType"].AsInt),
            ["costAmount"] = cdDa["Cost"]["Value"].AsInt,
            ["targetText"] = Loc(bf["TargetText"].AsString),
            ["description"] = Loc(bf["Description"].AsString),
            ["flavorText"] = Loc(bf["_flavorText"].AsString),
            ["flavorTextAuthor"] = Loc(bf["_flavorTextAuthor"].AsString),
            ["targetTypeRaw"] = cdDa["TargetType"].AsInt,
            ["creatureTargetRaw"] = cdDa["CreatureTarget"].AsInt,
            ["tileTargetRaw"] = cdDa["TileTarget"].AsInt,
            ["actionRaw"] = cdDa["Action"].AsInt,
            ["effects"] = effectsOutDa,
        });
    }

    var jsonOptsDa = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
    string jsonOutDa = System.Text.Json.JsonSerializer.Serialize(
        cardsOutDa.OrderBy(c => c["id"]!.ToString()).ToList(), jsonOptsDa);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathDa)!);
    File.WriteAllText(outPathDa, jsonOutDa);
    Console.WriteLine($"Wrote {cardsOutDa.Count} card(s) to {outPathDa}");
    return;
}

if (args.Length > 0 && args[0] == "dumptree")
{
    // args: dumptree <bundlePath> <assetId> <fieldPath, e.g. _animationConfig>
    // Read-only. Recursively prints every leaf field under the given
    // dotted field path, so two cards' full sub-object structure can be
    // diffed directly instead of guessing which field(s) matter based on
    // what existing tooling happens to already read.
    string bpathDt = args[1];
    string wantIdDt = args[2];
    string fieldPathDt = args[3];

    var amDt = new AssetsManager();
    var bunDt = amDt.LoadBundleFile(bpathDt);
    var afileDt = amDt.LoadAssetsFileFromBundle(bunDt, 0);

    void DumpLeaf(AssetTypeValueField f, string path)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            Console.WriteLine($"  {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            var name = child.FieldName;
            DumpLeaf(child, string.IsNullOrEmpty(path) ? name : $"{path}.{name}");
        }
    }

    foreach (var info in afileDt.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amDt.GetBaseField(afileDt, info);
        if (bf["m_Name"].AsString != wantIdDt) continue;

        AssetTypeValueField target = bf;
        foreach (var part in fieldPathDt.Split('.'))
        {
            target = target[part];
        }
        Console.WriteLine($"{wantIdDt}.{fieldPathDt}:");
        DumpLeaf(target, fieldPathDt);
        return;
    }
    Console.WriteLine($"{wantIdDt} not found.");
    return;
}

if (args.Length > 0 && args[0] == "extracttexture")
{
    // args: extracttexture <bundlePath> <outputPngPath>
    // Read-only. Decodes whatever Texture2D is actually embedded in the
    // given art bundle and saves it as a PNG, to directly verify what
    // pixels the game would actually load - rather than inferring from
    // file size/byte-diff alone.
    string bpathEx = args[1];
    string outPngEx = args[2];

    var amEx = new AssetsManager();
    var bunEx = amEx.LoadBundleFile(bpathEx);
    var afileEx = amEx.LoadAssetsFileFromBundle(bunEx, 0);

    AssetFileInfo? texInfoEx = null;
    foreach (var info in afileEx.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.Texture2D) { texInfoEx = info; break; }
    }
    if (texInfoEx == null) { Console.WriteLine("No Texture2D found."); return; }

    var texBaseFieldEx = amEx.GetBaseField(afileEx, texInfoEx);
    var texFileEx = TextureFile.ReadTextureFile(texBaseFieldEx);
    Console.WriteLine($"Texture: {texFileEx.m_Width}x{texFileEx.m_Height} format={(TextureFormat)texFileEx.m_TextureFormat}");

    bool ok = texFileEx.DecodeTextureImage(texFileEx.pictureData, outPngEx, ImageExportType.Png, 100);
    Console.WriteLine(ok ? $"Wrote {outPngEx}" : "Decode failed.");
    return;
}

if (args.Length > 0 && args[0] == "addsignaturetexture")
{
    // args: addsignaturetexture <cardsUnity3dPath> <donorTexturePathId> <newPngPath> <slug> <outputPath>
    // Registers a brand-new artist-signature Texture2D into cards.unity3d
    // (the shared bundle holding EVERY real artist's signature - see
    // "assets/resourcebundles/cards/signatures/<slug>.png" per inspectbundle's
    // container listing) - the missing half of "The Wyld Bunch"'s
    // ArtistAsset registration. addartistcredit (see that command's own
    // comment) already set ArtistAsset.SignatureTextureName="the_wyld_bunch"
    // for our credit entry, but never added the actual image the game
    // looks up by that slug - this is that missing piece.
    //
    // Same clone-and-add pattern as addartistcredit/OldOakBatch (this
    // bundle is a real .unity3d AssetBundle with full type-tree info, so
    // the ordinary Clone()+SetNewData(field) pattern is safe, no
    // byte-splice needed) - EXCEPT the pixel data itself is written as
    // plain uncompressed RGBA32 (via TextureFile.EncodeManagedImage, the
    // same technique CardArtBuilder.Build already uses), not whatever
    // Crunch-compressed format the donor used - Crunch ENCODING isn't
    // available in this toolchain (only decoding, and even that needed a
    // reflection-found API - see listcrunchapi), and there's no need to
    // match it: Unity reads RGBA32 Texture2D data just fine regardless of
    // what compression neighboring textures in the same bundle use.
    string bpathAst = args[1];
    long donorPathIdAst = long.Parse(args[2]);
    string newPngPathAst = args[3];
    string slugAst = args[4];
    string outPathAst = args[5];

    var amAst = new AssetsManager();
    var bunAst = amAst.LoadBundleFile(bpathAst);
    var afileAst = amAst.LoadAssetsFileFromBundle(bunAst, 0);

    AssetFileInfo? bundleInfoAst = null;
    AssetFileInfo? donorInfoAst = null;
    foreach (var info in afileAst.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoAst = info; }
        if (info.PathId == donorPathIdAst) { donorInfoAst = info; }
    }
    if (donorInfoAst == null) { Console.WriteLine($"Donor PathId={donorPathIdAst} not found."); return; }

    var bundleFieldAst = amAst.GetBaseField(afileAst, bundleInfoAst!);
    var containerArrayAst = bundleFieldAst["m_Container"]["Array"];

    AssetTypeValueField? donorEntryAst = null;
    foreach (var e in containerArrayAst.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == donorPathIdAst) { donorEntryAst = e; break; }
    }
    if (donorEntryAst == null) { Console.WriteLine($"No m_Container entry for donor PathId={donorPathIdAst}."); return; }

    var donorFieldAst = amAst.GetBaseField(afileAst, donorInfoAst);
    var newFieldAst = donorFieldAst.Clone();
    newFieldAst["m_Name"].AsString = slugAst;

    var texFileAst = TextureFile.ReadTextureFile(newFieldAst);
    byte[] encodedAst = TextureFile.EncodeManagedImage(newPngPathAst, TextureFormat.RGBA32, out int widthAst, out int heightAst);
    texFileAst.m_TextureFormat = (int)TextureFormat.RGBA32;
    texFileAst.SetPictureData(encodedAst, widthAst, heightAst);
    texFileAst.m_Width = widthAst;
    texFileAst.m_Height = heightAst;
    texFileAst.m_CompleteImageSize = encodedAst.Length;
    texFileAst.WriteTo(newFieldAst);

    var existingIdsAst = new HashSet<long>();
    foreach (var info in afileAst.file.AssetInfos) existingIdsAst.Add(info.PathId);
    var rngAst = new Random();
    long newIdAst;
    do { newIdAst = (long)(uint)rngAst.Next() << 32 | (uint)rngAst.Next(); } while (existingIdsAst.Contains(newIdAst) || newIdAst <= 0);

    // Texture2D is a built-in engine type, not a custom MonoBehaviour script -
    // unlike the MonoBehaviour donors elsewhere in this project (addartistcredit,
    // OldOakBatch), it has no real ScriptTypeIndex, so the 6-arg Create()
    // overload (which takes one) threw a NullReferenceException here. The
    // 5-arg overload (no scriptIndex) is the correct one for a built-in type.
    var newInfoAst = AssetFileInfo.Create(afileAst.file, newIdAst, donorInfoAst.TypeId, null, false);
    newInfoAst.TypeIdOrIndex = donorInfoAst.TypeIdOrIndex;
    newInfoAst.SetNewData(newFieldAst);
    afileAst.file.Metadata.AddAssetInfo(newInfoAst);

    var newEntryAst = donorEntryAst.Clone();
    newEntryAst["first"].AsString = $"assets/resourcebundles/cards/signatures/{slugAst}.png";
    newEntryAst["second"]["asset"]["m_PathID"].AsLong = newIdAst;
    containerArrayAst.Children.Add(newEntryAst);

    Console.WriteLine($"Registered signature texture '{slugAst}' ({widthAst}x{heightAst} RGBA32) - PathId={newIdAst}, donor PathId={donorPathIdAst}");

    bundleInfoAst!.SetNewData(bundleFieldAst);
    bunAst.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileAst.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathAst)!);
    using (var writer = new AssetsFileWriter(outPathAst))
    {
        bunAst.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathAst}");
    return;
}

if (args.Length > 0 && args[0] == "listcardfield")
{
    // args: listcardfield <gamedatabasePath> <CardData top-level int field, e.g. _range>
    // Read-only. Prints every card (real and ours) whose CardData.<field> is non-zero,
    // plus a count of cards where it is zero. Added 2026-12-25 to see how real cards use _range.
    var amLcf = new AssetsManager();
    var bunLcf = amLcf.LoadBundleFile(args[1]);
    var afLcf = amLcf.LoadAssetsFileFromBundle(bunLcf, 0);
    int zeroLcf = 0;
    foreach (var info in afLcf.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bfLcf = amLcf.GetBaseField(afLcf, info);
        var cdLcf = bfLcf["CardData"];
        if (cdLcf.IsDummy) continue;
        var fLcf = cdLcf[args[2]];
        if (fLcf.IsDummy) continue;
        int v = fLcf.AsInt;
        if (v == 0) { zeroLcf++; continue; }
        Console.WriteLine($"{bfLcf["m_Name"].AsString}\t{cdLcf["DebugName"].AsString}\tType={cdLcf["Type"].AsInt}\tTargetType={cdLcf["TargetType"].AsInt}\t{args[2]}={v}");
    }
    Console.WriteLine($"(cards with {args[2]}==0: {zeroLcf})");
    return;
}

if (args.Length > 0 && args[0] == "seteffectint")
{
    // args: seteffectint <gamedatabasePath> <outputPath> <cardId> <effectIndex> <fieldName> <newIntValue>
    // Sets one Int32 field directly on one of a card's CardData.Effects[i] entries
    // (e.g. ForcedTeleportTargetType 0=Nearest 1=Furthest). Added 2026-12-25 for
    // Wyldwind Passage -> Furthest. Writes to <outputPath>; move it into place
    // after the process exits (the game must be closed).
    string bpathSei = args[1];
    string outPathSei = args[2];
    string cardIdSei = args[3];
    int effIdxSei = int.Parse(args[4]);
    string fieldSei = args[5];
    int valueSei = int.Parse(args[6]);

    var amSei = new AssetsManager();
    var bunSei = amSei.LoadBundleFile(bpathSei);
    var afileSei = amSei.LoadAssetsFileFromBundle(bunSei, 0);
    bool foundSei = false;
    foreach (var info in afileSei.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bfSei = amSei.GetBaseField(afileSei, info);
        if (bfSei["m_Name"].AsString != cardIdSei) continue;
        var effSei = bfSei["CardData"]["Effects"]["Array"].Children[effIdxSei];
        // fieldName may be a dotted path inside the effect, e.g. StatusEffectConfig.Phase
        AssetTypeValueField leafSei = effSei;
        foreach (var part in fieldSei.Split('.')) leafSei = leafSei[part];
        int oldSei = leafSei.AsInt;
        leafSei.AsInt = valueSei;
        info.SetNewData(bfSei);
        Console.WriteLine($"{cardIdSei}.Effects[{effIdxSei}].{fieldSei}: {oldSei} -> {valueSei}");
        foundSei = true;
        break;
    }
    if (!foundSei) { Console.WriteLine($"WARNING: {cardIdSei} not found, not modified"); return; }
    bunSei.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSei.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSei)!);
    using (var writerSei = new AssetsFileWriter(outPathSei))
    {
        bunSei.file.Write(writerSei);
    }
    Console.WriteLine($"Wrote {outPathSei}");
    return;
}

if (args.Length > 0 && args[0] == "cutfirstframes")
{
    // args: cutfirstframes <artDir> <outDir>
    // Replaces the Python/PIL step of tools/add_first_frames.py: for every
    // WYL*.png in artDir (the 4096x4096 animated sheets) writes
    // <outDir>/<id lowercase>.png = the top-left 1024x512 tile (RGB), and
    // prints "<id>=<path>" lines ready to hand to addfirstframes.
    string artDirCf = args[1];
    string outDirCf = args[2];
    Directory.CreateDirectory(outDirCf);
    foreach (var f in Directory.GetFiles(artDirCf, "WYL*.png").OrderBy(x => x))
    {
        string idCf = Path.GetFileNameWithoutExtension(f).ToLower();
        StbImageSharp.ImageResult img;
        using (var fs = File.OpenRead(f))
            img = StbImageSharp.ImageResult.FromStream(fs, StbImageSharp.ColorComponents.RedGreenBlue);
        const int cw = 1024, ch = 512;
        var crop = new byte[cw * ch * 3];
        for (int y = 0; y < ch; y++)
            Array.Copy(img.Data, y * img.Width * 3, crop, y * cw * 3, cw * 3);
        string outCf = Path.Combine(outDirCf, idCf + ".png");
        using (var os = File.Create(outCf))
            new StbImageWriteSharp.ImageWriter().WritePng(crop, cw, ch, StbImageWriteSharp.ColorComponents.RedGreenBlue, os);
        Console.WriteLine($"{idCf}={outCf}");
    }
    return;
}

if (args.Length > 0 && args[0] == "addfirstframes")
{
    // args: addfirstframes <cardsUnity3dPath> <donorTexturePathId> <outputPath> <cardId=png> [<cardId=png> ...]
    // Adds the static first-frame Texture2D every base card has in
    // cards.unity3d at "assets/resourcebundles/cards/card_<id>/card_anim01.png"
    // (the game logs "Could not load first frame texture:
    // Assets/ResourceBundles/Cards/Card_WYLnn/Card_Anim01" for our cards,
    // which have none, and falls back to the helm art once their animated
    // bundle unloads). Same clone-and-add pattern as addsignaturetexture,
    // many cards per run. If a card's entry already exists (re-running the
    // installer) its pixels are replaced instead of adding a duplicate.
    // Pixels are plain RGBA32; the texture keeps the donor's m_Name
    // ("Card_Anim01"), like the base entries.
    string bpathFf = args[1];
    long donorPathIdFf = long.Parse(args[2]);
    string outPathFf = args[3];

    var amFf = new AssetsManager();
    var bunFf = amFf.LoadBundleFile(bpathFf);
    var afileFf = amFf.LoadAssetsFileFromBundle(bunFf, 0);

    AssetFileInfo? bundleInfoFf = null;
    AssetFileInfo? donorInfoFf = null;
    var infoById = new Dictionary<long, AssetFileInfo>();
    foreach (var info in afileFf.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) bundleInfoFf = info;
        if (info.PathId == donorPathIdFf) donorInfoFf = info;
        infoById[info.PathId] = info;
    }
    if (donorInfoFf == null) { Console.WriteLine($"Donor PathId={donorPathIdFf} not found."); return; }

    var bundleFieldFf = amFf.GetBaseField(afileFf, bundleInfoFf!);
    var containerFf = bundleFieldFf["m_Container"]["Array"];
    AssetTypeValueField? donorEntryFf = null;
    var entryByPath = new Dictionary<string, AssetTypeValueField>();
    foreach (var e in containerFf.Children)
    {
        entryByPath[e["first"].AsString] = e;
        if (e["second"]["asset"]["m_PathID"].AsLong == donorPathIdFf) donorEntryFf = e;
    }
    if (donorEntryFf == null) { Console.WriteLine($"No m_Container entry for donor PathId={donorPathIdFf}."); return; }

    var donorFieldFf = amFf.GetBaseField(afileFf, donorInfoFf);
    var usedIdsFf = new HashSet<long>(infoById.Keys);
    var rngFf = new Random();
    int added = 0, replaced = 0;

    for (int i = 4; i < args.Length; i++)
    {
        int eq = args[i].IndexOf('=');
        string cardIdFf = args[i].Substring(0, eq).ToLower();
        string pngFf = args[i].Substring(eq + 1);
        string containerPathFf = $"assets/resourcebundles/cards/card_{cardIdFf}/card_anim01.png";

        byte[] encodedFf = TextureFile.EncodeManagedImage(pngFf, TextureFormat.RGBA32, out int wFf, out int hFf);

        if (entryByPath.TryGetValue(containerPathFf, out var existingEntryFf))
        {
            long existingId = existingEntryFf["second"]["asset"]["m_PathID"].AsLong;
            var existingInfo = infoById[existingId];
            var existingField = amFf.GetBaseField(afileFf, existingInfo);
            var texEx = TextureFile.ReadTextureFile(existingField);
            texEx.m_TextureFormat = (int)TextureFormat.RGBA32;
            texEx.m_MipCount = 1;
            texEx.m_StreamData.path = ""; texEx.m_StreamData.offset = 0; texEx.m_StreamData.size = 0;
            texEx.SetPictureData(encodedFf, wFf, hFf);
            texEx.m_Width = wFf; texEx.m_Height = hFf;
            texEx.m_CompleteImageSize = encodedFf.Length;
            texEx.WriteTo(existingField);
            existingInfo.SetNewData(existingField);
            replaced++;
            continue;
        }

        var newFieldFf = donorFieldFf.Clone();
        var texFf = TextureFile.ReadTextureFile(newFieldFf);
        if (i == 4) Console.WriteLine($"donor: fmt={texFf.m_TextureFormat} mips={texFf.m_MipCount} stream='{texFf.m_StreamData.path}' off={texFf.m_StreamData.offset} size={texFf.m_StreamData.size} imgSize={texFf.m_CompleteImageSize}");
        texFf.m_TextureFormat = (int)TextureFormat.RGBA32;
        texFf.m_MipCount = 1;
        texFf.m_StreamData.path = ""; texFf.m_StreamData.offset = 0; texFf.m_StreamData.size = 0;
        texFf.SetPictureData(encodedFf, wFf, hFf);
        texFf.m_Width = wFf; texFf.m_Height = hFf;
        texFf.m_CompleteImageSize = encodedFf.Length;
        texFf.WriteTo(newFieldFf);

        long newIdFf;
        do { newIdFf = (long)(uint)rngFf.Next() << 32 | (uint)rngFf.Next(); } while (usedIdsFf.Contains(newIdFf) || newIdFf <= 0);
        usedIdsFf.Add(newIdFf);

        var newInfoFf = AssetFileInfo.Create(afileFf.file, newIdFf, donorInfoFf.TypeId, null, false);
        newInfoFf.TypeIdOrIndex = donorInfoFf.TypeIdOrIndex;
        newInfoFf.SetNewData(newFieldFf);
        afileFf.file.Metadata.AddAssetInfo(newInfoFf);

        var newEntryFf = donorEntryFf.Clone();
        newEntryFf["first"].AsString = containerPathFf;
        newEntryFf["second"]["asset"]["m_PathID"].AsLong = newIdFf;
        containerFf.Children.Add(newEntryFf);
        added++;
    }

    Console.WriteLine($"First-frame textures: {added} added, {replaced} replaced");
    bundleInfoFf!.SetNewData(bundleFieldFf);
    bunFf.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileFf.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathFf)!);
    using (var writerFf = new AssetsFileWriter(outPathFf))
    {
        bunFf.file.Write(writerFf);
    }
    Console.WriteLine($"Wrote {outPathFf}");
    return;
}

if (args.Length > 0 && args[0] == "replacesignaturetexture")
{
    // args: replacesignaturetexture <cardsUnity3dPath> <existingPathId> <newPngPath> <outputPath>
    // Overwrites an ALREADY-REGISTERED signature texture's pixel data in
    // place (same technique as CardArtBuilder.Build's texture-overwrite
    // step) - for iterating on "The Wyld Bunch"'s signature across several
    // candidate images without piling up duplicate container entries each
    // time (that's what addsignaturetexture is for - a first-time
    // registration; use this one for every retry after that).
    string bpathRst = args[1];
    long existingPathIdRst = long.Parse(args[2]);
    string newPngPathRst = args[3];
    string outPathRst = args[4];

    var amRst = new AssetsManager();
    var bunRst = amRst.LoadBundleFile(bpathRst);
    var afileRst = amRst.LoadAssetsFileFromBundle(bunRst, 0);

    AssetFileInfo? texInfoRst = null;
    foreach (var info in afileRst.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.Texture2D && info.PathId == existingPathIdRst) { texInfoRst = info; break; }
    }
    if (texInfoRst == null) { Console.WriteLine($"No Texture2D with PathId={existingPathIdRst} found."); return; }

    var texBaseFieldRst = amRst.GetBaseField(afileRst, texInfoRst);
    var texFileRst = TextureFile.ReadTextureFile(texBaseFieldRst);

    byte[] encodedRst = TextureFile.EncodeManagedImage(newPngPathRst, TextureFormat.RGBA32, out int widthRst, out int heightRst);
    texFileRst.m_TextureFormat = (int)TextureFormat.RGBA32;
    texFileRst.SetPictureData(encodedRst, widthRst, heightRst);
    texFileRst.m_Width = widthRst;
    texFileRst.m_Height = heightRst;
    texFileRst.m_CompleteImageSize = encodedRst.Length;
    texFileRst.WriteTo(texBaseFieldRst);
    texInfoRst.SetNewData(texBaseFieldRst);

    Console.WriteLine($"Replaced PathId={existingPathIdRst} pixel data ({widthRst}x{heightRst} RGBA32) from {newPngPathRst}");

    bunRst.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileRst.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRst)!);
    using (var writer = new AssetsFileWriter(outPathRst))
    {
        bunRst.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathRst}");
    return;
}

if (args.Length > 0 && args[0] == "listcrunchapi")
{
    // args: listcrunchapi - one-off reflection dump to find the right API
    // for decompressing a Crunch-compressed Texture2D (DXT5Crunched etc) -
    // TextureFile.DecodeTextureImage fails outright on these without an
    // explicit decompress-to-raw-DXT step first.
    foreach (var t in typeof(TextureFile).Assembly.GetTypes())
    {
        if (!t.Name.Contains("Crunch")) continue;
        Console.WriteLine(t.FullName);
        foreach (var m in t.GetMethods())
        {
            if (m.DeclaringType != t) continue;
            Console.WriteLine("  " + m);
            foreach (var p in m.GetParameters())
            {
                Console.WriteLine($"    param: {p.ParameterType} {p.Name}" + (p.IsOut ? " [out]" : "") + (p.HasDefaultValue ? $" = {p.DefaultValue}" : ""));
            }
        }
    }
    return;
}

if (args.Length > 0 && args[0] == "extracttexturebyid")
{
    // args: extracttexturebyid <bundlePath> <pathId> <outputPngPath>
    // Same as extracttexture, but for bundles with MANY Texture2D objects
    // (e.g. cards.unity3d, which holds every artist signature texture) -
    // targets one specific object by PathId instead of grabbing whichever
    // Texture2D comes first.
    string bpathExi = args[1];
    long wantPathIdExi = long.Parse(args[2]);
    string outPngExi = args[3];

    var amExi = new AssetsManager();
    var bunExi = amExi.LoadBundleFile(bpathExi);
    var afileExi = amExi.LoadAssetsFileFromBundle(bunExi, 0);

    AssetFileInfo? texInfoExi = null;
    foreach (var info in afileExi.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.Texture2D && info.PathId == wantPathIdExi) { texInfoExi = info; break; }
    }
    if (texInfoExi == null) { Console.WriteLine($"No Texture2D with PathId={wantPathIdExi} found."); return; }

    var texBaseFieldExi = amExi.GetBaseField(afileExi, texInfoExi);
    var texFileExi = TextureFile.ReadTextureFile(texBaseFieldExi);
    var formatExi = (TextureFormat)texFileExi.m_TextureFormat;
    Console.WriteLine($"Texture: {texFileExi.m_Width}x{texFileExi.m_Height} format={formatExi}");

    byte[] pixelDataExi = texFileExi.pictureData;
    // Crunch is a separate compression layer on top of a real DXT/ETC
    // format - has to be unpacked to that underlying format's raw bytes
    // before DecodeTextureImage can read it at all (confirmed via
    // AssetsTools.NET.Texture.CrunchDecoder, found by reflection since
    // this package's public docs don't cover it).
    var formatNameExi = formatExi.ToString();
    if (formatNameExi.EndsWith("Crunched"))
    {
        var underlyingFormatExi = Enum.Parse<TextureFormat>(formatNameExi.Substring(0, formatNameExi.Length - "Crunched".Length));
        int resultExi = CrunchDecoder.Decompress(pixelDataExi, texFileExi.m_Width, texFileExi.m_Height, underlyingFormatExi, out byte[] decompressedExi);
        Console.WriteLine($"Crunch decompress returned code={resultExi}, {decompressedExi.Length} bytes");
        if (decompressedExi.Length == 0) { Console.WriteLine("Crunch decompress produced no data."); return; }
        pixelDataExi = decompressedExi;
        texFileExi.m_TextureFormat = (int)underlyingFormatExi;
        Console.WriteLine($"Decompressed Crunch -> {underlyingFormatExi} ({pixelDataExi.Length} bytes)");
    }

    bool okExi = texFileExi.DecodeTextureImage(pixelDataExi, outPngExi, ImageExportType.Png, 100);
    Console.WriteLine(okExi ? $"Wrote {outPngExi}" : "Decode failed.");
    return;
}

if (args.Length > 0 && args[0] == "inspectbundle")
{
    // args: inspectbundle <bundlePath>
    // Read-only. Lists every object in the bundle's assets file (with
    // Texture2D dimensions where applicable), plus the AssetBundle's own
    // m_Container entries and m_MainAsset pointer - CardArtBuilder.Build
    // picks "whichever Texture2D it saw last" while iterating, which is
    // only correct if there's exactly one; this exists to check that
    // assumption directly instead of continuing to guess at it.
    string bpathIb = args[1];
    var amIb = new AssetsManager();
    var bunIb = amIb.LoadBundleFile(bpathIb);
    var afileIb = amIb.LoadAssetsFileFromBundle(bunIb, 0);

    Console.WriteLine("--- All objects ---");
    foreach (var info in afileIb.file.AssetInfos)
    {
        var typeName = Enum.IsDefined(typeof(AssetClassID), info.TypeId) ? ((AssetClassID)info.TypeId).ToString() : info.TypeId.ToString();
        var bfIb = amIb.GetBaseField(afileIb, info);
        var extra = "";
        if (info.TypeId == (int)AssetClassID.Texture2D)
        {
            extra = $" [{bfIb["m_Width"].AsInt}x{bfIb["m_Height"].AsInt}, name={bfIb["m_Name"].AsString}]";
        }
        else if (info.TypeId == (int)AssetClassID.MonoBehaviour)
        {
            extra = $" [name={bfIb["m_Name"].AsString}]";
        }
        Console.WriteLine($"  PathId={info.PathId} Type={typeName}{extra}");
    }

    Console.WriteLine("--- AssetBundle container/mainAsset ---");
    foreach (var info in afileIb.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.AssetBundle) continue;
        var bfIb = amIb.GetBaseField(afileIb, info);
        Console.WriteLine($"  m_AssetBundleName = {bfIb["m_AssetBundleName"].AsString}");
        Console.WriteLine($"  m_MainAsset.preloadIndex = {bfIb["m_MainAsset"]["preloadIndex"].AsInt}, preloadSize = {bfIb["m_MainAsset"]["preloadSize"].AsInt}, PathID = {bfIb["m_MainAsset"]["asset"]["m_PathID"].AsLong}");
        foreach (var e in bfIb["m_Container"]["Array"].Children)
        {
            Console.WriteLine($"  container: '{e["first"].AsString}' -> PathID={e["second"]["asset"]["m_PathID"].AsLong} preloadIndex={e["second"]["preloadIndex"].AsInt} preloadSize={e["second"]["preloadSize"].AsInt}");
        }
    }
    return;
}

if (args.Length > 0 && args[0] == "dumptreeraw")
{
    // args: dumptreeraw <assetsFilePath> <objectName> [fieldPath]
    // Read-only. Same recursive dump as dumptree, but for a raw
    // SerializedFile (.assets) instead of an AssetBundle - resources.assets
    // isn't a UnityFS bundle, it needs the same LoadAssetsFile + class
    // package approach RenameCard.cs uses for the loc table, or every
    // field read throws "signature not supported".
    string bpathDr = args[1];
    string wantNameDr = args[2];
    string? fieldPathDr = args.Length > 3 ? args[3] : null;

    var amDr = new AssetsManager();
    amDr.LoadClassPackage(ToolPaths.ClassPackage);
    var afileDr = amDr.LoadAssetsFile(bpathDr, true);
    amDr.LoadClassDatabaseFromPackage(afileDr.file.Metadata.UnityVersion);

    void DumpLeafDr(AssetTypeValueField f, string path)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            Console.WriteLine($"  {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            DumpLeafDr(child, string.IsNullOrEmpty(path) ? child.FieldName : $"{path}.{child.FieldName}");
        }
    }

    int matchCount = 0;
    foreach (var info in afileDr.file.AssetInfos)
    {
        var bfDr = amDr.GetBaseField(afileDr, info);
        if (bfDr.IsDummy) continue;
        var nameField = bfDr["m_Name"];
        if (nameField.IsDummy || nameField.AsString != wantNameDr) continue;
        matchCount++;
        var typeNameDr = Enum.IsDefined(typeof(AssetClassID), info.TypeId) ? ((AssetClassID)info.TypeId).ToString() : info.TypeId.ToString();
        Console.WriteLine($"Match: PathId={info.PathId} Type={typeNameDr}");
        var targetDr = fieldPathDr == null ? bfDr : bfDr[fieldPathDr];
        DumpLeafDr(targetDr, fieldPathDr ?? "");
        Console.WriteLine();
    }
    Console.WriteLine($"{matchCount} object(s) named '{wantNameDr}' found.");
    return;
}

if (args.Length > 0 && args[0] == "dumppathidraw")
{
    // args: dumppathidraw <assetsFilePath> <pathId> [fieldPath]
    // Read-only. Same as dumptreeraw but looks up by exact PathId instead
    // of by m_Name - for inspecting a specific component of a GameObject
    // (e.g. the ResourceBundle MonoBehaviour attached alongside Transform)
    // once its PathId is already known from a container/component listing.
    string bpathDp = args[1];
    long wantPathIdDp = long.Parse(args[2]);
    string? fieldPathDp = args.Length > 3 ? args[3] : null;

    var amDp = new AssetsManager();
    amDp.LoadClassPackage(ToolPaths.ClassPackage);
    var afileDp = amDp.LoadAssetsFile(bpathDp, true);
    amDp.LoadClassDatabaseFromPackage(afileDp.file.Metadata.UnityVersion);

    void DumpLeafDp(AssetTypeValueField f, string path)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            Console.WriteLine($"  {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            DumpLeafDp(child, string.IsNullOrEmpty(path) ? child.FieldName : $"{path}.{child.FieldName}");
        }
    }

    foreach (var info in afileDp.file.AssetInfos)
    {
        if (info.PathId != wantPathIdDp) continue;
        var typeNameDp = Enum.IsDefined(typeof(AssetClassID), info.TypeId) ? ((AssetClassID)info.TypeId).ToString() : info.TypeId.ToString();
        Console.WriteLine($"PathId={info.PathId} Type={typeNameDp}");
        var bfDp = amDp.GetBaseField(afileDp, info);
        var targetDp = fieldPathDp == null ? bfDp : bfDp[fieldPathDp];
        DumpLeafDp(targetDp, fieldPathDp ?? "");
        return;
    }
    Console.WriteLine($"PathId {wantPathIdDp} not found.");
    return;
}

if (args.Length > 0 && args[0] == "setintfield")
{
    // args: setintfield <bundlePath> <outputPath> <assetId> <fieldPath> <newIntValue>
    // Same generic dotted-field-path edit as setfield, but for an Int32
    // leaf - added 2026-11-27 after discovering setfield's `.AsString =`
    // setter doesn't round-trip cleanly for non-string fields in this
    // AssetsTools.NET version: it crashes at WRITE time (InvalidCastException
    // in AssetTypeValue.get_AsInt, "Object must implement IConvertible"),
    // not at set time - confirmed safe (nothing had been written to disk
    // yet when it threw) but still a real gap. Use `.AsInt =` directly
    // instead, which is the correct typed setter for this.
    string bpathIf = args[1];
    string outPathIf = args[2];
    string wantIdIf = args[3];
    string fieldPathIf = args[4];
    int newValueIf = int.Parse(args[5]);

    var amIf = new AssetsManager();
    var bunIf = amIf.LoadBundleFile(bpathIf);
    var afileIf = amIf.LoadAssetsFileFromBundle(bunIf, 0);

    bool foundIf = false;
    foreach (var info in afileIf.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bfIf = amIf.GetBaseField(afileIf, info);
        if (bfIf["m_Name"].AsString != wantIdIf) continue;

        AssetTypeValueField targetIf = bfIf;
        foreach (var part in fieldPathIf.Split('.')) targetIf = targetIf[part];
        int oldValueIf = targetIf.AsInt;
        targetIf.AsInt = newValueIf;
        info.SetNewData(bfIf);
        foundIf = true;
        Console.WriteLine($"{wantIdIf}.{fieldPathIf}: {oldValueIf} -> {newValueIf}");
        break;
    }
    if (!foundIf) { Console.WriteLine($"WARNING: {wantIdIf} not found, not modified"); return; }

    bunIf.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileIf.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathIf)!);
    using (var writer = new AssetsFileWriter(outPathIf))
    {
        bunIf.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathIf}. Move it over {bpathIf} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setfield")
{
    // args: setfield <bundlePath> <assetId> <fieldPath> <newValue>
    // In-place edit of a live gamedatabase.unity3d - sets one string field
    // on one card by dotted field path (e.g. _animationConfig.AtlasName).
    // Game must be closed (file lock) before running; writes to a sibling
    // .tmp path, caller moves it into place after this process exits.
    string bpathSf = args[1];
    string wantIdSf = args[2];
    string fieldPathSf = args[3];
    string newValueSf = args[4];

    var amSf = new AssetsManager();
    var bunSf = amSf.LoadBundleFile(bpathSf);
    var afileSf = amSf.LoadAssetsFileFromBundle(bunSf, 0);

    bool foundSf = false;
    foreach (var info in afileSf.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bfSf = amSf.GetBaseField(afileSf, info);
        if (bfSf["m_Name"].AsString != wantIdSf) continue;

        AssetTypeValueField targetSf = bfSf;
        foreach (var part in fieldPathSf.Split('.')) targetSf = targetSf[part];
        string oldValueSf = targetSf.AsString;
        targetSf.AsString = newValueSf;
        info.SetNewData(bfSf);
        foundSf = true;
        Console.WriteLine($"{wantIdSf}.{fieldPathSf}: '{oldValueSf}' -> '{newValueSf}'");
        break;
    }
    if (!foundSf) { Console.WriteLine($"WARNING: {wantIdSf} not found, not modified"); return; }

    bunSf.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSf.file);
    string tmpPathSf = bpathSf + ".tmp";
    using (var writer = new AssetsFileWriter(tmpPathSf))
    {
        bunSf.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathSf}. Move it over {bpathSf} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "addresourcebundle")
{
    // args: addresourcebundle <resourcesAssetsPath> <donorName> <newName> <outputPath>
    // Clones a ResourceBundle descriptor - a GameObject (donor: "Card_CON08"
    // etc) plus all its direct components (Transform + N MonoBehaviours,
    // whatever they turn out to be - ResourceBundle itself and possibly a
    // BuildAvailability-style marker) - and registers the clone under a new
    // name (e.g. "Card_WYL22"). This is the piece that was missing for
    // every WYL-series card: ResourceBundles.LookupResourceBundle only
    // finds names that have a real descriptor object like this one
    // discoverable via Resources.LoadAll<ResourceBundle>("ResourceBundles") -
    // confirmed missing for WYL01/WYL07/WYL22 via live trace logging
    // (found=False for all three, found=True for every real shipped card
    // checked). Every field gets carried over from the donor unchanged
    // except m_Name (which the lookup dictionary is keyed on) - deliberately
    // NOT touching AssetBundleHash or any other field my tooling can't even
    // see the layout of (resources.assets doesn't embed type-tree info for
    // custom scripts, only AssetBundle files do) - Clone() preserves the
    // full underlying field data regardless of whether field names resolve,
    // so whatever's really in there travels along untouched. If the hash
    // needs to specifically match the new bundle file's own content and
    // carrying over the donor's is wrong, that should surface as a still-
    // broken result we can iterate from, not a guess to make blind now.
    string bpathAr = args[1];
    string donorNameAr = args[2];
    string newNameAr = args[3];
    string outPathAr = args[4];

    var amAr = new AssetsManager();
    amAr.LoadClassPackage(ToolPaths.ClassPackage);
    var afileAr = amAr.LoadAssetsFile(bpathAr, true);
    amAr.LoadClassDatabaseFromPackage(afileAr.file.Metadata.UnityVersion);

    // Find the donor GameObject by name.
    AssetFileInfo? donorGoInfo = null;
    AssetTypeValueField? donorGoField = null;
    foreach (var info in afileAr.file.AssetInfos)
    {
        var bf = amAr.GetBaseField(afileAr, info);
        if (bf.IsDummy) continue;
        var nameField = bf["m_Name"];
        if (!nameField.IsDummy && nameField.AsString == donorNameAr)
        {
            donorGoInfo = info;
            donorGoField = bf;
            break;
        }
    }
    if (donorGoInfo == null) { Console.WriteLine($"Donor '{donorNameAr}' not found."); return; }

    // Collect the donor's component PathIds (Transform + MonoBehaviours).
    var componentPathIds = new List<long>();
    foreach (var entry in donorGoField!["m_Component"]["Array"].Children)
    {
        componentPathIds.Add(entry["component"]["m_PathID"].AsLong);
    }
    Console.WriteLine($"Donor '{donorNameAr}' (PathId={donorGoInfo.PathId}) has {componentPathIds.Count} component(s): {string.Join(", ", componentPathIds)}");

    var existingIdsAr = new HashSet<long>();
    foreach (var info in afileAr.file.AssetInfos) existingIdsAr.Add(info.PathId);
    long nextIdAr = 950000000001;
    long NextIdAr()
    {
        while (existingIdsAr.Contains(nextIdAr)) nextIdAr++;
        long id = nextIdAr++;
        existingIdsAr.Add(id);
        return id;
    }

    // Clone the GameObject itself.
    long newGoId = NextIdAr();
    var newGoField = donorGoField.Clone();
    newGoField["m_Name"].AsString = newNameAr;

    // Clone each component, remembering old->new PathId so the GameObject's
    // own m_Component array (and each component's m_GameObject backref) can
    // be fixed up afterward.
    var oldToNew = new Dictionary<long, long>();
    var clonedComponents = new List<(long newId, AssetFileInfo donorInfo, AssetTypeValueField field)>();
    foreach (var oldId in componentPathIds)
    {
        AssetFileInfo? compInfo = null;
        AssetTypeValueField? compField = null;
        foreach (var info in afileAr.file.AssetInfos)
        {
            if (info.PathId != oldId) continue;
            compInfo = info;
            compField = amAr.GetBaseField(afileAr, info);
            break;
        }
        if (compInfo == null) { Console.WriteLine($"WARNING: component PathId={oldId} not found, skipping"); continue; }

        long newCompId = NextIdAr();
        oldToNew[oldId] = newCompId;
        var clonedField = compField!.Clone();
        var gameObjectRef = clonedField["m_GameObject"];
        if (!gameObjectRef.IsDummy) gameObjectRef["m_PathID"].AsLong = newGoId;
        clonedComponents.Add((newCompId, compInfo, clonedField));
    }

    // Fix up the new GameObject's own component array to point at the new
    // component PathIds, same order as the donor's.
    int idx = 0;
    foreach (var entry in newGoField["m_Component"]["Array"].Children)
    {
        var oldId = componentPathIds[idx];
        if (oldToNew.TryGetValue(oldId, out var newId))
        {
            entry["component"]["m_PathID"].AsLong = newId;
        }
        idx++;
    }

    // Register everything: GameObject first, then components.
    // AssetFileInfo.Create() needs to resolve a full type tree for
    // whatever TypeId/ScriptTypeIndex it's given, which throws inside
    // AssetsTools.NET itself for the custom MonoBehaviour components -
    // resources.assets (a raw SerializedFile, unlike an AssetBundle) has
    // no embedded type-tree info for game-specific scripts, and the
    // generic .tpk class package only covers built-in Unity types. Sidestep
    // this entirely: construct a bare AssetFileInfo and copy every
    // property straight from the donor's own *already-resolved* info
    // object (it worked when the file was first loaded, so its type
    // resolution is already correct) rather than asking Create() to
    // re-derive it from scratch.
    AssetFileInfo CloneInfo(AssetFileInfo donor, long newPathId)
    {
        var info = new AssetFileInfo();
        info.PathId = newPathId;
        info.TypeId = donor.TypeId;
        info.ScriptTypeIndex = donor.ScriptTypeIndex;
        info.TypeIdOrIndex = donor.TypeIdOrIndex;
        info.OldTypeId = donor.OldTypeId;
        info.Stripped = donor.Stripped;
        return info;
    }

    var newGoInfo = CloneInfo(donorGoInfo, newGoId);
    newGoInfo.SetNewData(newGoField);
    afileAr.file.Metadata.AddAssetInfo(newGoInfo);

    foreach (var (newId, donorInfo, field) in clonedComponents)
    {
        var newInfo = CloneInfo(donorInfo, newId);
        newInfo.SetNewData(field);
        afileAr.file.Metadata.AddAssetInfo(newInfo);
    }

    Console.WriteLine($"Registered '{newNameAr}' - GameObject PathId={newGoId}, {clonedComponents.Count} component(s): {string.Join(", ", clonedComponents.ConvertAll(c => c.newId))}");

    Directory.CreateDirectory(Path.GetDirectoryName(outPathAr)!);
    using (var writer = new AssetsFileWriter(outPathAr))
    {
        afileAr.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathAr}");
    return;
}

if (args.Length > 0 && args[0] == "addatlasresourcebundle")
{
    // args: addatlasresourcebundle <resourcesAssetsPath> <donorName> <newName> <outputPath>
    // The real fix for the WYL-series "wrong art" bug. Live trace logging
    // shows ResourceBundles.LookupResourceBundle is called with names like
    // 'Card_CON08~2048x1536' (AtlasName + "~2048x1536"), and that object is
    // a completely standalone top-level MonoBehaviour (m_GameObject =
    // 0,0) - NOT a component of the "Card_CON08" GameObject (which is an
    // unrelated 3-component object: Transform + 2 MonoBehaviours with
    // blank m_Name, none of which is PathId 3289, the real
    // 'Card_CON08~2048x1536' asset). addresourcebundle cloned the wrong
    // thing - the GameObject tangle - which is why LookupResourceBundle
    // still returned found=False for 'Card_WYL22~2048x1536' after that
    // fix.
    //
    // First cut of THIS command used AssetTypeValueField.Clone() +
    // SetNewData(field), same as elsewhere in this file - and it turned
    // out to corrupt the object. The generic .tpk class package only
    // resolves MonoBehaviour's 4 built-in header fields (m_GameObject,
    // m_Enabled, m_Script, m_Name); everything after m_Name is this
    // script's own custom fields (SearchQueries, AssetBundleHash,
    // IsCached, etc), whose layout the tool has no type info for at all.
    // GetBaseField() silently stops at m_Name, so the "parsed" field tree
    // only ever contained those 4 fields to begin with - Clone() faithfully
    // deep-clones exactly what's in the tree, which is already missing
    // everything past m_Name. Writing that tree back out produces an
    // object several hundred bytes shorter than the real one, but with
    // TypeId/ScriptTypeIndex still claiming to be the full custom class -
    // Unity's own engine (which DOES know that class's real layout from
    // the compiled assembly) reads past the truncated data and crashes
    // with "Position out of bounds!" the moment anything actually tries to
    // load the object (which nothing did until the matching
    // ResourceManager.m_Container entry was added - see
    // addresourcemanagerentry - which is why this didn't surface until
    // that fix was deployed).
    //
    // Fix: byte-level splice instead of field-tree clone. Read the
    // donor's true raw bytes straight off disk (ByteOffset/ByteSize -
    // untouched by the tool's limited parsing). Separately, serialize
    // just the known-fields tree via WriteToByteArray() to measure
    // exactly how many leading bytes those 4 fields occupy for the
    // donor's own name - the remainder of the raw bytes is the opaque
    // custom-fields blob, copied verbatim, unexamined, unmodified. Rebuild
    // the new object as [freshly-serialized 4 fields with the NEW name] +
    // [that same opaque blob, byte-for-byte from the donor]. This never
    // needs to understand the custom fields' layout - it only ever
    // touches the part the tool can already correctly read and write.
    string bpathAt = args[1];
    string donorNameAt = args[2];
    string newNameAt = args[3];
    string outPathAt = args[4];

    var amAt = new AssetsManager();
    amAt.LoadClassPackage(ToolPaths.ClassPackage);
    var afileAt = amAt.LoadAssetsFile(bpathAt, true);
    amAt.LoadClassDatabaseFromPackage(afileAt.file.Metadata.UnityVersion);

    AssetFileInfo? donorInfoAt = null;
    AssetTypeValueField? donorFieldAt = null;
    foreach (var info in afileAt.file.AssetInfos)
    {
        var bf = amAt.GetBaseField(afileAt, info);
        if (bf.IsDummy) continue;
        var nameField = bf["m_Name"];
        if (!nameField.IsDummy && nameField.AsString == donorNameAt)
        {
            donorInfoAt = info;
            donorFieldAt = bf;
            break;
        }
    }
    if (donorInfoAt == null) { Console.WriteLine($"Donor '{donorNameAt}' not found."); return; }

    var existingIdsAt = new HashSet<long>();
    foreach (var info in afileAt.file.AssetInfos) existingIdsAt.Add(info.PathId);
    long nextIdAt = 960000000001;
    long NextIdAt()
    {
        while (existingIdsAt.Contains(nextIdAt)) nextIdAt++;
        long id = nextIdAt++;
        existingIdsAt.Add(id);
        return id;
    }

    long newIdAt = NextIdAt();

    // Read the donor's TRUE raw bytes straight from disk - not through the
    // field-tree parser, which only knows about the 4 built-in fields.
    long donorAbsOffsetAt = donorInfoAt.GetAbsoluteByteOffset(afileAt.file);
    afileAt.file.Reader.Position = donorAbsOffsetAt;
    byte[] donorRawAt = afileAt.file.Reader.ReadBytes((int)donorInfoAt.ByteSize);

    // Serialize just the known-fields tree (donor's own name, unmodified)
    // to measure exactly how many leading bytes those 4 fields occupy.
    byte[] donorKnownPrefixAt = donorFieldAt!.WriteToByteArray(false);
    if (donorKnownPrefixAt.Length > donorRawAt.Length ||
        !donorRawAt.AsSpan(0, donorKnownPrefixAt.Length).SequenceEqual(donorKnownPrefixAt))
    {
        Console.WriteLine("ERROR: known-fields prefix does not match donor's raw bytes - refusing to guess. " +
            $"donorRawLen={donorRawAt.Length} knownPrefixLen={donorKnownPrefixAt.Length}");
        return;
    }
    byte[] customTailAt = donorRawAt.AsSpan(donorKnownPrefixAt.Length).ToArray();
    Console.WriteLine($"Donor raw={donorRawAt.Length} bytes, known-fields prefix={donorKnownPrefixAt.Length} bytes, opaque custom tail={customTailAt.Length} bytes (copied verbatim)");

    var newFieldAt = donorFieldAt.Clone();
    newFieldAt["m_Name"].AsString = newNameAt;
    byte[] newKnownPrefixAt = newFieldAt.WriteToByteArray(false);
    byte[] newObjectBytesAt = new byte[newKnownPrefixAt.Length + customTailAt.Length];
    Buffer.BlockCopy(newKnownPrefixAt, 0, newObjectBytesAt, 0, newKnownPrefixAt.Length);
    Buffer.BlockCopy(customTailAt, 0, newObjectBytesAt, newKnownPrefixAt.Length, customTailAt.Length);

    AssetFileInfo info2 = new AssetFileInfo();
    info2.PathId = newIdAt;
    info2.TypeId = donorInfoAt.TypeId;
    info2.ScriptTypeIndex = donorInfoAt.ScriptTypeIndex;
    info2.TypeIdOrIndex = donorInfoAt.TypeIdOrIndex;
    info2.OldTypeId = donorInfoAt.OldTypeId;
    info2.Stripped = donorInfoAt.Stripped;
    info2.SetNewData(newObjectBytesAt);
    afileAt.file.Metadata.AddAssetInfo(info2);

    Console.WriteLine($"Registered '{newNameAt}' - standalone MonoBehaviour PathId={newIdAt} (donor PathId={donorInfoAt.PathId}), {newObjectBytesAt.Length} bytes");

    Directory.CreateDirectory(Path.GetDirectoryName(outPathAt)!);
    using (var writer = new AssetsFileWriter(outPathAt))
    {
        afileAt.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathAt}");
    return;
}

if (args.Length > 0 && args[0] == "addresourcemanagerentry")
{
    // args: addresourcemanagerentry <globalgamemanagersPath> <donorContainerPath> <newContainerPath> <newPathId> <outputPath>
    // The actual missing piece behind the WYL-series "wrong art" bug.
    // Resources.LoadAll<ResourceBundle>("ResourceBundles") does NOT scan
    // resources.assets for objects of the right type - Unity's Resources
    // system is a path-string index, ResourceManager.m_Container (an
    // array of (path, PPtr) pairs), living in globalgamemanagers (a
    // SEPARATE file from resources.assets), PathId=13, TypeId=ResourceManager.
    // Confirmed via live dump: donor entries look like
    // first="resourcebundles/card_con08~2048x1536",
    // second.m_FileID=6, second.m_PathID=3289 (that PathId matches exactly
    // the standalone MonoBehaviour ResourceBundle asset in resources.assets
    // - m_FileID=6 is globalgamemanagers' external-file-reference slot for
    // resources.assets). addatlasresourcebundle only added the object
    // itself into resources.assets; without a matching m_Container entry
    // here, Resources.LoadAll never discovers it at all, so
    // LookupResourceBundle keeps returning found=False even though the
    // object genuinely exists. This clones a donor container entry,
    // renames "first" to newContainerPath and repoints "second.m_PathID"
    // to newPathId (m_FileID left unchanged - same target file, resources.assets).
    string ggmPathRe = args[1];
    string donorPathRe = args[2];
    string newPathStrRe = args[3];
    long newTargetPathIdRe = long.Parse(args[4]);
    string outPathRe = args[5];

    var amRe = new AssetsManager();
    amRe.LoadClassPackage(ToolPaths.ClassPackage);
    var afileRe = amRe.LoadAssetsFile(ggmPathRe, true);
    amRe.LoadClassDatabaseFromPackage(afileRe.file.Metadata.UnityVersion);

    AssetFileInfo? rmInfoRe = null;
    foreach (var info in afileRe.file.AssetInfos)
    {
        if (info.PathId == 13) { rmInfoRe = info; break; }
    }
    if (rmInfoRe == null) { Console.WriteLine("ResourceManager (PathId=13) not found."); return; }

    var rmFieldRe = amRe.GetBaseField(afileRe, rmInfoRe);
    var containerArrayRe = rmFieldRe["m_Container"]["Array"];

    AssetTypeValueField? donorEntryRe = null;
    foreach (var e in containerArrayRe.Children)
    {
        if (e["first"].AsString == donorPathRe) { donorEntryRe = e; break; }
    }
    if (donorEntryRe == null) { Console.WriteLine($"Donor container path '{donorPathRe}' not found."); return; }

    foreach (var e in containerArrayRe.Children)
    {
        if (e["first"].AsString == newPathStrRe)
        {
            Console.WriteLine($"'{newPathStrRe}' already registered (m_PathID={e["second"]["m_PathID"].AsLong}). Not modified.");
            return;
        }
    }

    var newEntryRe = donorEntryRe.Clone();
    newEntryRe["first"].AsString = newPathStrRe;
    newEntryRe["second"]["m_PathID"].AsLong = newTargetPathIdRe;
    containerArrayRe.Children.Add(newEntryRe);

    rmInfoRe.SetNewData(rmFieldRe);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRe)!);
    using (var writer = new AssetsFileWriter(outPathRe))
    {
        afileRe.file.Write(writer);
    }
    Console.WriteLine($"Registered container entry '{newPathStrRe}' -> m_PathID={newTargetPathIdRe} (donor fileID kept from '{donorPathRe}')");
    Console.WriteLine($"Wrote {outPathRe}");
    return;
}

if (args.Length > 0 && args[0] == "reflectatvf")
{
    // One-off reflection diagnostic: dump AssetTypeValueField's own public
    // members to see what setters actually exist for 64-bit values, after
    // setcardvfx's .AsLong assignment silently failed to persist (verified
    // via dumptree showing the old value post-write despite the console
    // line claiming the change happened).
    var t = typeof(AssetTypeValueField);
    foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
    {
        Console.WriteLine($"PROP {p.PropertyType.Name} {p.Name} CanWrite={p.CanWrite}");
    }
    foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
    {
        if (m.Name.StartsWith("get_") || m.Name.StartsWith("set_")) continue;
        Console.WriteLine($"METHOD {m.ReturnType.Name} {m.Name}({string.Join(",", Array.ConvertAll(m.GetParameters(), pp => pp.ParameterType.Name))})");
    }
    return;
}

if (args.Length > 0 && args[0] == "setcardvfx")
{
    // args: setcardvfx <gamedatabasePath> <outputPath> <cardId> <attachType|-> <particlePathId|-|0>
    // Mutates a card's EffectConfig.AttachType and/or
    // EffectConfig.ParticleSystemController - built 2026-11-28 to backfill
    // real play-VFX onto the handful of Old Oak Fell cards that inherited
    // Particle_Wyld (the generic nature-magic placeholder every internal
    // TEST* debug card carries) or another mismatched particle from their
    // donor, in place of something matching the real game's own
    // category/type ratio (see surveyvfx). "-" leaves that argument's
    // field untouched; "0" for particlePathId clears the reference
    // entirely (EffectConfig.AttachType=0/Tile with no particle is the
    // real baseline for several effect-type categories, e.g. Bribery's
    // StealEquippedFollowers). particlePathId values come from
    // findparticlecontroller (the ParticleSystemController MonoBehaviour's
    // own PathID, not the GameObject's).
    string bpathCv2 = args[1];
    string outPathCv2 = args[2];
    string cardIdCv2 = args[3];
    string attachTypeStr = args[4];
    string particlePathIdStr = args[5];

    var amCv2 = new AssetsManager();
    var bunCv2 = amCv2.LoadBundleFile(bpathCv2);
    var afileCv2 = amCv2.LoadAssetsFileFromBundle(bunCv2, 0);

    bool foundCv2 = false;
    foreach (var info in afileCv2.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCv2.GetBaseField(afileCv2, info);
        if (bf["m_Name"].AsString != cardIdCv2) continue;

        var effectConfigCv2 = bf["EffectConfig"];
        if (attachTypeStr != "-")
        {
            int oldAttach = effectConfigCv2["AttachType"].AsInt;
            effectConfigCv2["AttachType"].AsInt = int.Parse(attachTypeStr);
            Console.WriteLine($"{cardIdCv2}: EffectConfig.AttachType {oldAttach} -> {attachTypeStr}");
        }
        if (particlePathIdStr != "-")
        {
            long newPathId = long.Parse(particlePathIdStr);
            var particleRef = effectConfigCv2["ParticleSystemController"];
            long oldPathId = particleRef["m_PathID"].AsLong;
            particleRef["m_PathID"].AsLong = newPathId;
            particleRef["m_FileID"].AsInt = 0;
            Console.WriteLine($"{cardIdCv2}: EffectConfig.ParticleSystemController.m_PathID {oldPathId} -> {newPathId}");
        }

        info.SetNewData(bf);
        foundCv2 = true;
        break;
    }
    if (!foundCv2) { Console.WriteLine($"{cardIdCv2} not found."); return; }

    bunCv2.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCv2.file);
    using (var writerCv2 = new AssetsFileWriter(outPathCv2))
    {
        bunCv2.file.Write(writerCv2);
    }
    Console.WriteLine($"Wrote {outPathCv2}. Move it over {bpathCv2} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "findparticlecontroller")
{
    // args: findparticlecontroller <bundlePath> <gameObjectName>
    // Read-only diagnostic: given a GameObject's exact m_Name (e.g.
    // "Particle_CardSpill", from a listgameobjects lookup), finds the
    // ParticleSystemController MonoBehaviour component ON that
    // GameObject and prints ITS OWN PathID - the value EffectConfig.
    // ParticleSystemController's PPtr actually needs (confirmed via
    // findpathid: that field points at the MonoBehaviour component, not
    // the GameObject itself - its m_Script.m_PathID is always
    // 5905275933630703414 for every ParticleSystemController seen so
    // far, which is how this picks the right component if the
    // GameObject carries more than one MonoBehaviour).
    string bpathFpc = args[1];
    string goNameFpc = args[2];
    const long ParticleSystemControllerScriptPathId = 5905275933630703414;

    var amFpc = new AssetsManager();
    var bunFpc = amFpc.LoadBundleFile(bpathFpc);
    var afileFpc = amFpc.LoadAssetsFileFromBundle(bunFpc, 0);

    long? targetGoPathId = null;
    foreach (var info in afileFpc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.GameObject) continue;
        var bf = amFpc.GetBaseField(afileFpc, info);
        if (bf["m_Name"].AsString != goNameFpc) continue;
        targetGoPathId = info.PathId;
        break;
    }
    if (targetGoPathId == null) { Console.WriteLine($"GameObject '{goNameFpc}' not found."); return; }

    foreach (var info in afileFpc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amFpc.GetBaseField(afileFpc, info);
        var goRef = bf["m_GameObject"];
        if (goRef == null || goRef["m_PathID"].AsLong != targetGoPathId.Value) continue;
        long scriptPathId = bf["m_Script"]["m_PathID"].AsLong;
        string marker = scriptPathId == ParticleSystemControllerScriptPathId ? "  <-- ParticleSystemController" : "";
        Console.WriteLine($"MonoBehaviour PathID={info.PathId} m_Script.m_PathID={scriptPathId}{marker}");
    }
    return;
}

if (args.Length > 0 && args[0] == "surveyvfx")
{
    // args: surveyvfx <bundlePath> <outputCsvPath>
    // Read-only survey, built 2026-11-28 while deciding how to backfill
    // play-effect VFX on all 45 Old Oak Fell cards (see delta reasons on
    // fled-at-first-howl/terror-of-the-treeline): for EVERY card
    // MonoBehaviour in the bundle (real cards AND ours), dumps
    // AssetIdString, DebugName, CardType, DeckCount (0 = a dev test/
    // placeholder card, not a real shipped one - filter these out when
    // building the real-card baseline), the first effect's _type (the
    // CardEffectType dispatch key - "LoseEquippedFollowers", "Rout",
    // etc.), EffectConfig.AttachType, and the resolved GameObject NAME
    // (not just the opaque PathID) of ParticleSystemController/
    // SecondaryParticleSystemController/EffectObject, plus whether Audio
    // is set. One pass, so the ratio of "has a VFX" to "no VFX" per
    // effect-type category, and which specific particle names show up,
    // can be computed directly from the CSV instead of guessing from a
    // handful of individually-dumped cards.
    string bpathSv = args[1];
    string outCsvSv = args[2];

    var amSv = new AssetsManager();
    var bunSv = amSv.LoadBundleFile(bpathSv);
    var afileSv = amSv.LoadAssetsFileFromBundle(bunSv, 0);

    // First pass: build PathID -> GameObject m_Name for every GameObject,
    // so particle/effect-object references can be resolved to a readable
    // name in the same pass as the cards below (m_FileID=0 local refs only
    // - every reference seen so far in this file has been local).
    var goNamesSv = new System.Collections.Generic.Dictionary<long, string>();
    foreach (var info in afileSv.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.GameObject) continue;
        var bf = amSv.GetBaseField(afileSv, info);
        goNamesSv[info.PathId] = bf["m_Name"].AsString;
    }

    string ResolveGoNameSv(AssetTypeValueField pptr)
    {
        long fileId = pptr["m_FileID"].AsLong;
        long pathId = pptr["m_PathID"].AsLong;
        if (pathId == 0) return "";
        if (fileId != 0) return $"[externalFile:{fileId}:{pathId}]";
        // The PPtr points at the MonoBehaviour component, not the
        // GameObject directly - resolve its own m_GameObject field first.
        foreach (var info2 in afileSv.file.AssetInfos)
        {
            if (info2.PathId != pathId) continue;
            var bf2 = amSv.GetBaseField(afileSv, info2);
            var goRef = bf2["m_GameObject"];
            if (goRef == null) return "";
            long goPathId = goRef["m_PathID"].AsLong;
            return goNamesSv.TryGetValue(goPathId, out var nm) ? nm : "";
        }
        return "";
    }

    using var writerSv = new StreamWriter(outCsvSv);
    writerSv.WriteLine("AssetIdString,DebugName,CardType,DeckCount,EffectType,AttachType,ParticleName,SecondaryParticleName,EffectObjectName,HasAudio");

    int countSv = 0;
    foreach (var info in afileSv.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSv.GetBaseField(afileSv, info);
        var cardDataF = bf["CardData"];
        var effectConfigF = bf["EffectConfig"];
        if (cardDataF == null || cardDataF.Children == null || cardDataF.Children.Count == 0) continue;
        if (effectConfigF == null || effectConfigF.Children == null || effectConfigF.Children.Count == 0) continue;

        string assetId = cardDataF["AssetIdString"].AsString;
        string debugName = cardDataF["DebugName"].AsString;
        int cardType = cardDataF["Type"].AsInt;
        int deckCount = cardDataF["DeckCount"].AsInt;

        string effectType = "";
        var effectsArr = cardDataF["Effects"]["Array"];
        if (effectsArr != null && effectsArr.Children.Count > 0)
        {
            effectType = effectsArr.Children[0]["_type"].AsString;
        }

        int attachType = effectConfigF["AttachType"].AsInt;
        string particleName = ResolveGoNameSv(effectConfigF["ParticleSystemController"]);
        string secondaryParticleName = ResolveGoNameSv(effectConfigF["SecondaryParticleSystemController"]);
        string effectObjectName = "";
        var effObjPptr = effectConfigF["EffectObject"];
        if (effObjPptr != null)
        {
            long eoPath = effObjPptr["m_PathID"].AsLong;
            if (eoPath != 0) effectObjectName = goNamesSv.TryGetValue(eoPath, out var eoNm) ? eoNm : $"[path:{eoPath}]";
        }
        string audioPath = effectConfigF["Audio"]["CustomPath"].AsString;
        long audioAssetPath = effectConfigF["Audio"]["Asset"]["m_PathID"].AsLong;
        bool hasAudio = (audioPath != null && audioPath != "event:/" && audioPath != "") || audioAssetPath != 0;

        string Esc(string s) => s == null ? "" : "\"" + s.Replace("\"", "'") + "\"";
        writerSv.WriteLine($"{Esc(assetId)},{Esc(debugName)},{cardType},{deckCount},{Esc(effectType)},{attachType},{Esc(particleName)},{Esc(secondaryParticleName)},{Esc(effectObjectName)},{hasAudio}");
        countSv++;
    }
    Console.WriteLine($"Wrote {countSv} card rows to {outCsvSv}");
    return;
}

if (args.Length > 0 && args[0] == "listgameobjects")
{
    // args: listgameobjects <bundlePath> <nameSubstring>
    // Read-only diagnostic: lists every GameObject (TypeId for GameObject,
    // not MonoBehaviour) in the bundle whose m_Name contains the given
    // substring, with its PathID - used to survey what reusable VFX
    // GameObjects (e.g. "Particle_Wyld", "Particle_Rot") actually exist,
    // after findpathid resolved a card's shared placeholder VFX reference
    // to one such name (2026-11-28 "green swirl" investigation).
    string bpathLg = args[1];
    string substrLg = args[2];
    var amLg = new AssetsManager();
    var bunLg = amLg.LoadBundleFile(bpathLg);
    var afileLg = amLg.LoadAssetsFileFromBundle(bunLg, 0);
    int countLg = 0;
    foreach (var info in afileLg.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.GameObject) continue;
        var bf = amLg.GetBaseField(afileLg, info);
        string nameLg = bf["m_Name"].AsString;
        if (!nameLg.Contains(substrLg, StringComparison.OrdinalIgnoreCase)) continue;
        Console.WriteLine($"{nameLg}  (PathID={info.PathId})");
        countLg++;
    }
    Console.WriteLine($"{countLg} match(es).");
    return;
}

if (args.Length > 0 && args[0] == "findpathid")
{
    // args: findpathid <bundlePath> <pathId>
    // Read-only diagnostic: resolves a PPtr's m_PathID (e.g. from an
    // EffectConfig.ParticleSystemController reference dumped via
    // dumptree) to the actual asset's name and type within the SAME
    // bundle file (m_FileID=0 means a local/same-file reference) - added
    // while investigating Sean's "green swirl" question (2026-11-28): is
    // the VFX on a custom card's play-effect shared with other cards, or
    // unique? This answers that directly instead of guessing from the
    // raw PathID number alone.
    string bpathFp = args[1];
    long wantPathId = long.Parse(args[2]);

    var amFp = new AssetsManager();
    var bunFp = amFp.LoadBundleFile(bpathFp);
    var afileFp = amFp.LoadAssetsFileFromBundle(bunFp, 0);
    foreach (var info in afileFp.file.AssetInfos)
    {
        if (info.PathId != wantPathId) continue;
        var bf = amFp.GetBaseField(afileFp, info);
        string nameFp = bf["m_Name"].AsString;
        Console.WriteLine($"PathID {wantPathId}: TypeId={info.TypeId} Name='{nameFp}'");

        // No m_Name on this type (common for a MonoBehaviour component,
        // whose name lives on its GameObject instead) - resolve
        // m_GameObject's PathID too, same-file only (m_FileID=0).
        var goRef = bf["m_GameObject"];
        if (goRef != null)
        {
            long goPathId = goRef["m_PathID"].AsLong;
            long goFileId = goRef["m_FileID"].AsLong;
            Console.WriteLine($"  m_GameObject: m_FileID={goFileId} m_PathID={goPathId}");
            if (goFileId == 0 && goPathId != 0)
            {
                foreach (var info2 in afileFp.file.AssetInfos)
                {
                    if (info2.PathId != goPathId) continue;
                    var bf2 = amFp.GetBaseField(afileFp, info2);
                    Console.WriteLine($"  -> GameObject m_Name='{bf2["m_Name"].AsString}'");
                    break;
                }
            }
        }

        void DumpLeafFp(AssetTypeValueField f, string path, int depth)
        {
            if (depth > 4) return;
            if (f.Children == null || f.Children.Count == 0)
            {
                Console.WriteLine($"  {path} = {f.AsString}");
                return;
            }
            foreach (var child in f.Children)
            {
                DumpLeafFp(child, string.IsNullOrEmpty(path) ? child.FieldName : $"{path}.{child.FieldName}", depth + 1);
            }
        }
        Console.WriteLine("  Full field dump:");
        DumpLeafFp(bf, "", 0);
        return;
    }
    Console.WriteLine($"PathID {wantPathId} not found in this bundle.");
    return;
}

if (args.Length > 0 && args[0] == "listtopfields")
{
    // args: listtopfields <bundlePath> <assetId>
    // Read-only diagnostic: prints every TOP-LEVEL field name on a card's
    // MonoBehaviour, with its value if it's a simple leaf (string/int) or
    // "[complex]" if it's a nested object/array - to find fields that
    // exist but aren't part of the known/handled set (e.g. an artist
    // credit field never overridden when cloning a donor).
    string bpathLtf = args[1];
    string wantIdLtf = args[2];
    var amLtf = new AssetsManager();
    var bunLtf = amLtf.LoadBundleFile(bpathLtf);
    var afileLtf = amLtf.LoadAssetsFileFromBundle(bunLtf, 0);
    foreach (var info in afileLtf.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amLtf.GetBaseField(afileLtf, info);
        if (bf["m_Name"].AsString != wantIdLtf) continue;
        foreach (var child in bf.Children)
        {
            bool isLeaf = child.Children == null || child.Children.Count == 0;
            string val = isLeaf ? child.AsString : "[complex]";
            Console.WriteLine($"{child.FieldName} = {val}");
        }
        return;
    }
    Console.WriteLine($"{wantIdLtf} not found");
    return;
}

if (args.Length > 0 && args[0] == "collapsecredit")
{
    // args: collapsecredit <bundlePath> <cardId> <outputPath>
    // Fixes the SECOND, previously-undiscovered half of the credit-leak
    // bug class (see clearartistcredit below for the first half,
    // ArtistAssetId): AnimatorAssetId is a SEPARATE sibling field, never
    // touched by any earlier fix, so it still carries whatever real
    // animator hash the card's ultimate donor had - confirmed 2026-09-02
    // for WYL24 (Withering Whisper): AnimatorAssetId._id=193806223 ==
    // GenerateHashCode("TeuvoHeikkila") bit-exact, while
    // ArtistAssetId._id was already correctly -528812267
    // ("TheWyldBunch"). A third field, ArtistSameAsAnimator (bool),
    // controls whether the in-game tooltip shows one combined "ART &
    // ANIMATION" box or two separate "ART"/"ANIMATION" boxes - it was
    // still 0 (false, "different people"), which is what made the leak
    // visibly show as a second real name+signature instead of just an
    // invisible wrong field. This sets AnimatorAssetId._id to the same
    // hash as ArtistAssetId._id (whatever that card's is - not
    // hardcoded, so this works regardless of which credit a card
    // actually has) and ArtistSameAsAnimator to 1, collapsing back to a
    // single accurate credit.
    string bpathCc = args[1];
    string wantIdCc = args[2];
    string outPathCc = args[3];

    var amCc = new AssetsManager();
    var bunCc = amCc.LoadBundleFile(bpathCc);
    var afileCc = amCc.LoadAssetsFileFromBundle(bunCc, 0);

    bool foundCc = false;
    foreach (var info in afileCc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCc.GetBaseField(afileCc, info);
        if (bf["m_Name"].AsString != wantIdCc) continue;

        long artistId = bf["ArtistAssetId"]["_id"].AsLong;
        long oldAnimatorId = bf["AnimatorAssetId"]["_id"].AsLong;
        int oldSameAs = bf["ArtistSameAsAnimator"].AsInt;

        bf["AnimatorAssetId"]["_id"].AsLong = artistId;
        bf["ArtistSameAsAnimator"].AsInt = 1;
        info.SetNewData(bf);
        foundCc = true;
        Console.WriteLine($"{wantIdCc}: AnimatorAssetId._id {oldAnimatorId} -> {artistId} (matches ArtistAssetId._id); ArtistSameAsAnimator {oldSameAs} -> 1");
        break;
    }
    if (!foundCc) { Console.WriteLine($"WARNING: {wantIdCc} not found, not modified"); return; }

    bunCc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCc.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathCc)!);
    using (var writer = new AssetsFileWriter(outPathCc))
    {
        bunCc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathCc}. Move it over {bpathCc} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setisanimated")
{
    // args: setisanimated <gamedatabasePath> <outputPath> <true|false> <cardId1> [cardId2 ...]
    // Real bug found live 2026-09-02 (see OldOakBatch2.cs's own comment on
    // this same field for the full story): a card cloned from a donor
    // whose OWN real card is non-animated (_isAnimated=0, e.g. ITM19
    // Royal Banner) inherits that false value even when the new card's
    // actual art (our own static-image pipeline) is always built in the
    // full animated-flipbook-sheet shape - the engine then reads that
    // sheet as a single static frame, producing scrambled/wrong-looking
    // art. This patches _isAnimated directly on already-deployed cards
    // (re-running the batch-build command instead would just skip them
    // as "already exists" and never touch this field).
    string bpathIa = args[1];
    string outPathIa = args[2];
    bool valueIa = bool.Parse(args[3]);
    var idsIa = args.Skip(4).ToHashSet();

    var amIa = new AssetsManager();
    var bunIa = amIa.LoadBundleFile(bpathIa);
    var afileIa = amIa.LoadAssetsFileFromBundle(bunIa, 0);

    var foundIa = new HashSet<string>();
    foreach (var info in afileIa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amIa.GetBaseField(afileIa, info);
        var nm = bf["m_Name"];
        if (nm.IsDummy || !idsIa.Contains(nm.AsString)) continue;

        bool oldValue = bf["_isAnimated"].AsBool;
        bf["_isAnimated"].AsBool = valueIa;
        info.SetNewData(bf);
        foundIa.Add(nm.AsString);
        Console.WriteLine($"{nm.AsString}: _isAnimated {oldValue} -> {valueIa}");
    }
    foreach (var missing in idsIa.Except(foundIa))
        Console.WriteLine($"WARNING: {missing} not found, not modified");

    bunIa.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileIa.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathIa)!);
    using (var writer = new AssetsFileWriter(outPathIa))
    {
        bunIa.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathIa}. Move it over {bpathIa} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setloc")
{
    // args: setloc <resourcesAssetsPath> <outputPath> <KEY1>=<value1> [<KEY2>=<value2> ...]
    // Generic single/multi loc-string overwrite - added 2026-09-03 for the
    // card-check review flow: a value change (setcardvalue above) needs
    // its human-readable description text updated to match too (see
    // feedback-armello-delta-description-sync memory), and this is the
    // direct way to do that without needing a whole batch-specific command.
    // Always overwrites (same as addoldoakloc/2's own policy) - a stale
    // key here is exactly the bug this exists to fix.
    string resPathSl = args[1];
    string outPathSl = args[2];
    var entriesSl = args.Skip(3).Select(a => { int eq = a.IndexOf('='); return (key: a[..eq], val: a[(eq + 1)..]); })
        .ToDictionary(p => p.key, p => p.val);
    RenameCard.AppendLocEntries(resPathSl, outPathSl, entriesSl, new HashSet<string>(entriesSl.Keys));
    return;
}

if (args.Length > 0 && args[0] == "settargetshape")
{
    // args: settargetshape <gamedatabasePath> <outputPath> <cardId> <targetType> <creatureTarget> <tileTarget> <action>
    // Sets CardData.TargetType/CreatureTarget/TileTarget/Action directly.
    // Added 2026-09-03: a SECOND real bug found on Rootwoven Charm in the
    // same session as setexpiry - fixing Expiry to permanent wasn't
    // enough, the card still played like a one-time consumable (didn't
    // persist in the equipped-items inventory) because its
    // TargetType/CreatureTarget/Action shape (1/25/1, matching a
    // self-target INSTANT/consumable like CON01 Wyld Weed) never matched
    // a real equippable item's shape (0/0/3, confirmed via ITM19 Royal
    // Banner) in the first place - a completely separate field triple from
    // Expiry, both needed fixing for this one card. Worth checking on any
    // other of the "8 extra" pre-batch-discipline cards that turn out to
    // have similar mismatches (see project-armello-card-modding-technique
    // memory).
    string bpathTs = args[1];
    string outPathTs = args[2];
    string cardIdTs = args[3];
    int targetTypeTs = int.Parse(args[4]);
    int creatureTargetTs = int.Parse(args[5]);
    int tileTargetTs = int.Parse(args[6]);
    int actionTs = int.Parse(args[7]);

    var amTs = new AssetsManager();
    var bunTs = amTs.LoadBundleFile(bpathTs);
    var afileTs = amTs.LoadAssetsFileFromBundle(bunTs, 0);

    bool foundTs = false;
    foreach (var info in afileTs.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amTs.GetBaseField(afileTs, info);
        if (bf["m_Name"].AsString != cardIdTs) continue;

        var cdTs = bf["CardData"];
        string old = $"TargetType={cdTs["TargetType"].AsInt} CreatureTarget={cdTs["CreatureTarget"].AsInt} TileTarget={cdTs["TileTarget"].AsInt} Action={cdTs["Action"].AsInt}";
        cdTs["TargetType"].AsInt = targetTypeTs;
        cdTs["CreatureTarget"].AsInt = creatureTargetTs;
        cdTs["TileTarget"].AsInt = tileTargetTs;
        cdTs["Action"].AsInt = actionTs;
        Console.WriteLine($"{cardIdTs}: {old} -> TargetType={targetTypeTs} CreatureTarget={creatureTargetTs} TileTarget={tileTargetTs} Action={actionTs}");

        info.SetNewData(bf);
        foundTs = true;
        break;
    }
    if (!foundTs) { Console.WriteLine($"WARNING: {cardIdTs} not found, not modified"); return; }

    bunTs.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileTs.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathTs)!);
    using (var writer = new AssetsFileWriter(outPathTs))
    {
        bunTs.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathTs}. Move it over {bpathTs} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setexpiry")
{
    // args: setexpiry <gamedatabasePath> <outputPath> <cardId> <type> <duration>
    // Sets a card's first effect's StatusEffectConfig.ExpiryConditions[0]
    // (Type/Duration) directly. Added 2026-09-03 after a real bug found
    // during card-check review: Rootwoven Charm's v9 spec/description both
    // clearly intend a PERMANENT effect (Type=4/Duration=0, confirmed the
    // convention every other permanent card in this project uses), but the
    // live card had Type=2/Duration=2 ("next 2 turns") instead - a build
    // bug from the older, pre-batch-discipline pipeline this card came
    // from, not a design choice. See project-armello-card-modding-technique
    // memory's field-path reference for what Type values mean (2=N turns,
    // 4=permanent).
    string bpathSe = args[1];
    string outPathSe = args[2];
    string cardIdSe = args[3];
    int newTypeSe = int.Parse(args[4]);
    int newDurationSe = int.Parse(args[5]);

    var amSe = new AssetsManager();
    var bunSe = amSe.LoadBundleFile(bpathSe);
    var afileSe = amSe.LoadAssetsFileFromBundle(bunSe, 0);

    bool foundSe = false;
    foreach (var info in afileSe.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSe.GetBaseField(afileSe, info);
        if (bf["m_Name"].AsString != cardIdSe) continue;

        var expirySe = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"]["ExpiryConditions"]["Array"];
        if (expirySe.Children.Count == 0) { Console.WriteLine($"WARNING: {cardIdSe} has no ExpiryConditions entry to modify - not touched."); return; }
        int oldType = expirySe.Children[0]["Type"].AsInt;
        int oldDuration = expirySe.Children[0]["Duration"].AsInt;
        expirySe.Children[0]["Type"].AsInt = newTypeSe;
        expirySe.Children[0]["Duration"].AsInt = newDurationSe;
        Console.WriteLine($"{cardIdSe}: Expiry Type={oldType} Duration={oldDuration} -> Type={newTypeSe} Duration={newDurationSe}");

        info.SetNewData(bf);
        foundSe = true;
        break;
    }
    if (!foundSe) { Console.WriteLine($"WARNING: {cardIdSe} not found, not modified"); return; }

    bunSe.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSe.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSe)!);
    using (var writer = new AssetsFileWriter(outPathSe))
    {
        bunSe.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSe}. Move it over {bpathSe} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "removeeffect")
{
    // args: removeeffect <bundlePath> <outputPath> <cardId> <effectIndex>
    // Removes Effects[effectIndex] entirely from a card's Effects array
    // (not just zeroing it out) - for when a whole ability is being
    // dropped from a card's design, not replaced/neutralized. Added
    // 2026-11-29 for Creedspeaker of the Blighted, dropping its original
    // wound-steal-Health ability after Sean decided to simplify the card
    // down to just its two newer abilities (RotDamageImmunity + the
    // poison-adjacent aura).
    string bpathRe = args[1];
    string outPathRe = args[2];
    string cardIdRe = args[3];
    int effectIndexRe = int.Parse(args[4]);

    var amRe = new AssetsManager();
    var bunRe = amRe.LoadBundleFile(bpathRe);
    var afileRe = amRe.LoadAssetsFileFromBundle(bunRe, 0);

    bool foundRe = false;
    foreach (var info in afileRe.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amRe.GetBaseField(afileRe, info);
        if (bf["m_Name"].AsString != cardIdRe) continue;

        var effectsRe = bf["CardData"]["Effects"]["Array"];
        if (effectIndexRe < 0 || effectIndexRe >= effectsRe.Children.Count)
        {
            Console.WriteLine($"WARNING: {cardIdRe} only has {effectsRe.Children.Count} effect(s), index {effectIndexRe} out of range - not modified.");
            return;
        }
        int beforeCountRe = effectsRe.Children.Count;
        effectsRe.Children.RemoveAt(effectIndexRe);
        info.SetNewData(bf);
        foundRe = true;
        Console.WriteLine($"{cardIdRe}: removed Effects[{effectIndexRe}] - Effects count {beforeCountRe} -> {effectsRe.Children.Count}");
        break;
    }
    if (!foundRe) { Console.WriteLine($"WARNING: {cardIdRe} not found, not modified"); return; }

    bunRe.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileRe.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRe)!);
    using (var writer = new AssetsFileWriter(outPathRe))
    {
        bunRe.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathRe}. Move it over {bpathRe} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "addeffectfromdonor")
{
    // args: addeffectfromdonor <gamedatabasePath> <outputPath> <targetCardId> <donorCardId> <donorEffectIndex>
    // Generic version of the addstonewards pattern: clones ONE specific
    // Effects[] entry (by index) from any donor card and appends it to a
    // target card's own Effects array, untouched otherwise. Added
    // 2026-11-27 for Fingers of the Mire ("steal 1 equipped Item" + a
    // paired "-1 Action Point", cloning MAG19 Wake the Trees's own clean
    // Instant/ActionPoints-1 effect entry) - reusable for any future
    // "bolt a second real effect onto an existing card" case without
    // writing a new bespoke command each time, matching addstonewards's
    // own discipline of cloning a real donor's exact proven shape rather
    // than hand-constructing a new effect from field names.
    string bpathAe = args[1];
    string outPathAe = args[2];
    string targetIdAe = args[3];
    string donorIdAe = args[4];
    int donorIndexAe = int.Parse(args[5]);

    var amAe = new AssetsManager();
    var bunAe = amAe.LoadBundleFile(bpathAe);
    var afileAe = amAe.LoadAssetsFileFromBundle(bunAe, 0);

    AssetTypeValueField? donorFieldAe = null;
    AssetFileInfo? targetInfoAe = null;
    AssetTypeValueField? targetFieldAe = null;
    foreach (var info in afileAe.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amAe.GetBaseField(afileAe, info);
        var name = bf["m_Name"].AsString;
        if (name == donorIdAe) donorFieldAe = bf;
        if (name == targetIdAe) { targetInfoAe = info; targetFieldAe = bf; }
    }
    if (donorFieldAe == null) { Console.WriteLine($"WARNING: donor {donorIdAe} not found in this bundle - not modified."); return; }
    if (targetFieldAe == null) { Console.WriteLine($"WARNING: {targetIdAe} not found - not modified."); return; }

    var donorEffectsAe = donorFieldAe["CardData"]["Effects"]["Array"];
    if (donorIndexAe < 0 || donorIndexAe >= donorEffectsAe.Children.Count)
    {
        Console.WriteLine($"WARNING: donor {donorIdAe} only has {donorEffectsAe.Children.Count} effect(s), index {donorIndexAe} out of range - not modified.");
        return;
    }
    var targetEffectsAe = targetFieldAe["CardData"]["Effects"]["Array"];
    int beforeCountAe = targetEffectsAe.Children.Count;

    var cloned = donorEffectsAe.Children[donorIndexAe].Clone();
    targetEffectsAe.Children.Add(cloned);

    targetInfoAe!.SetNewData(targetFieldAe);
    Console.WriteLine($"{targetIdAe}: appended effect #{donorIndexAe} cloned from {donorIdAe} - Effects count {beforeCountAe} -> {targetEffectsAe.Children.Count}");

    bunAe.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileAe.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathAe)!);
    using (var writer = new AssetsFileWriter(outPathAe))
    {
        bunAe.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathAe}. Move it over {bpathAe} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "replaceeffectfromdonor")
{
    // args: replaceeffectfromdonor <bundlePath> <outputPath> <targetCardId> <targetEffectIndex> <donorCardId> <donorEffectIndex>
    // Sibling to addeffectfromdonor - REPLACES an existing Effects[] entry
    // in place instead of appending a new one. Added 2026-11-28 to fix
    // Fingers of the Mire (WYL33)'s Effects[1]: it was built as a bare
    // Instant/ActionPoints(12)/-1 effect (cloned from real MAG19 Wake the
    // Trees), which - same root cause just found and fixed on Cry of the
    // Banes - is a functional no-op when played on another creature during
    // the CASTER's own turn: BaseCreatureStats.ResetActionPoints() fully
    // overwrites ActionPoints(12) from RefillActionPoints(11) the instant
    // the TARGET's own turn starts, erasing whatever an Instant effect did
    // to stat 12 while it wasn't their turn yet. Rather than hand-building
    // a StatusEffectConfig with StatChanges/ExpiryConditions lists from
    // scratch, this clones WYL11 (Cry of the Banes)'s own Effects[0] -
    // already the exact right proven shape (StatusEffect/CharacterStats/
    // RefillActionPoints(11)/-1/EndOfTurn duration=1) - straight over
    // WYL33's broken Effects[1].
    string bpathRe = args[1];
    string outPathRe = args[2];
    string targetIdRe = args[3];
    int targetIndexRe = int.Parse(args[4]);
    string donorIdRe = args[5];
    int donorIndexRe = int.Parse(args[6]);

    var amRe = new AssetsManager();
    var bunRe = amRe.LoadBundleFile(bpathRe);
    var afileRe = amRe.LoadAssetsFileFromBundle(bunRe, 0);

    AssetTypeValueField? donorFieldRe = null;
    AssetFileInfo? targetInfoRe = null;
    AssetTypeValueField? targetFieldRe = null;
    foreach (var info in afileRe.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amRe.GetBaseField(afileRe, info);
        var name = bf["m_Name"].AsString;
        if (name == donorIdRe) donorFieldRe = bf;
        if (name == targetIdRe) { targetInfoRe = info; targetFieldRe = bf; }
    }
    if (donorFieldRe == null) { Console.WriteLine($"WARNING: donor {donorIdRe} not found in this bundle - not modified."); return; }
    if (targetFieldRe == null) { Console.WriteLine($"WARNING: {targetIdRe} not found - not modified."); return; }

    var donorEffectsRe = donorFieldRe["CardData"]["Effects"]["Array"];
    if (donorIndexRe < 0 || donorIndexRe >= donorEffectsRe.Children.Count)
    {
        Console.WriteLine($"WARNING: donor {donorIdRe} only has {donorEffectsRe.Children.Count} effect(s), index {donorIndexRe} out of range - not modified.");
        return;
    }
    var targetEffectsRe = targetFieldRe["CardData"]["Effects"]["Array"];
    if (targetIndexRe < 0 || targetIndexRe >= targetEffectsRe.Children.Count)
    {
        Console.WriteLine($"WARNING: {targetIdRe} only has {targetEffectsRe.Children.Count} effect(s), index {targetIndexRe} out of range - not modified.");
        return;
    }

    var clonedRe = donorEffectsRe.Children[donorIndexRe].Clone();
    targetEffectsRe.Children[targetIndexRe] = clonedRe;

    targetInfoRe!.SetNewData(targetFieldRe);
    Console.WriteLine($"{targetIdRe}: Effects[{targetIndexRe}] replaced with effect #{donorIndexRe} cloned from {donorIdRe}");

    bunRe.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileRe.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRe)!);
    using (var writer = new AssetsFileWriter(outPathRe))
    {
        bunRe.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathRe}. Move it over {bpathRe} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "addstonewards")
{
    // args: addstonewards <gamedatabasePath> <outputPath> <targetCardId>
    // Clones real TRK37 (Stone Wards)'s TWO Effects[] entries (confirmed via
    // cpp2il decompile, 2026-11-26: _type=StatusEffect/SimpleEffect=
    // SanctifiedWards, AND a separate _type=StoneWards entry with the same
    // nested config - real callers found in Bane/Corrupted/Tile movement
    // code, e.g. Bane.* checks tile.GetSanctifiedWards() before entering a
    // tile and calls SanctifiedWardsProtectTriggered() to block it - this is
    // genuinely working Bane-immunity, NOT the dead BonusGoldAndPrestige
    // Income SimpleEffect TRK13 Patronage & Industry relies on) onto a
    // target card, APPENDING both to its existing Effects array (doesn't
    // touch any effect already there). Clones BOTH of TRK37's entries rather
    // than guessing which one the real tile-ward flag depends on - cloning
    // the full proven shape avoids that gamble. Strips PeriodicStatChanges
    // from both cloned entries (TRK37's own +1 Gold/+1 Prestige kicker) -
    // this command only adds the confirmed Bane-ward protection, not an
    // economy bonus; re-add PeriodicStatChanges by hand if that's wanted too.
    string bpathSW = args[1];
    string outPathSW = args[2];
    string targetIdSW = args[3];

    var amSW = new AssetsManager();
    var bunSW = amSW.LoadBundleFile(bpathSW);
    var afileSW = amSW.LoadAssetsFileFromBundle(bunSW, 0);

    AssetTypeValueField? donorFieldSW = null;
    AssetFileInfo? targetInfoSW = null;
    AssetTypeValueField? targetFieldSW = null;
    foreach (var info in afileSW.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSW.GetBaseField(afileSW, info);
        var name = bf["m_Name"].AsString;
        if (name == "TRK37") donorFieldSW = bf;
        if (name == targetIdSW) { targetInfoSW = info; targetFieldSW = bf; }
    }
    if (donorFieldSW == null) { Console.WriteLine("WARNING: TRK37 donor not found in this bundle - not modified."); return; }
    if (targetFieldSW == null) { Console.WriteLine($"WARNING: {targetIdSW} not found - not modified."); return; }

    var donorEffectsSW = donorFieldSW["CardData"]["Effects"]["Array"];
    var targetEffectsSW = targetFieldSW["CardData"]["Effects"]["Array"];
    int beforeCountSW = targetEffectsSW.Children.Count;

    for (int i = 0; i < donorEffectsSW.Children.Count; i++)
    {
        var cloned = donorEffectsSW.Children[i].Clone();
        cloned["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"].Children.Clear();
        targetEffectsSW.Children.Add(cloned);
    }

    targetInfoSW!.SetNewData(targetFieldSW);
    Console.WriteLine($"{targetIdSW}: appended {donorEffectsSW.Children.Count} cloned Stone Wards effect(s) (PeriodicStatChanges stripped) - Effects count {beforeCountSW} -> {targetEffectsSW.Children.Count}");

    bunSW.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSW.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSW)!);
    using (var writer = new AssetsFileWriter(outPathSW))
    {
        bunSW.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSW}. Move it over {bpathSW} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setcosttype")
{
    // args: setcosttype <gamedatabasePath> <outputPath> <cardId> <newCostType> <newCostValue>
    // Sets CardData.Cost.Type/.Value directly (CardCostType: 0=None 1=Cost
    // 2=Gain 3=ConsumeAll). Added 2026-09-03 for the Offering Bowl redesign
    // ("costs all remaining Gold, gain Prestige proportional to Gold
    // spent") - real precedent MAG07 Spirit Strike uses Cost.Type=
    // ConsumeAll/Value=0 (the Value field is meaningless for ConsumeAll,
    // the real amount paid is computed at play time and surfaced via
    // PlayedCardData.StatPaidInfo.Change - see project-armello-custom-
    // effects memory).
    string bpathCt = args[1];
    string outPathCt = args[2];
    string cardIdCt = args[3];
    int newCostTypeCt = int.Parse(args[4]);
    int newCostValueCt = int.Parse(args[5]);

    var amCt = new AssetsManager();
    var bunCt = amCt.LoadBundleFile(bpathCt);
    var afileCt = amCt.LoadAssetsFileFromBundle(bunCt, 0);

    bool foundCt = false;
    foreach (var info in afileCt.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCt.GetBaseField(afileCt, info);
        if (bf["m_Name"].AsString != cardIdCt) continue;

        var costCt = bf["CardData"]["Cost"];
        int oldType = costCt["Type"].AsInt;
        int oldValue = costCt["Value"].AsInt;
        costCt["Type"].AsInt = newCostTypeCt;
        costCt["Value"].AsInt = newCostValueCt;
        Console.WriteLine($"{cardIdCt}: Cost.Type {oldType} -> {newCostTypeCt}, Cost.Value {oldValue} -> {newCostValueCt}");

        info.SetNewData(bf);
        foundCt = true;
        break;
    }
    if (!foundCt) { Console.WriteLine($"WARNING: {cardIdCt} not found, not modified"); return; }

    bunCt.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCt.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathCt)!);
    using (var writer = new AssetsFileWriter(outPathCt))
    {
        bunCt.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathCt}. Move it over {bpathCt} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setstatuseffecttype")
{
    // args: setstatuseffecttype <gamedatabasePath> <outputPath> <cardId> <newType>
    // Sets a card's first effect's StatusEffectConfig._type directly (e.g.
    // "CharacterStats", "DiceBuff", "SimpleEffect"). Added 2026-09-03 after
    // a real bug found during card-check review: Bramble Mail's data had
    // _type="DiceBuff" but its actual amount was populated in the
    // StatChange list (StatsType=Fight/StatsAmount=1) - a field DiceBuff
    // effects never read (confirmed via real ITM21 War Horn, a genuine
    // DiceBuff card, which instead uses InstantStatsType/
    // InstantStatsChangeAmount and has an EMPTY StatChanges list). Real
    // flat/permanent stat items (ITM19 Royal Banner, ITM52 Mahogany Staff)
    // use _type="CharacterStats" specifically because that's the sub-type
    // that actually reads StatChanges - so a card with a populated
    // StatChanges entry needs _type="CharacterStats" to have any effect.
    string bpathSt = args[1];
    string outPathSt = args[2];
    string cardIdSt = args[3];
    string newTypeSt = args[4];

    var amSt = new AssetsManager();
    var bunSt = amSt.LoadBundleFile(bpathSt);
    var afileSt = amSt.LoadAssetsFileFromBundle(bunSt, 0);

    bool foundSt = false;
    foreach (var info in afileSt.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSt.GetBaseField(afileSt, info);
        if (bf["m_Name"].AsString != cardIdSt) continue;

        var cfgSt = bf["CardData"]["Effects"]["Array"].Children[0]["StatusEffectConfig"];
        string oldTypeSt = cfgSt["_type"].AsString;
        cfgSt["_type"].AsString = newTypeSt;
        Console.WriteLine($"{cardIdSt}: StatusEffectConfig._type {oldTypeSt} -> {newTypeSt}");

        info.SetNewData(bf);
        foundSt = true;
        break;
    }
    if (!foundSt) { Console.WriteLine($"WARNING: {cardIdSt} not found, not modified"); return; }

    bunSt.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSt.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSt)!);
    using (var writer = new AssetsFileWriter(outPathSt))
    {
        bunSt.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSt}. Move it over {bpathSt} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "setcardvalue")
{
    // args: setcardvalue <gamedatabasePath> <outputPath> <cardId> <newCostAmount|-> <newEffectAmount|->
    // Pushes a card-check review value change (recorded in
    // armello-old-oak-expansion-v9-delta.json) into the ACTUAL live card,
    // not just our own tracking data - added 2026-09-03 after a real gap:
    // changing a card's agreed value in the delta file does NOT touch the
    // live game at all, so functional-testing a just-changed value showed
    // the OLD number until this existed. "-" for either arg leaves that
    // field untouched. Auto-detects which effect field actually holds the
    // stat amount for THIS card's own effect shape (Instant vs
    // StatusEffect vs the Dawn-tick PeriodicStatChange Followers use) -
    // covers the two most common review-change shapes; a card whose value
    // change needs a field this doesn't know about still needs a manual
    // fix, same as any other card-modding-technique gap.
    string bpathCv = args[1];
    string outPathCv = args[2];
    string cardIdCv = args[3];
    string newCostStr = args[4];
    string newEffectStr = args[5];

    var amCv = new AssetsManager();
    var bunCv = amCv.LoadBundleFile(bpathCv);
    var afileCv = amCv.LoadAssetsFileFromBundle(bunCv, 0);

    bool foundCv = false;
    foreach (var info in afileCv.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCv.GetBaseField(afileCv, info);
        if (bf["m_Name"].AsString != cardIdCv) continue;

        var cdCv = bf["CardData"];
        if (newCostStr != "-")
        {
            int oldCost = cdCv["Cost"]["Value"].AsInt;
            cdCv["Cost"]["Value"].AsInt = int.Parse(newCostStr);
            Console.WriteLine($"{cardIdCv}: Cost.Value {oldCost} -> {newCostStr}");
        }
        if (newEffectStr != "-")
        {
            var effCv = cdCv["Effects"]["Array"].Children[0];
            string effTypeCv = effCv["_type"].AsString;
            if (effTypeCv == "Instant")
            {
                int old = effCv["InstantStatsChangeAmount"].AsInt;
                effCv["InstantStatsChangeAmount"].AsInt = int.Parse(newEffectStr);
                Console.WriteLine($"{cardIdCv}: InstantStatsChangeAmount {old} -> {newEffectStr}");
            }
            else
            {
                var statChangesCv = effCv["StatusEffectConfig"]["StatChanges"]["_list"]["Array"];
                var periodicCv = effCv["StatusEffectConfig"]["PeriodicStatChanges"]["_list"]["Array"];
                if (statChangesCv.Children.Count > 0)
                {
                    int old = statChangesCv.Children[0]["StatsAmount"].AsInt;
                    statChangesCv.Children[0]["StatsAmount"].AsInt = int.Parse(newEffectStr);
                    Console.WriteLine($"{cardIdCv}: StatChanges[0].StatsAmount {old} -> {newEffectStr}");
                }
                else if (periodicCv.Children.Count > 0)
                {
                    int old = periodicCv.Children[0]["StatsAmount"].AsInt;
                    periodicCv.Children[0]["StatsAmount"].AsInt = int.Parse(newEffectStr);
                    Console.WriteLine($"{cardIdCv}: PeriodicStatChanges[0].StatsAmount {old} -> {newEffectStr}");
                }
                else
                {
                    Console.WriteLine($"WARNING: {cardIdCv} effect type '{effTypeCv}' has no StatChanges/PeriodicStatChanges/Instant field this command knows how to set - not modified. Needs a manual fix.");
                }
            }
        }
        info.SetNewData(bf);
        foundCv = true;
        break;
    }
    if (!foundCv) { Console.WriteLine($"WARNING: {cardIdCv} not found, not modified"); return; }

    bunCv.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCv.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathCv)!);
    using (var writer = new AssetsFileWriter(outPathCv))
    {
        bunCv.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathCv}. Move it over {bpathCv} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "clearartistcredit")
{
    // args: clearartistcredit <bundlePath> <assetId> <outputPath>
    // Every WYL card built by cloning a real donor's field tree carries
    // over that donor's ArtistAssetId._id (a hashed reference into a
    // separate creator-credit registry elsewhere in gamedatabase.unity3d -
    // confirmed for WYL22/TRK11: both share _id=1315445058, which resolves
    // to a literal "Adam Duncan" record found by raw byte search). None of
    // the explicit field overrides in buildwyl22 (or any other build*
    // command) ever touched this field, so the donor's real-world artist
    // gets silently credited on our custom card. Fix: zero it out, matching
    // the same card's own AnimatorAssetId._id=0, which is already unset/no-op -
    // 0 is evidently this game's "no credit" convention, not a real hash.
    string bpathCa = args[1];
    string wantIdCa = args[2];
    string outPathCa = args[3];

    var amCa = new AssetsManager();
    var bunCa = amCa.LoadBundleFile(bpathCa);
    var afileCa = amCa.LoadAssetsFileFromBundle(bunCa, 0);

    bool foundCa = false;
    foreach (var info in afileCa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCa.GetBaseField(afileCa, info);
        if (bf["m_Name"].AsString != wantIdCa) continue;

        long oldId = bf["ArtistAssetId"]["_id"].AsLong;
        bf["ArtistAssetId"]["_id"].AsLong = 0;
        info.SetNewData(bf);
        foundCa = true;
        Console.WriteLine($"{wantIdCa}.ArtistAssetId._id: {oldId} -> 0");
        break;
    }
    if (!foundCa) { Console.WriteLine($"WARNING: {wantIdCa} not found, not modified"); return; }

    bunCa.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCa.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathCa)!);
    using (var writer = new AssetsFileWriter(outPathCa))
    {
        bunCa.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathCa}. Move it over {bpathCa} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "listartistassets")
{
    // args: listartistassets <bundlePath>
    // Read-only. Finds every ArtistAsset (LeagueOfGeeks.ArmelloUnity.ArtistAsset,
    // base LeagueOfGeeks.UnityCommon.GameDatabaseAsset) - identified by
    // having both a "Name" and "SignatureTextureName" field (ArtistAsset's
    // own declared fields per decompiled metadata) - the credit-registry
    // entries CardData.ArtistAssetId/AnimatorAssetId._id reference by
    // matching AssetId._id.
    string bpathLa = args[1];
    var amLa = new AssetsManager();
    var bunLa = amLa.LoadBundleFile(bpathLa);
    var afileLa = amLa.LoadAssetsFileFromBundle(bunLa, 0);
    foreach (var info in afileLa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amLa.GetBaseField(afileLa, info);
        if (bf.IsDummy) continue;
        // Confirmed 2026-09-02: AssetId._id access used to sit in the SAME
        // try block as Name/SignatureTextureName, so if this particular
        // class doesn't expose a field named exactly "AssetId" (it
        // doesn't - real matching happens via the hash of m_Name, per
        // addartistcredit's own comment, not a stored self-ID field), the
        // whole match got silently discarded even after Name and
        // SignatureTextureName were already found successfully. Confirmed
        // via raw grep that "SignatureTextureName", "TheWyldBunch", and
        // "Simon Boxer" all genuinely exist in the live file, while this
        // command printed zero rows - this was why. Now isolated so a
        // missing AssetId field can't hide a real match.
        AssetTypeValueField? nameF = null, sigF = null;
        try
        {
            nameF = bf["Name"];
            sigF = bf["SignatureTextureName"];
        }
        catch (DummyFieldAccessException) { continue; }
        if (nameF == null || sigF == null || nameF.IsDummy || sigF.IsDummy) continue;
        string assetIdStr = "?";
        try { var a = bf["AssetId"]["_id"]; if (!a.IsDummy) assetIdStr = a.AsString; } catch (DummyFieldAccessException) { }
        Console.WriteLine($"PathId={info.PathId} m_Name={bf["m_Name"].AsString} Name={nameF.AsString} SignatureTextureName={sigF.AsString} AssetId._id={assetIdStr}");
    }
    return;
}

if (args.Length > 0 && args[0] == "findownerraw")
{
    // args: findownerraw <assetsFilePath> <byteOffset>
    // Read-only. Maps a raw file byte offset (e.g. found via a plain
    // string search for readable text embedded in a custom-script object
    // resources.assets can't parse field-by-field) to the AssetInfo that
    // owns it, by checking which object's [ByteOffset, ByteOffset+ByteSize)
    // range contains it.
    string bpathFo = args[1];
    long wantOffsetFo = long.Parse(args[2]);
    var amFo = new AssetsManager();
    amFo.LoadClassPackage(ToolPaths.ClassPackage);
    var afileFo = amFo.LoadAssetsFile(bpathFo, true);
    amFo.LoadClassDatabaseFromPackage(afileFo.file.Metadata.UnityVersion);
    foreach (var info in afileFo.file.AssetInfos)
    {
        long abs = info.GetAbsoluteByteOffset(afileFo.file);
        if (wantOffsetFo >= abs && wantOffsetFo < abs + info.ByteSize)
        {
            var typeNameFo = Enum.IsDefined(typeof(AssetClassID), info.TypeId) ? ((AssetClassID)info.TypeId).ToString() : info.TypeId.ToString();
            Console.WriteLine($"Owner: PathId={info.PathId} Type={typeNameFo} ByteOffset={abs} ByteSize={info.ByteSize} (offset {wantOffsetFo - abs} into object)");
            return;
        }
    }
    Console.WriteLine("No owning object found for that offset.");
    return;
}

if (args.Length > 0 && args[0] == "dumppathidbundle")
{
    // args: dumppathidbundle <bundlePath> <pathId> [fieldPath]
    // Read-only. Same as dumppathidraw but for a .unity3d AssetBundle file
    // (loaded via LoadBundleFile, not LoadAssetsFile) - for objects whose
    // PathId is known (e.g. from inspectbundle's container listing) but
    // whose m_Name is blank, so dumptree's by-name lookup can't find them.
    string bpathDb = args[1];
    long wantPathIdDb = long.Parse(args[2]);
    string? fieldPathDb = args.Length > 3 ? args[3] : null;

    var amDb = new AssetsManager();
    var bunDb = amDb.LoadBundleFile(bpathDb);
    var afileDb = amDb.LoadAssetsFileFromBundle(bunDb, 0);

    void DumpLeafDb(AssetTypeValueField f, string path)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            Console.WriteLine($"  {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            DumpLeafDb(child, string.IsNullOrEmpty(path) ? child.FieldName : $"{path}.{child.FieldName}");
        }
    }

    foreach (var info in afileDb.file.AssetInfos)
    {
        if (info.PathId != wantPathIdDb) continue;
        var typeNameDb = Enum.IsDefined(typeof(AssetClassID), info.TypeId) ? ((AssetClassID)info.TypeId).ToString() : info.TypeId.ToString();
        Console.WriteLine($"PathId={info.PathId} Type={typeNameDb}");
        var bfDb = amDb.GetBaseField(afileDb, info);
        if (bfDb.IsDummy) { Console.WriteLine("  [dummy - could not resolve fields]"); return; }
        var targetDb = fieldPathDb == null ? bfDb : bfDb[fieldPathDb];
        DumpLeafDb(targetDb, fieldPathDb ?? "");
        return;
    }
    Console.WriteLine($"PathId {wantPathIdDb} not found.");
    return;
}

if (args.Length > 0 && args[0] == "scanartistids")
{
    // args: scanartistids <bundlePath>
    // Read-only diagnostic: tallies every distinct ArtistAssetId._id value
    // actually referenced by real cards, to confirm which computed hashes
    // are genuinely matched by real content (vs never-referenced/no-op ids
    // like 0, which may just fall through to a UI prefab's own baked
    // default label text rather than a real GameDatabaseManager match).
    string bpathSa = args[1];
    var amSa = new AssetsManager();
    var bunSa = amSa.LoadBundleFile(bpathSa);
    var afileSa = amSa.LoadAssetsFileFromBundle(bunSa, 0);
    var counts = new Dictionary<long, List<string>>();
    foreach (var info in afileSa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSa.GetBaseField(afileSa, info);
        if (bf.IsDummy) continue;
        AssetTypeValueField? idF = null;
        try { idF = bf["ArtistAssetId"]["_id"]; } catch (DummyFieldAccessException) { }
        if (idF == null || idF.IsDummy) continue;
        long id = idF.AsLong;
        string nm = bf["m_Name"].AsString;
        if (!counts.TryGetValue(id, out var list)) { list = new List<string>(); counts[id] = list; }
        list.Add(nm);
    }
    foreach (var kv in counts.OrderByDescending(kv => kv.Value.Count))
    {
        Console.WriteLine($"_id={kv.Key} count={kv.Value.Count} cards=[{string.Join(",", kv.Value.Take(10))}]");
    }
    return;
}

if (args.Length > 0 && args[0] == "addartistcredit")
{
    // args: addartistcredit <bundlePath> <donorArtistPathId> <internalId> <displayName> <slug> <outputPath>
    // Registers a brand new ArtistAsset (real, permanent creator-credit
    // entry - see 'assets/resourcebundles/gamedatabase/artists/*.asset' in
    // inspectbundle's container listing for the real roster this joins:
    // AdamDuncan, DouglasHolgate, ArmelloArtTeam, etc). Every WYL card
    // built by cloning a real donor silently carries over that donor's
    // ArtistAssetId._id (a hash of the credited artist's identifier
    // string, verified via GameDatabaseAssetId.GenerateHashCode: classic
    // Java-style polynomial hash, h = 31*h + c per char, Int32 overflow -
    // confirmed bit-exact against "AdamDuncan" -> 1315445058, the value
    // every WYL card originally carried from its donor). Setting
    // ArtistAssetId._id to 0 does NOT hide the credit - 0 doesn't match
    // any real registered artist, so GetArtistAsset returns null and the
    // ArtistInfoToolTip prefab's own baked-in default label text
    // ("Armello Art Team") shows instead, unchanged - confirmed via
    // scanartistids (only WYL22 ever had _id=0; the real "Armello Art
    // Team" roster entry has its own real hash, 1921771482, referenced by
    // one real base-game card). This command clones a real donor
    // ArtistAsset's structure, sets its own new identity (m_Name is what
    // GenerateHashCode is computed from at runtime - the caller must
    // supply internalId as EXACTLY the string whose hash was precomputed
    // for the matching setartistcredit call), and registers it in the
    // AssetBundle's own m_Container (same registration path as every
    // other object in this bundle file - a real .unity3d AssetBundle has
    // full type-tree info, unlike raw resources.assets, so the ordinary
    // Clone()+SetNewData(field) pattern used everywhere else in this file
    // is safe here, no byte-splice needed).
    string bpathAc = args[1];
    long donorPathIdAc = long.Parse(args[2]);
    string internalIdAc = args[3];
    string displayNameAc = args[4];
    string slugAc = args[5];
    string outPathAc = args[6];

    var amAc = new AssetsManager();
    var bunAc = amAc.LoadBundleFile(bpathAc);
    var afileAc = amAc.LoadAssetsFileFromBundle(bunAc, 0);

    AssetFileInfo? bundleInfoAc = null;
    AssetFileInfo? donorInfoAc = null;
    foreach (var info in afileAc.file.AssetInfos)
    {
        if (info.TypeId == (int)AssetClassID.AssetBundle) { bundleInfoAc = info; }
        if (info.PathId == donorPathIdAc) { donorInfoAc = info; }
    }
    if (donorInfoAc == null) { Console.WriteLine($"Donor PathId={donorPathIdAc} not found."); return; }

    var bundleFieldAc = amAc.GetBaseField(afileAc, bundleInfoAc!);
    var containerArrayAc = bundleFieldAc["m_Container"]["Array"];

    AssetTypeValueField? donorEntryAc = null;
    foreach (var e in containerArrayAc.Children)
    {
        if (e["second"]["asset"]["m_PathID"].AsLong == donorPathIdAc) { donorEntryAc = e; break; }
    }
    if (donorEntryAc == null) { Console.WriteLine($"No m_Container entry for donor PathId={donorPathIdAc}."); return; }

    var existingIdsAc = new HashSet<long>();
    foreach (var info in afileAc.file.AssetInfos) existingIdsAc.Add(info.PathId);
    var rngAc = new Random();
    long newIdAc;
    do { newIdAc = (long)(uint)rngAc.Next() << 32 | (uint)rngAc.Next(); } while (existingIdsAc.Contains(newIdAc) || newIdAc <= 0);

    var donorFieldAc = amAc.GetBaseField(afileAc, donorInfoAc);
    var newFieldAc = donorFieldAc.Clone();
    newFieldAc["m_Name"].AsString = internalIdAc;
    newFieldAc["Name"].AsString = displayNameAc;
    newFieldAc["SignatureTextureName"].AsString = slugAc;

    var newInfoAc = AssetFileInfo.Create(afileAc.file, newIdAc, donorInfoAc.TypeId, donorInfoAc.ScriptTypeIndex, null, false);
    newInfoAc.TypeIdOrIndex = donorInfoAc.TypeIdOrIndex;
    newInfoAc.SetNewData(newFieldAc);
    afileAc.file.Metadata.AddAssetInfo(newInfoAc);

    var newEntryAc = donorEntryAc.Clone();
    newEntryAc["first"].AsString = $"assets/resourcebundles/gamedatabase/artists/{internalIdAc.ToLowerInvariant()}.asset";
    newEntryAc["second"]["asset"]["m_PathID"].AsLong = newIdAc;
    containerArrayAc.Children.Add(newEntryAc);

    Console.WriteLine($"Registered ArtistAsset '{internalIdAc}' (Name='{displayNameAc}') - PathId={newIdAc}, donor PathId={donorPathIdAc}");

    bundleInfoAc!.SetNewData(bundleFieldAc);
    bunAc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileAc.file);
    string tmpPathAc = outPathAc;
    Directory.CreateDirectory(Path.GetDirectoryName(tmpPathAc)!);
    using (var writer = new AssetsFileWriter(tmpPathAc))
    {
        bunAc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {tmpPathAc}");
    return;
}

if (args.Length > 0 && args[0] == "setartistcredit")
{
    // args: setartistcredit <bundlePath> <cardAssetId> <newId> <outputPath>
    string bpathSc = args[1];
    string wantIdSc = args[2];
    long newIdSc = long.Parse(args[3]);
    string outPathSc = args[4];

    var amSc = new AssetsManager();
    var bunSc = amSc.LoadBundleFile(bpathSc);
    var afileSc = amSc.LoadAssetsFileFromBundle(bunSc, 0);

    bool foundSc = false;
    foreach (var info in afileSc.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSc.GetBaseField(afileSc, info);
        if (bf["m_Name"].AsString != wantIdSc) continue;

        long oldId = bf["ArtistAssetId"]["_id"].AsLong;
        bf["ArtistAssetId"]["_id"].AsLong = newIdSc;
        info.SetNewData(bf);
        foundSc = true;
        Console.WriteLine($"{wantIdSc}.ArtistAssetId._id: {oldId} -> {newIdSc}");
        break;
    }
    if (!foundSc) { Console.WriteLine($"WARNING: {wantIdSc} not found, not modified"); return; }

    bunSc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileSc.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathSc)!);
    using (var writer = new AssetsFileWriter(outPathSc))
    {
        bunSc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathSc}");
    return;
}

if (args.Length > 0 && args[0] == "fixcabname")
{
    // args: fixcabname <bundlePath> <newInternalName> <outputPath>
    // Renames every AssetBundleDirectoryInfo.Name entry inside a .unity3d
    // bundle (the "CAB-xxxxxxxx..." internal archive-entry identifier,
    // embedded by Unity's bundle builder at build time - NOT the same
    // thing as the m_Container path strings or any PathId). All WYL-series
    // art bundles (WYL01-12, WYL22, MOC001) share the exact same CAB- hash
    // because they all trace back to the same original donor/clone
    // lineage - confirmed via raw byte search. This was investigated once
    // before (see project-armello-resourcebundle-fix memory) and ruled
    // out as the direct cause, because at the time every bundle's raw
    // texture content was checked and none of them contained the wrong
    // (helm) art - but that was before real per-card animated art existed
    // in each file. Now that the files genuinely differ, live symptom
    // (Dawnpetal Salve's big card-preview panel showing Whispered Blame's
    // art, right after Whispered Blame's own art displayed correctly
    // earlier in the same session, despite LookupResourceBundle correctly
    // finding='True' for both and the deployed WYL01 file itself
    // containing the correct pink-flower texture when extracted directly)
    // matches EXACTLY what a same-CAB-hash bundle-cache collision inside
    // Unity's own AssetBundle loader would look like: Unity's runtime
    // AssetBundle system dedupes/caches loaded bundles by this internal
    // content-identity string, not by file path - so once one bundle with
    // a given CAB- hash is loaded, every subsequent LoadFromFile call for
    // a DIFFERENT file sharing that same internal hash silently returns
    // the already-cached (first-loaded) bundle instead of reading the new
    // file's actual content. Giving each card's bundle a distinct internal
    // name should make Unity treat them as genuinely separate bundles.
    string bpathFc = args[1];
    string newNameFc = args[2];
    string outPathFc = args[3];

    var amFc = new AssetsManager();
    var bunFc = amFc.LoadBundleFile(bpathFc);
    var afileFc = amFc.LoadAssetsFileFromBundle(bunFc, 0);

    var dirInfos = bunFc.file.BlockAndDirInfo.DirectoryInfos;
    for (int i = 0; i < dirInfos.Count; i++)
    {
        string oldName = dirInfos[i].Name;
        dirInfos[i].Name = i == 0 ? newNameFc : $"{newNameFc}.resS";
        Console.WriteLine($"DirectoryInfos[{i}].Name: '{oldName}' -> '{dirInfos[i].Name}'");
    }

    // Must re-apply the SerializedFile data after renaming, or
    // AssetBundleFile.Write will fall back to stale/no replacer data for
    // that entry.
    bunFc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileFc.file);

    Directory.CreateDirectory(Path.GetDirectoryName(outPathFc)!);
    using (var writer = new AssetsFileWriter(outPathFc))
    {
        bunFc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathFc}");
    return;
}

if (args.Length > 0 && args[0] == "findbyeffecttype")
{
    // args: findbyeffecttype <bundlePath> <effectTypeSubstring>
    // Read-only search: scans every real card's Effects[]._type for a
    // substring match, printing the full effect encoding for each hit -
    // used to find a real donor card using a specific CardEffectType
    // (e.g. "GrantTemporaryCard") so a new card can clone a proven real
    // encoding instead of guessing field values blind.
    string bpathFb = args[1];
    string wantSubstr = args[2];
    var amFb = new AssetsManager();
    var bunFb = amFb.LoadBundleFile(bpathFb);
    var afileFb = amFb.LoadAssetsFileFromBundle(bunFb, 0);
    foreach (var info in afileFb.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amFb.GetBaseField(afileFb, info);
        if (bf.IsDummy) continue;
        var cd = bf["CardData"];
        if (cd.IsDummy) continue;
        var effArr = cd["Effects"]["Array"];
        if (effArr.IsDummy) continue;
        foreach (var eff in effArr.Children)
        {
            string t = eff["_type"].AsString;
            if (!t.Contains(wantSubstr, StringComparison.OrdinalIgnoreCase)) continue;
            Console.WriteLine($"{bf["m_Name"].AsString} ({cd["DebugName"].AsString}): _type={t} GrantedCardCount={eff["GrantedCardCount"].AsInt} GrantedCardCategory={eff["GrantedCardCategory"].AsInt} CardsToLose={eff["CardsToLose"].AsInt}");
        }
    }
    return;
}

if (args.Length > 0 && args[0] == "clearanimatorcredits")
{
    // args: clearanimatorcredits <bundlePath> <outputPath> <cardId1> [cardId2 ...]
    // Several WYL cards inherited a nonzero AnimatorAssetId._id from their
    // real donor card (separate from ArtistAssetId, same leaked-donor-credit
    // shape) - this produces a SECOND "Animation: <real donor>" credit box
    // in the in-game tooltip alongside the real "Art:" box (confirmed live
    // on WYL24 previously, found systemically across 15 cards via
    // scanvalue/dumptree 2026-11-29). Zeroing AnimatorAssetId._id matches
    // the already-correct state of the other 30 cards (0 = no second
    // credit box shown, same convention as ArtistAssetId._id=0).
    string bpathCac = args[1];
    string outPathCac = args[2];
    var idsCac = args.Skip(3).ToHashSet();

    var amCac = new AssetsManager();
    var bunCac = amCac.LoadBundleFile(bpathCac);
    var afileCac = amCac.LoadAssetsFileFromBundle(bunCac, 0);

    var foundCac = new HashSet<string>();
    foreach (var info in afileCac.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amCac.GetBaseField(afileCac, info);
        var nm = bf["m_Name"];
        if (nm.IsDummy || !idsCac.Contains(nm.AsString)) continue;

        long oldId = bf["AnimatorAssetId"]["_id"].AsLong;
        bf["AnimatorAssetId"]["_id"].AsLong = 0;
        info.SetNewData(bf);
        foundCac.Add(nm.AsString);
        Console.WriteLine($"{nm.AsString}: AnimatorAssetId._id {oldId} -> 0");
    }
    foreach (var missing in idsCac.Except(foundCac))
        Console.WriteLine($"WARNING: {missing} not found, not modified");

    bunCac.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileCac.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathCac)!);
    using (var writer = new AssetsFileWriter(outPathCac))
    {
        bunCac.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathCac}. Move it over {bpathCac} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "renameartistcredit")
{
    // args: renameartistcredit <bundlePath> <pathId> <newName> <outputPath>
    // In-place edit of an already-registered ArtistAsset's own display
    // "Name" field (NOT which card points at it - see setartistcredit for
    // that) - built 2026-11-29 to rename "The Wyld Bunch" -> "Bearly
    // Studios" in one place, updating every card that shares this one
    // ArtistAssetId._id at once.
    string bpathRc = args[1];
    long pathIdRc = long.Parse(args[2]);
    string newNameRc = args[3];
    string outPathRc = args[4];

    var amRc = new AssetsManager();
    var bunRc = amRc.LoadBundleFile(bpathRc);
    var afileRc = amRc.LoadAssetsFileFromBundle(bunRc, 0);

    bool foundRc = false;
    foreach (var info in afileRc.file.AssetInfos)
    {
        if (info.PathId != pathIdRc) continue;
        var bf = amRc.GetBaseField(afileRc, info);
        string oldName = bf["Name"].AsString;
        bf["Name"].AsString = newNameRc;
        info.SetNewData(bf);
        foundRc = true;
        Console.WriteLine($"PathId={pathIdRc}: Name '{oldName}' -> '{newNameRc}'");
        break;
    }
    if (!foundRc) { Console.WriteLine($"WARNING: PathId={pathIdRc} not found, not modified"); return; }

    bunRc.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afileRc.file);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRc)!);
    using (var writer = new AssetsFileWriter(outPathRc))
    {
        bunRc.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathRc}. Move it over {bpathRc} after this process exits.");
    return;
}

if (args.Length > 0 && args[0] == "scanvalue")
{
    // args: scanvalue <bundlePath> <valueSubstring>
    // Read-only. Like scananyasset, but matches on the leaf VALUE
    // (case-insensitive substring), not the field name - built 2026-11-29
    // to locate wherever a known display string (e.g. an artist credit's
    // "Name" field) actually lives, when the field's own name/path isn't
    // known in advance.
    string bpathSv = args[1];
    string wantValueSv = args[2];
    var amSv = new AssetsManager();
    var bunSv = amSv.LoadBundleFile(bpathSv);
    var afileSv = amSv.LoadAssetsFileFromBundle(bunSv, 0);

    void ScanLeafSv(AssetTypeValueField f, string path, string assetName, long pathId)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            string s;
            try { s = f.AsString; } catch { return; }
            if (!string.IsNullOrEmpty(s) && s.Contains(wantValueSv, StringComparison.OrdinalIgnoreCase))
                Console.WriteLine($"{assetName} (PathId={pathId}): {path} = {s}");
            return;
        }
        foreach (var child in f.Children)
        {
            var name = child.FieldName;
            ScanLeafSv(child, string.IsNullOrEmpty(path) ? name : $"{path}.{name}", assetName, pathId);
        }
    }

    foreach (var info in afileSv.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSv.GetBaseField(afileSv, info);
        if (bf.IsDummy) continue;
        string assetName = bf["m_Name"].AsString;
        ScanLeafSv(bf, "", assetName, info.PathId);
    }
    return;
}

if (args.Length > 0 && args[0] == "scananyasset")
{
    // args: scananyasset <bundlePath> <fieldNameSubstring>
    // Read-only. Like scanfield, but scans EVERY MonoBehaviour's full
    // field tree (not just card-shaped ones under CardData.Effects[]) -
    // used to find config-level singletons like GameConfig
    // (InfectedRot/CorruptedRot thresholds) rather than per-card data.
    string bpathSaa = args[1];
    string wantNameSaa = args[2];
    var amSaa = new AssetsManager();
    var bunSaa = amSaa.LoadBundleFile(bpathSaa);
    var afileSaa = amSaa.LoadAssetsFileFromBundle(bunSaa, 0);

    void ScanLeafSaa(AssetTypeValueField f, string path, string assetName)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            if (path.Contains(wantNameSaa, StringComparison.OrdinalIgnoreCase))
                Console.WriteLine($"{assetName}: {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            var name = child.FieldName;
            ScanLeafSaa(child, string.IsNullOrEmpty(path) ? name : $"{path}.{name}", assetName);
        }
    }

    foreach (var info in afileSaa.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSaa.GetBaseField(afileSaa, info);
        if (bf.IsDummy) continue;
        string assetName = bf["m_Name"].AsString;
        ScanLeafSaa(bf, "", assetName);
    }
    return;
}

if (args.Length > 0 && args[0] == "scanfield")
{
    // args: scanfield <bundlePath> <fieldNameSubstring>
    // Read-only. Recursively scans EVERY card's CardData.Effects[] for any
    // leaf field whose NAME contains the given substring, printing every
    // card that has one along with its value - used to find the exact
    // real field name for a sub-type we only know from decompile/dumpenum
    // (e.g. EndTurnAdjacentOpponentEffectType), and whether any REAL
    // shipped card (not just our own WYL clones) actually uses it with a
    // non-default value, before trusting it to work like a real proven
    // mechanic.
    string bpathSf = args[1];
    string wantNameSf = args[2];
    var amSf = new AssetsManager();
    var bunSf = amSf.LoadBundleFile(bpathSf);
    var afileSf = amSf.LoadAssetsFileFromBundle(bunSf, 0);

    void ScanLeaf(AssetTypeValueField f, string path, string cardId, string debugName)
    {
        if (f.Children == null || f.Children.Count == 0)
        {
            if (path.Contains(wantNameSf, StringComparison.OrdinalIgnoreCase))
                Console.WriteLine($"{cardId} ({debugName}): {path} = {f.AsString}");
            return;
        }
        foreach (var child in f.Children)
        {
            var name = child.FieldName;
            ScanLeaf(child, string.IsNullOrEmpty(path) ? name : $"{path}.{name}", cardId, debugName);
        }
    }

    foreach (var info in afileSf.file.AssetInfos)
    {
        if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
        var bf = amSf.GetBaseField(afileSf, info);
        if (bf.IsDummy) continue;
        var cd = bf["CardData"];
        if (cd.IsDummy) continue;
        var effArr = cd["Effects"]["Array"];
        if (effArr.IsDummy) continue;
        string cardId = bf["m_Name"].AsString;
        string debugName = cd["DebugName"].AsString;
        foreach (var eff in effArr.Children)
        {
            ScanLeaf(eff, "Effects[]", cardId, debugName);
        }
    }
    return;
}

if (args.Length > 0 && args[0] == "buildoldoakcards")
{
    // args: buildoldoakcards <gamedatabasePath> <outputPath>
    OldOakBatch.BuildCardData(args[1], args[2]);
    return;
}

if (args.Length > 0 && args[0] == "buildoldoakcards2")
{
    // args: buildoldoakcards2 <gamedatabasePath> <outputPath>
    // Second batch (OldOakBatch2.cs) - the 20 cards from the 45-card spec
    // that were never built into the live game, wired up 2026-09-02.
    OldOakBatch2.BuildCardData(args[1], args[2]);
    return;
}

if (args.Length > 0 && args[0] == "addoldoakloc2")
{
    // args: addoldoakloc2 <resourcesAssetsPath> <outputPath>
    // Same overwrite-everything policy as addoldoakloc's own batch -
    // these keys (CARD_WYL26_NAME etc.) are fresh sequential slots, not
    // expected to collide with anything live, but overwriting is harmless
    // even if they do (same reasoning as batch 1's own comment above).
    var locEntries2 = OldOakBatch2.LocEntries();
    RenameCard.AppendLocEntries(args[1], args[2], locEntries2, new HashSet<string>(locEntries2.Keys));
    return;
}

if (args.Length > 0 && args[0] == "addoldoakloc")
{
    // args: addoldoakloc <resourcesAssetsPath> <outputPath>
    // WYL13-WYL21/23/24's loc keys turned out to already exist in the live
    // string table - stale leftovers from an earlier, unrelated 24-card
    // design pass (real text like "Bramble Mail", "Wyldstone Cache" - not
    // our current cards). Verified zero references anywhere in the live
    // gamedatabase.unity3d before overwriting (grep byte search, all
    // zero), so forcing all of this batch's keys through as overwrites is
    // safe - nothing live depended on the stale values.
    var locEntries = OldOakBatch.LocEntries();
    RenameCard.AppendLocEntries(args[1], args[2], locEntries, new HashSet<string>(locEntries.Keys));
    return;
}

if (args.Length > 0 && args[0] == "addatlasresourcebundlebatch")
{
    // args: addatlasresourcebundlebatch <resourcesAssetsPath> <donorName> <outputPath> <newName1> [newName2 ...]
    // Batch form of addatlasresourcebundle - registers many standalone
    // ResourceBundle MonoBehaviours (one per newName) in a single file
    // write, using the same byte-splice technique (see
    // project-armello-resourcebundle-fix memory: field-tree Clone() alone
    // silently truncates this object's opaque custom-script fields).
    string bpathAb = args[1];
    string donorNameAb = args[2];
    string outPathAb = args[3];
    var newNamesAb = args.Skip(4).ToList();

    var amAb = new AssetsManager();
    amAb.LoadClassPackage(ToolPaths.ClassPackage);
    var afileAb = amAb.LoadAssetsFile(bpathAb, true);
    amAb.LoadClassDatabaseFromPackage(afileAb.file.Metadata.UnityVersion);

    AssetFileInfo? donorInfoAb = null;
    AssetTypeValueField? donorFieldAb = null;
    // One pass over every asset: find the donor AND remember every existing name, so the
    // per-card "already registered?" check below is a set lookup instead of re-reading
    // the whole file once per card (that was ~46 full passes and several minutes).
    var existingNamesAb = new HashSet<string>();
    foreach (var info in afileAb.file.AssetInfos)
    {
        var bf = amAb.GetBaseField(afileAb, info);
        if (bf.IsDummy) continue;
        var nameField = bf["m_Name"];
        if (nameField.IsDummy) continue;
        string nmAb = nameField.AsString;
        existingNamesAb.Add(nmAb);
        if (donorInfoAb == null && nmAb == donorNameAb) { donorInfoAb = info; donorFieldAb = bf; }
    }
    if (donorInfoAb == null) { Console.WriteLine($"Donor '{donorNameAb}' not found."); return; }

    long donorAbsOffsetAb = donorInfoAb.GetAbsoluteByteOffset(afileAb.file);
    afileAb.file.Reader.Position = donorAbsOffsetAb;
    byte[] donorRawAb = afileAb.file.Reader.ReadBytes((int)donorInfoAb.ByteSize);
    byte[] donorKnownPrefixAb = donorFieldAb!.WriteToByteArray(false);
    if (donorKnownPrefixAb.Length > donorRawAb.Length ||
        !donorRawAb.AsSpan(0, donorKnownPrefixAb.Length).SequenceEqual(donorKnownPrefixAb))
    {
        Console.WriteLine("ERROR: known-fields prefix does not match donor's raw bytes - refusing to guess.");
        return;
    }
    byte[] customTailAb = donorRawAb.AsSpan(donorKnownPrefixAb.Length).ToArray();

    var existingIdsAb = new HashSet<long>();
    foreach (var info in afileAb.file.AssetInfos) existingIdsAb.Add(info.PathId);
    long nextIdAb = 970000000001;
    long NextIdAb() { while (existingIdsAb.Contains(nextIdAb)) nextIdAb++; long id = nextIdAb++; existingIdsAb.Add(id); return id; }

    foreach (var newNameAb in newNamesAb)
    {
        if (existingNamesAb.Contains(newNameAb)) { Console.WriteLine($"'{newNameAb}' already registered - skipping."); continue; }
        existingNamesAb.Add(newNameAb);

        long newIdAb = NextIdAb();
        var newFieldAb = donorFieldAb.Clone();
        newFieldAb["m_Name"].AsString = newNameAb;
        byte[] newKnownPrefixAb = newFieldAb.WriteToByteArray(false);
        byte[] newObjectBytesAb = new byte[newKnownPrefixAb.Length + customTailAb.Length];
        Buffer.BlockCopy(newKnownPrefixAb, 0, newObjectBytesAb, 0, newKnownPrefixAb.Length);
        Buffer.BlockCopy(customTailAb, 0, newObjectBytesAb, newKnownPrefixAb.Length, customTailAb.Length);

        AssetFileInfo infoAb = new AssetFileInfo();
        infoAb.PathId = newIdAb;
        infoAb.TypeId = donorInfoAb.TypeId;
        infoAb.ScriptTypeIndex = donorInfoAb.ScriptTypeIndex;
        infoAb.TypeIdOrIndex = donorInfoAb.TypeIdOrIndex;
        infoAb.OldTypeId = donorInfoAb.OldTypeId;
        infoAb.Stripped = donorInfoAb.Stripped;
        infoAb.SetNewData(newObjectBytesAb);
        afileAb.file.Metadata.AddAssetInfo(infoAb);
        Console.WriteLine($"Registered '{newNameAb}' - PathId={newIdAb}, {newObjectBytesAb.Length} bytes");
    }

    Directory.CreateDirectory(Path.GetDirectoryName(outPathAb)!);
    using (var writer = new AssetsFileWriter(outPathAb))
    {
        afileAb.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathAb}");
    return;
}

if (args.Length > 0 && args[0] == "addresourcemanagerentrybatch")
{
    // args: addresourcemanagerentrybatch <globalgamemanagersPath> <donorContainerPath> <outputPath> <newPath1>=<pathId1> [newPath2>=<pathId2> ...]
    string ggmPathRb = args[1];
    string donorPathRb = args[2];
    string outPathRb = args[3];
    var pairsRb = args.Skip(4).Select(a => { var parts = a.Split('='); return (path: parts[0], pathId: long.Parse(parts[1])); }).ToList();

    var amRb = new AssetsManager();
    amRb.LoadClassPackage(ToolPaths.ClassPackage);
    var afileRb = amRb.LoadAssetsFile(ggmPathRb, true);
    amRb.LoadClassDatabaseFromPackage(afileRb.file.Metadata.UnityVersion);

    AssetFileInfo? rmInfoRb = null;
    foreach (var info in afileRb.file.AssetInfos) { if (info.PathId == 13) { rmInfoRb = info; break; } }
    if (rmInfoRb == null) { Console.WriteLine("ResourceManager (PathId=13) not found."); return; }

    var rmFieldRb = amRb.GetBaseField(afileRb, rmInfoRb);
    var containerArrayRb = rmFieldRb["m_Container"]["Array"];

    AssetTypeValueField? donorEntryRb = null;
    foreach (var e in containerArrayRb.Children) { if (e["first"].AsString == donorPathRb) { donorEntryRb = e; break; } }
    if (donorEntryRb == null) { Console.WriteLine($"Donor container path '{donorPathRb}' not found."); return; }

    foreach (var (newPathStrRb, newTargetPathIdRb) in pairsRb)
    {
        bool already = false;
        foreach (var e in containerArrayRb.Children) { if (e["first"].AsString == newPathStrRb) { already = true; break; } }
        if (already) { Console.WriteLine($"'{newPathStrRb}' already registered - skipping."); continue; }

        var newEntryRb = donorEntryRb.Clone();
        newEntryRb["first"].AsString = newPathStrRb;
        newEntryRb["second"]["m_PathID"].AsLong = newTargetPathIdRb;
        containerArrayRb.Children.Add(newEntryRb);
        Console.WriteLine($"Registered container entry '{newPathStrRb}' -> m_PathID={newTargetPathIdRb}");
    }

    rmInfoRb.SetNewData(rmFieldRb);
    Directory.CreateDirectory(Path.GetDirectoryName(outPathRb)!);
    using (var writer = new AssetsFileWriter(outPathRb))
    {
        afileRb.file.Write(writer);
    }
    Console.WriteLine($"Wrote {outPathRb}");
    return;
}

Console.WriteLine("ArmelloModTool ready.");

if (args.Length > 0 && args[0] == "inspectcreateapi")
{
    var t = typeof(AssetFileInfo);
    foreach (var m in t.GetMethods())
    {
        if (m.Name != "Create") continue;
        Console.WriteLine(m);
        foreach (var p in m.GetParameters())
            Console.WriteLine($"  {p.ParameterType} {p.Name}" + (p.HasDefaultValue ? $" = {p.DefaultValue}" : ""));
    }
    return;
}

if (args.Length > 0 && args[0] == "inspectil2cppinject")
{
    var coreDir = ToolPaths.GameDir + @"\BepInEx\core";
    var interopDir = ToolPaths.GameDir + @"\BepInEx\interop";
    AppDomain.CurrentDomain.AssemblyResolve += (sender, resolveArgs) => {
        var name = new System.Reflection.AssemblyName(resolveArgs.Name).Name + ".dll";
        foreach (var dir in new[] { coreDir, interopDir }) {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
        }
        return null;
    };
    var asmPath = Path.Combine(coreDir, "Il2CppInterop.Runtime.dll");
    var asm = System.Reflection.Assembly.LoadFrom(asmPath);
    foreach (var t in asm.GetTypes())
    {
        if (t.Name != "ClassInjector") continue;
        Console.WriteLine(t.FullName);
        foreach (var m in t.GetMethods())
        {
            if (!m.Name.Contains("Register")) continue;
            Console.WriteLine("  " + m);
        }
    }
    return;
}

if (args.Length > 2 && args[0] == "listmethods")
{
    // args: listmethods <TypeName> <substring[|substring...]>
    // Read-only. Lists public methods of an engine type (from the BepInEx interop
    // DLLs) whose name contains any substring - for finding the real API to call.
    var coreDirLm = ToolPaths.GameDir + @"\BepInEx\core";
    var interopDirLm = ToolPaths.GameDir + @"\BepInEx\interop";
    AppDomain.CurrentDomain.AssemblyResolve += (sender, resolveArgs) => {
        var name = new System.Reflection.AssemblyName(resolveArgs.Name).Name + ".dll";
        foreach (var dir in new[] { coreDirLm, interopDirLm }) {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
        }
        return null;
    };
    var asmLm = System.Reflection.Assembly.LoadFrom(Path.Combine(interopDirLm, "Assembly-CSharp.dll"));
    var wantLm = args[2].Split('|');
    foreach (var t in asmLm.GetTypes())
    {
        if (t.Name != args[1]) continue;
        Console.WriteLine(t.FullName + " : " + t.BaseType?.Name);
        foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            if (wantLm.Any(w => m.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
                Console.WriteLine($"  {m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
    }
    return;
}

if (args.Length > 0 && args[0] == "dumpenum")
{
    // args: dumpenum <TypeName substring> - reflects Assembly-CSharp.dll's
    // interop DLL (Il2CppInterop regenerates real managed types, enum
    // members included, from IL2CPP metadata - same technique already used
    // for CreatureStatsType/CardCostType). Prints every enum type whose
    // name contains the given substring, name=value per member - for
    // recovering a real field's enum mapping (e.g. TileType) instead of
    // guessing from a handful of known cards.
    var coreDirDe = ToolPaths.GameDir + @"\BepInEx\core";
    var interopDirDe = ToolPaths.GameDir + @"\BepInEx\interop";
    AppDomain.CurrentDomain.AssemblyResolve += (sender, resolveArgs) => {
        var name = new System.Reflection.AssemblyName(resolveArgs.Name).Name + ".dll";
        foreach (var dir in new[] { coreDirDe, interopDirDe }) {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
        }
        return null;
    };
    var wantSubstr = args[1];
    var asmDe = System.Reflection.Assembly.LoadFrom(Path.Combine(interopDirDe, "Assembly-CSharp.dll"));
    foreach (var t in asmDe.GetTypes())
    {
        if (!t.IsEnum || !t.Name.Contains(wantSubstr, StringComparison.OrdinalIgnoreCase)) continue;
        Console.WriteLine(t.FullName);
        foreach (var name in Enum.GetNames(t))
            Console.WriteLine($"  {name} = {(int)Enum.Parse(t, name)}");
    }
    return;
}

if (args.Length > 0 && args[0] == "inspectgameobjectapi")
{
    var coreDir = ToolPaths.GameDir + @"\BepInEx\core";
    var interopDir = ToolPaths.GameDir + @"\BepInEx\interop";
    AppDomain.CurrentDomain.AssemblyResolve += (sender, resolveArgs) => {
        var name = new System.Reflection.AssemblyName(resolveArgs.Name).Name + ".dll";
        foreach (var dir in new[] { coreDir, interopDir }) {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
        }
        return null;
    };
    var asm = System.Reflection.Assembly.LoadFrom(Path.Combine(interopDir, "UnityEngine.CoreModule.dll"));
    var goType = asm.GetType("UnityEngine.GameObject");
    foreach (var m in goType!.GetMethods())
    {
        if (m.Name != "AddComponent") continue;
        Console.WriteLine(m);
    }
    Console.WriteLine("--- MonoBehaviour ctors ---");
    var mbType = asm.GetType("UnityEngine.MonoBehaviour");
    foreach (var c in mbType!.GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
    {
        Console.WriteLine(c);
    }
    return;
}

if (args.Length > 0 && args[0] == "inspectregisteroptions")
{
    var coreDir = ToolPaths.GameDir + @"\BepInEx\core";
    var interopDir = ToolPaths.GameDir + @"\BepInEx\interop";
    AppDomain.CurrentDomain.AssemblyResolve += (sender, resolveArgs) => {
        var name = new System.Reflection.AssemblyName(resolveArgs.Name).Name + ".dll";
        foreach (var dir in new[] { coreDir, interopDir }) {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return System.Reflection.Assembly.LoadFrom(candidate);
        }
        return null;
    };
    var asm = System.Reflection.Assembly.LoadFrom(Path.Combine(coreDir, "Il2CppInterop.Runtime.dll"));
    var t = asm.GetType("Il2CppInterop.Runtime.Injection.RegisterTypeOptions");
    Console.WriteLine(t);
    foreach (var p in t!.GetProperties()) Console.WriteLine("  prop: " + p);
    foreach (var f in t!.GetFields()) Console.WriteLine("  field: " + f);
    return;
}

if (args.Length > 0 && args[0] == "reflectafi")
{
    var t = typeof(AssetFileInfo);
    foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
    {
        if (m.Name.StartsWith("get_") || m.Name.StartsWith("set_")) continue;
        Console.WriteLine($"METHOD {m.ReturnType.Name} {m.Name}({string.Join(",", Array.ConvertAll(m.GetParameters(), pp => pp.ParameterType.Name))})");
    }
    return;
}
