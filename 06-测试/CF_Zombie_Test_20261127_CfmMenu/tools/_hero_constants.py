import re,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
P=Path(__file__).resolve().parent.parent/"evidence"/"decompiled"/"Assembly-CSharp"
files=["CFGhostBladeSkills","CFDevilHunterSkills","CFMasterHeroSkills","CFMasterHunterUnitySkill","CFAsceticHeroSkills","CFMysticHeroSkills","CFMechanicHeroSkills","CFSubtletyHeroSkills","CFSubtletyDagger","CFSubtletyBoomerang","CFSubtletyFrozen","CFNezhaSkills","CFNezhaBurn","CFNezhaWave","CFTopMasterGrenadeSkills","CFTopGravityField","CFSunWuKongSkill","CFMasterHeroSkill","CFHeroDashMotion","CFMechanicTurret","CFMechanicArcane","CFMysticIcePrison","CFMysticColdBurst","CFMasterSwordAuraFit","CFBladeHeroPVFit"]
for name in files:
    hits=list(P.rglob(name+".cs"))
    if not hits: print("MISSING",name); continue
    t=hits[0].read_text(encoding="utf-8")
    print("=====",name,"("+str(len(t.splitlines()))+" lines) =====")
    for i,l in enumerate(t.splitlines(),1):
        if re.search(r"\b(const|static readonly)\b",l) and "=" in l or re.match(r"\s*public\s+(float|int|bool|string)\s+\w+\s*=\s*[^;]+;",l) and re.search(r"\d",l):
            print(f"  {i}: {l.strip()[:210]}")