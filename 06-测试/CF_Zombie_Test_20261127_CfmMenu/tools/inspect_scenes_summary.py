import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
S=json.loads((D/"scene_summary.json").read_text(encoding="utf-8"))
for name,v in S.items():
    print("====",name,"roots",v["roots"],"names",v["root_names"])
    for mi in v["mapinfo"]:
        d=mi["data"]; print("   MapInfo:",{k:val for k,val in d.items() if k not in ("m_GameObject","m_Enabled","m_Script","m_Name")})
    for bm in v["botmatch_keys"]: print("   BotMatch pid",bm["path_id"],"keys",bm["keys"])
    if not v["mapinfo"] and not v["botmatch_keys"]: print("   custom",v["custom_counts"])
print("=== BotMatch level1 sample values ===")
L1=json.loads((D/"scene_dump"/"level1.json").read_text(encoding="utf-8"))
d=L1["custom"]["CFBots.CFBotMatch"][0]["data"]
for k,v in d.items():
    if k in ("m_GameObject","m_Enabled","m_Script","m_Name"): continue
    if isinstance(v,list):
        print(k,"list",len(v),"first",str(v[:2])[:200])
    elif isinstance(v,dict): print(k,"dict",str(v)[:180])
    else: print(k,"=",repr(v))