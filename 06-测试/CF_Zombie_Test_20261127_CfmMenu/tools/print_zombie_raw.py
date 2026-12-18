import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
d=json.loads((D/"zombie_catalogs_raw.json").read_text(encoding="utf-8"))["85344"]
print("n nano next skill abl weapon addHP cost nDmg hDmg resource | label | pose | fem | keys | rates reaches | body hands held icons")
for s in d["stages"]:
    body=s["body"].split(":")[-1].split("#")[0]; hands=s["hands"].split(":")[-1].split("#")[0]; held=",".join(x.split(":")[-1].split("#")[0] for x in s["held"])
    print(f"{s['nanoType']:>4} n{s['nextType']:>4} sk{s['skillId']:>4} ab{s['ability']:>3} w{s['weaponIndex']:>4} hp+{s['addHP']:>5} c{s['skillCost']:>5} d{s['normalDamage']:>5}/{s['heavyDamage']:<5} {s['resource']:<22} | {s['label']:<22} | {s['pose']:<10} | f{int(s['female'])} | {",".join(s['keys']):<8} | {s['normalRate']:.2f}/{s['heavyRate']:.2f} {s['normalReach']:.1f}/{s['heavyReach']:.1f} | {body} / {hands} / {held}")