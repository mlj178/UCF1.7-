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
    d["alternateRanged"]=r.boolean(); d["sniper"]=r.boolean(); r.align(4)
    for k in ["capacity","pellets"]: d[k]=r.i32()
    for k in ["gunDamage","fireInterval","knockback","meleeReach"]: d[k]=r.f32()
    d["female"]=r.boolean(); r.align(4)
    d["weapon"]=pptr_str(r.pptr()); d["alternateWeapon"]=pptr_str(r.pptr())
    d["ranged"]=r.boolean(); d["magic"]=r.boolean(); r.align(4)
    return d
for pid in [85337]:
    b=raw_obj(pid); r=R(b); r.i32() # skip m_EditorClassIdentifier? wait ScriptableObject starts fields directly?
    # check first ints
    print("first 24 bytes",b[:24].hex(" "))