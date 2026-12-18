import sys,re
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
P=Path(__file__).resolve().parent.parent/"evidence"/"decompiled"/"Assembly-CSharp"
for rel in ["cowsins/Weapon_SO.cs","cowsins/WeaponIdentification.cs","cowsins/WeaponSpecificEffects.cs","CFNativeWeaponPlayer.cs","CFWeaponSoundSet.cs","CFWeaponSoundEntry.cs","CFWeaponSoundBinding.cs","CFEngineWeaponBridge.cs"]:
    p=P/rel
    print("=====",rel,p.exists())
    if not p.exists(): continue
    txt=p.read_text(encoding="utf-8")
    lines=txt.splitlines()
    # print public serialized fields with nearby [Header] attributes; stop before first method body
    for i,l in enumerate(lines):
        if re.match(r"\s*(public|private|protected)\s+[^=;]+;\s*$",l) and ("(" not in l or "=>" not in l): print(f"{i+1:4}: {l.strip()}")
        if re.match(r"\s*(public|private)\s+[A-Za-z0-9_<>\[\]]+\s+[A-Za-z0-9_]+\s*\(",l): break
    print("    [lines]",len(lines))