import sys,json,csv
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import *
rows=list(csv.DictReader(open(DATA/"unity_object_index.csv",encoding="utf-8-sig")))
idx={(r["source_file"],r["path_id"]):r for r in rows}
def ps(p):
    fid,pid=p
    if not pid: return None
    r=idx.get(("resources.assets",str(pid)))
    return {"file_id":fid,"path_id":pid,"type":r["type"] if r else "?","name":(r["name"] if r and r["name"] not in ("","nan") else "")}
out=[]
for pid in [85038,85039,85040,85041,85267,85268,85269,85270,85271,85272,85273,85274]:
    b=raw_obj(pid); r=R(b)
    source=r.string(); n=r.i32(); parts=[]
    try:
        for _ in range(n):
            hand=r.boolean(); mesh=ps(r.pptr()); bones=r.sarr(); parts.append({"hand":hand,"mesh":mesh,"boneNames":bones})
        ok=(r.p==len(b))
    except Exception as e: ok=False; print("ERR",pid,e,"at",r.p,"len",len(b)); break
    print("pid",pid,"source",repr(source),"parts",n,"consumed",r.p,"/",len(b),ok)
    for p in parts: print("   ","hand" if p["hand"] else "arm","mesh",p["mesh"]["name"] if p["mesh"] else None,"bones",p["boneNames"])
    out.append({"path_id":pid,"source":source,"parts":parts,"consumed":r.p,"total":len(b)})
dump_json(out,"arm_model_skins.json")