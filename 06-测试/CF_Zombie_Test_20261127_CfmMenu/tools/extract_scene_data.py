#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Read-only export of selected components from level0..level11 scenes using UnityPy + typetree generator."""
import json, sys, time, traceback
from pathlib import Path
TOOLS=Path(__file__).resolve().parent; DOC=TOOLS.parent
sys.path.insert(0,str(TOOLS/"_pylibs")); sys.path.insert(0,str(TOOLS))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from unity_raw import GAME, DATA_DIR, DATA
tt=TypeTreeGenerator("6000.6.7f1"); tt.load_local_dll_folder(str(DATA_DIR/"Managed"))
idx={}
with open(DATA/"unity_object_index.csv",encoding="utf-8-sig") as f:
    for r in __import__("csv").DictReader(f): idx.setdefault(r["source_file"],{})[int(r["path_id"])]=r
outdir=DATA/"scene_dump"; outdir.mkdir(exist_ok=True)
TARGET={"CFBots.CFMapInfo","CFBots.CFBotMatch","CFAssault.CFSourceMarker","CFQQWorkshop.CFSourceMarker","CFQQWorkshop.CFSourceLadder","CFBots.CFCampPoint","CFMaps.CFEerieLampFlicker","CFBots.CFNavigationWorkshop","CFBots.CFMentor"}
summary={}
def clean(v):
    if isinstance(v,dict):
        if set(v.keys())=={"m_FileID","m_PathID"}:
            pid=v["m_PathID"]
            if pid==0: return None
            return v
        return {k:clean(x) for k,x in v.items()}
    if isinstance(v,list): return [clean(x) for x in v]
    if isinstance(v,(bytes,bytearray)): return {"__bytes_len":len(v)}
    return v
for i in range(12):
    name=f"level{i}"; env=UnityPy.load(str(DATA_DIR/name)); env.typetree_generator=tt
    objs={o.path_id:o for o in env.objects}
    rec={"name":name,"types":{},"custom":{},"root_names":[],"mapinfo":[],"botmatch":[]}
    for o in env.objects: rec["types"][o.type.name]=rec["types"].get(o.type.name,0)+1
    # roots: read Transforms and GameObjects names
    go_name={}; roots=[]; children={}
    for o in env.objects:
        if o.type.name=="GameObject":
            try: go_name[o.path_id]=o.read_typetree(check_read=False).get("m_Name","")
            except Exception: pass
    for o in env.objects:
        if o.type.name=="Transform" or o.type.name=="RectTransform":
            try:
                tr=o.read_typetree(check_read=False); go=tr.get("m_GameObject",{}).get("m_PathID",0); fa=tr.get("m_Father",{}).get("m_PathID",0)
                nm=go_name.get(go,f"<{go}>"); children.setdefault(fa,[]).append((go,nm))
                if fa==0: roots.append(f"{nm}#{go}")
            except Exception: pass
    rec["roots"]=roots
    # custom MB classes counts from index
    for pid,r in idx.get(name,{}).items():
        sc=r["script_class"]
        if r["type"]=="MonoBehaviour" and sc in TARGET:
            try:
                d=clean(objs[pid].read_typetree(check_read=False)); d.pop("m_Scribt",None)
                rec["custom"].setdefault(sc,[]).append({"path_id":pid,"data":d})
                if sc=="CFBots.CFMapInfo": rec["mapinfo"].append({"path_id":pid,"data":d})
                if sc=="CFBots.CFBotMatch": rec["botmatch"].append({"path_id":pid,"data":d})
            except Exception as e: rec["custom"].setdefault(sc+"#ERR",[]).append({"path_id":pid,"error":str(e)[:160]})
    (outdir/f"{name}.json").write_text(json.dumps(rec,ensure_ascii=False,indent=1),encoding="utf-8")
    summary[name]={"roots":len(roots),"root_names":roots[:12],"custom_counts":{k:len(v) for k,v in rec["custom"].items()},"mapinfo":rec["mapinfo"],"botmatch_keys":[{ "path_id":x["path_id"],"keys":list(x["data"].keys())} for x in rec["botmatch"]]}
    print(name,"roots",len(roots),"custom", {k:len(v) for k,v in rec["custom"].items()}, flush=True)
(DATA/"scene_summary.json").write_text(json.dumps(summary,ensure_ascii=False,indent=1),encoding="utf-8")
