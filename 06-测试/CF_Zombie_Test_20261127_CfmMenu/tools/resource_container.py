import UnityPy, sys, json, csv
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data"
OUT=Path(__file__).resolve().parent.parent/"data"
e=UnityPy.load(D+r"\globalgamemanagers")
rows=[]
for o in e.objects:
    if o.type.name=="ResourceManager":
        d=o.read_typetree()
        for name,ptr in d["m_Container"]:
            rows.append((name,ptr.get("m_FileID"),ptr.get("m_PathID")))
with open(OUT/"resources_container.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.writer(f); w.writerow(["resource_path","file_id","path_id"]); w.writerows(rows)
print("entries",len(rows))
print("file_id counts", {k:sum(1 for r in rows if r[1]==k) for k in sorted(set(r[1] for r in rows))})
for r in rows:
    if any(x in r[0].lower() for x in ["roster","zombie","nano","hero","arsenal","subtlety","ascetic","damage","motion","character","fx","weapon","skill","assets","map","mode","config","l10n","voice","sound","icon"]): print(r)