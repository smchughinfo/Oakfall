# Oakfall

A 45-card fan expansion for Armello: card data and art patched into the player's own copy of the game,
plus a BepInEx plugin for nine cards.

## Read before changing anything

| Working on | Read |
|---|---|
| card data, builds, releases | `documentation/agents/workflows.md` |
| new or cloned cards | `documentation/agents/registration.md` |
| art | `documentation/agents/art-gotchas.md`, `dev/animations/notes.md` |
| the plugin | `documentation/agents/plugin.md`, `documentation/agents/engine-bugs.md` |
| testing, the rig | `documentation/agents/testing.md` |
| the installer | `documentation/installer.md` |

## Never

- Commit Armello's own files (original or modified), or any key or password.
- Patch game files while Armello is running.
- Use parallax, warping or whole-card fog in card art.
- Send logs or crash reports to test something: it emails a real person.

## Ask first

- Publishing a release.
- Running the rig (it takes over the screen and mouse).

## Things that bite

- Art is registered in two files. Miss one and the card is silently invisible.
- A generic clone of those registration objects corrupts them. Use the mod tool's commands.
- "Harmony patched it" doesn't mean the method ever runs. Check the log.
- Without `ignore_disable_switch = true`, BepInEx silently never starts.
- Check the plugin loaded: `ArmelloCustomCards loaded.` in `BepInEx/LogOutput.log`.
- Start the game through Steam, not `armello.exe`.
