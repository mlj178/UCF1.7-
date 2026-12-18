import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
d=json.loads((D/"CFNanoCombatArt"/"85333.json").read_text(encoding="utf-8"))
for r in d["roles"]:
    print(r["name"],"| bg",(r.get("background") or {}).get("name"),"#",(r.get("background") or {}).get("path_id"),"| line",(r.get("line") or {}).get("name"),"| fx",(r.get("effect") or {}).get("name"))
print("icons:",[(i["name"],(i.get("texture") or {}).get("name")) for i in d["icons"]])
print("--- CFNanoOriginalHudArt heroes portraits ---")
o=json.loads((D/"CFNanoOriginalHudArt"/"85339.json").read_text(encoding="utf-8"))
for h in o["heroes"]: print(h["kind"],h["characterType"],"| portrait",(h.get("portrait") or {}).get("name"),"| card",(h.get("selectionCard") or {}).get("name"),"| scoreIcon",(h.get("scoreIcon") or {}).get("name"))
print("extras",[(x["name"],(x.get("sprite") or {}).get("name")) for x in o.get("extras",[])])