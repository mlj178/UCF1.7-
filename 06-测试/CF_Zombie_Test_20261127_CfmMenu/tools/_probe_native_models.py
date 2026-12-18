import json,sys,csv
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent/"_pylibs")); sys.path.insert(0,str(Path(__file__).resolve().parent))
import UnityPy
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import DATA_DIR,DATA
MB=DATA/"mb_dump"
roster=json.loads((DATA/"character_roster_raw.json").read_text(encoding="utf-8"))["entries"]
native=set()
for e in roster:
    for t in ("gr","bl"):
        botpid=int(e[t]["bot"].rsplit("#",1)[1]); a=json.loads((MB/"CFBotAgent"/f"{botpid}.json").read_text(encoding="utf-8")); apid=a["animationPlayer"]["path_id"]; anim=json.loads((MB/"CFBotAnimation"/f"{apid}.json").read_text(encoding="utf-8")); native.add(anim["native"]["path_id"])
e=UnityPy.load(str(DATA_DIR/"resources.assets")); by={o.path_id:o for o in e.objects}
for pid in sorted(native):
    o=by[pid]; h=o.parse_monobehaviour_head(); print(pid,h.m_Script.m_PathID,h.m_GameObject.m_PathID, h.m_Name)
    # find gameobject via read typetree head not name. use index fallback map go id maybe row name
rows=list(csv.DictReader(open(DATA/"unity_object_index.csv",encoding="utf-8-sig")))
gomap={int(r["path_id"]):r["name"] for r in rows if r["source_file"]=="resources.assets" and r["type"]=="GameObject"}
for pid in sorted(native):
    o=by[pid]; h=o.parse_monobehaviour_head(); go=h.m_GameObject.m_PathID; print(pid,"->GO",go,gomap.get(go))