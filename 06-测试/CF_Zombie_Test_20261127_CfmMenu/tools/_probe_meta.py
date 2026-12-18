import os, sys, json
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
G=Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
D=G/"CrossFire_Data"
for rel in ["app.info","boot.config","StreamingAssets/aa/settings.json","RuntimeInitializeOnLoads.json","ScriptingAssemblies.json"]:
    p=D/rel; b=p.read_bytes()
    print("====",rel,len(b),"bytes ====")
    try: print(b.decode("utf-8")[:3500])
    except Exception as e: print(b[:200], e)
print("=== dirs under Data ===")
for p in sorted(D.iterdir()):
    if p.is_dir():
        fs=[x for x in p.rglob("*") if x.is_file()]
        print(f"{sum(x.stat().st_size for x in fs):>12} {len(fs):>4} {p.name}")
print("=== StreamingAssets tree ===")
for p in sorted((D/"StreamingAssets").rglob("*")):
    if p.is_file(): print(f"{p.stat().st_size:>10} {p.relative_to(D)}")