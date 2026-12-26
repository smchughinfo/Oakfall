using System.Text.Json;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

// Copies Oakfall's own objects and text out of a modded game (maintainer), and
// into a player's untouched game (install.ps1). Test cards are never packed.
static class ModPack
{
    public record Obj(long PathId, long TemplatePathId, string Name, string Key, int PreloadIndex, int PreloadSize, byte[] Data);

    static bool Ours(string name) => name.StartsWith("WYL", StringComparison.Ordinal)
        || name == "TheWyldBunch" || name == "the_wyld_bunch";

    static (AssetsManager, BundleFileInstance, AssetsFileInstance) Open(string path)
    {
        var am = new AssetsManager();
        var bun = am.LoadBundleFile(path);
        return (am, bun, am.LoadAssetsFileFromBundle(bun, 0));
    }

    static string Name(AssetsManager am, AssetsFileInstance f, AssetFileInfo i)
    {
        var n = am.GetBaseField(f, i)["m_Name"];
        return n.IsDummy ? "" : n.AsString;
    }

    // origPath: an untouched copy of the same bundle, or "-" to work without
    // one: then basePackPath (an earlier pack of the same bundle) is used, and
    // every object in the live file that is NOT listed in that pack counts as
    // an original. That is enough when we only edit objects that were already
    // packed (no new objects), which is the normal case once Oakfall exists.
    public static void Pack(string origPath, string livePath, string outPath, string? basePackPath = null)
    {
        var (am, _, live) = Open(livePath);
        HashSet<long> originals;
        if (origPath == "-")
        {
            if (basePackPath == null) throw new ArgumentException("packmod with '-' needs a base pack as 4th argument");
            var packed = JsonSerializer.Deserialize<List<Obj>>(File.ReadAllText(basePackPath))!.Select(o => o.PathId).ToHashSet();
            originals = live.file.AssetInfos.Select(i => i.PathId).Where(id => !packed.Contains(id)).ToHashSet();
        }
        else
        {
            var (_, _, orig) = Open(origPath);
            originals = orig.file.AssetInfos.Select(i => i.PathId).ToHashSet();
        }
        var container = am.GetBaseField(live, live.file.GetAssetsOfType(AssetClassID.AssetBundle)[0])["m_Container"]["Array"].Children;
        var objs = new List<Obj>();
        foreach (var info in live.file.AssetInfos)
        {
            if (originals.Contains(info.PathId)) continue;
            string name = Name(am, live, info);
            if (!Ours(name)) continue;
            var template = live.file.AssetInfos.First(t => originals.Contains(t.PathId)
                && t.TypeId == info.TypeId && t.GetScriptIndex(live.file) == info.GetScriptIndex(live.file));
            var entry = container.First(e => e["second"]["asset"]["m_PathID"].AsLong == info.PathId);
            live.file.Reader.Position = info.GetAbsoluteByteOffset(live.file);
            objs.Add(new Obj(info.PathId, template.PathId, name, entry["first"].AsString,
                entry["second"]["preloadIndex"].AsInt, entry["second"]["preloadSize"].AsInt,
                live.file.Reader.ReadBytes((int)info.ByteSize)));
        }
        File.WriteAllText(outPath, JsonSerializer.Serialize(objs.OrderBy(o => o.Name, StringComparer.Ordinal)));
        Console.WriteLine($"Packed {objs.Count} objects -> {outPath}");
    }

    public static void Apply(string targetPath, string packPath, string outPath)
    {
        var (am, bun, file) = Open(targetPath);
        var objs = JsonSerializer.Deserialize<List<Obj>>(File.ReadAllText(packPath))!;
        var abInfo = file.file.GetAssetsOfType(AssetClassID.AssetBundle)[0];
        var ab = am.GetBaseField(file, abInfo);
        var array = ab["m_Container"]["Array"];
        int added = 0;
        foreach (var o in objs)
        {
            if (file.file.GetAssetInfo(o.PathId) != null) continue; // already installed
            var t = file.file.GetAssetInfo(o.TemplatePathId)
                ?? throw new Exception($"Template object for {o.Name} not found - different game version?");
            var info = AssetFileInfo.Create(file.file, o.PathId, t.TypeId, t.GetScriptIndex(file.file), null, false);
            info.TypeIdOrIndex = t.TypeIdOrIndex;
            info.SetNewData(o.Data);
            file.file.Metadata.AddAssetInfo(info);
            var entry = ValueBuilder.DefaultValueFieldFromArrayTemplate(array);
            entry["first"].AsString = o.Key;
            entry["second"]["preloadIndex"].AsInt = o.PreloadIndex;
            entry["second"]["preloadSize"].AsInt = o.PreloadSize;
            entry["second"]["asset"]["m_FileID"].AsInt = 0;
            entry["second"]["asset"]["m_PathID"].AsLong = o.PathId;
            array.Children.Add(entry);
            added++;
        }
        abInfo.SetNewData(ab);
        bun.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(file.file);
        using var writer = new AssetsFileWriter(outPath);
        bun.file.Write(writer);
        Console.WriteLine($"Added {added} of {objs.Count} objects");
    }

    // ---- English text table (resources.assets) ----

    static (AssetsManager, AssetsFileInstance, AssetFileInfo, AssetTypeValueField) English(string path)
    {
        var am = new AssetsManager();
        am.LoadClassPackage(ToolPaths.ClassPackage);
        var file = am.LoadAssetsFile(path, true);
        am.LoadClassDatabaseFromPackage(file.file.Metadata.UnityVersion);
        foreach (var info in file.file.GetAssetsOfType(AssetClassID.TextAsset))
        {
            var bf = am.GetBaseField(file, info);
            if (bf["m_Name"].AsString == "English") return (am, file, info, bf);
        }
        throw new Exception("English string table not found");
    }

    static string Key(string line) => line.Split(',')[0];

    public static void PackText(string origPath, string livePath, string outPath)
    {
        var orig = English(origPath).Item4["m_Script"].AsString.Split('\n').ToHashSet();
        var lines = English(livePath).Item4["m_Script"].AsString.Split('\n').Where(l => !orig.Contains(l) && !l.StartsWith("CARD_TEST") && !l.StartsWith("CARD_CUSTOMTEST") && !l.StartsWith("CARD_WORMBONE")).ToList();
        File.WriteAllText(outPath, string.Join('\n', lines));
        Console.WriteLine($"Packed {lines.Count} text lines -> {outPath}");
        foreach (var l in lines.Where(l => !l.Contains("WYL"))) Console.WriteLine($"  non-card line: {l}");
    }

    public static void ApplyText(string targetPath, string packPath, string outPath)
    {
        var (_, file, info, bf) = English(targetPath);
        var lines = bf["m_Script"].AsString.Split('\n').ToList();
        var index = new Dictionary<string, int>();
        for (int i = 0; i < lines.Count; i++) index[Key(lines[i])] = i;
        foreach (var l in File.ReadAllText(packPath).Split('\n'))
        {
            if (l.Length == 0) continue;
            if (index.TryGetValue(Key(l), out int i)) lines[i] = l;
            else { index[Key(l)] = lines.Count; lines.Add(l); }
        }
        bf["m_Script"].AsString = string.Join('\n', lines);
        info.SetNewData(bf);
        using var writer = new AssetsFileWriter(outPath);
        file.file.Write(writer);
        Console.WriteLine("Text applied");
    }
}
