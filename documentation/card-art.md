# The card art builder

**Short version:** every card is a painting plus a small recipe. Python adds light and movement on top,
packs the frames into one big picture, and the installer turns that picture into something Armello can play.
No frame is repainted by an AI, so nothing flickers.

<p align="center">
  <img src="images/wyldwind-passage.gif" alt="Wyldwind Passage: a tornado of leaves and lightning in a forest" width="480">
</p>

## The pipeline

```mermaid
flowchart LR
    o["original.jpg"] --> r["render.py"]
    j["recipe.json"] --> r
    r --> fr["24 frames<br>1024×512"]
    fr --> sh["build_atlas_sheet.py<br>one 4096×4096 sheet"]
    sh --> bu["CardArtBuilder<br>(runs at install)"]
    bu --> u["card_wylNN…unity3d"]
```

## The sheet

All 24 frames live in one 4096×4096 image, 4 across and 8 down. The game doesn't read it left to right.
Here is Wyldwind Passage, where each number is the order that square is played in:

<p align="center">
  <img src="images/atlas-sheet.jpg" alt="A 4 by 8 sprite sheet labelled with playback order" width="660">
</p>

## The effects

Which effect script the 45 recipes use (a card can use more than one). `fx2` does the everyday work:
glows, glints, light shafts and motes.

```mermaid
xychart-beta
    title "Cards using each effect script"
    x-axis ["fx2", "sparkle", "wind", "flash", "flame", "storm", "fx"]
    y-axis "cards" 0 --> 45
    bar [44, 4, 3, 2, 1, 1, 1]
```

## Rebuild one yourself

You need Python with `numpy`, `opencv-python` and `Pillow`, plus `ffmpeg`.

```bash
cd dev/animations
python3 render.py 24 wyldwind-passage
python3 ../rig/build_atlas_sheet.py _build/r24/wyldwind-passage/work/frames_final sheet.png
```

The finished sheets are in [`art/cards-animated/`](../art/cards-animated), named by card ID
(look the ID up in [`data/english.txt`](../data/english.txt); Wyldwind Passage is `WYL05`).

What worked and what got rejected: [`dev/animations/notes.md`](../dev/animations/notes.md).
