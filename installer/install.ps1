<#
.SYNOPSIS
    Installs, toggles or removes Oakfall (The Year the Old Oak Fell), the 45-card
    Armello expansion, in your own copy of Armello.

.DESCRIPTION
    Default action is Install. Everything Oakfall adds lives under
    "<Armello>\Oakfall\" (backups, state, logs) plus BepInEx in the game folder;
    state.json records exactly what was added so it can be removed again.

    Install   backs up the 4 game files it patches, installs BepInEx (pinned
              version, hash-checked), patches your game's data with the Oakfall
              cards, art, first-frame textures and text, installs the plugin, and
              sets the BepInEx options Oakfall needs.
    Disable   "soft uninstall": swaps your original files back in (instant renames)
              and turns BepInEx off. Oakfall cards disappear but nothing is deleted.
    Enable    swaps the Oakfall files back in.
    Uninstall puts the original files back and removes everything Oakfall added.
    Status    prints what is installed.

    Re-running Install is safe.

.PARAMETER ArmelloPath
    Folder containing armello.exe. Auto-detected from Steam if omitted.
.PARAMETER Disable / Enable / Uninstall / Status
    Pick one action instead of Install.
.PARAMETER Yes
    Don't ask questions (for scripts). Required for unattended runs.
.PARAMETER ShowConsole
    Leave BepInEx's console window enabled (default: hidden; logs still go to
    BepInEx\LogOutput.log).
.PARAMETER Force
    Install even if your game files don't match stock Armello 2.2.2-p4 (not recommended).
.PARAMETER NoShortcut
    Don't put an Oakfall companion link on the desktop.
.PARAMETER PayloadDir
    Where the tool, data, art and plugin come from. Defaults to "payload" next to
    this script's parent folder; when running from the git repo it falls back to the
    repo's own folders (needs the tool and plugin already built).
#>
[CmdletBinding()]
param(
    [string]$ArmelloPath,
    [switch]$Disable,
    [switch]$Enable,
    [switch]$Uninstall,
    [switch]$Status,
    [switch]$Yes,
    [switch]$ShowConsole,
    [switch]$Force,
    [switch]$NoShortcut,
    [string]$PayloadDir
)

$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent

$BepInExUrl  = "https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip"
$BepInExSha  = "5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4"
$TestedSteamBuild = 20278580   # Steam buildid of Armello 2.2.2-p4, the build Oakfall was made on
$BepInExProduct = "6.0.0-be.793"
$DonorCardId = "CON08"
$PatchedFiles = [ordered]@{   # name -> path relative to the game folder
    "resources.assets"    = "armello_Data\resources.assets"
    "globalgamemanagers"  = "armello_Data\globalgamemanagers"
    "gamedatabase.unity3d"= "armello_Data\StreamingAssets\ResourceBundles\gamedatabase.unity3d"
    "cards.unity3d"       = "armello_Data\StreamingAssets\ResourceBundles\cards.unity3d"
}

# SHA-256 of the stock files (Armello 2.2.2-p4, build 60237, Steam). Install refuses to patch anything else.
$StockSha = @{
    "resources.assets"     = "e4c574dceaf5bad917b4014d6730ec25aac51010c188370ab3c3b57e4f0f5bb7"
    "globalgamemanagers"   = "19a34156a220f791dd98b77b4ffccd40fe689c4ffbc2edcc048c9c222feee20f"
    "gamedatabase.unity3d" = "887df70989edb33d5e672d6931dd45c4d5cb9e91dbcd241bcedfac239927fa29"
    "cards.unity3d"        = "a044a3e442352eadd1ac36454091b41d2d543e1503b5de9bb77e6ce969f90cdc"
}
function Say($m)  { Write-Host $m }
# Appends to <Armello>\Oakfall\install.log once that folder exists, so "Send logs" includes failures.
function Write-Log($m) { if ($script:LogFile -and (Test-Path (Split-Path $script:LogFile))) { Add-Content $script:LogFile ("{0}  {1}" -f (Get-Date -Format s), $m) } }
trap { Write-Log "ERROR: $_ (line $($_.InvocationInfo.ScriptLineNumber))"; break }
$script:StepNo = 0; $script:StepTotal = 0
function Step($m) { if ($script:StepTotal) { $script:StepNo++; $m = "[$($script:StepNo)/$($script:StepTotal)] $m" }; Write-Host "`n==> $m" -ForegroundColor Cyan }
function Ok($m)   { Write-Host "    OK: $m" -ForegroundColor Green }
function Warn($m) { Write-Host "    WARNING: $m" -ForegroundColor Yellow }
function Die($m)  { Write-Log "FAILED: $m"; Write-Host "`nFAILED: $m" -ForegroundColor Red; Write-Host "If you think this is a bug, run installer\send_crash_report.ps1 (optional, sends only what it shows you) and open an issue on the project GitHub page." -ForegroundColor DarkGray; exit 1 }

# ---------------------------------------------------------------- locating Armello
function Find-Armello {
    $libs = @()
    $steam = $null
    foreach ($k in 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam','HKCU:\Software\Valve\Steam') {
        try { $p = (Get-ItemProperty $k -ErrorAction Stop); $v = if ($p.InstallPath) { $p.InstallPath } else { $p.SteamPath }; if ($v) { $steam = $v; break } } catch {}
    }
    if ($steam) {
        $libs += $steam
        $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += ($m.Groups[1].Value -replace '\\\\','\') }
        }
    }
    foreach ($l in $libs) {
        $c = Join-Path $l "steamapps\common\Armello"
        if (Test-Path (Join-Path $c "armello.exe")) { return $c }
    }
    return $null
}

if (-not $ArmelloPath) {
    $ArmelloPath = Find-Armello
    if ($ArmelloPath) { Say "Found Armello: $ArmelloPath" }
    elseif ($Yes) { Die "Couldn't find Armello. Pass -ArmelloPath." }
    else { $ArmelloPath = Read-Host "Couldn't find Armello automatically. Enter its folder (the one containing armello.exe), e.g. C:\Program Files (x86)\Steam\steamapps\common\Armello" }
}
$ArmelloPath = $ArmelloPath.Trim('"').TrimEnd('\')
if (-not (Test-Path (Join-Path $ArmelloPath "armello.exe"))) { Die "No armello.exe in '$ArmelloPath'. Is this the Armello folder?" }
foreach ($rel in $PatchedFiles.Values) { if (-not (Test-Path (Join-Path $ArmelloPath $rel)) -and -not (Test-Path (Join-Path $ArmelloPath "Oakfall"))) { Die "Expected game file missing: $rel. Is this a complete Armello install?" } }

$OakDir   = Join-Path $ArmelloPath "Oakfall"
$OrigDir  = Join-Path $OakDir "original"     # pristine copies (while Oakfall is ON)
$ModDir   = Join-Path $OakDir "modded"       # Oakfall copies (while Oakfall is OFF)
$StateFile= Join-Path $OakDir "state.json"
$LogFile  = Join-Path $OakDir "install.log"
$DoorIni  = Join-Path $ArmelloPath "doorstop_config.ini"

function Get-State {
    if (-not (Test-Path $StateFile)) { return $null }
    $st = Get-Content $StateFile -Raw | ConvertFrom-Json
    # state written by the first installer version: Oakfall installed BepInEx itself
    if ($st.PSObject.Properties.Name -notcontains "bepinexOwned") {
        $st | Add-Member bepinexOwned $true; $st | Add-Member bepinexFiles @(); $st | Add-Member doorstopIgnoreWas $null
    }
    return $st
}
function Save-State($s) { New-Item -ItemType Directory -Path $OakDir -Force | Out-Null; $s | ConvertTo-Json -Depth 5 | Set-Content $StateFile -Encoding UTF8 }
function Log($m) { Write-Log $m }

function Assert-GameClosed {
    if (Get-Process -Name armello -ErrorAction SilentlyContinue) { Die "Armello is running. Close it and run this again." }
}

function Set-IniValue($path, $key, $value) {
    $lines = Get-Content $path
    $hit = $false
    $lines = $lines | ForEach-Object { if ($_ -match "^\s*$([regex]::Escape($key))\s*=") { $hit = $true; "$key = $value" } else { $_ } }
    if (-not $hit) { $lines += "$key = $value" }
    Set-Content $path $lines
}

function Set-BepInExConfig {
    $cfg = Join-Path $ArmelloPath "BepInEx\config\BepInEx.cfg"
    New-Item -ItemType Directory -Path (Split-Path $cfg) -Force | Out-Null
    $console = if ($ShowConsole) { "true" } else { "false" }
    if (Test-Path $cfg) {
        $t = Get-Content $cfg -Raw
        $t = [regex]::Replace($t, '(?ms)(\[Logging\.Console\].*?^Enabled\s*=\s*)\w+', "`${1}$console")
        $t = [regex]::Replace($t, '(?ms)(\[Logging\.Disk\].*?^InstantFlushing\s*=\s*)\w+', '${1}true')
        Set-Content $cfg $t -NoNewline
    } else {
        # BepInEx fills in every other default on first launch and keeps these.
        Set-Content $cfg "[Logging.Console]`nEnabled = $console`n`n[Logging.Disk]`nInstantFlushing = true`n"
    }
}

# ---------------------------------------------------------------- Status
if ($Status) {
    $s = Get-State
    if (-not $s) { Say "Oakfall is not installed in $ArmelloPath"; exit 0 }
    Say "Armello folder : $ArmelloPath"
    Say "Oakfall        : installed $($s.installedAt), currently $(if ($s.enabled) {'ON'} else {'OFF'})"
    Say "Oakfall folder : $OakDir"
    exit 0
}

# ---------------------------------------------------------------- Disable / Enable
function Confirm-GameClosed($action) {
    if (-not $Yes) {
        Warn "Make sure Armello is NOT running. Changing game files while it runs could make the game unstable."
        $a = Read-Host "Is Armello closed, and do you want to turn Oakfall $action? (y/N)"
        if ($a -notmatch '^[yY]') { Say "Cancelled."; exit 0 }
    }
    Assert-GameClosed   # it may have been started while the question was on screen
}
function Swap-Files($fromDir, $toDir) {
    # Same-volume renames: instant. Each patched file currently in the game is moved to
    # $toDir and the copy waiting in $fromDir takes its place.
    New-Item -ItemType Directory -Path $toDir -Force | Out-Null
    foreach ($name in $PatchedFiles.Keys) {
        $live = Join-Path $ArmelloPath $PatchedFiles[$name]
        $other = Join-Path $fromDir $name
        if (-not (Test-Path $other)) { Die "Missing $other - can't swap safely. Nothing changed for this file." }
        Move-Item $live (Join-Path $toDir $name) -Force
        Move-Item $other $live -Force
    }
}

$PluginRel = "BepInEx\plugins\ArmelloCustomCards.dll"

if ($Disable -or $Enable -or $Uninstall) {
    Assert-GameClosed
    $s = Get-State
    if (-not $s) { Die "Oakfall isn't installed here (no $StateFile)." }
}

if ($Disable) {
    if (-not $s.enabled) { Say "Oakfall is already OFF."; exit 0 }
    Confirm-GameClosed "OFF"
    Step "Turning Oakfall OFF"
    Swap-Files $OrigDir $ModDir
    if ($s.bepinexOwned) { Set-IniValue $DoorIni "enabled" "false" }
    else {   # their BepInEx and other mods keep running; only our plugin steps aside
        $plugin = Join-Path $ArmelloPath $PluginRel
        if (Test-Path $plugin) { Move-Item $plugin (Join-Path $ModDir "ArmelloCustomCards.dll") -Force }
    }
    $s.enabled = $false; Save-State $s; Log "disabled"
    Ok "Oakfall is OFF. Your original game files are back. Saved games containing Oakfall cards may not load until you turn it back ON."
    exit 0
}
if ($Enable) {
    if ($s.enabled) { Say "Oakfall is already ON."; exit 0 }
    Confirm-GameClosed "ON"
    Step "Turning Oakfall ON"
    Swap-Files $ModDir $OrigDir
    $parked = Join-Path $ModDir "ArmelloCustomCards.dll"
    if (Test-Path $parked) { Move-Item $parked (Join-Path $ArmelloPath $PluginRel) -Force }
    Set-IniValue $DoorIni "enabled" "true"
    $s.enabled = $true; Save-State $s; Log "enabled"
    Ok "Oakfall is ON."
    exit 0
}

# ---------------------------------------------------------------- Uninstall
if ($Uninstall) {
    if (-not $Yes) {
        $a = Read-Host "This puts your original game files back and removes everything Oakfall added. Continue? (y/N)"
        if ($a -notmatch '^[yY]') { Say "Cancelled."; exit 0 }
    }
    Step "Uninstalling Oakfall"
    # Make sure the ORIGINAL files are the ones in the game.
    if (-not $s.enabled) {
        Swap-Files $ModDir $OrigDir; $s.enabled = $true
        # Earlier releases switched BepInEx off here even when it was yours; switch it back on.
        if (-not $s.bepinexOwned -and (Test-Path $DoorIni)) { Set-IniValue $DoorIni "enabled" "true" }
    }
    foreach ($name in $PatchedFiles.Keys) {
        Copy-Item (Join-Path $OrigDir $name) (Join-Path $ArmelloPath $PatchedFiles[$name]) -Force
    }
    Ok "Original game files restored"
    if ($s.PSObject.Properties.Name -contains "shortcut" -and $s.shortcut -and (Test-Path $s.shortcut)) { Remove-Item $s.shortcut -Force }
    foreach ($f in @($s.addedFiles)) { $p = Join-Path $ArmelloPath $f; if (Test-Path $p) { Remove-Item $p -Force } }
    if ($s.bepinexOwned) {
        foreach ($f in $s.bepinexFiles) { $p = Join-Path $ArmelloPath $f; if (Test-Path $p) { Remove-Item $p -Force } }
        foreach ($d in 'BepInEx','dotnet') { $p = Join-Path $ArmelloPath $d; if (Test-Path $p) { Remove-Item $p -Recurse -Force } }
        Ok "Removed Oakfall's art bundles, plugin and the BepInEx it installed"
    } else {
        if ($s.doorstopIgnoreWas -and $s.doorstopIgnoreWas -ne "true" -and (Test-Path $DoorIni)) { Set-IniValue $DoorIni "ignore_disable_switch" $s.doorstopIgnoreWas }
        Ok "Removed Oakfall's art bundles and plugin. Your own BepInEx and its other mods were left alone."
    }
    $copy = Join-Path $env:TEMP "oakfall_uninstall.log"
    if (Test-Path $LogFile) { Copy-Item $LogFile $copy -Force }
    Remove-Item $OakDir -Recurse -Force
    Say "`nOakfall is removed. You can also run 'Verify integrity of game files' in Steam to be sure."
    exit 0
}

# ---------------------------------------------------------------- Install
Assert-GameClosed
$script:StepTotal = 10   # keep in sync with the Step calls below (the companion shows a progress bar from "[n/10]")

function Resolve-Payload {
    $p = @{}
    $base = if ($PayloadDir) { $PayloadDir } elseif (Test-Path (Join-Path $Root "payload")) { Join-Path $Root "payload" } else { $null }
    if ($base) {
        $p.Tool = Join-Path $base "tool\ArmelloModTool.exe"; $p.Tpk = Join-Path $base "tool\classdata.tpk"
        $p.Data = Join-Path $base "data"; $p.Art = Join-Path $base "art\cards-animated"; $p.Plugin = Join-Path $base "plugin\ArmelloCustomCards.dll"
    } else {
        $p.Tool = Join-Path $Root "tools\ArmelloModTool\bin\Debug\net8.0\ArmelloModTool.exe"; $p.Tpk = Join-Path $Root "tools\ArmelloModTool\classdata.tpk"
        $p.Data = Join-Path $Root "data"; $p.Art = Join-Path $Root "art\cards-animated"
        $p.Plugin = Join-Path $Root "tools\ArmelloCustomCards\bin\Release\netstandard2.1\ArmelloCustomCards.dll"
    }
    foreach ($k in $p.Keys) { if (-not (Test-Path $p[$k])) { Die "Missing install file ($k): $($p[$k])" } }
    return $p
}
$P = Resolve-Payload

$state = Get-State
if ($state -and -not $state.enabled) { Die "Oakfall is currently OFF. Run with -Enable first (or -Uninstall)." }

Step "Backing up your game files"
New-Item -ItemType Directory -Path $OrigDir -Force | Out-Null
if ($state) {
    Ok "Oakfall already installed - reusing the original backups in $OrigDir and re-applying"
    foreach ($name in $PatchedFiles.Keys) { Copy-Item (Join-Path $OrigDir $name) (Join-Path $ArmelloPath $PatchedFiles[$name]) -Force }
} else {
    if (-not $Force) {
        $mismatch = @()
        foreach ($name in $PatchedFiles.Keys) {
            $h = (Get-FileHash (Join-Path $ArmelloPath $PatchedFiles[$name]) -Algorithm SHA256).Hash.ToLower()
            if ($h -ne $StockSha[$name]) { $mismatch += $name }
        }
        if ($mismatch.Count -gt 0) {
            $build = 0
            $acf = Join-Path $ArmelloPath "..\..\appmanifest_290340.acf"
            if (Test-Path $acf) { $m = [regex]::Match((Get-Content $acf -Raw), '"buildid"\s+"(\d+)"'); if ($m.Success) { $build = [int64]$m.Groups[1].Value } }
            if ($build -gt $TestedSteamBuild) {
                Warn "Your Armello is a NEWER build ($build) than the one Oakfall was made for ($TestedSteamBuild)."
                Warn "Oakfall is untested on it. The installer will try anyway: it builds everything in a temp folder first and stops without touching your game if anything looks wrong."
                Warn "If it fails, or the game misbehaves afterwards, run -Uninstall, and please report it on the project's GitHub page."
                Log "newer build $build, proceeding with warning"
            } else {
                Die "These game files aren't stock Armello ($($mismatch -join ', ')) - something else has modified them, or this is an older build (Steam build $build; Oakfall was made on $TestedSteamBuild). In Steam: right-click Armello > Properties > Installed Files > Verify integrity of game files, then run this again. (-Force skips this check.)"
            }
        }
    }
    foreach ($name in $PatchedFiles.Keys) {
        Copy-Item (Join-Path $ArmelloPath $PatchedFiles[$name]) (Join-Path $OrigDir $name)
    }
    Ok "Originals saved in $OrigDir"
}
Log "backup ok"

Step "Installing BepInEx 6.0.0-be.793"
$bepCore = Join-Path $ArmelloPath "BepInEx\core\BepInEx.Unity.IL2CPP.dll"
$bepExisting = (Test-Path $bepCore) -or (Test-Path (Join-Path $ArmelloPath "winhttp.dll")) -or (Test-Path (Join-Path $ArmelloPath "BepInEx\core"))
$bepOwned = $true; $bepFiles = @(); $doorWas = $null
$BepMarker = Join-Path $OakDir "bepinex-is-ours"   # left behind only if an install fails part way
if ($state -and $state.PSObject.Properties.Name -contains "bepinexOwned") { $bepOwned = [bool]$state.bepinexOwned; $bepFiles = @($state.bepinexFiles); $doorWas = $state.doorstopIgnoreWas }
elseif ($bepExisting -and -not (Test-Path $BepMarker)) { $bepOwned = $false }

if (-not $bepOwned) {
    $ver = if (Test-Path $bepCore) { (Get-Item $bepCore).VersionInfo.ProductVersion } else { "unknown" }
    if ($ver -like "$BepInExProduct*") { Say "    You already have BepInEx installed ($BepInExProduct, the version Oakfall needs)." } else { Warn "You already have BepInEx installed ($ver). Oakfall was built against $BepInExProduct." }
    if ($ver -notlike "$BepInExProduct*" -and -not $Force) {
        Die "Your BepInEx isn't $BepInExProduct, and replacing it could break your other mods. Nothing was changed. Options: remove your BepInEx and run this again (Oakfall installs the right one), or use -Force to add Oakfall to your BepInEx anyway (it may not work)."
    }
    Ok "Using your existing BepInEx. It was left untouched - Oakfall only adds its plugin, and your console/log settings are unchanged (to hide the console yourself: BepInEx\config\BepInEx.cfg, [Logging.Console] Enabled = false)."
    if (Test-Path $DoorIni) {
        $m = [regex]::Match((Get-Content $DoorIni -Raw), '(?m)^\s*ignore_disable_switch\s*=\s*(\w+)')
        $doorWas = if ($m.Success) { $m.Groups[1].Value } else { "false" }
        if ($doorWas -ne "true") { Set-IniValue $DoorIni "ignore_disable_switch" "true"; Set-IniValue $DoorIni "enabled" "true"; Warn "Changed ignore_disable_switch to true in your doorstop_config.ini (Oakfall needs it; Uninstall puts it back)." }
    }
} else {
    $zip = Join-Path $env:TEMP "BepInEx-be793.zip"
    if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower() -ne $BepInExSha) {
        Say "    downloading (about 33 MB) from builds.bepinex.dev ..."
        try { Invoke-WebRequest -Uri $BepInExUrl -OutFile $zip -UseBasicParsing }
        catch {
            $mirror = Join-Path (Split-Path $P.Tool -Parent) "BepInEx-be793.zip"   # copy shipped in release packages
            if (Test-Path $mirror) { Copy-Item $mirror $zip -Force } else { Die "Couldn't download BepInEx ($($_.Exception.Message)). Check your connection and run again." }
        }
    }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLower() -ne $BepInExSha) { Remove-Item $zip -Force; Die "BepInEx download didn't match the expected checksum. Not installing it." }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $bepFiles = @()
    $za = [System.IO.Compression.ZipFile]::OpenRead($zip)
    try { foreach ($e in $za.Entries) { if ($e.Name) { $bepFiles += $e.FullName } } } finally { $za.Dispose() }
    Set-Content $BepMarker "Oakfall installed this BepInEx."
    Expand-Archive -Path $zip -DestinationPath $ArmelloPath -Force
    Set-IniValue $DoorIni "ignore_disable_switch" "true"
    Set-IniValue $DoorIni "enabled" "true"
    Set-BepInExConfig
    Ok "BepInEx installed (console $(if ($ShowConsole) {'shown'} else {'hidden - Oakfall set this; it is in BepInEx\config\BepInEx.cfg, [Logging.Console] Enabled'}), instant log flushing)"
}

# --- patch the data
$env:ARMELLO_PATH = $ArmelloPath
$env:ARMELLO_DATA_DIR = Join-Path $ArmelloPath "armello_Data"
$env:ARMELLO_MODTOOL_TPK = $P.Tpk
function Tool { param([string[]]$a)
    $ErrorActionPreference = "Continue"   # else PS 5.1 aborts on the tool's first stderr line, skipping the message below
    $out = & $P.Tool @a 2>&1
    if ($LASTEXITCODE -ne 0) { $text = ($out | ForEach-Object { "$_" }) -join "`n"; Write-Host $text; Write-Log $text; Die "ArmelloModTool $($a[0]) failed (exit $LASTEXITCODE). Your game files were not changed by this step." }
    return $out
}
$work = Join-Path $OakDir "work"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path $work | Out-Null
$bundles = Join-Path $ArmelloPath "armello_Data\StreamingAssets\ResourceBundles"
$orig = @{}; foreach ($n in $PatchedFiles.Keys) { $orig[$n] = Join-Path $OrigDir $n }

Step "Adding the 45 cards"
$gdb = Join-Path $work "gamedatabase.unity3d"; $crd = Join-Path $work "cards.step1.unity3d"
Tool @("applymod", $orig["gamedatabase.unity3d"], (Join-Path $P.Data "gamedatabase.json"), $gdb) | Out-Null
Tool @("applymod", $orig["cards.unity3d"], (Join-Path $P.Data "cards.json"), $crd) | Out-Null
$ids = @()
foreach ($line in (Tool @("listcards", $gdb, "WYL"))) { if ($line -match "^(WYL\d+)\s") { $ids += $matches[1] } }
if ($ids.Count -ne 45) { Die "Expected 45 cards, found $($ids.Count). Nothing in your game has been changed." }
Ok "45 cards"

Step "Adding card text"
$res2 = Join-Path $work "resources.s2"
Tool @("applytext", $orig["resources.assets"], (Join-Path $P.Data "english.txt"), $res2) | Out-Null
Ok "text"

Step "Registering art"
$res3 = Join-Path $work "resources.s3"
$regOut = Tool (@("addatlasresourcebundlebatch", $res2, "Card_$($DonorCardId)~2048x1536", $res3) + @($ids | ForEach-Object { "Card_$($_)~2048x1536" }))
$pathIds = @{}
foreach ($line in $regOut) { if ($line -match "'Card_(WYL\d+)~2048x1536'.*PathId=(\d+)") { $pathIds[$matches[1]] = $matches[2] } }
if ($pathIds.Count -ne 45) { Die "Registered $($pathIds.Count) of 45 art entries. Nothing in your game has been changed." }
$ggm = Join-Path $work "globalgamemanagers"
$entryArgs = @("addresourcemanagerentrybatch", $orig["globalgamemanagers"], "resourcebundles/card_$($DonorCardId.ToLower())~2048x1536", $ggm)
foreach ($id in $ids) { $entryArgs += "resourcebundles/card_$($id.ToLower())~2048x1536=$($pathIds[$id])" }
Tool $entryArgs | Out-Null
Ok "art registered"

Step "Building animated art bundles"
# Each card's bundle is independent, so several are built at once (each build is ~8 s of one CPU core
# and ~1 GB of RAM). Built into the work folder; moved into the game only at the end.
$artWork = Join-Path $work "art"; New-Item -ItemType Directory -Path $artWork | Out-Null
$added = @(); $todo = New-Object System.Collections.Queue
foreach ($id in $ids) {
    if (-not (Test-Path (Join-Path $P.Art "$id.png"))) { Warn "No art for $id - skipped"; continue }
    $todo.Enqueue($id)
}
$artTotal = $todo.Count
$ramGB = try { [math]::Floor((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB) } catch { 8 }
$par = [math]::Max(1, [math]::Min([math]::Min(4, [math]::Floor([Environment]::ProcessorCount / 2)), [math]::Floor($ramGB / 3)))
Say "    $artTotal cards, $par at a time"
$running = @{}; $doneArt = 0
while ($todo.Count -gt 0 -or $running.Count -gt 0) {
    while ($todo.Count -gt 0 -and $running.Count -lt $par) {
        $id = $todo.Dequeue()
        $outB = Join-Path $artWork "card_$($id.ToLower())~2048x1536.unity3d"
        $argsA = @("buildart", $DonorCardId, "`"$(Join-Path $P.Art "$id.png")`"", $id, "`"$outB`"")
        $pr = Start-Process -FilePath $P.Tool -ArgumentList $argsA -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $artWork "$id.out") -RedirectStandardError (Join-Path $artWork "$id.err")
        $null = $pr.Handle
        $running[$id] = $pr
    }
    Start-Sleep -Milliseconds 250
    foreach ($k in @($running.Keys)) {
        if ($running[$k].HasExited) {
            $code = $running[$k].ExitCode
            if ($code -ne 0) { Write-Log (Get-Content (Join-Path $artWork "$k.err"), (Join-Path $artWork "$k.out") -Raw -ErrorAction SilentlyContinue); Die "Building the art for $k failed (exit $code). Nothing in your game has been changed." }
            $running.Remove($k); $doneArt++
            $added += "armello_Data\StreamingAssets\ResourceBundles\card_$($k.ToLower())~2048x1536.unity3d"
            Say "    [art $doneArt/$artTotal] $k"
        }
    }
}
Ok "$($added.Count) art bundles"

Step "Adding first-frame textures"
$ff = Join-Path $work "ff"
$cut = @(Tool @("cutfirstframes", $P.Art, $ff) | Where-Object { $_ -match '^wyl\d+=' })
$listing = (Tool @("inspectbundle", $orig["cards.unity3d"])) -join "`n"
if ($listing -notmatch "container: 'assets/resourcebundles/cards/card_(?!wyl)[^/]+/card_anim01\.png' -> PathID=(-?\d+)") { Die "Couldn't find a base-game first-frame texture to copy. Nothing in your game has been changed." }
$donor = $matches[1]
$crd2 = Join-Path $work "cards.unity3d"
Tool (@("addfirstframes", $crd, $donor, $crd2) + $cut) | Out-Null
if ((Get-Item $crd2).Length -lt 1000000) { Die "First-frame step produced a bad file. Nothing in your game has been changed." }
Ok "$($cut.Count) first frames"

Step "Installing the plugin"
$plug = Join-Path $ArmelloPath "BepInEx\plugins"
New-Item -ItemType Directory -Path $plug -Force | Out-Null
Copy-Item $P.Plugin $plug -Force
Ok "plugin installed"

Step "Writing the patched files into your game"
Copy-Item $res3 (Join-Path $ArmelloPath $PatchedFiles["resources.assets"]) -Force
Copy-Item $ggm  (Join-Path $ArmelloPath $PatchedFiles["globalgamemanagers"]) -Force
Copy-Item $gdb  (Join-Path $ArmelloPath $PatchedFiles["gamedatabase.unity3d"]) -Force
Copy-Item $crd2 (Join-Path $ArmelloPath $PatchedFiles["cards.unity3d"]) -Force
foreach ($rel in $added) { Move-Item (Join-Path $artWork (Split-Path $rel -Leaf)) (Join-Path $ArmelloPath $rel) -Force }   # same drive: instant
Remove-Item $work -Recurse -Force

Step "Adding the Oakfall companion"
$cd = Join-Path $OakDir "companion"
New-Item -ItemType Directory -Path "$cd\assets" -Force | Out-Null
foreach ($f in "install.ps1","Oakfall-Companion.ps1","assets\oakfall.ico") {
    $src = Join-Path $PSScriptRoot $f; $dst = Join-Path $cd $f
    if ((Test-Path $src) -and ((Resolve-Path $src).Path -ne $dst)) { Copy-Item $src $dst -Force }
}
$lnk = $null
if (-not $NoShortcut -and (Test-Path (Join-Path $cd "Oakfall-Companion.ps1"))) {
    try {
        $lnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "Oakfall.lnk"
        $sh = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
        $sh.TargetPath = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
        $sh.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$cd\Oakfall-Companion.ps1`""
        $sh.IconLocation = "$cd\assets\oakfall.ico"
        $sh.Description = "Oakfall: logs, options and uninstall (optional - not needed to play)"
        $sh.Save()
        Ok "Desktop link 'Oakfall' created (optional - open it for logs, on/off and uninstall)"
    } catch { Warn "Couldn't create the desktop link: $($_.Exception.Message)"; $lnk = $null }
}

Save-State ([pscustomobject]@{
    shortcut = $lnk;
    installedAt = (Get-Date -Format s); enabled = $true; bepinexVersion = "6.0.0-be.793"
    bepinexOwned = $bepOwned; bepinexFiles = @($bepFiles); doorstopIgnoreWas = $doorWas
    addedFiles  = @($added + "BepInEx\plugins\ArmelloCustomCards.dll")
})
Remove-Item $BepMarker -Force -ErrorAction SilentlyContinue
Log "install complete"

Write-Host "`n========== Oakfall is installed ==========" -ForegroundColor Cyan
if (-not $bepOwned) { Say "(Used your existing BepInEx - see the note above.)" }
Say "Launch Armello from Steam as usual - there's nothing special to run."
if ($lnk) { Say "We put an 'Oakfall' link on your desktop. It is OPTIONAL: open it any time to see logs, turn Oakfall on/off, send logs to us, or uninstall." }
Say "The FIRST launch takes noticeably longer (about a minute on our test PC): BepInEx downloads a few Unity files (needs internet) and builds its working files once."
Say "Just let it finish and reach the menu - the game does not restart itself. Every launch after that is normal."
Say "Turn Oakfall off/on:  install.ps1 -Disable / -Enable        Remove it:  install.ps1 -Uninstall"
Say "Logs: $ArmelloPath\BepInEx\LogOutput.log        Report bugs on the project's GitHub page."
Say "Everything Oakfall added is under: $OakDir (plus BepInEx in the game folder)."
