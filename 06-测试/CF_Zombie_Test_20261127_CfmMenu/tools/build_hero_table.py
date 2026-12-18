#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build hero catalog CSV from decoded CFNanoHeroCatalog + localization + runtime HP rules."""
import csv,json,sys
from pathlib import Path
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"; MB=DATA/"mb_dump"
sys.stdout.reconfigure(encoding="utf-8")
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
cat=J(DATA/"nano_hero_catalog_raw.json")["profiles"]
loc={e["source"]:e for e in J(DATA/"localization_catalog.raw.json")["entries"]}
retired={"MasterHunterDragon","MasterHunterPhantom","MasterHeroTerracotta","HeroVeteran"}
unity_hp=[9000,7000,9000,1400,9000,15000,13000,13000,0,14000]
orig_hp={0:11500,1:7000,2:7000,3:14000,4:7000,5:15000,6:12000,7:13000,8:14000,9:12000,10:6000,11:9000,12:7000,13:0,14:12840,15:13000,16:13000,17:14000,18:0,19:13000,20:0,21:0}
# OriginalRules.Read field0 by kind enum index: see source note; keys above correspond to CFNanoHeroKind numeric indices, not catalog offsets
def effective_hp(kind):
    if kind<len(unity_hp) and unity_hp[kind]>0: return unity_hp[kind],"CFNanoUnityRules.hp[kind] (overrides)"
    if orig_hp.get(kind,0)>0: return orig_hp[kind],"CFNanoOriginalRules.Read(kind,0)"
    return 7500,"config.heroHP default"
wmap={int(r["path_id"]):r["display_name"] for r in csv.DictReader(open(DATA/"weapons_all_resources.csv",encoding="utf-8-sig"))}
def ns(x):
    if not x: return ""
    if isinstance(x,str):
        t=x.split("#")[0]
        return t.split(":")[-1] if ":" in t else t
    return x.get("name","")
def nm(x):
    if not x: return ""
    if isinstance(x,str):
        pid=x.rsplit("#",1)[-1]
        if x.startswith("MonoBehaviour:cowsins.Weapon_SO#"): return wmap.get(int(pid),x)
        return ns(x)
    return x.get("name","")
rows=[]
for i,p in enumerate(cat):
    l=loc.get(p["label"]); hp,src=effective_hp(p["kind"])
    rows.append({"catalog_order":i,"kind":p["kind"],"enumName":p["kindName"],"in_catalog":True,"retired_flag":p["kindName"] in retired,"label":p["label"],"en_label":l.get("en","") if l else "","zh_label":l.get("zh","") if l else "","display_label_note":"CFNanoHeroSelection.DisplayLabel returns Na Tra · Nezha for this kind" if p["kindName"]=="BlazeHeroNezha" else ("no localization entry; UI falls back to raw label" if not l else ""),"source":p["source"],"pose":p["pose"],"attackSuffix":p["attackSuffix"],"skillClip":p["skillClip"],"skillHint":p["skillHint"],"female":p["female"],"damage_profile":p["damage"],"heavyDamage_profile":p["heavyDamage"],"gunDamage_profile":p["gunDamage"],"fireInterval":p["fireInterval"],"capacity":p["capacity"],"pellets":p["pellets"],"knockback":p["knockback"],"meleeReach":p["meleeReach"],"normalRate":p["normalRate"],"heavyRate":p["heavyRate"],"cooldown_profile":p["cooldown"],"ranged":p["ranged"],"alternateRanged":p["alternateRanged"],"sniper":p["sniper"],"magic":p["magic"],"alternatePose":p["alternatePose"],"effective_HP_default_originalRules":hp,"effective_HP_source":src,"body":nm(p["body"]),"hands":nm(p["hands"]),"held":nm(p["held"]),"sentry":nm(p["sentry"]),"arms_skin":nm(p["arms"]),"armMaterial":nm(p["armMaterial"]),"handMaterial":nm(p["handMaterial"]),"weapon_SO":nm(p["weapon"]),"alternateWeapon_SO":nm(p["alternateWeapon"]),"projectileSound":nm(p["projectileSound"]),"impactSound":nm(p["impactSound"]),"utilitySound":nm(p["utilitySound"]),"swings":";".join(nm(x) for x in p["swings"]),"alternateHands":";".join(nm(x) for x in p["alternateHands"]),"alternateHeld":";".join(nm(x) for x in p["alternateHeld"]),"skillHands":nm(p["skillHands"]),"utilityHands":nm(p["utilityHands"]),"skillHeld":nm(p["skillHeld"]),"utilityHeld":nm(p["utilityHeld"]),"projectileModel":nm(p["projectileModel"])})
cols=list(rows[0].keys())
with open(DATA/"heroes_catalog.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=cols); w.writeheader(); w.writerows(rows)
print("heroes",len(rows),"female",sum(r["female"] for r in rows),"ranged",sum(r["ranged"] for r in rows),"missing zh",[r["label"] for r in rows if not r["zh_label"]])
for r in rows: print(r["kind"],r["enumName"],"|",r["zh_label"],"|",r["label"],"| female",r["female"],"| HP",r["effective_HP_default_originalRules"],"| prof dmg",r["damage_profile"],r["heavyDamage_profile"],"gun",r["gunDamage_profile"],"cap",r["capacity"],"rate",r["normalRate"],r["heavyRate"],"cd",r["cooldown_profile"],"| weapon",r["weapon_SO"])