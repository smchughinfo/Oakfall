#!/usr/bin/env python3
"""
Add the static "first frame" texture every Oakfall card needs to the game's
cards.unity3d.

Why: the base game keeps a 1024x512 first-frame Texture2D per card in
cards.unity3d (container path assets/resourcebundles/cards/card_<id>/card_anim01.png).
Our 45 cards have none, so once a card's animated bundle unloads the game logs
"Could not load first frame texture ..." and falls back to the helm art.

What it does (standalone, so it can be dropped into the installer later):
  1. cuts each card's first frame = the top-left 1024x512 tile of
     art/cards-animated/WYLnn.png
  2. picks a base-game first-frame texture as the structural donor
  3. runs ArmelloModTool `addfirstframes` (adds, or replaces if re-run)
  4. swaps the result into the game's cards.unity3d (original backed up once)

Safe to re-run: existing entries are replaced, never duplicated.
Armello must be CLOSED.

Usage:
  python add_first_frames.py --game "D:\\SteamLibrary\\steamapps\\common\\Armello"
  python add_first_frames.py --game ... --only WYL12          # one card
  python add_first_frames.py --game ... --dry-run             # build, don't install
Needs the built ArmelloModTool (tools/ArmelloModTool/bin/Debug/net8.0).
"""
from __future__ import annotations

import argparse
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
ART_DIR = REPO / "art" / "cards-animated"
TOOL_DIR = REPO / "tools" / "ArmelloModTool" / "bin" / "Debug" / "net8.0"
ON_WSL = "microsoft" in os.uname().release.lower() if hasattr(os, "uname") else False
BACKUP_NAME = "cards.unity3d.before-first-frames.bak"


def win(p: Path | str) -> str:
    """Path as the Windows tool wants it."""
    p = str(p)
    if ON_WSL:
        return subprocess.run(["wslpath", "-w", p], capture_output=True, text=True, check=True).stdout.strip()
    return p


def local(p: str) -> Path:
    """Path as this Python wants it (accepts D:\\... under WSL)."""
    if ON_WSL and re.match(r"^[A-Za-z]:[\\/]", p):
        return Path(subprocess.run(["wslpath", "-u", p], capture_output=True, text=True, check=True).stdout.strip())
    return Path(p)


def run_tool(game_win: str, *args: str) -> str:
    exe = TOOL_DIR / ("ArmelloModTool.exe" if (TOOL_DIR / "ArmelloModTool.exe").exists() else "ArmelloModTool.dll")
    cmd = [str(exe)] if exe.suffix == ".exe" else ["dotnet", str(exe)]
    env = dict(os.environ, ARMELLO_PATH=game_win)
    if ON_WSL:
        env["WSLENV"] = (env.get("WSLENV", "") + ":ARMELLO_PATH").lstrip(":")
    r = subprocess.run(cmd + list(args), capture_output=True, text=True, env=env)
    out = (r.stdout or "") + (r.stderr or "")
    if r.returncode != 0:
        sys.exit(f"ArmelloModTool {args[0]} failed (exit {r.returncode}):\n{out}")
    return out


def armello_running() -> bool:
    try:
        if os.name == "nt" or ON_WSL:
            out = subprocess.run(["tasklist.exe" if ON_WSL else "tasklist"], capture_output=True, text=True).stdout
            return "armello.exe" in out.lower()
    except FileNotFoundError:
        pass
    return False


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game", required=True, help="Armello folder (the one containing armello.exe)")
    ap.add_argument("--only", help="a single card id, e.g. WYL12")
    ap.add_argument("--dry-run", action="store_true", help="build the new cards.unity3d but don't install it")
    a = ap.parse_args()

    game_dir = local(a.game)
    data_dirs = [d for d in game_dir.iterdir() if d.is_dir() and d.name.lower() == "armello_data"]
    if not data_dirs:
        sys.exit(f"No Armello_Data folder in {game_dir}")
    cards = data_dirs[0] / "StreamingAssets" / "ResourceBundles" / "cards.unity3d"
    if not cards.exists():
        sys.exit(f"Not found: {cards}")
    if not TOOL_DIR.exists():
        sys.exit(f"ArmelloModTool isn't built: {TOOL_DIR}")
    if not a.dry_run and armello_running():
        sys.exit("Armello is running - close it first.")

    ids = sorted(p.stem for p in ART_DIR.glob("WYL*.png"))
    if a.only:
        ids = [i for i in ids if i.upper() == a.only.upper()]
    if not ids:
        sys.exit("No cards to do.")

    from PIL import Image

    work = Path(tempfile.mkdtemp(prefix="oakfall_ff_"))
    try:
        # 1. first frames
        args = []
        for cid in ids:
            png = work / f"{cid.lower()}.png"
            Image.open(ART_DIR / f"{cid}.png").convert("RGB").crop((0, 0, 1024, 512)).save(png)
            args.append(f"{cid.lower()}={win(png)}")
        print(f"Cut {len(ids)} first frames")

        # 2. donor = a base-game first-frame texture (any one works)
        listing = run_tool(a.game, "inspectbundle", win(cards))
        m = re.search(r"container: 'assets/resourcebundles/cards/card_(?!wyl)[^/]+/card_anim01\.png' -> PathID=(-?\d+)", listing)
        if not m:
            sys.exit("Couldn't find a base-game card_anim01 texture to use as donor.")
        donor = m.group(1)

        # 3. build into a temp file
        out = work / "cards.out.unity3d"
        res = run_tool(a.game, "addfirstframes", win(cards), donor, win(out), *args)
        print(next((l for l in res.splitlines() if l.startswith("First-frame")), res.strip()))
        if not out.exists() or out.stat().st_size < 1_000_000:
            sys.exit("Tool produced no/too-small output; nothing installed.")

        if a.dry_run:
            keep = REPO / "_install_work"
            keep.mkdir(exist_ok=True)
            shutil.copy(out, keep / "cards.first-frames.unity3d")
            print(f"Dry run: wrote {keep / 'cards.first-frames.unity3d'} (game untouched)")
            return

        # 4. install (backup the pre-change original once)
        backup = game_dir / BACKUP_NAME
        if not backup.exists():
            shutil.copy2(cards, backup)
            print(f"Backed up original to {backup}")
        shutil.copy2(out, cards)
        print(f"Installed into {cards}")
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
