# Testing

**Short version:** there's a rig that lets an agent launch Armello, deal itself a card and look at the screen.
It works by taking over the mouse, so ask the human first.

## The rig

[`dev/rig/README.md`](../../dev/rig/README.md) covers what each script does and how to measure your own
screen. It's tuned to one computer.

## Checking an installer change without touching your game

Build a stand-in folder: an empty `armello.exe`, copies of the four untouched files from
`<Armello>\Oakfall\original\`, and `card_con08~2048x1536.unity3d`. Then run `install.ps1` against it with
`-ArmelloPath <folder> -PayloadDir <unzipped release>\payload -Yes -NoShortcut`, and try `-Disable`,
`-Enable` and `-Uninstall`. Never leave off `-NoShortcut`, or you'll repoint the real desktop shortcut.

This proves the files are right. It can't prove the game runs; launch it through Steam for that.

## Open item

- **Card border masking** (removing the blurred 3D game-board background
  from card screenshots, for a wiki-style card compendium) gets about
  98.8% clean via a distinct-color-count signal across all 45 captures,
  but 2-3 small corner zones (near the coin-emblem icons) still leak a
  small amount of real background, because this capture tooling uses a
  fixed camera angle every time — that patch of background has zero
  cross-sample variation to detect it by. The likely real fix (vary the
  camera angle between captures) hasn't been tried yet.
