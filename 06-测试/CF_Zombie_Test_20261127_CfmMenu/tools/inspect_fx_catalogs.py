import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
for c in ["CFZombieFxCatalog","CFHeroFxLibrary","CFHeroWeaponEffects"]:
    for f in sorted((D/c).glob("*.json")):
        d=J(f); print("==",c,f.name,"keys",list(d.keys())[:20])
        for k,v in d.items():
            if k.startswith("m_"): continue
            if isinstance(v,list): print("   ",k,"list",len(v),"first keys",list(v[0].keys()) if v and isinstance(v[0],dict) else str(v[:2])[:120])
            elif isinstance(v,dict): print("   ",k,"dict keys",list(v.keys())[:15])
            else: print("   ",k,str(v)[:100])
print("== CFHeroWeaponEffects sample entries ==")
for f in sorted((D/"CFHeroWeaponEffects").glob("*.json"))[:6]: print(f.stem,J(f))
print("== CFHeroFxLibrary sub counts ==")
for f in sorted((D/"CFHeroFxLibrary").glob("*.json")):
    d=J(f)
    for k,v in d.items():
        if isinstance(v,list):
            print(f.name,k,len(v)); 
            for x in v[:3]: print("    ",str(x)[:240])
        elif isinstance(v,dict): print(f.name,k,"dict",len(v),str(list(v.keys())[:8])[:200])