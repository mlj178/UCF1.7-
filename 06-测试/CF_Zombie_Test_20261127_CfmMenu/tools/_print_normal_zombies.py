import csv,sys,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
zs=list(csv.DictReader(open(D/"zombie_stages.csv",encoding="utf-8-sig")))
for res in ["RedNano","HulkNano","CrazyNano","SmokeNano","AssassinNano","JiangshiNano","SpiderNano","FakeNano","PsychoNano","RedNanoClassic"]:
    ss=[r for r in zs if r["resource"]==res]
    print("==",res,ss[0]["label_zh"],"order",[r["nanoType"] for r in ss])
    for r in ss: print("  ",r["nanoType"],"rank",r["evolution_rank"],"next",r["nextType"],"beh",r["behavior_skill"],"keys",r["keys"],"notices",r["skill0_native"],r["skill1_native"],"addHP",r["addHP"],"rates",r["normalRate"],r["heavyRate"],"reach",r["normalReach"],r["heavyReach"],"body",r["body"],"hands",r["hands"],"held",r["held"],"icon0",r["icons"].split(";")[0] if r["icons"] else "", "passive",r["passiveIcon"])