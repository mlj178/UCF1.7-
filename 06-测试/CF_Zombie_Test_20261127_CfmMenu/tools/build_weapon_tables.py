#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build weapon CSV tables from dumped MonoBehaviour typetrees (no game writes)."""
import csv, json, re, sys
from pathlib import Path
from collections import Counter, defaultdict
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"; MB=DATA/"mb_dump"
sys.stdout.reconfigure(encoding="utf-8")
idx=[]
with open(DATA/"unity_object_index.csv",encoding="utf-8-sig") as f: idx=list(csv.DictReader(f))
by_pid={}
for r in idx: by_pid.setdefault(r["path_id"],[]).append(r)
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
def ptr_name(p): return "" if not p else (p.get("name") or p.get("script_class") or "")
arsenal=J(next((MB/"CFArsenalCatalog").glob("*.json")))["entries"]
ars_by_pid={int(e["weapon"]["path_id"]):e for e in arsenal}
# items keyed by displayName
items={}
for f in (MB/"CFArsenalItem").glob("*.json"):
    d=J(f); items[d["displayName"]]=d
# hero profiles
heroes=J(MB/"CFNanoHeroCatalog"/"85337.json")["profiles"]
# resolve aux refs from other catalogs
def load(c,pid=None):
    fs=[MB/c/f"{pid}.json"] if pid else sorted((MB/c).glob("*.json")); return [J(f) for f in fs]
nano_assets=load("CFNanoAssets")[0]; nano_fx=load("CFNanoUnityFxAssets")[0]; subtlety=load("CFSubtletyHeroData")[0]; ascetic=load("CFAsceticHeroData")[0]
# reverse usage hints by direct references
usage=defaultdict(list)
for i,p in enumerate(heroes):
    for k in ("weapon","alternateWeapon"):
        if p.get(k): usage[int(p[k]["path_id"])].append(f"hero:{p['label']}:{k}")
for k in ("claws","blades","gatling","launcher"):
    if nano_assets.get(k): usage[int(nano_assets[k]["path_id"])].append(f"CFNanoAssets.{k}")
if nano_fx.get("supplyFal"): usage[int(nano_fx["supplyFal"]["path_id"])].append("CFNanoUnityFxAssets.supplyFal")
for i,w in enumerate(subtlety.get("weapons",[])):
    if w: usage[int(w["path_id"])].append(f"CFSubtletyHeroData.weapons[{i}]")
# new supply asset refs
for c in ("CFNanoUnitySupplyAssets","CFNanoUnitySupplyRocket","CFNanoUnitySupplyGrenadePayload","CFNanoGrenadeLauncher","CFSpecialWeapon"):
    for d in load(c):
        for k,v in d.items():
            if isinstance(v,dict) and v.get("script_class")=="cowsins.Weapon_SO": usage[int(v["path_id"])].append(f"{c}.{k}")
            if isinstance(v,list):
                for j,x in enumerate(v):
                    if isinstance(x,dict) and x.get("script_class")=="cowsins.Weapon_SO": usage[int(x["path_id"])].append(f"{c}.{k}[{j}]")
fields=["path_id","asset_name","display_name","description","category","source_pool","catalog_index","arsenal_item","special_kind","shoot_style","shoot_method","reload_style","preset","fire_rate","reload_time","empty_reload_time","magazine_size","bullets_per_fire","ammo_cost_per_fire","bullet_range","infinite_bullets","limited_magazines","total_magazines","damage_per_bullet","damage_per_hit","critical_damage_multiplier","penetration_amount","penetration_damage_reduction","attack_rate","attack_range","hit_delay","aiming_fov","allow_aim","apply_bullet_spread","spread_amount","aim_spread_amount","weight_multiplier","max_stack","item_size","icon","pickup_graphic","weapon_object_pid","weapon_object_name","world_model","arrow_audio_shooting_count","arrow_audio_fields","runtime_usage_refs","notes"]
styles=["Hitscan","Projectile","Melee","Custom"]; methods=["Press","PressAndHold","HoldAndRelease","HoldUntilReady"]
rows=[]
for f in sorted((MB/"Weapon_SO").glob("*.json"), key=lambda x:int(x.stem)):
    pid=int(f.stem); d=J(f)
    is_res=pid>=80000
    if not is_res: continue # legacy demo separately below
    a=ars_by_pid.get(pid); nm=d.get("_name") or d.get("m_Name"); cat=(a or {}).get("category") or (d.get("description") or "").split(" — ")[0].strip()
    it=items.get(nm) or items.get(d.get("m_Name"))
    wi=J(MB/"WeaponIdentification"/f"{d['weaponObject']['path_id']}.json") if d.get("weaponObject") else {}
    audio=d.get("audioSFX") or {}
    audio_counts={k:(len(v) if isinstance(v,list) else (1 if v else 0)) for k,v in audio.items() if isinstance(v,(list,dict)) or v is None}
    audio_fields=[k for k,v in (audio or {}).items() if (isinstance(v,list) and len(v)) or (isinstance(v,dict) and v)]
    sz=d.get("itemSize") or {}
    row={"path_id":pid,"asset_name":d.get("m_Name"),"display_name":nm,"description":d.get("description"),"category":cat,"source_pool":"resources.assets/cowsins.Weapon_SO","catalog_index":arsenal.index(a) if a else "","arsenal_item":it["path_id"] if False else (next((k for k,v in items.items() if v.get("displayName")==it.get("displayName")), "") if isinstance(it,dict) else ""),
         "special_kind":(["None"]+["Knife","Axe","Shovel","Grenade","Flash","Smoke","C4"])[it["special"]] if isinstance(it,dict) else "","shoot_style":styles[d.get("shootStyle",0)] if 0<=d.get("shootStyle",0)<4 else d.get("shootStyle"),"shoot_method":methods[d.get("shootMethod",0)] if 0<=d.get("shootMethod",0)<4 else d.get("shootMethod"),"reload_style":d.get("reloadStyle"),"preset":d.get("presetName"),
         "icon":ptr_name(d.get("icon")),"pickup_graphic":ptr_name(d.get("pickUpGraphics")),"weapon_object_pid":(d.get("weaponObject") or {}).get("path_id",""),"weapon_object_name":ptr_name(wi.get("m_GameObject")),"world_model":ptr_name(it.get("worldModel")) if isinstance(it,dict) else "","runtime_usage_refs":"; ".join(usage.get(pid,[])),
         "item_size":f"{sz.get('x')}x{sz.get('y')}"}
    for k in fields:
        if k in row: continue
        v=d.get({"fire_rate":"fireRate","reload_time":"reloadTime","empty_reload_time":"emptyReloadTime","magazine_size":"magazineSize","bullets_per_fire":"bulletsPerFire","ammo_cost_per_fire":"ammoCostPerFire","bullet_range":"bulletRange","infinite_bullets":"infiniteBullets","limited_magazines":"limitedMagazines","total_magazines":"totalMagazines","damage_per_bullet":"damagePerBullet","damage_per_hit":"damagePerHit","critical_damage_multiplier":"criticalDamageMultiplier","penetration_amount":"penetrationAmount","penetration_damage_reduction":"penetrationDamageReduction","attack_rate":"attackRate","attack_range":"attackRange","hit_delay":"hitDelay","aiming_fov":"aimingFOV","allow_aim":"allowAim","apply_bullet_spread":"applyBulletSpread","spread_amount":"spreadAmount","aim_spread_amount":"aimSpreadAmount","weight_multiplier":"weightMultiplier","max_stack":"maxStack"}.get(k,k))
        if k=="arrow_audio_shooting_count": v=audio_counts.get("shooting",0)
        if k=="arrow_audio_fields": v=";".join(audio_fields)
        row[k]="" if v is None else v
    if pid==85349: row["notes"]="also CFNanoAssets.blades; CFNanoHeroCatalog 内置名字 Hero Dual Kukri"
    elif pid==85350: row["notes"]="CFNanoAssets.claws 生化幽灵爪"
    elif pid==85266: row["notes"]="MechanicHero 副武器槽（alternateWeapon）"
    elif pid==85319: row["notes"]="MechanicWomanHero 副武器槽（alternateWeapon）"
    elif pid==85327: row["notes"]="CFSubtletyHeroData.weapons[2]，冰飞刀；不在 CFNanoHeroCatalog 直接字段"
    rows.append(row)
# field order ensure all
cols=[k for k in fields if k in rows[0]]+[k for k in fields if k not in rows[0]]
def writecsv(path,rs,cols):
    with open(path,"w",newline="",encoding="utf-8-sig") as f:
        w=csv.DictWriter(f,fieldnames=cols,extrasaction="ignore"); w.writeheader(); w.writerows(rs)
writecsv(DATA/"weapons_all_resources.csv",rows,cols)
# catalog table
cat_rows=[]
for i,a in enumerate(arsenal):
    pid=int(a["weapon"]["path_id"]); r=next((x for x in rows if x["path_id"]==pid),None)
    if r:
        x={"catalog_index":i,"catalog_name":a["name"],"category":a["category"],"evidence":a["evidence"],"weapon_so_path_id":pid}; x.update(r); cat_rows.append(x)
    else: cat_rows.append({"catalog_index":i,"catalog_name":a["name"],"category":a["category"],"evidence":a["evidence"],"weapon_so_path_id":pid})
cc=list(dict.fromkeys(["catalog_index","catalog_name","category","weapon_so_path_id","display_name","evidence"]+cols))
writecsv(DATA/"weapons_catalog_61.csv",cat_rows,cc)
# extras not in catalog
catpids={int(a["weapon"]["path_id"]) for a in arsenal}
writecsv(DATA/"weapons_not_in_catalog.csv",[r for r in rows if r["path_id"] not in catpids],cols)
# legacy demo
leg=[]
for f in sorted((MB/"Weapon_SO").glob("*.json"), key=lambda x:int(x.stem)):
    pid=int(f.stem)
    if pid>=80000: continue
    d=J(f); leg.append({"path_id":pid,"asset_name":d.get("m_Name"),"display_name":d.get("_name"),"description":d.get("description"),"damage_per_bullet":d.get("damagePerBullet"),"magazine_size":d.get("magazineSize"),"bullet_range":d.get("bulletRange"),"shoot_style":d.get("shootStyle"),"shoot_method":d.get("shootMethod"),"preset":d.get("presetName"),"icon":ptr_name(d.get("icon"))})
if leg:
    with open(DATA/"weapons_sharedassets2_legacy.csv","w",newline="",encoding="utf-8-sig") as f:
        w=csv.DictWriter(f,fieldnames=list(leg[0].keys())); w.writeheader(); w.writerows(leg)
print("resources Weapon_SO rows",len(rows),"catalog rows",len(cat_rows),"not in catalog",len(rows)-len(cat_rows),"legacy",len(leg))
print("catalog categories",Counter(a["category"] for a in arsenal))
print("not in catalog:")
for r in rows:
    if r["path_id"] not in catpids: print(" ",r["path_id"],r["display_name"],"|",r["category"],"|",r["runtime_usage_refs"])