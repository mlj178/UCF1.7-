import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
def load(c,pid=None):
    fs=sorted((D/c).glob("*.json")) if pid is None else [D/c/f"{pid}.json"]
    return json.loads(fs[0].read_text(encoding="utf-8"))
def ptr(p): return "" if not p else (p.get("name") or p.get("script_class") or str(p.get("path_id")))
d=load("CFNanoUnityFxAssets")
print("=== CFNanoUnityFxAssets keys ===", list(d.keys()))
print("attributes",len(d["attributes"]))
for a in d["attributes"]: print(" ",a.get("id"),a.get("name"),"|",a.get("description"),"|icon",ptr(a.get("icon")))
print("effects",len(d["effects"]),[(e.get("name"),ptr(e.get("prefab"))) for e in d["effects"]])
print("=== CFNanoCombatArt roles ===")
ca=load("CFNanoCombatArt"); print("roles",len(ca["roles"]))
for r in ca["roles"]: print(" ",r.get("name"),"keys",list(r.keys()))
print("icons",[i.get("name") for i in ca["icons"]])
print("=== CFNanoHeroWeaponHudArt ===")
h=load("CFNanoHeroWeaponHudArt")
for e in h["entries"]: print(" ",e.get("kind"),e.get("form"),"|",e.get("displayName"),"|",e.get("sourceStem"),"|",e.get("evidence"))
print("=== CFNanoHeroSkillArt ===")
s=load("CFNanoHeroSkillArt")
for hh in s["heroes"]:
    print(" kind",hh["kind"],"skills:",[ (x.get("name"),x.get("key"),x.get("sourcePath")) for x in hh["skills"]])
print("=== CFNanoOriginalHudArt.heroes ===")
o=load("CFNanoOriginalHudArt")
for hh in o["heroes"]: print(" ",hh.get("kind"),hh.get("characterType"),"|hpbg",ptr(hh.get("hpBackground")),"|line",ptr(hh.get("hpLine")),"|keys",list(hh.keys()))
print("=== CFNanoNativeAssets keys ===", list(load("CFNanoNativeAssets").keys()))
