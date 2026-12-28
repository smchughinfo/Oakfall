# How the installer works

**Short version:** one readable PowerShell script. It saves your four game files, patches them,
and can swap them back whenever you like.

The whole installer is one PowerShell script: [`installer/install.ps1`](../installer/install.ps1).
Everything else is a wrapper around it:

| You run | What it is |
|---|---|
| `Install Oakfall.cmd` (in the release zip) | two lines that call `install.ps1` |
| `Oakfall.cmd` (releases after 2026.12.27b) | opens the window |
| `installer\Oakfall-Companion.ps1` | the window itself. Its buttons call `install.ps1` |
| `installer\install.ps1` | the real thing |

Read it first if you like. The release zip also carries two compiled files, `ArmelloModTool.exe`
and `ArmelloCustomCards.dll`; their source is in [`tools/`](../tools).

## Running it directly

Windows blocks `.ps1` files by default, so run it like this, from the unzipped folder:

```powershell
powershell -ExecutionPolicy Bypass -File installer\install.ps1
```

That `Bypass` applies to this one run and changes no setting on your PC.

| Switch | What it does |
|---|---|
| *(none)* | install, or re-apply |
| `-Disable` / `-Enable` | turn Oakfall off / on |
| `-Uninstall` | put your files back and remove what Oakfall added |
| `-Status` | say what's installed |
| `-ArmelloPath "D:\...\Armello"` | skip auto-detect |
| `-Yes` | don't ask questions |
| `-ShowConsole` | keep BepInEx's console window |
| `-NoShortcut` | no desktop shortcut |
| `-Force` | install even over unfamiliar game files or a different BepInEx |

For the window, double-click `Oakfall.cmd`. In release 2026.12.27b, which doesn't have it, right-click
`installer\Oakfall-Companion.ps1` → **Run with PowerShell**.

## What install does

```mermaid
flowchart TD
    a["Find Armello<br>(Steam libraries, or ask)"] --> b{"Are the 4 game files<br>stock 2.2.2-p4?"}
    b -- "no" --> stop["Stop<br>(a newer game build only warns)"]
    b -- "yes" --> c["Copy the 4 originals<br>to Oakfall\original"]
    c --> d["BepInEx: download and checksum,<br>or use yours"]
    d --> e["Build everything in Oakfall\work<br>cards, text, art"]
    e --> f["All good? Copy the results<br>into the game"]
    f --> g["Add companion, shortcut,<br>state.json"]
```

The patching happens in a scratch folder. The game's data files are only overwritten once every
build step has succeeded.

## What ends up where

Everything is in your Armello folder (plus the desktop shortcut).

| Path | What |
|---|---|
| `Oakfall\original\` | your four files, untouched |
| `Oakfall\modded\` | our four files, while Oakfall is off |
| `Oakfall\companion\` | a copy of the scripts, so you can delete the download |
| `Oakfall\state.json` | what was added, so it can be removed |
| `Oakfall\install.log` | install / on / off history |
| `armello_Data\...\ResourceBundles\card_wyl*` | the card art, about 3 GB |
| `BepInEx\plugins\ArmelloCustomCards.dll` | the plugin |
| `BepInEx\`, `dotnet\`, `winhttp.dll`, `doorstop_config.ini` | BepInEx itself, if you didn't already have it |

## On, off, uninstall

- **Off** moves our four files to `Oakfall\modded` and moves yours back. If Oakfall installed BepInEx,
  it also sets `enabled = false` in `doorstop_config.ini`. If BepInEx was yours, it stays on and only our
  plugin is moved out of the way.
- **On** does the reverse.
- **Uninstall** puts your files back and removes the rest. If BepInEx was yours, it stays.

Saved games containing Oakfall cards may not load while it's off.

## If something goes wrong

See [known problems](known-issues.md).

## Sending logs

Nothing is sent unless you press **Send logs** and confirm (or run `send_crash_report.ps1` yourself).

```mermaid
flowchart LR
    a["You press<br>Send logs"] --> b["It lists the files<br>and asks you"]
    b --> c["Emailed to Sean"]
    c --> d["You get a report ID<br>for a GitHub issue"]
```

It sends the BepInEx log, the install log and your note through `vibes.seanmchugh.dev`, with your
Windows user name replaced in the logs. `send_crash_report.ps1` does the same without the report ID.

## Running from a git clone

The release zip is ready to run. A clone isn't; you need to build two things first, with the
.NET 8 SDK:

1. Install the release zip and launch Armello once, so BepInEx generates the files the plugin
   compiles against.
2. Build:
   ```powershell
   dotnet build tools\ArmelloModTool
   dotnet build tools\ArmelloCustomCards -c Release "-p:GameDir=D:\path\to\Armello"
   ```
3. Run `installer\install.ps1` as above.
