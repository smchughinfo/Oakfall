#!/usr/bin/env python3
"""
Write the LIVE game's values into specs/card-spec.json and design/card-manifest.json
(the live game is the source of truth). Only the fields accounting_page.py compares are touched:
type, deckCount, cost stat/amount, description, targetText, flavorText, flavorTextAuthor.
Card names and ids are NOT changed (build scripts and image paths still use them).
Where the manifest keeps a {from, to} change record, only "to" is updated.

Usage: python sync_specs_from_live.py --game "D:\\...\\Armello" [--dry-run]
Reset any test deck stacking first. Then re-run accounting_page.py to confirm 0 differences.
"""
from __future__ import annotations
import argparse, json, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import accounting_page as ap

REPO = ap.REPO

def setv(obj, key, value):
    cur = obj.get(key)
    if isinstance(cur, dict) and "to" in cur: cur["to"] = value
    else: obj[key] = value

def main():
    p = argparse.ArgumentParser(); p.add_argument("--game", required=True); p.add_argument("--dry-run", action="store_true")
    a = p.parse_args()
    cards = ap.build(a.game)                       # per card: spec/manifest diffs (f, old, new)
    spec_path, man_path = REPO / "specs/card-spec.json", REPO / "design/card-manifest.json"
    spec_doc = json.loads(spec_path.read_text(encoding="utf-8")); man = json.loads(man_path.read_text(encoding="utf-8"))
    chg = json.loads((REPO / "specs/card-spec-changes.json").read_text(encoding="utf-8"))
    ren = {}
    for v in chg.values():
        n = (v.get("changes") or {}).get("name")
        if isinstance(n, dict): ren[n["from"]] = n["to"]
    ren.setdefault("Tangleroot Snare", "Rootpull"); ren.setdefault("Fingers of the Mire", "Sticky Fingers")
    def entry(items, live_name):
        return next(s for s in items if ren.get(s["name"], s["name"]) == live_name)
    changed = 0
    for c in cards:
        for lab, items in (("spec", spec_doc["cards"]), ("manifest", man)):
            if not c[lab]: continue
            e = entry(items, c["name"])
            for d in c[lab]:
                f, new = d["f"], d["new"]
                if f == "costAmount":
                    cost = e.setdefault("cost", {}); setv(cost, "amount", int(new) if new.lstrip("-").isdigit() else new)
                elif f == "costStat": setv(e.setdefault("cost", {}), "stat", new)
                elif f == "description":
                    key = "description" if "description" in e else "mechanicNote"
                    setv(e, key, new)
                elif f == "flavorAuthor": setv(e, "flavorTextAuthor", new)
                elif f == "deckCount": setv(e, "deckCount", int(new))
                else: setv(e, f, new)
                changed += 1
    print(f"{changed} values updated")
    if not a.dry_run:
        spec_path.write_text(json.dumps(spec_doc, indent=2, ensure_ascii=True), encoding="utf-8")
        man_path.write_text(json.dumps(man, indent=2, ensure_ascii=False), encoding="utf-8")

if __name__ == "__main__": main()
