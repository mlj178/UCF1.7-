import json,sys,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"scene_dump"
for i in [1,6,7,8,9,10,11]:
    r=json.loads((D/f"level{i}.json").read_text(encoding="utf-8"))
    print("level",i)
    for sc,items in r["custom"].items():
        if "Marker" in sc: print(" ",sc,dict(collections.Counter(x["data"].get("sourceClass","") for x in items).most_common()))
    if i in (10,11): print("  patrol count",len(r["custom"]["CFBots.CFBotMatch"][0]["data"].get("patrolPoints",[])))
print("level11 roots",json.loads((D/"level11.json").read_text(encoding="utf-8"))["roots"]); print("level10 roots",json.loads((D/"level10.json").read_text(encoding="utf-8"))["roots"])