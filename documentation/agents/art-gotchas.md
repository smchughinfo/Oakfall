# Art traps

**Short version:** ways a card ends up wearing another card's art, a scrambled sheet, or a stranger's name in the credits.
We hit every one of these.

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

## Animated art

The original art pipeline used a single static image, repeated into all
of a card's animation-flipbook slots (Armello always cycles through
all of them regardless of what's really animated) — deliberately, so it reads
as a still frame with zero risk of a blank-slot flash. `art/cards-animated/`
now ships **real** animated sheets instead: genuine frames for every card
(subtle procedural effects — glow, glint, drifting motes, never camera
motion/parallax or whole-card pulsing fog, per the animator's own standing
rules), tiled into the same 4096x4096, 4-col x 8-row grid. **The game plays 24 of the
32 squares, and not left to right** (the order is in `dev/rig/build_atlas_sheet.py`;
picture in [card-art.md](../card-art.md)).
Since `_isAnimated` was already `1` on every card, swapping the art was a
pure self-clone texture overwrite (`buildart <existing-card-id> <new-sheet>
<same-card-id> <output>`) — no registration changes.

## First-frame textures

The base game keeps a static first-frame Texture2D per card in `cards.unity3d`
(`assets/resourcebundles/cards/card_<id>/card_anim01.png`). Our cards had none,
so after a card's animated bundle unloaded the game fell back to the helm art
on the next hover.
The installer adds all 45 (`cutfirstframes` then `addfirstframes` in `ArmelloModTool`; the old
`tools/add_first_frames.py` is superseded).

Pitfall if you touch the tool command: the base textures are BC7 with 11 mips,
streamed from a .resS. A cloned texture given single inline RGBA32 data must
also get `m_MipCount = 1` and a cleared `m_StreamData`, or the NVIDIA driver
crashes when a hand containing that card loads.

## Art credit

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
