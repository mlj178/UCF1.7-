import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
d=json.loads((D/"Weapon_SO"/"85286.json").read_text(encoding="utf-8"))
for k,v in d.items():
    s=json.dumps(v,ensure_ascii=False)
    print(k,"=",s[:180]+("..." if len(s)>180 else ""))
print("===== CFArsenalCatalog =====")
a=json.loads(next((D/"CFArsenalCatalog").glob("*.json")).read_text(encoding="utf-8"))
print(a.keys(), "entries",len(a.get("entries",[])))
for e in a["entries"][:10]: print(json.dumps(e,ensure_ascii=False)[:600])
print("===== WeaponIdentification =====")
w=json.loads((D/"WeaponIdentification"/"85286.json").read_text(encoding="utf-8")) if (D/"WeaponIdentification"/"85286.json").exists() else None
print(list((D/"WeaponIdentification").glob("*.json"))[:3])
wid=json.loads(next((D/"WeaponIdentification").glob("*.json")).read_text(encoding="utf-8"))
for k,v in wid.items(): print(" ",k,"=",json.dumps(v,ensure_ascii=False)[:160])