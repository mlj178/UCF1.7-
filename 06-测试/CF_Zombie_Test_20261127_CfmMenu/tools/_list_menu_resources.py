import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
rows=list(csv.DictReader(open(D/"resources_container.csv",encoding="utf-8-sig")))
print("ResourceManager container entries",len(rows))
for r in rows:
    if r["resource_path"].startswith(("cfmenucfm/","cfmenu/")): print(r["resource_path"],r["path_id"])
print("--- key prefixes count ---")
from collections import Counter
c=Counter(r["resource_path"].split("/")[0] for r in rows)
print(c)