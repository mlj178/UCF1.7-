import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
rows=list(csv.DictReader(open(D/"file_inventory.csv",encoding="utf-8-sig")))
for r in rows:
    p=r["rel_path"]
    if p.startswith("CrossFire_Data/") and "/" not in p[len("CrossFire_Data/"):]: print(f"{int(r['bytes']):>10} {p}")
print("--- bundles ---")
for r in rows:
    if r["ext"] in (".bundle",): print(f"{int(r['bytes']):>10} {r['rel_path']}")