import sys,time,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent/"_pylibs"))
sys.path.insert(0,str(Path(__file__).resolve().parent/"tools"))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from unity_raw import GAME, DATA_DIR
t0=time.time(); tt=TypeTreeGenerator("6000.6.7f1"); tt.load_local_dll_folder(str(DATA_DIR/"Managed")); print("loaded dlls",time.time()-t0)
e=UnityPy.load(str(DATA_DIR/"resources.assets")); e.typetree_generator=tt; print("env loaded",time.time()-t0)
by={o.path_id:o for o in e.objects}
for pid in [85043,85337,85332]:
    try:
        d=by[pid].read_typetree(); print("pid",pid,"keys",list(d.keys())); print(str(d)[:500])
    except Exception as ex:
        import traceback; print("ERR",pid,type(ex).__name__,ex); traceback.print_exc(limit=2)