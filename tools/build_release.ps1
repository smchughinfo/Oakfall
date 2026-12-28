<#
.SYNOPSIS
    Builds the end-user release package: dist\Oakfall-<version>.zip

.DESCRIPTION
    Package layout (what a user downloads):
      Install Oakfall.cmd          double-click installer (runs installer\install.ps1)
      Oakfall.cmd                  double-click to open the companion window
      installer\install.ps1        the PowerShell installer (all switches)
      installer\send_crash_report.ps1
      payload\tool\                ArmelloModTool.exe (self-contained, no .NET needed), classdata.tpk,
                                   BepInEx-be793.zip (fallback copy of the pinned BepInEx, LGPL)
      payload\data\                card data + text
      payload\art\cards-animated\  the 45 animated sheets
      payload\plugin\              ArmelloCustomCards.dll (release build)
      README.txt, LICENSE

    Needs the .NET SDK and the game's BepInEx interop (for the plugin build): pass the path of
    a game folder that has BepInEx started once.
#>
param(
    [Parameter(Mandatory)][string]$GameDir,       # an Armello folder with BepInEx\interop (plugin compiles against it)
    [string]$Version = (Get-Date -Format "yyyy.MM.dd"),
    [string]$BepInExZip                            # optional local copy of the pinned BepInEx zip to bundle
)
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent
$Out  = Join-Path $Root "dist\Oakfall-$Version"
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
New-Item -ItemType Directory -Path "$Out\installer","$Out\payload\tool","$Out\payload\plugin" -Force | Out-Null

Write-Host "==> tool (self-contained)"
dotnet publish (Join-Path $Root "tools\ArmelloModTool") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$Out\payload\tool" | Out-Host
if (-not (Test-Path "$Out\payload\tool\ArmelloModTool.exe")) { throw "tool publish failed" }
Get-ChildItem "$Out\payload\tool" -Filter *.pdb | Remove-Item -Force
Copy-Item (Join-Path $Root "tools\ArmelloModTool\classdata.tpk") "$Out\payload\tool\"

Write-Host "==> BepInEx interop (the plugin compiles against files BepInEx generates on first launch)"
$interop = Join-Path $GameDir "BepInEx\interop"
if (-not (Test-Path (Join-Path $GameDir "BepInEx\core"))) { throw "No BepInEx in $GameDir - install Oakfall there first (installer\install.ps1)." }
if (-not (Get-ChildItem $interop -Filter *.dll -ErrorAction SilentlyContinue)) {
    Write-Host "    not generated yet - launching Armello once through Steam (about a minute)"
    Start-Process "steam://rungameid/290340"
    $log = Join-Path $GameDir "BepInEx\LogOutput.log"
    $deadline = (Get-Date).AddMinutes(8)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 5
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "Chainloader startup complete" -Quiet -ErrorAction SilentlyContinue)) { break }
    }
    Get-Process -Name armello -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 3
    if (-not (Get-ChildItem $interop -Filter *.dll -ErrorAction SilentlyContinue)) { throw "BepInEx didn't generate its interop files. Launch Armello once by hand and retry." }
}

Write-Host "==> plugin (release)"
dotnet build (Join-Path $Root "tools\ArmelloCustomCards") -c Release --no-incremental "-p:GameDir=$GameDir" | Out-Host
$dll = Join-Path $Root "tools\ArmelloCustomCards\bin\Release\netstandard2.1\ArmelloCustomCards.dll"
if (-not (Test-Path $dll)) { throw "plugin build failed" }
Copy-Item $dll "$Out\payload\plugin\"

Write-Host "==> data, art, installer"
Copy-Item (Join-Path $Root "data") "$Out\payload\data" -Recurse
New-Item -ItemType Directory -Path "$Out\payload\art" | Out-Null
Copy-Item (Join-Path $Root "art\cards-animated") "$Out\payload\art\cards-animated" -Recurse
Copy-Item (Join-Path $Root "installer\*") "$Out\installer\" -Recurse
Copy-Item (Join-Path $Root "LICENSE") $Out
if ($BepInExZip) { Copy-Item $BepInExZip "$Out\payload\tool\BepInEx-be793.zip" }

Set-Content "$Out\Install Oakfall.cmd" "@echo off`r`npowershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0installer\install.ps1`"`r`npause`r`n"
Set-Content "$Out\Oakfall.cmd" "@echo off`r`nstart `"`" powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"%~dp0installer\Oakfall-Companion.ps1`"`r`n"
Set-Content "$Out\README.txt" @"
Oakfall - The Year the Old Oak Fell (45-card Armello expansion), release $Version

INSTALL: close Armello, double-click "Install Oakfall.cmd". It finds Armello through Steam,
backs up the files it changes, and installs everything. The first Armello launch afterwards is slow.
Prefer a window? Double-click "Oakfall.cmd".

WINDOWS MAY WARN YOU: this is not code-signed. If you see "Windows protected your PC", choose
More info > Run anyway. installer\install.ps1 is plain text - read it first if you like.

Options (PowerShell): installer\install.ps1 -Disable | -Enable | -Uninstall | -Status | -ArmelloPath <folder>
Full docs and bug reports: see the project page on GitHub.
Third-party: BepInEx (LGPL-2.1), AssetsTools.NET (MIT), StbImageSharp (public domain).
"@

Write-Host "==> zip"
$zip = "$Out.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$Out\*" -DestinationPath $zip -CompressionLevel Optimal
$h = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
Set-Content "$zip.sha256" "$h  $(Split-Path $zip -Leaf)"
Write-Host ("`nDone: {0} ({1:N0} MB)`nSHA-256: {2}" -f $zip, ((Get-Item $zip).Length / 1MB), $h)
