using System.Linq;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;

static class CardArtBuilder
{
    public static void Build(string donorCardId, string sheetPngPath, string newCardId, string outputBundlePath)
    {
        // Windows-style path, not WSL-style - this tool runs via Windows
        // dotnet.exe, which can't resolve /mnt/c/... paths (same class of
        // bug as the ArmelloCustomCards.csproj GameDir fix earlier this
        // project - a /mnt/c/... literal gets misread as C:\mnt\c\...).
        string dataDir = ToolPaths.DataDir.Replace('\\', '/');
        string donorPath = $"{dataDir}/StreamingAssets/ResourceBundles/card_{donorCardId.ToLower()}~2048x1536.unity3d";

        var am = new AssetsManager();
        var bun = am.LoadBundleFile(donorPath);
        var afile = am.LoadAssetsFileFromBundle(bun, 0);

        string donorUpper = donorCardId.ToUpper();
        string donorLower = donorCardId.ToLower();
        string newUpper = newCardId.ToUpper();
        string newLower = newCardId.ToLower();

        AssetFileInfo? textureInfo = null;

        foreach (var info in afile.file.AssetInfos)
        {
            var bf = am.GetBaseField(afile, info);
            if (bf.IsDummy) continue;

            RenameStringsRecursive(bf, donorUpper, newUpper, donorLower, newLower);

            if (info.TypeId == (int)AssetClassID.Texture2D)
            {
                textureInfo = info;
            }

            info.SetNewData(bf);
        }

        if (textureInfo == null)
        {
            Console.WriteLine("ERROR: no Texture2D found in donor bundle.");
            return;
        }

        var texBaseField = am.GetBaseField(afile, textureInfo);
        var texFile = TextureFile.ReadTextureFile(texBaseField);

        byte[] encoded = TextureFile.EncodeManagedImage(sheetPngPath, TextureFormat.RGBA32, out int width, out int height);
        texFile.m_TextureFormat = (int)TextureFormat.RGBA32;
        texFile.SetPictureData(encoded, width, height);
        texFile.m_Width = width;
        texFile.m_Height = height;
        texFile.m_CompleteImageSize = encoded.Length;
        texFile.WriteTo(texBaseField);
        textureInfo.SetNewData(texBaseField);

        bun.file.BlockAndDirInfo.DirectoryInfos[0].SetNewData(afile.file);

        // Every card bundle built this way starts from the same original
        // donor/clone lineage and so carries an identical internal
        // "CAB-xxxxxxxx" archive-entry name (embedded by Unity's bundle
        // builder, unrelated to any card/asset identity - see AssetBundleDirectoryInfo.Name).
        // Confirmed live 2026-08-26: Unity's own AssetBundle loader dedupes
        // loaded bundles by this internal name, not by file path - so two
        // DIFFERENT card bundles sharing the same CAB- name caused one
        // card's art to silently display another's (whichever bundle
        // loaded first "won" for the rest of the session). Giving every
        // built bundle a name derived from its own card ID keeps them
        // permanently distinct so this can't recur.
        var dirInfos = bun.file.BlockAndDirInfo.DirectoryInfos;
        for (int i = 0; i < dirInfos.Count; i++)
        {
            dirInfos[i].Name = i == 0 ? $"CAB-{newLower}uniqueartbundle00000000" : $"CAB-{newLower}uniqueartbundle00000000.resS";
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputBundlePath)!);
        using (var writer = new AssetsFileWriter(outputBundlePath))
        {
            bun.file.Write(writer);
        }

        Console.WriteLine($"Built {outputBundlePath} ({new FileInfo(outputBundlePath).Length} bytes) from donor {donorCardId} -> {newCardId}");
    }

    private static void RenameStringsRecursive(AssetTypeValueField field, string fromUpper, string toUpper, string fromLower, string toLower)
    {
        if (field.TypeName == "string")
        {
            string s = field.AsString;
            if (s.Contains(fromUpper) || s.Contains(fromLower))
            {
                field.AsString = s.Replace(fromUpper, toUpper).Replace(fromLower, toLower);
            }
            return;
        }

        foreach (var child in field.Children)
        {
            RenameStringsRecursive(child, fromUpper, toUpper, fromLower, toLower);
        }
    }
}
