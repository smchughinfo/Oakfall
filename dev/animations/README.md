# Card animations

Procedural animations on the original card art (zero flicker, exact loops).
Credit: **Bearly Studios**.

```
scripts/        the effect scripts (fx2.py is the main one)
cards/<card>/   original.jpg, recipe.json, frames32/, frames24/
render.py       rebuild a card from its recipe:  python render.py 24 "bramble-mail"
verify.py       compare a fresh render with the saved frames
notes.md        the lessons and the rejected effects (read before adding anything)
```

- The game plays **24 frames per card** from a 4096x4096 sheet, in the order
  `tools`' `dev/rig/build_atlas_sheet.py` packs them (not left to right).
- `frames32` is the approved loop; `frames24` is what ships. Both are git-ignored
  (about 2 GB); `recipe.json` rebuilds them.
- The Stonesinger uses `original_no_antler.jpg`.
