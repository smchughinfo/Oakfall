# How it works

**Short version:** Oakfall is mostly data. The installer adds 45 cards to your own copy of Armello,
and a small plugin handles the 12 that need real logic. The game's code files are never edited.

## What the installer builds

```mermaid
flowchart LR
    subgraph ours["In the download"]
        d["card data + text"]
        a["45 art sheets"]
        p["plugin DLL"]
    end
    tool["ArmelloModTool<br>(run by the installer)"]
    subgraph game["Your Armello folder"]
        f["4 patched data files"]
        b["45 art bundles"]
        x["BepInEx\plugins"]
    end
    d --> tool
    a --> tool
    tool --> f
    tool --> b
    p --> x
```

| Patched file (in `armello_Data`) | What we add |
|---|---|
| `StreamingAssets\ResourceBundles\gamedatabase.unity3d` | the 45 cards |
| `StreamingAssets\ResourceBundles\cards.unity3d` | card objects and still first frames |
| `resources.assets` | names and descriptions, art registration |
| `globalgamemanagers` | the index that lets the game find the art |

## What happens when you press Play

```mermaid
flowchart LR
    s["Steam: Play"] --> e["armello.exe"]
    e --> data["reads the patched data<br>(33 cards need nothing else)"]
    e --> w["winhttp.dll<br>(Doorstop)"]
    w --> bep["BepInEx"]
    bep --> plug["Oakfall plugin"]
    plug -- "Harmony patches, in memory" --> custom["12 cards with custom logic"]
```

## The 12 cards that need the plugin

| Card | What the plugin does |
|---|---|
| Brother Fennick | stops your opponent's Rot symbols exploding |
| Cry of the Banes | picks -2 or +2 Action Points from the target's Rot |
| Fallen Oak Aegis | unequipping takes back the Health that equipping gave |
| Feast of Ruin | counts only adjacent Banes, and doubles the heal |
| Heartwood Buckler | unequipping takes back the Health that equipping gave |
| Offering Bowl | turns the Gold you spent into Prestige |
| Terror of the Treeline | moves the target somewhere safe, so it isn't routed off the map |
| The Hollow-Market Fence | hands you an item when you lose Prestige |
| The Stonesinger | adds the bonus when a quest rewards a Spirit Stone |
| The Vanished Courier | makes him leave after a few Dawns |
| Warden of the Treeline | grants the Prestige for a kill |
| Wyldheart Talisman | unequipping takes back the Health that equipping gave |

Two of these work around [bugs in Armello itself](agents/engine-bugs.md). The source is one file:
[`Class1.cs`](../tools/ArmelloCustomCards/Class1.cs).
