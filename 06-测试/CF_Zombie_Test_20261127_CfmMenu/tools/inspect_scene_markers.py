import json,sys,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"scene_dump"
for name in ["level1","level8","level10","level11"]:
    r=json.loads((D/f"{name}.json").read_text(encoding="utf-8"))
    print("====",name)
    for sc,items in r["custom"].items():
        if "Marker" in sc or "Ladder" in sc or "CampPoint" in sc or "Eerie" in sc:
            print(" ",sc,len(items),"keys",list(items[0]["data"].keys()))
            d=items[0]["data"]; print("   first:", {k:(v if not isinstance(v,(list,dict)) else (str(v)[:160])) for k,v in d.items() if not k.startswith("m_")})
            # count discrete primitive values per field
            for k in d:
                if k.startswith("m_"): continue
                vals=[json.dumps(it["data"].get(k),ensure_ascii=False) for it in items]
                if len(set(vals))<=8: print("    ",k,collections.Counter(vals).most_common(8))