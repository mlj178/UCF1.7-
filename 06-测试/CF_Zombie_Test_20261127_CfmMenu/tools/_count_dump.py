import sys,os
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
d=Path(r"D:\trae_project\ucf1.7-modifier\06-测试\CF_Zombie_Test_20261127_CfmMenu\data\mb_dump")
for sub in sorted(d.iterdir()):
    if sub.is_dir():
        fs=list(sub.glob("*.json")); print(f"{sub.name:<35} {len(fs):>4} files {sum(f.stat().st_size for f in fs):>10} bytes")