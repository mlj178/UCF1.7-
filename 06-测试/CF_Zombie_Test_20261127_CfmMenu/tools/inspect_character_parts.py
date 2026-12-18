import json,sys,csv
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
for c,pid in [("CFBotAgent",88600),("CFPlayerLegModel",87389),("CFArmModelSkin",85041),("CFArmModelSkin",85038)]:
    p=D/c/f"{pid}.json"
    if not p.exists(): print("MISSING",p); continue
    d=J(p); print("====",c,pid,"keys",list(d.keys()))
    for k,v in d.items():
        if k.startswith("m_") and k not in ("m_GameObject",): continue
        s=json.dumps(v,ensure_ascii=False); print("   ",k,"=",s[:260]+("..." if len(s)>260 else ""))
print("=== roster raw unique assets ===")
r=J(__import__("pathlib").Path(__file__).resolve().parent.parent/"data"/"character_roster_raw.json")
for e in r["entries"]:
    print(e["id"],e["label"],"gr arms",e["gr"]["arms"],"bl arms",e["bl"]["arms"])