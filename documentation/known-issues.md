# Known problems

**Short version:** things that can go wrong, what we haven't tested, and what to do about it.

## Not tested

Only single player, on the base game, on Windows. Multiplayer, League of Geeks' expansions and
other operating systems are unknown. We also haven't tried a PC with Smart App Control on.

## If Windows blocks it

- **"Windows protected your PC"** (SmartScreen): **More info → Run anyway**. Or, before unzipping,
  right-click the zip → Properties → tick **Unblock**.
- **Smart App Control** (Windows 11): it blocks unsigned apps and scripts and
  [has no per-app exception](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).
  Check under Windows Security → App & browser control. Turning it off lowers your PC's protection,
  so that's your call.
- **Work or school PC**: company policy can forbid scripts outright.

## Installing

- **"These game files aren't stock"**: in Steam, right-click Armello → Properties → Installed Files →
  *Verify integrity of game files*, then run the installer again.
- **You have a different BepInEx**: Oakfall needs **6.0.0-be.793 (IL2CPP, x64)**. With no BepInEx we
  install it. With that version we use yours, and may set `ignore_disable_switch = true`. With any other
  version the installer stops without changing your game. Remove yours, or run
  `install.ps1 -Force` (may not work).
- **Not enough space**: the card art takes about 3 GB.

## Playing

- **First launch is slow** (about a minute) and needs internet. The game doesn't restart by itself.
- **A card doesn't do what it says**: look in `BepInEx\LogOutput.log` for lines starting with
  `ArmelloCustomCards`. If there are none, BepInEx didn't start.
- **Saved games with Oakfall cards** may not load while Oakfall is off.
- **Steam updated Armello**: the saved originals are now from the old version. Don't re-run, turn off or
  uninstall with them. Delete the `Oakfall` folder, verify integrity in Steam, then install again.

## Fixed after release 2026.12.27b

These are fixed in the code, and reach players with the next release.

| In 2026.12.27b | Until then |
|---|---|
| With your own BepInEx, turning Oakfall off turns off **all** your mods, and uninstalling while off leaves them off | set `enabled = true` in `doorstop_config.ini` |
| If a first install fails part way and you retry, uninstall leaves BepInEx behind | delete `BepInEx`, `dotnet`, `winhttp.dll` and `doorstop_config.ini` after uninstalling, if Oakfall was your only mod |
| **Send logs** doesn't include why an install failed, and a failing patch step shows a raw PowerShell error | paste the red text into a GitHub issue |
| `send_crash_report.ps1` doesn't hide your Windows user name | use the **Send logs** button instead |
| No `Oakfall.cmd` to open the window from the download | right-click `installer\Oakfall-Companion.ps1` → **Run with PowerShell** |
| A wounded hero gains 1 Health each time they unequip and re-equip Heartwood Buckler or Wyldheart Talisman (2 with Fallen Oak Aegis) | don't swap them to heal |
