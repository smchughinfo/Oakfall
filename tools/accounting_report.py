#!/usr/bin/env python3
"""
Accounting: compare the LIVE game's 45 Oakfall cards against specs/card-spec.json and
design/card-manifest.json, matched by card name (known renames applied from
specs/card-spec-changes.json). The live game is the source of truth.

Usage:  python accounting_report.py --game "D:\\SteamLibrary\\steamapps\\common\\Armello" [--out report.txt]
Needs the built ArmelloModTool. Armello can be open or closed (read-only).
Deck counts that differ because a card is stacked for testing show up as differences:
reset them first (dev/rig/stack_deck.py "<any card>" <its ship count>).
"""
from __future__ import annotations
import argparse, json, os, re, subprocess, sys, tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
TOOL = REPO / "tools" / "ArmelloModTool" / "bin" / "Debug" / "net8.0" / "ArmelloModTool.exe"
ON_WSL = hasattr(os, "uname") and "microsoft" in os.uname().release.lower()

def wp(p):  # path as the Windows tool wants it
    return subprocess.run(["wslpath", "-w", str(p)], capture_output=True, text=True, check=True).stdout.strip() if ON_WSL else str(p)
def lp(p):  # path as this python wants it
    if ON_WSL and re.match(r"^[A-Za-z]:[\\/]", p):
        return Path(subprocess.run(["wslpath", "-u", p], capture_output=True, text=True, check=True).stdout.strip())
    return Path(p)
def S(x): return "" if x is None else str(x).strip()

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--game", required=True); ap.add_argument("--out")
    a = ap.parse_args()
    gd = lp(a.game); data = next(d for d in gd.iterdir() if d.name.lower() == "armello_data")
    gdb = data / "StreamingAssets" / "ResourceBundles" / "gamedatabase.unity3d"; res = data / "resources.assets"
    tmp = Path(tempfile.mkdtemp()) / "live.json"
    env = dict(os.environ, ARMELLO_PATH=a.game)
    if ON_WSL: env["WSLENV"] = (env.get("WSLENV", "") + ":ARMELLO_PATH").lstrip(":")
    r = subprocess.run([str(TOOL), "dumpallcardsjson", wp(gdb), wp(res), wp(tmp), "TEST"], capture_output=True, text=True, env=env)
    if r.returncode or not tmp.exists(): sys.exit(r.stdout + r.stderr)
    live = {c["id"]: c for c in json.load(open(tmp, encoding="utf-8")) if c["id"].startswith("WYL")}
    spec = json.load(open(REPO / "specs/card-spec.json", encoding="utf-8"))["cards"]
    man = json.load(open(REPO / "design/card-manifest.json", encoding="utf-8"))
    chg = json.load(open(REPO / "specs/card-spec-changes.json", encoding="utf-8"))
    renames = {}
    for v in chg.values():
        n = (v.get("changes") or {}).get("name")
        if isinstance(n, dict): renames[n["from"]] = n["to"]
    renames.setdefault("Tangleroot Snare", "Rootpull"); renames.setdefault("Fingers of the Mire", "Sticky Fingers")
    bylive = {c["name"]: c for c in live.values()}
    out = []
    def cmp(lab, src, lv):
        sc = src.get("cost") or {}
        pairs = [("type", src.get("type"), lv["type"]), ("deckCount", src.get("deckCount"), lv["deckCount"]),
                 ("costStat", sc.get("stat"), lv["costStat"]), ("costAmount", sc.get("amount"), lv["costAmount"]),
                 ("description", src.get("description") or src.get("mechanicNote"), lv["description"]),
                 ("targetText", src.get("targetText"), lv["targetText"]), ("flavorText", src.get("flavorText"), lv["flavorText"]),
                 ("flavorAuthor", src.get("flavorTextAuthor"), lv["flavorTextAuthor"])]
        return [(lv["id"], lv["name"], f, x, y) for f, x, y in pairs if S(x) != S(y)]
    summary = []
    for lab, items in (("spec", spec), ("manifest", man)):
        rows, unmatched, seen = [], [], set()
        for s in items:
            lv = bylive.get(renames.get(s["name"], s["name"]))
            if not lv: unmatched.append(s["name"]); continue
            seen.add(lv["id"]); rows += cmp(lab, s, lv)
        unmatched += ["LIVE-ONLY:" + c["name"] for i, c in live.items() if i not in seen]
        out.append(f"=== {lab} vs LIVE (matched by name, known renames applied): {len(rows)} differences in {len({r[0] for r in rows})} of {len(live)} cards")
        out.append("unmatched: " + str(unmatched))
        for i, n, f, x, y in sorted(rows, key=lambda r: (r[0], r[2])): out.append(f"{i} {n} | {f}: {lab}={x!r} | live={y!r}")
        out.append(""); summary.append(f"{lab}: {len(rows)} differences in {len({r[0] for r in rows})} cards")
    text = "\n".join(out)
    if a.out: Path(a.out).write_text(text, encoding="utf-8")
    else: print(text)
    print("\n".join(summary), file=sys.stderr)

if __name__ == "__main__": main()
