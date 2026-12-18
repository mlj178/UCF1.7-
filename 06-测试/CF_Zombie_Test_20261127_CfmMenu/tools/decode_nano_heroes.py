import sys, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import *
KINDS=["HumanBoss","Savior","WomanHumanBoss","GhostBlade","DevilHunter","MasterHumanHero","MasterHunter","AsceticHero","MysticHero","MechanicHero","MasterHunterDragon","TopMasterHero","SubtletyHero","MasterHunterPhantom","MechanicWomanHero","MasterHeroAssassin","MasterHeroTerracotta","BlazeHeroNezha","HeroVeteran","AsceticHeroSavageFist","HumanHeroTerminator","SunWuKong"]
def prof(r):
    d={"kind":r.i32(),"kindName":None}
    d["kindName"]=KINDS[d["kind"]] if 0<=d["kind"]<len(KINDS) else f"?{d['kind']}"
    for k in ["label","source","pose","attackSuffix","skillClip","skillHint"]: d[k]=r.string()
    for k in ["body","hands","held","sentry","arms","armMaterial","handMaterial","projectileSound","impactSound","utilitySound"]: d[k]=pptr_str(r.pptr())
    d["swings"]=[pptr_str(p) for p in r.pptrarr()]
    for k in ["normalRate","heavyRate","damage","heavyDamage","cooldown"]: d[k]=r.f32()
    d["alternateHands"]=[pptr_str(p) for p in r.pptrarr()]
    d["alternateHeld"]=[pptr_str(p) for p in r.pptrarr()]
    for k in ["skillHands","utilityHands","skillHeld","utilityHeld","projectileModel"]: d[k]=pptr_str(r.pptr())
    d["alternatePose"]=r.string()
    d["alternateRanged"]=r.boolean(); d["sniper"]=r.boolean()
    for k in ["capacity","pellets"]: d[k]=r.i32()
    for k in ["gunDamage","fireInterval","knockback","meleeReach"]: d[k]=r.f32()
    d["female"]=r.boolean()
    d["weapon"]=pptr_str(r.pptr()); d["alternateWeapon"]=pptr_str(r.pptr())
    d["ranged"]=r.boolean(); d["magic"]=r.boolean()
    return d
for pid in [85337]:
    b=raw_obj(pid); r=R(b)
    n=r.i32(); print("pid",pid,"profiles",n,"rawlen",len(b))
    ps=[]
    for i in range(n):
        try: ps.append(prof(r))
        except Exception as e: print("ERR at",i,"pos",r.p,"rest",r.rest(),repr(e)); break
    print("consumed",r.p,"total",len(b),"rest",r.rest())
    dump_json({"path_id":pid,"profiles":ps,"consumed":r.p,"total":len(b)},"nano_hero_catalog_raw.json")
    for p in ps:
        print("==",p["kind"],p["kindName"],"|",p["label"],"|",p["source"],"|pose",p["pose"],"|skillClip",p["skillClip"],"|skillHint",p["skillHint"],"|female",p["female"],"|dmg",p["damage"],p["heavyDamage"],"gun",p["gunDamage"],"cap",p["capacity"],"pellets",p["pellets"],"int",p["fireInterval"],"rates",p["normalRate"],p["heavyRate"],"rc",p["ranged"],p["alternateRanged"],p["sniper"],"magic",p["magic"],"cd",p["cooldown"])
        print("    body",p["body"],"| hands",p["hands"],"| held",p["held"],"| weapon",p["weapon"],"| altWpn",p["alternateWeapon"],"| arms",p["arms"],"| sentry",p["sentry"])
        print("    altHands",p["alternateHands"],"altHeld",p["alternateHeld"],"skillHands",p["skillHands"],"utilityHands",p["utilityHands"],"skillHeld",p["skillHeld"],"utilityHeld",p["utilityHeld"],"proj",p["projectileModel"],"pose",p["alternatePose"],"swings",len(p["swings"]))
        print("    sfx proj=",p["projectileSound"],"impact=",p["impactSound"],"utility=",p["utilitySound"],"swings=",p["swings"])