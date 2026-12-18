import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
d=json.loads((D/"CFDamageRules"/"85037.json").read_text(encoding="utf-8"))
for k,v in d.items():
    if k.startswith("m_"): continue
    if isinstance(v,list):
        print("KEY",k,"len",len(v))
        for x in v[:70]:
            if isinstance(x,dict):
                print("  ",x.get("name"),x.get("category"),"weapon",(x.get("weapon") or {}).get("path_id"),"aliases",[(a.get("name"),a.get("path_id")) for a in x.get("aliases",[])], {kk:vv for kk,vv in x.items() if kk not in ("name","category","weapon","aliases")})
            else: print("  ",x)
    elif isinstance(v,dict): print(k,str(v)[:800])
    else: print(k,v)
print("=== CFNanoUnitySupplyAssets ===")
for f in sorted((D/"CFNanoUnitySupplyAssets").glob("*.json")): print(f.name, f.read_text(encoding="utf-8")[:1500])