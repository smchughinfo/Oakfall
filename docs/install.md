# Installing Oakfall (The Year the Old Oak Fell)

A 45-card fan expansion for Armello (Steam, build 2.2.2-p4). The installer patches
**your own copy** of the game; we never redistribute Armello's files.

> **Windows may warn you.** The installer and companion app are not code-signed
> (a certificate costs money we'd rather not spend). If Windows shows "Windows protected
> your PC / unknown publisher", click **More info -> Run anyway**. The PowerShell script
> is plain text you can read first, and release hashes are published on GitHub.

## Quick start

```powershell
.\installer\install.ps1            # finds Armello via Steam, asks nothing else
```

Useful switches (each has a GUI equivalent in the companion app, when it exists):

| Switch | What it does |
|---|---|
| `-ArmelloPath "D:\...\Armello"` | use this folder instead of auto-detect |
| `-Yes` | never prompt |
| `-Disable` / `-Enable` | turn Oakfall off / on (instant; swaps files, nothing deleted) |
| `-Uninstall` | restore original files, remove everything Oakfall added |
| `-Status` | print what's installed |
| `-ShowConsole` | keep BepInEx's console window |
| `-Force` | patch even if the game files aren't stock 2.2.2-p4 |

Then launch Armello from Steam as normal. **The first launch is slow** (about a minute on our
test PC): BepInEx downloads a few Unity files from unity.bepinex.dev (so you need internet) and
builds its working files once. The game does not restart itself; later launches are normal. There's nothing special to run: with Oakfall installed, the
Steam Play button loads the plugin.

## What the installer does

1. Refuses to continue unless your four patched game files are stock (SHA-256 check;
   fix with Steam > Verify integrity of game files).
2. Backs those four files up to `<Armello>\Oakfall\original\`.
3. Downloads BepInEx 6.0.0-be.793 (IL2CPP) from builds.bepinex.dev, checks its SHA-256,
   extracts it into the game folder, sets `ignore_disable_switch = true` (without it BepInEx
   silently never starts), hides the console, turns on instant log flushing.
4. Patches the game data with `ArmelloModTool` (cards, text, art registration, 45 art
   bundles, first-frame textures), then installs the plugin to `BepInEx\plugins\`.
5. Records everything it added in `<Armello>\Oakfall\state.json`.

Everything Oakfall adds is under `<Armello>\Oakfall\` plus BepInEx in the game folder.
To remove Oakfall completely: run `-Uninstall`; if you also remove Armello in Steam, delete
whatever folder Steam leaves behind.

Plugin cards (Offering Bowl, The Stonesinger, The Vanished Courier, Warden of the Treeline,
The Hollow-Market Fence, Cry of the Banes, Brother Fennick) rely on the plugin; the rest are
plain data.

## Developer notes

The manual command-by-command steps this script automates are in `docs/for-agents.md`.
Design of the installer and the planned companion app: `docs/installer-plan.md`.
When running from the git repo (not a release package) the script uses the repo's own
build outputs: build `tools/ArmelloModTool` (Debug) and `tools/ArmelloCustomCards` (Release,
`-p:GameDir=<Armello>`) first.

## Something went wrong

- **Wrong or missing art on a card** — almost always a registration step
  got skipped. Re-run the script; it's idempotent (it detects already-built
  output and skips).
- **Game won't start / "file is corrupted" on boot** — restore your
  backed-up files immediately (the script tells you exactly where it put
  them). If you were running steps by hand instead of via the script,
  double check you used the byte-splice commands (`addatlasresourcebundle*`,
  `addresourcemanagerentry*`) and not a generic asset-clone tool — a plain
  field-tree clone of these specific objects silently corrupts them.
- **A plugin card doesn't do what it says** — check `BepInEx/LogOutput.log` for a line starting with
  `ArmelloCustomCards:`. If the plugin isn't loading at all, double-check
  it landed in `BepInEx/plugins/` (not somewhere else) and that BepInEx
  itself starts (you should see a console window briefly on launch, or
  check BepInEx's own log).

## Reporting a crash or bug

If something breaks, run `installer\send_crash_report.ps1` — it
grabs BepInEx's log and sends it to us along with anything you'd like to
add. It's entirely optional and only runs when you run it yourself; nothing
in this mod reports anything automatically or in the background.

## For developers / future agents

The full technical writeup — every bug we found, every dead end, the asset
registration internals — lives in `docs/for-agents.md` and the design docs
under `design/`. `vibes.seanmchugh.dev/oakfall` is deliberately just the fun
public-facing summary; this repo is where the real detail lives.
