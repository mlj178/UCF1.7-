#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build zombie stage CSV tables from decoded catalog + typetree notices + localization."""
import csv, json, sys
from pathlib import Path
from collections import defaultdict, Counter
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"; MB=DATA/"mb_dump"
sys.stdout.reconfigure(encoding="utf-8")
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
raw=J(DATA/"zombie_catalogs_raw.json"); main=raw["85344"]; util=raw["85348"]
loc=J(DATA/"localization_catalog.raw.json")["entries"]
locmap={e["source"]:e for e in loc}
notices=J(MB/"CFZombieSkillNoticeCatalog"/"85347.json")["entries"]
# write notices csv
with open(DATA/"zombie_skill_notices.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=["nanoType","slot","skillId","nativeName","title","description","source","resource"]); w.writeheader()
    for e in notices: w.writerow({k:e.get(k,"") for k in w.fieldnames})
notice_map=defaultdict(dict)
for e in notices: notice_map[e["nanoType"]][e["slot"]]=e
# group notices native names per type
type_summary={}
for t,slots in sorted(notice_map.items()):
    type_summary[t]=slots
by={s["nanoType"]:s for s in main["stages"]}
choices=set(main["choices"]); excl={22,23,24,34,35,36,71,75,95,96,97,98}
selectable=[t for t in main["choices"] if t in by and t not in excl]
normal=[t for t in selectable if "Terminator" not in by[t]["resource"]]
master=[t for t in selectable if "Terminator" in by[t]["resource"] and t not in (16,28,31)]
pools={}
for t in selectable: pools.setdefault(t,[]).append("test_all")
for t in normal: pools.setdefault(t,[]).append("normal_respawn")
for t in (16,28,31): pools.setdefault(t,[]).append("initial_terminator")
for t in master: pools.setdefault(t,[]).append("master_terminator")
# evolution rank per code
def evo_rank(t):
    seen=set(); num=1; stage=by.get(t)
    while stage and stage["nanoType"] not in seen:
        seen.add(stage["nanoType"])
        pred=next((s for s in main["stages"] if s["nextType"]==stage["nanoType"] and s["resource"]==stage["resource"] and s["nanoType"]!=stage["nanoType"]),None)
        if not pred: break
        num+=1; stage=pred
    return num
def behavior(skillId):
    return {110:1,111:1,112:1,113:1,114:3,116:56,117:89,118:10,119:77}.get(skillId,skillId)
def eff_cost(s,slot):
    res=s["resource"]; beh=behavior(s["skillId"]); t=s["nanoType"]
    if t==108: return s["skillCost"]
    if res.startswith("VoidTerminator"): return 0
    if res.startswith("OutlawTerminator"): return 1000
    if res=="ArmoredTerminator" and slot==0: return 0
    if res.startswith("QueenTerminator"): return 1000 if slot==0 else 500
    if beh==94: return 1200
    if beh in (121,125): return 0
    return s["skillCost"]
def names(p): return p.split(":")[-1].split("#")[0] if p else ""
incoming=defaultdict(list)
for s in main["stages"]:
    if s["nextType"]>0: incoming[s["nextType"]].append(s["nanoType"])
rows=[]
for s in main["stages"]:
    t=s["nanoType"]; loc_e=locmap.get(s["label"]);
    if s["label"]=="Lu Bu · Preview": loc_e=None
    ns=notice_map.get(t,{})
    def sk(slot,k): return ns.get(slot,{}).get(k,"")
    row={"nanoType":t,"nextType":s["nextType"],"evolution_rank":evo_rank(t),"resource":s["resource"],"label":s["label"],"label_en":loc_e.get("en") if loc_e else "","label_zh":loc_e.get("zh") if loc_e else "","pose":s["pose"],"source_note":s["source"],"female":s["female"],"skillId_raw":s["skillId"],"behavior_skill":behavior(s["skillId"]),"ability":s["ability"],"weaponIndex":s["weaponIndex"],"addHP":s["addHP"],"skillCost_field":s["skillCost"],"skillCost_slot0_effective":eff_cost(s,0),"skillCost_slot1_effective":eff_cost(s,1),"normalDamage":s["normalDamage"],"heavyDamage":s["heavyDamage"],"normalRate":round(s["normalRate"],3),"heavyRate":round(s["heavyRate"],3),"normalReach":round(s["normalReach"],2),"heavyReach":round(s["heavyReach"],2),"keys":",".join(k for k in s["keys"] if k),"skill0_native":sk(0,"nativeName"),"skill0_title":sk(0,"title"),"skill0_desc":sk(0,"description"),"skill1_native":sk(1,"nativeName"),"skill1_title":sk(1,"title"),"skill1_desc":sk(1,"description"),"notice_title0_source":sk(0,"title"),"in_choices":t in choices,"is_selectable":t not in excl and t in by,"selection_pools":";".join(pools.get(t,[])),"next_target_of":";".join(str(x) for x in incoming.get(t,[])),"body":names(s["body"]),"hands":names(s["hands"]),"held":";".join(names(x) for x in s["held"]),"icons":";".join(names(x) for x in s["icons"]),"keyIcons":";".join(names(x) for x in s["keyIcons"]),"passiveIcon":names(s["passiveIcon"]),"hpBackground":names(s["hpBackground"]),"hpLine":names(s["hpLine"]),"hpEffect":names(s["hpEffect"]),"keyIcons":";".join(names(x) for x in s["keyIcons"])}
    rows.append(row)
cols=list(rows[0].keys())
with open(DATA/"zombie_stages.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=cols); w.writeheader(); w.writerows(rows)
# utilities
with open(DATA/"zombie_utilities.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=cols); w.writeheader()
    for s in util["stages"]:
        row={k:"" for k in cols}; row.update({"nanoType":s["nanoType"],"nextType":s["nextType"],"resource":s["resource"],"label":s["label"],"pose":s["pose"],"skillId_raw":s["skillId"],"behavior_skill":behavior(s["skillId"]),"normalDamage":s["normalDamage"],"heavyDamage":s["heavyDamage"],"body":names(s["body"]),"hands":names(s["hands"]),"keys":",".join(s["keys"]),"skillCost_field":s["skillCost"],"source_note":"from CFZombieUtilities (loaded separately as CFZombieCatalog)"}); w.writerow(row)
# summary checks
missing_notice=[r["nanoType"] for r in rows if not r["skill0_native"] and not r["skill1_native"]]
print("stages",len(rows),"with notice",len(rows)-len(missing_notice),"missing notice for",missing_notice)
print("selectable",len(selectable),"normal",len(normal),"master",len(master))
print("unselectable but in choices",sorted(choices-excl-set(selectable)))
print("skill native counts across stage rows:")
cc=Counter()
for r in rows:
    for slot in ("skill0","skill1"):
        nm=r[slot+"_native"]
        if nm: cc[(r["label"],nm,r[slot+"_title"])]+=1
for k,v in sorted(cc.items()): print(" ",v,k)
print("missing zh mapping:",[(r["nanoType"],r["label"]) for r in rows if not r["label_zh"]])
print("female stages count",sum(1 for r in rows if r["female"]),"resources distinct",len(set(r["resource"] for r in rows)))