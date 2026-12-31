<p align="center">
  <a href="https://vibes.seanmchugh.dev/oakfall">
    <img src="documentation/images/oakfall-logo.png" alt="Oakfall: see the project page" width="460">
  </a>
</p>

<p align="center">
  <i>The Year the Old Oak Fell</i>: a 45-card fan expansion for Armello.<br>
  <a href="https://vibes.seanmchugh.dev/oakfall"><b>See the cards</b></a> ·
  <a href="https://github.com/smchughinfo/Oakfall/releases/latest"><b>Download</b></a>
</p>

## 0. Buy Armello

We love Armello. Buy Armello. You have to buy Armello.
**[Buy Armello on Steam.](https://store.steampowered.com/app/290340/Armello/)**

Oakfall has only been tested **single player**, on the **base game** (none of
League of Geeks' own expansions), on **Windows**.

## 1. Install

1. Download the zip from **[Releases](https://github.com/smchughinfo/Oakfall/releases/latest)** and unzip it.
2. Close Armello.
3. Double-click **`Install Oakfall.cmd`**, then launch Armello from Steam like always.

You need Windows 10 or 11, Armello on Steam (2.2.2-p4), about 4 GB free, and internet for the first launch.

```mermaid
flowchart LR
    a["Double-click<br>install"] --> b["Your files<br>are saved"] --> c["Our cards<br>are added"] --> d["Play"]
```

Turning Oakfall on or off just swaps those saved files. Nothing gets rebuilt.

```mermaid
flowchart LR
    on(["Oakfall ON<br>our files in the game"])
    off(["Oakfall OFF<br>your files in the game"])
    on -- "turn off" --> off
    off -- "turn on" --> on
```

You also get an optional **Oakfall** window (desktop shortcut) for on/off, uninstall and sending logs.
It's all PowerShell, so you can read it, and because we're not paying Satya's code-signing extortion fees.
Who knew you could make a GUI in PowerShell? Claude, apparently. I had no idea.

➡️ [How the installer works](documentation/installer.md) ·
[Windows warnings, BepInEx and other known problems](documentation/known-issues.md)

## 2. How it works

We add cards to the game's data. Twelve tricky ones get help from a small plugin
([BepInEx](https://github.com/BepInEx/BepInEx)). The game's code files are never edited.

```mermaid
flowchart LR
    c["45 new cards"] --> g["Armello"]
    p["Little helper plugin<br>for 12 tricky cards"] --> g
    g --> y["You play"]
```

➡️ [The details, and which cards need the plugin](documentation/how-it-works.md)

## 3. The card art

Every card moves. We take a painting, add light and weather on top, and loop it.

<p align="center">
  <img src="documentation/images/wyldwind-passage.gif" alt="Wyldwind Passage: a tornado of leaves and lightning in a forest" width="480">
</p>

```mermaid
flowchart LR
    a["A painting"] --> b["Add movement"] --> c["24 frames"] --> d["It loops<br>in game"]
```

➡️ [The card art builder](documentation/card-art.md)

## 4. For agents (and curious humans)

What we learned the hard way. Start at [`CLAUDE.md`](CLAUDE.md) if you're an agent.

- **[Armello had two bugs nobody could have hit](documentation/agents/engine-bugs.md)**, until our cards
  used triggers no shipped card ever had.
- **[A card can be perfectly built and still invisible](documentation/agents/registration.md)**, with no error at all.
- **[Cards wearing other cards' art](documentation/agents/art-gotchas.md)**, and other art traps.
- **[The plugin can fail in total silence](documentation/agents/plugin.md)**.
- **[Changing cards, art and releases](documentation/agents/workflows.md)**.
- **[Letting an agent play the game](documentation/agents/testing.md)** to check its own work.

## License

MIT for this repo's code. Armello is © League of Geeks. This is an unofficial, non-commercial fan project.
Art credit: Bearly Studios. Third party: BepInEx (LGPL-2.1), AssetsTools.NET (MIT), StbImageSharp (public domain).
