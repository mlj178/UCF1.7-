import sys,time,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent/"_pylibs")); sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from unity_raw import GAME, DATA_DIR
tt=TypeTreeGenerator("6000.6.7f1"); tt.load_local_dll_folder(str(DATA_DIR/"Managed"))
env=UnityPy.load(str(DATA_DIR/"resources.assets")); env.typetree_generator=tt
by={o.path_id:o for o in env.objects}
for pid in [85054,85055,85286,85099,85325,85326,85318]:
    t0=time.time()
    try:
        d=by[pid].read_typetree(); print("pid",pid,"ok",round(time.time()-t0,2),"s keys",len(d), list(d.keys())[:12], flush=True)
    except Exception as e: print("pid",pid,"ERR",type(e).__name__,str(e)[:200], flush=True)