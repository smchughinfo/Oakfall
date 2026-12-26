#!/usr/bin/env python3
"""Build a single-file HTML page of live-vs-spec differences (same comparison as accounting_report.py).
Usage: python accounting_page.py --game "D:\\...\\Armello" --out page.html"""
from __future__ import annotations
import argparse, json, os, re, subprocess, sys, tempfile
from pathlib import Path
REPO = Path(__file__).resolve().parent.parent
TOOL = REPO / "tools/ArmelloModTool/bin/Debug/net8.0/ArmelloModTool.exe"
ON_WSL = hasattr(os, "uname") and "microsoft" in os.uname().release.lower()
TODAY = {"WYL05", "WYL11", "WYL12", "WYL13", "WYL33"}   # changed in the 2026-12-25 session
def wp(p): return subprocess.run(["wslpath","-w",str(p)],capture_output=True,text=True,check=True).stdout.strip() if ON_WSL else str(p)
def lp(p):
    if ON_WSL and re.match(r"^[A-Za-z]:[\\/]", p): return Path(subprocess.run(["wslpath","-u",p],capture_output=True,text=True,check=True).stdout.strip())
    return Path(p)
def S(x): return "" if x is None else str(x).strip()
def cur(v): return v.get("to") if isinstance(v, dict) and "to" in v else v   # manifest keeps {from,to} change records

def build(game):
    gd = lp(game); data = next(d for d in gd.iterdir() if d.name.lower()=="armello_data")
    tmp = Path(tempfile.mkdtemp())/"live.json"; env = dict(os.environ, ARMELLO_PATH=game)
    if ON_WSL: env["WSLENV"]=(env.get("WSLENV","")+":ARMELLO_PATH").lstrip(":")
    r = subprocess.run([str(TOOL),"dumpallcardsjson",wp(data/"StreamingAssets/ResourceBundles/gamedatabase.unity3d"),wp(data/"resources.assets"),wp(tmp),"TEST"],capture_output=True,text=True,env=env)
    if not tmp.exists(): sys.exit(r.stdout+r.stderr)
    live = {c["id"]:c for c in json.load(open(tmp,encoding="utf-8")) if c["id"].startswith("WYL")}
    spec = json.load(open(REPO/"specs/card-spec.json",encoding="utf-8"))["cards"]
    man = json.load(open(REPO/"design/card-manifest.json",encoding="utf-8"))
    chg = json.load(open(REPO/"specs/card-spec-changes.json",encoding="utf-8"))
    ren = {}
    for v in chg.values():
        n=(v.get("changes") or {}).get("name")
        if isinstance(n,dict): ren[n["from"]]=n["to"]
    ren.setdefault("Tangleroot Snare","Rootpull"); ren.setdefault("Fingers of the Mire","Sticky Fingers")
    bylive = {c["name"]:c for c in live.values()}
    cards = {i:{"id":i,"name":c["name"],"today":i in TODAY,"type":c["type"],
                "live":{"cost":f'{c["costAmount"]} {c["costStat"]}' if c.get("costStat") else str(c["costAmount"]),"deck":c["deckCount"],"desc":c["description"]},
                "spec":[], "manifest":[]} for i,c in live.items()}
    labels={"type":"Type","deckCount":"Deck count","costStat":"Cost stat","costAmount":"Cost","description":"Description","targetText":"Target text","flavorText":"Flavor text","flavorAuthor":"Flavor author"}
    for lab,items in (("spec",spec),("manifest",man)):
        for s in items:
            lv = bylive.get(ren.get(s["name"],s["name"]))
            if not lv: continue
            sc = cur(s.get("cost")) if not isinstance(s.get("cost"),dict) or "type" in s["cost"] else s["cost"]
            sc = s.get("cost") or {}
            pairs=[("type",cur(s.get("type")),lv["type"]),("deckCount",cur(s.get("deckCount")),lv["deckCount"]),
                   ("costStat",cur(sc.get("stat")),lv["costStat"]),("costAmount",cur(sc.get("amount")),lv["costAmount"]),
                   ("description",cur(s.get("description") or s.get("mechanicNote")),lv["description"]),
                   ("targetText",cur(s.get("targetText")),lv["targetText"]),("flavorText",cur(s.get("flavorText")),lv["flavorText"]),
                   ("flavorAuthor",cur(s.get("flavorTextAuthor")),lv["flavorTextAuthor"])]
            for f,x,y in pairs:
                if S(x)!=S(y): cards[lv["id"]][lab].append({"f":f,"label":labels[f],"old":S(x),"new":S(y)})
    return sorted(cards.values(), key=lambda c:c["id"])

HTML = open(REPO/"tools/accounting_page.template.html",encoding="utf-8").read()
def main():
    ap=argparse.ArgumentParser(); ap.add_argument("--game",required=True); ap.add_argument("--out",required=True); a=ap.parse_args()
    cards=build(a.game)
    Path(a.out).write_text(HTML.replace("/*__DATA__*/[]", json.dumps(cards,ensure_ascii=False)), encoding="utf-8")
    print(f"{len(cards)} cards; spec diffs in {sum(1 for c in cards if c['spec'])}, manifest diffs in {sum(1 for c in cards if c['manifest'])}")
if __name__=="__main__": main()
