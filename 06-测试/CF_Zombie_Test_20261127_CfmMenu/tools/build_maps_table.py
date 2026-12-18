#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build maps.csv from scenes, BuildSettings order and inventory."""
import csv,json,sys
from pathlib import Path
from collections import Counter
sys.stdout.reconfigure(encoding="utf-8")
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
build=["Assets/CFGame/Scenes/CF_MainMenu.unity","Assets/CFGame/Scenes/CF_Pyramid20_TDM.unity","Assets/CFBots/Scenes/CF_Bot_Training.unity","Assets/Cowsins/Demo/MainMenu.unity","Assets/Cowsins/Demo/MovementShowroom.unity","Assets/Cowsins/Demo/Showroom.unity","Assets/CFGame/Scenes/CF_TransportShip20_TDM.unity","Assets/CFGame/Scenes/CF_BootCamp_TDM.unity","Assets/CFGame/Scenes/CF_SubmarineBay_TDM.unity","Assets/CFGame/Scenes/CF_Fortress_TDM.unity","Assets/CFGame/Scenes/CF_KhuVuc13_TDM.unity","Assets/CFGame/Scenes/CF_TruongBinh_TDM.unity"]
menu_titles=["KIM TỰ THÁP 2.0","TÀU CHỞ HÀNG 2.0","BOOTCAMP","SUBMARINE BAY","FORTRESS","KHU VỰC 13 · WORKSHOP","TRẬN TRƯỜNG BÌNH · WORKSHOP"]
menu_paths=["Assets/CFGame/Scenes/CF_Pyramid20_TDM.unity","Assets/CFGame/Scenes/CF_TransportShip20_TDM.unity","Assets/CFGame/Scenes/CF_BootCamp_TDM.unity","Assets/CFGame/Scenes/CF_SubmarineBay_TDM.unity","Assets/CFGame/Scenes/CF_Fortress_TDM.unity","Assets/CFGame/Scenes/CF_KhuVuc13_TDM.unity","Assets/CFGame/Scenes/CF_TruongBinh_TDM.unity"]
inv={r["rel_path"]:int(r["bytes"]) for r in csv.DictReader(open(DATA/"file_inventory.csv",encoding="utf-8-sig"))}
idx=list(csv.DictReader(open(DATA/"unity_object_index.csv",encoding="utf-8-sig")))
rows=[]
for i,path in enumerate(build):
    name=f"level{i}"; rec=J(DATA/"scene_dump"/f"{name}.json"); types=Counter(rec["types"])
    mi=rec["mapinfo"][0]["data"] if rec["mapinfo"] else {}
    bm=rec["botmatch"][0]["data"] if rec["botmatch"] else {}
    shared=f"sharedassets{i}.assets"
    shared_types=Counter(r["type"] for r in idx if r["source_file"]==shared)
    role="CF主菜单/大厅" if i==0 else ("CF战斗地图(TDM文件名,菜单可选)" if i in (1,6,7,8,9,10,11) else ("训练场" if i==2 else "Cowsins演示残留场景"))
    custom=Counter(r["script_class"] for r in idx if r["source_file"]==name and r["type"]=="MonoBehaviour" and (r["script_class"].startswith("CF") or r["script_class"].startswith("cowsins")))
    markers={k:v for k,v in custom.items() if "CFSourceMarker" in k or "CFSourceLadder" in k or k=="CFBots.CFCampPoint" or k=="CFMaps.CFEerieLampFlicker"}
    row={"level_file":name,"build_index":i,"scene_path":path,"role":role,"in_cfm_map_list":path in menu_paths,"cfm_map_index":menu_paths.index(path) if path in menu_paths else "","cfm_map_title":menu_titles[menu_paths.index(path)] if path in menu_paths else "","mapinfo_displayName":mi.get("displayName",""),"sourceMap":mi.get("sourceMap",""),"mapScale":mi.get("mapScale",""),"level_bytes":inv.get(f"CrossFire_Data/{name}",0),"level_resS_bytes":inv.get(f"CrossFire_Data/{name}.resS",0),"sharedassets_file":"sharedassets"+str(i)+".assets","sharedassets_bytes":inv.get(f"CrossFire_Data/{shared}",0),"sharedassets_resS_bytes":inv.get(f"CrossFire_Data/{shared}.resS",0),"scene_objects":sum(types.values()),"scene_GameObject":types.get("GameObject",0),"scene_MonoBehaviour":types.get("MonoBehaviour",0),"scene_MeshRenderer":types.get("MeshRenderer",0),"scene_MeshFilter":types.get("MeshFilter",0),"scene_SkinnedMeshRenderer":types.get("SkinnedMeshRenderer",0),"scene_Animator":types.get("Animator",0),"shared_Mesh":shared_types.get("Mesh",0),"shared_Material":shared_types.get("Material",0),"shared_Texture2D":shared_types.get("Texture2D",0),"shared_AudioClip":shared_types.get("AudioClip",0),"shared_NavMeshData":shared_types.get("NavMeshData",0),"botmatch_grCount":bm.get("grCount",""),"botmatch_blCount":bm.get("blCount",""),"botmatch_ability":bm.get("ability",""),"botmatch_autoStart":bm.get("autoStart",""),"botmatch_respawn":bm.get("respawn",""),"botmatch_respawnSeconds":bm.get("respawnSeconds",""),"grSpawns_count":len(bm.get("grSpawns",[])),"blSpawns_count":len(bm.get("blSpawns",[])),"patrolPoints_count":len(bm.get("patrolPoints",[])),"grYaw_count":len(mi.get("grYaw",[])),"blYaw_count":len(mi.get("blYaw",[])),"markers":json.dumps(markers,ensure_ascii=False)}
    rows.append(row)
cols=list(rows[0].keys())
with open(DATA/"maps.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=cols); w.writeheader(); w.writerows(rows)
for r in rows: print(r["level_file"],r["cfm_map_title"],r["mapinfo_displayName"],r["sourceMap"],r["mapScale"],"spawns",r["grSpawns_count"],r["blSpawns_count"],"patrol",r["patrolPoints_count"],"counts",r["botmatch_grCount"],r["botmatch_blCount"],"yaw",r["grYaw_count"],r["blYaw_count"],"levelMB",round(r["level_bytes"]/1048576,2),round(r["level_resS_bytes"]/1048576,2),"sharedMB",round(r["sharedassets_bytes"]/1048576,2),round(r["sharedassets_resS_bytes"]/1048576,2),"mesh",r["shared_Mesh"],"MR",r["scene_MeshRenderer"],"markers",r["markers"])