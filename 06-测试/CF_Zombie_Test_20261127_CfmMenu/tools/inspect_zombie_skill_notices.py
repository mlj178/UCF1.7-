import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
d=json.loads((D/"CFZombieSkillNoticeCatalog"/"85347.json").read_text(encoding="utf-8"))
print("keys",list(d.keys()),"entries",len(d["entries"]))
for e in d["entries"]:
    print(f"type{e.get('nanoType')} slot{e.get('slot')} skill{e.get('skillId')} | native={e.get('nativeName')} | title={e.get('title')} | desc={e.get('description')} | source={str(e.get('source'))[:110]}")