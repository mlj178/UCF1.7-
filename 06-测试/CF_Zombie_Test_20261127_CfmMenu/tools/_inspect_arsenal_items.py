import json,sys,glob
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
for f in sorted((D/"CFArsenalItem").glob("*.json")):
    d=json.loads(f.read_text(encoding="utf-8")); wm=d.get("worldModel") or {}
    print(f.stem,"|",d.get("displayName"),"|",d.get("category"),"|pose",d.get("characterPose"),"|special",d.get("special"),"|scoped",d.get("scoped"),"|oneHanded",d.get("oneHanded"),"|world",wm.get("name"),wm.get("path_id"),"|evidence",str(d.get("evidence"))[:100])
print("=== Weapon_SO sharedassets2 (pid under 10000?) ===")
for f in sorted((D/"Weapon_SO").glob("*.json"), key=lambda x:int(x.stem)):
    pid=int(f.stem)
    if pid>50000: continue
    d=json.loads(f.read_text(encoding="utf-8"))
    print(f.stem,"|",d.get("m_Name"),"|",d.get("_name"),"|",d.get("description"),"|dmg",d.get("damagePerBullet"),"mag",d.get("magazineSize"),"style",d.get("shootStyle"),"method",d.get("shootMethod"),"wobj",(d.get("weaponObject") or {}).get("path_id"))