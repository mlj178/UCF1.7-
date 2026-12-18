import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
rows=list(csv.DictReader(open(D/"resources_container.csv",encoding="utf-8-sig")))
for team in ("gr","bl"):
    print(team,[(r["resource_path"].split("/")[-1],r["path_id"]) for r in rows if r["resource_path"].startswith("cfmenucfm/portraits/"+team+"/")])
# also verify role paths?