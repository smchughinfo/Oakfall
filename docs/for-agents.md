# For agents (and future humans): the real technical story

This is the detailed, honest version. `vibes.seanmchugh.dev/oakfall` is the
fun public page; this file is where the actual bugs, dead ends, and
gotchas live, so the next person (human or AI) who touches this mod
doesn't have to rediscover any of it.

## The core technique: donor/clone + two-file registration

Every one of the 45 cards is built by cloning a real base-game card's data
object (`CardData`), then overwriting its fields. This works because
Armello's own asset format (Unity `.unity3d` bundles + `resources.assets`
+ `globalgamemanagers`, read via [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET))
exposes full field trees for inspection and editing, so building a card needs no
changes to the game's code. Where data alone wasn't enough, we read the game's
compiled code to learn how an effect behaves (for Feast of Ruin, by disassembling
`ConsumableCardEffects.GrantHealthForEachBane`) and changed the behaviour at runtime
with the BepInEx plugin. The game's code files are never edited or redistributed.

**A brand-new card needs registration in TWO separate files, not one:**

1. `resources.assets` — a standalone `MonoBehaviour` named
   `Card_<ID>~2048x1536` (the real `ResourceBundle` object).
2. `globalgamemanagers` — a `ResourceManager.m_Container` entry mapping
   the lowercase path string (`resourcebundles/card_<id>~2048x1536`) to
   that object's PathId.

Unity's `Resources.LoadAll<ResourceBundle>("ResourceBundles")` is a
path-string index into #2, not a type scan — a correctly-built object in
#1 is invisible to the game with no error anywhere if #2 is missing. This
exact gap caused a real bug once: seven early cards (WYL03/05/07/08/09/10/12)
shipped with correct data and correct, uniquely-named art bundle files on
disk, but had never actually been registered in `globalgamemanagers` at
all. A card "looking done" is not proof its registration completed — check
the live trace log or just try loading it.

**Both registration commands use a byte-splice technique, not a generic
field-tree `Clone()`.** A plain clone of these two specific object types
silently truncates their custom-script MonoBehaviour fields past the 4
built-in ones the generic class package (`classdata.tpk`) can resolve —
producing a corrupted object that crashes the game the moment anything
tries to load it, not at write time. `addatlasresourcebundle(batch)` and
`addresourcemanagerentry(batch)` in `ArmelloModTool/Program.cs` already
handle this correctly. Don't reimplement registration by hand.

## Known gotchas in the art pipeline

- **CAB-name collisions.** Every `.unity3d` bundle has an internal
  `CAB-xxxxxxxx` archive-entry name baked in by Unity's builder. The
  runtime's `AssetBundle` loader dedupes/caches bundles **by this internal
  name, not by file path** — two different card files that happen to
  share a CAB name (any pair cloned from the same donor lineage without an
  explicit rename) will silently substitute whichever one loaded first,
  for the entire session. Symptom: "card randomly shows another card's
  art, but the file on disk is correct." `CardArtBuilder.Build` now
  auto-renames the CAB entry to `CAB-{cardId}uniqueartbundle00000000` for
  every card it builds — permanent fix, but worth knowing if you ever
  touch an older or differently-built bundle.
- **`_isAnimated` lies.** A card cloned from a donor whose own real card
  is non-animated (`_isAnimated=0`) inherits that false value even when
  its actual art is a full animated-flipbook-shaped sheet — the engine
  then misreads the sheet (scrambled/wrong art), and the trace log still
  shows `found=True` for the resource lookup, because that only proves
  the path-string lookup succeeded, not that the resulting pixels are
  correct. `setisanimated` in `Program.cs` patches this directly on
  already-deployed cards. All 45 Oakfall cards currently have
  `_isAnimated=1` (confirmed 2026-11-29 via `dumptree <id> _isAnimated`)
  — this is why swapping in real animated sheets (see below) required no
  registration changes, just a texture overwrite.
- **Filename matching is a recurring failure class.** Source JPG filenames
  under `art/cards/` don't reliably match a card's display name even
  after lowercasing (e.g. "Terror of the Treeline" → `terror of the tree
  line.jpg`, extra space). Normalize both sides to bare alphanumerics
  (`re.sub(r"[^a-z0-9]", "", s.lower())`) before comparing, with
  `difflib.get_close_matches` as a fallback — this has bitten multiple
  independent scripts in this project's history.

## Animated art (added 2026-11-29, "Bearly Studios")

The original art pipeline used a single static image, repeated into all
32 of a card's animation-flipbook slots (Armello always cycles through
all 32 regardless of what's really animated) — deliberately, so it reads
as a still frame with zero risk of a blank-slot flash. `art/cards-animated/`
now ships **real** animated sheets instead: 32 genuine frames per card
(subtle procedural effects — glow, glint, drifting motes, never camera
motion/parallax or whole-card pulsing fog, per the animator's own standing
rules), tiled into the same 4096x4096, 4-col x 8-row, row-major grid.
Since `_isAnimated` was already `1` on every card, swapping the art was a
pure self-clone texture overwrite (`buildart <existing-card-id> <new-sheet>
<same-card-id> <output>`) — no registration changes.

## Art credit (found + fixed 2026-11-29)

All 45 cards share **one** registered `ArtistAsset` (internal id
`TheWyldBunch`, display name now **"Bearly Studios"** — the animator's own
chosen handle). A card's credit is `CardData.ArtistAssetId._id`, a Java-
style polynomial hash (`GenerateHashCode`) of the artist's internal id
string, pointing at that shared object — rename the one object's `Name`
field and every card's displayed credit updates at once.

Two real bugs found and fixed while auditing this:

1. **8 cards still carried a real donor artist's credit**, never updated
   when they were cloned (WYL03, WYL04, WYL05, WYL07, WYL08, WYL09, WYL10,
   WYL12 — the same "early build batch" cards that had the missing-
   registration bug above; likely the same era of less-careful build
   tooling). Fixed by pointing their `ArtistAssetId._id` at our own shared
   credit object.
2. **15 cards had a leftover `AnimatorAssetId`** (a SEPARATE field from
   `ArtistAssetId`) still pointing at a real donor artist — this produces
   a **second** "Animation: &lt;real name&gt;" credit box in the in-game
   tooltip, alongside the correct "Art:" box. Confirmed live on one card
   previously; a systematic scan (`scanvalue`/`dumptree` over all 45 cards)
   found 14 more. Fixed by zeroing `AnimatorAssetId._id` on all 45 cards
   (0 = no second box shown, matching the 30 cards that were already
   clean) — we don't have a distinct "animator" credit concept of our own,
   so showing none is correct, not a regression.

If you ever add a new card by cloning a donor, **check both fields**
(`ArtistAssetId._id` and `AnimatorAssetId._id`), not just the one that's
obviously used.

## Two real vanilla Armello engine bugs (found 2026-11-29, not anything this mod broke)

Both have the identical shape: native dispatch enters correctly, with the
right creature and the right trigger type, then silently fails internally
with no decompiled method body available anywhere to explain why. Both
only ever surfaced because these were the first cards in the engine's
whole shipped history to exercise these specific trigger types.

**1. Warden of the Treeline (WYL23, "On Kill, +1 Prestige").**
`BaseCreatureStatusEffectManager.OnCombatEnd` correctly self-ticks
`KillCombatEffect` (trigger 12) onto the real killer, but for
`KilledCombatOpponentEffect` (trigger 13) it calls
`StatusEffectManager.ApplyStatChangeTicksToCreature` with the **dead
opponent** as the target creature instead of the killer — near-certainly a
copy-paste mistake passing `opponent` instead of `me`. Confirmed via
direct log trace. Redirecting that one argument back to the real killer
fixes the
*targeting*, but a second, deeper bug remains even then: `StatChangeTick`
fires with the right creature and the right effect card, yet the
`Prestige` stat never actually changes — it doesn't appear to route
through `BaseCreatureStats.ChangeStatRelative` the normal way for this
trigger type, and there's no shipped precedent to compare against to go
further. **Real fix shipped:** `WardenDirectGrantPatch` grants the
Prestige directly, bypassing native dispatch for this trigger entirely,
gated the same way the native path is (opponent actually killed, opponent
not a King) plus our own equipped-Follower check. A sibling patch,
`WardenSpellKillGrantPatch`, extends the same "+1 Prestige for a kill" to
non-combat kills (e.g. a lethal spell card) by hooking
`ConsumableCardEffects.ApplyAllEffects` and checking whether the played
card's target ended up dead — there's no single native "something died"
method actually exercised by this game version for a non-combat kill
(`BaseCreature.ProcessKillerEffects` and `.Kill()` were both investigated
and ruled out as dead ends).

**2. The Hollow-Market Fence (WYL19, "Whenever you lose Prestige, gain a
Consumable Item").** `BaseCreatureStatusEffectManager.OnLosePrestige` and
`GrantTemporaryCards` both fire correctly (confirmed via trace: right
creature, right `GrantCardPersistentEffectType`), but the chain never
reaches `DeckManager.GetRandomGrantedCardFromCategory` or
`CreateTemporaryCard` afterward — a silent native failure, same shape as
Warden's. **Real fix shipped:** `HollowMarketFenceDirectGrantPatch` grants
the card directly — calling the same real APIs the native path almost
certainly uses internally (`GetRandomGrantedCardFromCategory` to pick a
card, `CreateTemporaryCard` to materialize it), then `Player.OnAddCard`
(confirmed public via reflection — the real "put this card in a player's
hand" entry point, distinct from the Follower-equipping path this project
already used elsewhere) to place it.

**The general lesson, if you hit a custom card that "should" work by the
data but silently doesn't:** don't assume it's your own data or mod code.
Trace the real native dispatch chain with Harmony prefix/postfix patches
(cheap, safe, `return`-value-preserving) before concluding anything. If
the trace shows correct entry with no correct effect, and there's no
shipped card to compare against, stop chasing the native internals with no
decompiled source to read — grant the effect directly via whatever real,
confirmed-public API the native path would have used. This is now a
three-for-three pattern in this project (Stonesinger's quest-reward
timing bug, Warden, Hollow-Market Fence all needed this).

## First-frame textures (added 2026-12-25) - NOW IN THE INSTALLER (2026-12-25, installer/install.ps1; supersedes tools/add_first_frames.py)

The base game keeps a static first-frame Texture2D per card in `cards.unity3d`
(`assets/resourcebundles/cards/card_<id>/card_anim01.png`). Our cards had none,
so after a card's animated bundle unloaded the game fell back to the helm art
on the next hover. `tools/add_first_frames.py --game <Armello folder>` adds all
45 (idempotent; backs up cards.unity3d once; Armello must be closed).

**Whoever builds or edits the installer: call that script from it.** It is a
standalone script on purpose - Sean deferred the installer, so it is tested on
its own first. Do not copy its steps from memory; call or port the script.

Note this is a reminder about ONE thing that was fixed outside the installer
after the installer was written. It is not a checklist of what the installer
needs - when building or changing the installer, look for other fixes made
since (git log, `tools/`, `dev/`) rather than assuming this is the only one.

Pitfall if you touch the tool command: the base textures are BC7 with 11 mips,
streamed from a .resS. A cloned texture given single inline RGBA32 data must
also get `m_MipCount = 1` and a cleared `m_StreamData`, or the NVIDIA driver
crashes when a hand containing that card loads.

## The plugin only works if BepInEx actually starts (found 2026-12-25) - NOW IN THE INSTALLER (2026-12-25, installer/install.ps1)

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

## Known limitations / honest open items

- **`install.ps1` has only been tested on a stand-in game folder** built from
  untouched copies of the game files (two runs: fresh, then repeated). The
  resulting card data, text and art matched the maintainer's working game.
  The BepInEx plugin step did not run there, and the result has not been
  launched as a game. If you are the first to run it on a clean install,
  please open an issue with anything that breaks.
- **The installer no longer rebuilds cards from the batch commands.** Those
  only produced 32 of the 45. It copies the finished objects and text in
  `data/` (made with `packmod`/`packtext` from a modded game against an
  untouched one).
- **Card border masking** (removing the blurred 3D game-board background
  from card screenshots, for a wiki-style card compendium) gets about
  98.8% clean via a distinct-color-count signal across all 45 captures,
  but 2-3 small corner zones (near the coin-emblem icons) still leak a
  small amount of real background, because this capture tooling uses a
  fixed camera angle every time — that patch of background has zero
  cross-sample variation to detect it by. The likely real fix (vary the
  camera angle between captures) hasn't been tried yet.
