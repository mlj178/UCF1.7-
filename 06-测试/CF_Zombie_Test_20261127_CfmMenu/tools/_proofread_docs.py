import re,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent
pats=["CFNanoZombieSpecial","CFNanoSpecial","CFAIAscetic","CFAIScetic","ReviveSpacing","CFNClassic","Monо","CFNanoSkill","CFTeamViewmode","CFSublety","CFNanoProfile","CFNanoCombatArt","CFNanoCombatHUD","CFHeroWeaponEffects","CFZombieHudResources","守卫者"]
for f in sorted(D.glob("*.md")):
    t=f.read_text(encoding="utf-8")
    for pat in pats:
        for m in re.finditer(pat,t):
            s=max(0,m.start()-28); print(f.name,pat,":",repr(t[s:m.end()+35]))
# print selected patched passages
for fn,key in [("04-生化幽灵清单与评估.md","重生改职业"),("04-生化幽灵清单与评估.md","VoidTerminator15"),("05-超级终结者清单与评估.md","统计口径"),("05-超级终结者清单与评估.md","普通感染体成为终结者"),("07-模式与系统机制.md","通用Active类"),("08-资源结构、工具与迁移初判.md","引擎代差")]:
    t=(D/fn).read_text(encoding="utf-8"); i=t.find(key); print("---",fn,key,"---"); print(t[max(0,i-20):i+430].replace("\n"," "))