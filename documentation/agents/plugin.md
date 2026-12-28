# The plugin, and making sure it runs

**Short version:** if BepInEx doesn't start, the custom cards still appear and just don't do their thing. Nothing tells you.
Check the log, don't assume.

Several cards need the BepInEx plugin (`tools/ArmelloCustomCards`): Cry of the
Banes (+2/-2 AP by Rot), Terror of the Treeline (safe Rout), Offering Bowl,
and others. If BepInEx silently does not start, those cards still install and
appear, and just don't do their custom part - with no error anywhere.

What made it silently not start on the test install: Doorstop 4's disable
switch. With `ignore_disable_switch = false` (the default in
`doorstop_config.ini`) the proxy `winhttp.dll` loaded but the .NET runtime
never did, so no BepInEx, no console, no plugin - for every harness/Steam
launch. Setting `ignore_disable_switch = true` fixed it. **The installer must
set that line when it installs BepInEx.**

Versions that are known to work together (check these before assuming a
different BepInEx will do): BepInEx 6.0.0-be.793 (Unity IL2CPP x64), Doorstop
4.6.0 (`.doorstop_version`), Armello build `release-2.2.2-p4-60237`, plugin
built as a normal (non-DEV) Debug build:
`dotnet build -c Debug -p:GameDir=<Armello folder>` -> `ArmelloCustomCards.dll`
in `BepInEx/plugins`. Launch the game THROUGH STEAM (`steam://rungameid/290340`);
running `armello.exe` directly does not start the game.

How to verify that the plugin is really running (do this, don't assume):
- after a launch, `BepInEx/LogOutput.log` has a fresh timestamp and contains
  `ArmelloCustomCards loaded.`;
- the running process has `coreclr.dll` loaded (and a BepInEx console window
  exists unless it was minimized/hidden);
- BepInEx's disk log is only flushed on a clean exit unless
  `InstantFlushing = true` in `BepInEx/config/BepInEx.cfg` (useful while testing).
Note the game log (`AppData/LocalLow/League of Geeks/Armello/logs`) does NOT
contain the plugin's lines.

This section records ONE failure that was found, not everything an installer
must check. When building or changing the installer, also look for anything
else that can fail silently on a clean machine.
