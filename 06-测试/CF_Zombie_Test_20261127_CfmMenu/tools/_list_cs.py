import os, sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
P=Path(__file__).resolve().parent.parent/"evidence"/"decompiled"/"Assembly-CSharp"
for sub in ["CFMaps","CFPort","CFZombiePort","CFHUD","CFQQWorkshop","CFAssault"]:
    print("---", sub, "---")
    for f in sorted((P/sub).glob("*.cs")): print(f"{f.stat().st_size:>7} {f.name}")
print("--- CFBots ---")
fs=sorted((P/"CFBots").glob("*.cs"), key=lambda f:(-f.stat().st_size, f.name))
print(", ".join(f"{f.stem}({f.stat().st_size})" for f in fs))
print("--- root files ---")
fs=sorted(P.glob("*.cs"), key=lambda f:(-f.stat().st_size, f.name))
print(", ".join(f"{f.stem}({f.stat().st_size})" for f in fs))