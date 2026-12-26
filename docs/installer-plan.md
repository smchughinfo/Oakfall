# Oakfall installer — agreed design (Sean, 2026-12-25)

Sean's end-state vision, in his words boiled down. NOT a complete list — he expects
things to be thought of along the way.

## Pieces
1. **`installer/install.ps1`** — plain PowerShell installer for anyone who wants to do it
   manually. Every GUI option has a command-line switch analog.
2. **Companion app (GUI)** — the "real" installer, and afterwards a permanent program
   (desktop shortcut) the user can reopen to change settings. Runs ONLY when the user
   chooses to open it; it is not required to play. We tell the user so on the last
   install screen: "we put a link on your desktop; come back if you want to change options".
3. **No signing certificate** (Sean can't afford ~$10/mo). Warn users about the Windows
   "protected your PC / unknown publisher" screen on the GitHub README. Publish SHA-256
   hashes. The PowerShell script is the no-exe fallback.

## Installer behavior
- Directory chooser for the Armello folder, auto-detected from Steam (registry +
  libraryfolders.vdf), with a placeholder like
  `C:\Program Files (x86)\Steam\steamapps\common\Armello`. Validate it is Armello.
- Download BepInEx 6.0.0-be.793 IL2CPP (pinned URL + SHA-256) and install it. Ship or fetch
  the modding tool.
- **Back up every file we modify** before touching anything.
- Everything we add lives in one place so cleanup is easy: `<Armello>\Oakfall\` (backups,
  state, logs, companion) plus BepInEx files in the game root. State file records exactly
  what was added.
- **Uninstall button** (restores backups, removes what we added). Advice to users: run our
  Uninstall, then uninstall Armello in Steam, then delete the leftover Armello folder.
  (Steam normally leaves untracked files behind. Unverified — test it.) Steam's
  "Verify integrity of game files" also reverts the patched game files.
- **Soft uninstall / toggle ("Oakfall on/off")**: rename-swap the modded and original copies of
  the patched files and flip `enabled` in `doorstop_config.ini`. Instant (same-volume
  rename). Warn that saves containing Oakfall cards may not load while off. Untested.
- Set `ignore_disable_switch = true` in `doorstop_config.ini` (else the plugin silently never
  loads — see docs/for-agents.md).
- Call the first-frame step (now `ArmelloModTool cutfirstframes` + `addfirstframes`; the
  old Python script is superseded).
- Hide the BepInEx console; set `InstantFlushing = true` so the companion can tail the log.

## Companion app
- On open: a normal window that stays open (the 10 s auto-close countdown was dropped 2026-12-25 —
  it only made sense for a launcher popup). Closing it never affects the game. Armello does not need to be launched from it
  (Steam Play button already loads the mod).
- Tabs: **Logs** (tail `BepInEx\LogOutput.log`; tell the user to start the companion BEFORE
  Armello for full logs — the log is overwritten each launch), **About** (what Oakfall is,
  GitHub link, install location, "report bugs on GitHub"), **Options** (on/off toggle, uninstall).
- **NO automatic crash-data sending. Ever.** Logs leave the machine only when the user
  presses "Send logs": confirm dialog says it will be emailed to Sean, lists the exact files
  sent (BepInEx LogOutput.log, ...) and notes paths can contain the Windows username. The
  button generates a short **report hash**; the user is told to quote it in a GitHub issue.
  Endpoint exists: `vibes/api/oakfall-crash-report` (Azure Function, emails via ACS,
  2 MB cap, 25/day global rate limit) — needs a small change to accept + subject-line the hash.
- Old "stale launcher turns red" idea dropped (no longer makes sense).
- Existing `installer/send_crash_report.ps1` stays as the manual CLI analog.

## Status (2026-12-25 evening)
BUILT + tested on a Steam-verified stock game: install.ps1 (all switches), existing-BepInEx
coexistence, newer-build warning, toggle, uninstall, release packager (tools/build_release.ps1),
companion GUI (installer/Oakfall-Companion.ps1: install wizard, on/off, uninstall, live Logs tab,
Send logs with OAK-XXXXXXXX report ID, About),
vibes endpoint accepts reportId (deployed). Testing hooks: -SnapshotDir (PNG per tab), -AutoAction.
NOT done: first GitHub release upload, the GitHub repo push (history squash), Windows-warning note on
the release page, real-click test of the GUI by a human.
