import sys,re,os
from pathlib import Path
from collections import defaultdict
sys.stdout.reconfigure(encoding="utf-8")
P=Path(__file__).resolve().parent.parent/"evidence"/"decompiled"/"Assembly-CSharp"
kinds=["HumanBoss","Savior","WomanHumanBoss","GhostBlade","DevilHunter","MasterHumanHero","MasterHunter","AsceticHero","MysticHero","MechanicHero","MasterHunterDragon","TopMasterHero","SubtletyHero","MasterHunterPhantom","MechanicWomanHero","MasterHeroAssassin","MasterHeroTerracotta","BlazeHeroNezha","HeroVeteran","AsceticHeroSavageFist","HumanHeroTerminator","SunWuKong"]
docs={}
for f in P.rglob("*.cs"):
    docs[f]=f.read_text(encoding="utf-8",errors="replace")
for k in kinds:
    hits=[]
    for f,t in docs.items():
        if f.stem in ("CFNanoHeroCatalog","CFNanoHeroKind","CFNanoOriginalHudArt","CFNanoHeroSelection","CFNanoVisual","CFHeroFxAudit"): continue
        n=len(re.findall(r"CFNanoHeroKind\."+k+r"\b",t))
        if n: hits.append(f.name+":"+str(n))
    print(k,"=>",", ".join(hits))