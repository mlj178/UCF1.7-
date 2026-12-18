import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
MB=D/"mb_dump"
def J(p): return json.loads(Path(p).read_text(encoding="utf-8"))
raw=J(D/"character_roster_raw.json")["entries"]; arms=J(D/"arm_model_skins.json")
armby={a["path_id"]:a for a in arms}
idx={}
import csv
for r in csv.DictReader(open(D/"unity_object_index.csv",encoding="utf-8-sig")): idx[(r["source_file"],int(r["path_id"]))]=r
def parse_ptr(s):
    # formats "Type:Name#pid" or "MonoBehaviour:Class#pid"
    if not s: return None
    nm,pid=s.rsplit("#",1); return int(pid),nm
for e in raw:
    print("====",e["id"],"/",e["label"])
    for team in ("gr","bl"):
        s=e[team]; botpid=parse_ptr(s["bot"])[0]; r=J(MB/"CFBotAgent"/f"{botpid}.json")
        go=r["m_GameObject"]; ap=r.get("animationPlayer") or {}
        appid=ap.get("path_id"); anim=J(MB/"CFBotAnimation"/f"{appid}.json") if appid and (MB/"CFBotAnimation"/f"{appid}.json").exists() else {}
        native=anim.get("native") or {}; npid=native.get("path_id");
        wp=r.get("weapon") or {}
        legpid=parse_ptr(s["legs"])[0] if s["legs"] else None; legs=J(MB/"CFPlayerLegModel"/f"{legpid}.json") if legpid else {}
        armref=parse_ptr(s["arms"])[0] if s["arms"] else None; arm=armby.get(armref) if armref else None
        print(f"  {team.upper()}: bot#{botpid} go={go.get('name')} maxHP={r.get('maxHealth')} armor={r.get('maxArmor')} botWeapon={(wp.get('path_id'))} animPlayer#{appid} pose={anim.get('pose')} native={native.get('name')}#{npid} legs#{legpid} legObj={legs.get('m_GameObject',{}).get('name')} arms={arm['source'] if arm else None} armMats={[(arm['parts'][i]['mesh']['name'] if arm['parts'][i]['mesh'] else None) for i in range(len(arm['parts']))] if arm else None} material={s['armMaterial'].split(':')[-1]} handMat={s['handMaterial'].split(':')[-1]} hp={s['hpBackground'].split(':')[-1]}/{s['hpFill'].split(':')[-1]}/{s['hpLine'].split(':')[-1]}")
    print(f"   portraits: Resources/CFMenuCFM/Portraits/{team.upper()}/{e['id']} ; artifacts={e['gr']['arms']} | {e['bl']['arms']}")