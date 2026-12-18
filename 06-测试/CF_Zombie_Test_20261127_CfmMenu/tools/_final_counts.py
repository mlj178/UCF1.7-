import csv,sys,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
z=list(csv.DictReader(open(D/"zombie_stages.csv",encoding="utf-8-sig")))
print("term rows",sum("Terminator" in r["resource"] for r in z),"nont",sum("Terminator" not in r["resource"] for r in z),"resource names",len(set(r["resource"] for r in z)))
h=list(csv.DictReader(open(D/"heroes_catalog.csv",encoding="utf-8-sig")))
print("female heroes",sum(r["female"]=="True" for r in h),[r["zh_label"] or r["label"] for r in h if r["female"]=="True"])
w=list(csv.DictReader(open(D/"weapons_catalog_61.csv",encoding="utf-8-sig")))
print("nonblank fire",sum(bool(r["fire_rate"]) for r in w),"len",len(w))
# folder size categories
doc=Path(__file__).resolve().parent.parent
for sub in ["data","evidence","tools",""]:
    p=doc/sub if sub else doc
    fs=[x for x in p.rglob("*") if x.is_file() and (sub or x.parent==doc)]
    print(sub or "root docs",len(fs),round(sum(x.stat().st_size for x in fs)/1048576,2),"MiB")