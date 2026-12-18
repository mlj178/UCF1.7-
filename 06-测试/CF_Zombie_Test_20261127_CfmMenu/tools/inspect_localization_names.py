import json,sys,re
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
ent=json.loads((D/"localization_catalog.raw.json").read_text(encoding="utf-8"))["entries"]
for site_key in ["CFNanoHeroes.asset","CFZombieCatalog.asset","CFNanoHeroWeaponHudArt.asset","CFZombieRuntime.cs"]:
    hits=[e for e in ent if any(site_key in s for s in (e.get("sites") or []))]
    print("====",site_key,len(hits))
    for e in hits: print(" ",repr(e.get("source")),"| en:",e.get("en"),"| zh:",e.get("zh"),"| sites:",e.get("sites"))
print("==== search wukong/悟空/terracotta/etc")
for e in ent:
    blob=json.dumps(e,ensure_ascii=False).lower()
    if any(k in blob for k in ["wukong","ngộ không","悟空","terracotta","veteran","phantom","dragon","孙悟空","monkey"]):
        print(" ",repr(e.get("source")),"| en:",e.get("en"),"| zh:",e.get("zh"),"| sites:",e.get("sites"))