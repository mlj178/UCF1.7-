import sys,json,csv
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent/"_pylibs")); sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from unity_raw import DATA_DIR,DATA
tt=TypeTreeGenerator("6000.6.7f1"); tt.load_local_dll_folder(str(DATA_DIR/"Managed"))
e=UnityPy.load(str(DATA_DIR/"resources.assets")); e.typetree_generator=tt; by={o.path_id:o for o in e.objects}
d=by[85053].read_typetree(); print("keys",len(d),list(d.keys()))
for k,v in d.items():
    if k.startswith("m_"): continue
    s=json.dumps(v,ensure_ascii=False) if not isinstance(v,(int,float,str,bool)) else str(v)
    print(k,"=",s[:200])
(DATA/"mb_dump"/"MonkeyKingConfigSO").mkdir(exist_ok=True)
(DATA/"mb_dump"/"MonkeyKingConfigSO"/"85053.json").write_text(json.dumps(d,ensure_ascii=False,indent=1),encoding="utf-8")