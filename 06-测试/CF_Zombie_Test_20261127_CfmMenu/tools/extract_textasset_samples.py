import sys,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent/"_pylibs"))
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from unity_raw import DATA_DIR,DATA
e=UnityPy.load(str(DATA_DIR/"resources.assets")); by={o.path_id:o for o in e.objects}
for pid in [15089,18605,14472,12537,8832,22323]:
    o=by[pid]; d=o.read(); b=d.m_Script if isinstance(d.m_Script,(bytes,bytearray)) else str(d.m_Script).encode("utf-8",errors="replace")
    print("====",pid,"name",d.m_Name,"len",len(b),"head repr",repr(bytes(b[:220])))
    if pid==15089:
        out=DATA/"localization_catalog.raw.json"; out.write_bytes(bytes(b)); print("saved",out,len(b))
    if pid==18605:
        out=DATA/"textasset_18605.head.bin"; out.write_bytes(bytes(b[:2048]))