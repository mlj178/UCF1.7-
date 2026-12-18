import sys, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import *
def side(r):
    fields=["bot","legs","arms","armMaterial","handMaterial","hpBackground","hpFill","hpLine"]
    return {k:pptr_str(r.pptr()) for k in fields}
r=R(raw_obj(85043))
n=r.i32(); entries=[]
for _ in range(n):
    e={"id":r.string(),"label":r.string(),"gr":side(r),"bl":side(r)}
    entries.append(e)
print("consumed",r.p,"total",len(r.b),"rest",r.rest())
for e in entries:
    print("==",e["id"],"/",e["label"])
    for team in ("gr","bl"):
        print(" ",team, {k:v for k,v in e[team].items() if v})
dump_json({"path_id":85043,"entries":entries},"character_roster_raw.json")