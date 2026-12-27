# Oakfall

*The Year the Old Oak Fell* — a 45-card fan expansion for [Armello](https://www.armello.com),
built entirely from data: real `CardData` objects, real art, real
localization, installed into your own legally-owned copy of the game.

**No axe touched it. No storm broke it. It simply lay down one night like
a tired animal — and by morning, the whole Wyldwood knew.**

Two brand-new mechanics headline the set: **Creedspeaker of the Blighted**
(rot damage immunity + a poison aura that spreads to adjacent players) and
his counterpart **Brother Fennick** — built as opposing villain/hero
answers to each other. The rest of the set ranges across new Items,
Spells, Trickery, and Followers, including three new Follower-only
mechanics the base game never tried (one of which turned out to expose
two genuine bugs in Armello's own engine — see `docs/for-agents.md`).

## Get it

Download the latest release zip, unzip it, and double-click **Install Oakfall.cmd**
(or open `installer\Oakfall-Companion.ps1` for a window with a folder picker, logs,
on/off and uninstall). Prefer the command line? `installer\install.ps1` has a switch for everything
(`-Disable`, `-Enable`, `-Uninstall`, `-Status`, `-ArmelloPath`, ...).

> **Windows will probably warn you** ("Windows protected your PC - unknown publisher"). The
> installer isn't code-signed because certificates cost money. Click **More info -> Run anyway**.
> Everything is plain-text PowerShell you can read first, and each release lists its SHA-256 hash.
> Oakfall never sends anything automatically; logs are only emailed if you press **Send logs**
> in the companion window and confirm.

Full install guide, prerequisites, and troubleshooting: **[docs/install.md](docs/install.md)**.

Just want to look at the cards? **[vibes.seanmchugh.dev/oakfall](https://vibes.seanmchugh.dev/oakfall)**
— no install required.

## What's in this repo

- `installer/` — `install.ps1` (the installer), `Oakfall-Companion.ps1` (the GUI), `send_crash_report.ps1`.
- `tools/build_release.ps1` — builds the end-user release zip (`dist/`).
- `data/` — the 45 finished cards, their text and the art credit, as the
  installer copies them into your game.
- `art/` — each card's source art (`cards/`) and finished animated sheet
  (`cards-animated/`).
- `tools/ArmelloModTool/` — the data-editing tool this expansion was built
  with (reads/writes Armello's own asset files directly via
  [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET)).
- `tools/ArmelloCustomCards/` — a small BepInEx/Harmony plugin that a few
  of the 45 cards need. The release build contains only those fixes; the
  maintainers' diagnostics compile in only with `-p:DefineConstants=DEV`.
- `design/`, `specs/` — lore, art guidelines, the card spec and review log.
- `dev/` — maintainer tools: the testing rig and the animation recipes
  (see `dev/README.md`).
- `docs/for-agents.md` — the real technical writeup: every bug found,
  every dead end, every gotcha. Read this before changing anything.

This repo never includes modified copies of Armello's own files — it's
tools and data only, applied against your own copy.

## License

MIT (this repo's own code). Armello itself is © League of Geeks; this is
an unofficial, non-commercial fan project.
