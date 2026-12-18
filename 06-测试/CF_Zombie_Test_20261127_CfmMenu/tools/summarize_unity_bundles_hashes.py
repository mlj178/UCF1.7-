import json,sys,hashlib,os,time
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
s=json.loads((D/"unity_files_summary.json").read_text(encoding="utf-8"))
print("UNITY",s["unity_version"],"files",len(s["files"]))
for k,v in s["files"].items():
    if not k.startswith("alt") and len(k)>60: print(k.split("/")[-1],v["objects"],v["types"])
G=Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
rows=[]
for rel in ["CrossFire.exe","UnityPlayer.dll","CrossFire_Data/Managed/Assembly-CSharp.dll","CrossFire_Data/Managed/CFM.MonkeyKing.Runtime.dll","CrossFire_Data/Managed/CFPorter.Runtime.dll","CrossFire_Data/globalgamemanagers","CrossFire_Data/resources.assets","CrossFire_Data/sharedassets1.assets","CrossFire_Data/StreamingAssets/aa/catalog.bin"]:
    p=G/rel; h=hashlib.sha256(); f=p.open("rb")
    while True:
        b=f.read(1<<20)
        if not b: break
        h.update(b)
    rows.append((rel,p.stat().st_size,h.hexdigest()))
import csv
with open(D/"hashes_sha256.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.writer(f); w.writerow(["rel_path","bytes","sha256"]); w.writerows(rows)
for r in rows: print(r)