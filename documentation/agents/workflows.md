# Changing things

**Short version:** art is rebuilt from recipes, card data is copied out of a modded game, and players only get
a change when there's a new release.

## Building

.NET 8 SDK. The plugin compiles against files BepInEx generates, so the game needs BepInEx installed and
launched once ([how](../installer.md#running-from-a-git-clone)).

```powershell
dotnet build tools\ArmelloModTool
dotnet build tools\ArmelloCustomCards -c Release "-p:GameDir=<Armello>"
```

Working from WSL: these are Windows programs (`/mnt/c/Program Files/dotnet/dotnet.exe`), so give them
Windows paths. A `/mnt/...` path in `GameDir` fails as "could not locate the assembly".

## Card data and text

`data/cards.json`, `data/gamedatabase.json` and `data/english.txt` are packed game objects. Don't hand-edit
the `.json` files. Change the card in your installed game with `ArmelloModTool`, then pack it back:

```powershell
$t = "tools\ArmelloModTool\bin\Debug\net8.0\ArmelloModTool.exe"
$g = "<Armello>\armello_Data"; $o = "<Armello>\Oakfall\original"
& $t packmod  "$o\gamedatabase.unity3d" "$g\StreamingAssets\ResourceBundles\gamedatabase.unity3d" data\gamedatabase.json
& $t packmod  "$o\cards.unity3d"        "$g\StreamingAssets\ResourceBundles\cards.unity3d"        data\cards.json
& $t packtext "$o\resources.assets"     "$g\resources.assets"                                     data\english.txt
```

**Pack before you re-run the installer.** It copies the originals back over the game, and your edit is gone.

The commands in `Program.cs` that first built the cards only ever produced 32 of the 45, so `data/` is the
source of truth. `tools/accounting_report.py` compares the live game with `specs/card-spec.json`.

## Art

1. Edit `dev/animations/cards/<card>/recipe.json` (read [the notes](../../dev/animations/notes.md) first).
2. `python3 render.py 24 <card>`
3. `python3 ../rig/build_atlas_sheet.py _build/r24/<card>/work/frames_final ../../art/cards-animated/WYLnn.png`
4. Install, and look at it in game. If the website shows the card, recapture it too.

## Releasing

```powershell
tools\build_release.ps1 -GameDir "<Armello>" -BepInExZip "<previous dist>\payload\tool\BepInEx-be793.zip"
```

This writes `dist\Oakfall-<date>.zip` and its SHA-256. Upload both to a GitHub release, then update
[known problems](../known-issues.md).
