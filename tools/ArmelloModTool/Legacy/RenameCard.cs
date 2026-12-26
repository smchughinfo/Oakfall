using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

static class RenameCard
{
    public static void AppendLocEntries(string sourceResourcesPath, string outPath, Dictionary<string, string> entries, HashSet<string>? overwriteKeys = null)
    {
        var am = new AssetsManager();
        am.LoadClassPackage(ToolPaths.ClassPackage);
        var afile = am.LoadAssetsFile(sourceResourcesPath, true);
        am.LoadClassDatabaseFromPackage(afile.file.Metadata.UnityVersion);

        AssetFileInfo? englishInfo = null;
        foreach (var info in afile.file.AssetInfos)
        {
            if (info.TypeId != (int)AssetClassID.TextAsset) continue;
            var bf = am.GetBaseField(afile, info);
            if (bf["m_Name"].AsString == "English") { englishInfo = info; break; }
        }
        if (englishInfo == null) { Console.WriteLine("English string table TextAsset not found!"); return; }

        var englishField = am.GetBaseField(afile, englishInfo);
        string script = englishField["m_Script"].AsString;

        // Keys in overwriteKeys get their existing CSV line removed first, so the new
        // value actually takes effect instead of silently no-opping - needed when a key
        // exists but points at stale/orphaned content from an earlier, unrelated design
        // pass (verified un-referenced by any live CardData before calling this).
        if (overwriteKeys != null && overwriteKeys.Count > 0)
        {
            var lines = script.Split('\n');
            var kept = new List<string>();
            int removed = 0;
            foreach (var line in lines)
            {
                int comma = line.IndexOf(',');
                string lineKey = comma >= 0 ? line[..comma] : line;
                if (overwriteKeys.Contains(lineKey)) { removed++; continue; }
                kept.Add(line);
            }
            script = string.Join('\n', kept);
            Console.WriteLine($"Removed {removed} stale line(s) for keys marked overwrite.");
        }

        var sb = new StringBuilder(script);
        if (!script.EndsWith("\n")) sb.Append('\n');
        int added = 0, skipped = 0;
        foreach (var (key, value) in entries)
        {
            bool forceOverwrite = overwriteKeys != null && overwriteKeys.Contains(key);
            if (!forceOverwrite && script.Contains(key + ",")) { skipped++; continue; }
            string escaped = value.Replace("\"", "\"\"");
            sb.Append($"{key},\"{escaped}\"\n");
            added++;
        }
        englishField["m_Script"].AsString = sb.ToString();
        englishInfo.SetNewData(englishField);
        Console.WriteLine($"Appended {added} loc entries ({skipped} already present, skipped).");

        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        using (var writer = new AssetsFileWriter(outPath))
        {
            afile.file.Write(writer);
        }
        Console.WriteLine($"Wrote {outPath}");
    }
}
