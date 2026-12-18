#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build roster CSV tables from decoded CFCharacterRoster + related dumped components."""
import csv,json,sys
from pathlib import Path
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"; MB=DATA/"mb_dump"
sys.stdout.reconfigure(encoding="utf-8")
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
roster=J(DATA/"character_roster_raw.json")["entries"]
arms={a["path_id"]:a for a in J(DATA/"arm_model_skins.json")}
native={88600:(36639,"SWAT GR • original CF",87539),86641:(41760,"OMOH BL • original CF",88195),86534:(52513,"SOV GR original CF",88468),85689:(37535,"SOV BL original CF",86525),87161:(43360,"MOS GR original CF",85988),88054:(31366,"MOS BL original CF",86888),86449:(45255,"SWAT_Elite GR original CF",85882),88137:(44271,"SWAT_Elite BL original CF",87055),88165:(27760,"Ixions GR original CF",88443),88250:(52061,"Ixions BL original CF",86090),86115:(37172,"BOPE GR original CF",86474),86625:(44819,"BOPE BL original CF",88498),86151:(33557,"FoxHowl GR original CF",86975),87781:(39300,"FoxHowl BL original CF",86869),86517:(49538,"DX GR original CF",86972),87923:(25738,"DX BL original CF",86760),85869:(52110,"GSG9 GR original CF",85990),87626:(46139,"GSG9 BL original CF",87458)}
def pid(s): return int(s.rsplit("#",1)[1]) if s and "MonoBehaviour" in s else 0
def nm(s): return s.split(":")[-1].rsplit("#",1)[0] if s else ""
rows=[]
for i,e in enumerate(roster):
    for team in ("GR","BL"):
        s=e[team.lower()]; botpid=pid(s["bot"]); r=J(MB/"CFBotAgent"/f"{botpid}.json"); anim=J(MB/"CFBotAnimation"/f"{r['animationPlayer']['path_id']}.json"); legpid=pid(s["legs"]); leg=J(MB/"CFPlayerLegModel"/f"{legpid}.json"); armid=pid(s["arms"]); arm=arms.get(armid) or {};
        meshes=[p["mesh"]["name"] if p.get("mesh") else "" for p in arm.get("parts",[])]; bones=[len(p.get("boneNames",[])) for p in arm.get("parts",[])]
        np=native.get(botpid,(0,"",""));
        rig="无显式覆盖(默认prefab)" if armid==0 else ("女款前臂/手部模型 WOMAN" if "WOMAN" in arm.get("source","") else "男款前臂/手部模型 MAN")
        rows.append({"entry_index":i,"id":e["id"],"label":e["label"],"team":team,"menu_display_name":("SWAT" if team=="GR" else "OMOH") if e["id"]=="default" else e["label"],"rig_class":rig,"bot_component_pid":botpid,"bot_prefab_gameobject":r["m_GameObject"]["name"],"bot_maxHealth":r.get("maxHealth"),"bot_maxArmor":r.get("maxArmor"),"bot_weapon_SO_pid":(r.get("weapon") or {}).get("path_id"),"native_model_component_pid":anim.get("native",{}).get("path_id"),"native_model_gameobject_pid":np[0],"native_model_name":np[1],"legs_component_pid":legpid,"legs_gameobject":leg.get("m_GameObject",{}).get("name"),"legs_animation_pid":(leg.get("animationPlayer") or {}).get("path_id"),"bot_pose":anim.get("pose"),"arm_skin_pid":armid or "","arm_skin_source":arm.get("source",""),"arm_meshes":"; ".join(meshes),"arm_bone_counts":"/".join(str(x) for x in bones),"arm_material":nm(s["armMaterial"]),"hand_material":nm(s["handMaterial"]),"hp_background_sprite":nm(s["hpBackground"]),"hp_fill_sprite":nm(s["hpFill"]),"hp_line_sprite":nm(s["hpLine"]),"portrait_texture_key":f"CFMenuCFM/Portraits/{team}/{e['id']}","voice_binding":""})
cols=list(rows[0].keys())
with open(DATA/"characters_roster.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=cols); w.writeheader(); w.writerows(rows)
# arm skins refs
with open(DATA/"arm_model_skins.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=["path_id","source","part","mesh","bone_count","bone_names"]); w.writeheader()
    for a in arms.values():
        for p in a["parts"]: w.writerow({"path_id":a["path_id"],"source":a["source"],"part":"hand" if p["hand"] else "arm","mesh":(p["mesh"] or {}).get("name",""),"bone_count":len(p["boneNames"]),"bone_names":";".join(p["boneNames"])})
print("rows",len(rows),"entries",len(roster))
from collections import Counter
print(Counter(r["rig_class"] for r in rows))