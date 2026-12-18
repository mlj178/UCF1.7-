import sys, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import *
def stage(r):
    d={}
    for k in ["nanoType","nextType","skillId","ability","weaponIndex","addHP","skillCost","normalDamage","heavyDamage"]: d[k]=r.i32()
    for k in ["resource","label","pose","source"]: d[k]=r.string()
    d["female"]=r.boolean(); r.align(4)
    for k in ["body","hands"]: d[k]=pptr_str(r.pptr())
    d["held"]=[pptr_str(p) for p in r.pptrarr()]
    for k in ["passiveIcon","hpBackground","hpLine","hpEffect"]: d[k]=pptr_str(r.pptr())
    d["icons"]=[pptr_str(p) for p in r.pptrarr()]
    d["keyIcons"]=[pptr_str(p) for p in r.pptrarr()]
    d["keys"]=r.sarr()
    for k in ["normalRate","heavyRate","normalReach","heavyReach"]: d[k]=r.f32()
    return d
out={}
for pid in [85344,85348]:
    r=R(raw_obj(pid)); n=r.i32(); print("pid",pid,"stages",n,"rawlen",len(r.b))
    stages=[]
    for i in range(n):
        try: stages.append(stage(r))
        except Exception as e: print("ERR at",i,r.p,e); break
    choices=r.iarr() if r.rest()>=4 else []
    print("consumed",r.p,"total",len(r.b),"rest",r.rest(),"choices",len(choices),choices)
    print("first stage sample:", json.dumps(stages[0],ensure_ascii=False)[:700])
    out[str(pid)]={"stages":stages,"choices":choices,"consumed":r.p,"total":len(r.b)}
    for s in stages[:8]: print("  ",s["nanoType"],s["nextType"],s["skillId"],s["ability"],s["resource"],"|",s["label"],"|",s["pose"],"|",s["source"],"hp+",s["addHP"],"dmg",s["normalDamage"],s["heavyDamage"])
dump_json(out,"zombie_catalogs_raw.json")