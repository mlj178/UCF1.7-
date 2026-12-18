import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
zs=list(csv.DictReader(open(D/"zombie_stages.csv",encoding="utf-8-sig")))
groups=[]
for r in zs:
    if "Terminator" in r["resource"] and (not groups or groups[-1][0]!=r["resource"]): groups.append((r["resource"],[]))
    if "Terminator" in r["resource"]: groups[-1][1].append(r)
for res,ss in groups:
    r=ss[0]
    print(f"{res:<28} n={len(ss)} ids={[x['nanoType'] for x in ss]} zh={r['label_zh']} female={r['female']} keys={r['keys']} beh={sorted(set(x['behavior_skill'] for x in ss))} skills={sorted(set(x['skill0_native']+'/'+x['skill1_native'] for x in ss))} addHP={[x['addHP'] for x in ss]} dmg={r['normalDamage']}/{r['heavyDamage']} rates={sorted(set(x['normalRate']+'/'+x['heavyRate'] for x in ss))} reach={r['normalReach']}/{r['heavyReach']} pools={sorted(set(p for x in ss for p in x['selection_pools'].split(';') if p))}")