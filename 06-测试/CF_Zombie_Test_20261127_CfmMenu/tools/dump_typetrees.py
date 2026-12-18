#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Dump selected MonoBehaviour typetrees with UnityPy + TypeTreeGeneratorAPI (read-only on game).
Requires: UnityPy 1.25.4; TypeTreeGeneratorAPI 0.0.10 (tools/_pylibs or installed).
Writes data/mb_dump/<short class>/<pid>.json and data/mb_dump/_index.json."""
import csv, json, sys, time
from pathlib import Path
TOOLS=Path(__file__).resolve().parent; DOC=TOOLS.parent
sys.path.insert(0,str(TOOLS/"_pylibs")); sys.path.insert(0,str(TOOLS))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from unity_raw import DATA_DIR, DATA

tt=TypeTreeGenerator("6000.6.7f1"); tt.load_local_dll_folder(str(DATA_DIR/"Managed"))
idx={}
with open(DATA/"unity_object_index.csv",encoding="utf-8-sig") as f:
    for r in csv.DictReader(f): idx.setdefault(r["source_file"],[]).append(r)
def short_class(sc): return sc.split(".")[-1]

TARGETS={
 "resources.assets": ["CFCharacterRoster","CFZombieCatalog","CFNanoHeroCatalog","CFSubtletyHeroData","CFAsceticHeroData","CFDamageRules","CFZombieSkillNoticeCatalog","CFZombieFxCatalog","CFNanoHeroSkillArt","CFNanoHeroWeaponHudArt","CFNanoOriginalHudArt","CFNanoAssets","CFNanoNativeAssets","CFNanoCombatArt","CFNanoCombatAudio","CFNanoUnityFxAssets","CFCombatHUDArt","CFClassicMatchArt","CFClassicHeroFxAssets","CFHeroFxLibrary","CFHeroWeaponEffects","CFHeroWeaponMount","Weapon_SO","WeaponIdentification","CFWeaponSoundSet","CFWeaponSoundPlayer","CFMuzzleFlash","CFRecoil","CFRecoilProfile","CFScopedView","CFEngineWeaponBridge","CFSpecialWeapon","CFTeamViewmodel","CFArsenalItem","CFBotAgent","CFPlayerLegModel","CFArmModelSkin","CFBotAnimation","CFBotWeaponVisual","CFBotHitbox","CFBotDismemberment","CFNanoHeldAnchor","CFNanoNativeNode","CFTeamMember","CFRadarMap","CFNanoUnitySupplyGrenadePayload","CFNanoUnitySupplyAssets","CFNanoUnitySupplyRocket","CFNanoGrenadeLauncher","CFMotionLibrary","CFCharacterPlayer","CFLuBuRigPlayback","CFPortrait","CFWeaponMotion","CFNativeWeaponPlayer","CFAllMeshSource"],
 "sharedassets1.assets": ["CFArsenalCatalog"],
 "sharedassets2.assets": ["Weapon_SO","WeaponIdentification"],
}
wanted=set(sys.argv[1:]) if len(sys.argv)>1 else None

def res_ptr(src_file, ptr):
    pid=ptr.get("m_PathID",0); fid=ptr.get("m_FileID",0)
    if pid==0: return None
    # path IDs may exceed signed range? Unity path ids are signed int64
    r=next((x for x in idx.get(src_file,[]) if x["path_id"]==str(pid)),None) if False else None
    return {"file_id":fid,"path_id":pid}

# Fast lookup dictionaries
lookup={sf:{int(r["path_id"]):r for r in rows} for sf,rows in idx.items()}
def resolve_ptr(src_file,ptr):
    pid=ptr.get("m_PathID",0); fid=ptr.get("m_FileID",0)
    if pid==0: return None
    r=lookup.get(src_file,{}).get(pid)
    if not r: return {"file_id":fid,"path_id":pid,"unresolved":True}
    out={"file_id":fid,"path_id":pid,"type":r["type"],"name":r["name"]}
    if r["type"]=="MonoBehaviour": out["name"]=""; out["script_class"]=r["script_class"]
    return out
def clean(v,src_file):
    if isinstance(v,dict):
        if "m_FileID" in v and "m_PathID" in v and len(v)==2: return resolve_ptr(src_file,v)
        return {k:clean(x,src_file) for k,x in v.items()}
    if isinstance(v,list): return [clean(x,src_file) for x in v]
    if isinstance(v,(bytes,bytearray)): return {"__bytes_len":len(v)}
    return v

for src_file, classes in TARGETS.items():
    env=UnityPy.load(str(DATA_DIR/src_file)); env.typetree_generator=tt
    by={o.path_id:o for o in env.objects}
    for c in classes:
        if wanted is not None and c not in wanted: continue
        rows=[r for r in idx.get(src_file,[]) if r["type"]=="MonoBehaviour" and short_class(r["script_class"])==c]
        if not rows: continue
        t0=time.time(); ok=0; fails=[]; skipped=0
        outdir=DATA/"mb_dump"/c; outdir.mkdir(parents=True,exist_ok=True)
        for r in rows:
            pid=int(r["path_id"]); f=outdir/f"{pid}.json"
            if f.exists() and f.stat().st_size>10: skipped+=1; continue
            try:
                d=by[pid].read_typetree(check_read=False); d2=clean(d,src_file)
                f.write_text(json.dumps(d2,ensure_ascii=False,indent=1),encoding="utf-8"); ok+=1
            except Exception as e: fails.append((pid,type(e).__name__,str(e)[:120]))
        print(f"{src_file}:{c} total={len(rows)} new={ok} skipped={skipped} fail={len(fails)} {time.time()-t0:.1f}s", flush=True)
        for x in fails[:3]: print("   FAIL",x, flush=True)

# rebuild index of dumped files
index=[]
for cdir in sorted((DATA/"mb_dump").iterdir()):
    if not cdir.is_dir(): continue
    for f in sorted(cdir.glob("*.json")):
        if f.name=="_index.json": continue
        index.append({"script_class":cdir.name,"path_id":int(f.stem),"file":f.relative_to(DATA).as_posix(),"bytes":f.stat().st_size})
(DATA/"mb_dump"/"_index.json").write_text(json.dumps(index,ensure_ascii=False,indent=1),encoding="utf-8")
print("INDEX",len(index), flush=True)
