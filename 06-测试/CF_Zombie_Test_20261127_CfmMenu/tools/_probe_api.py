import UnityPy, inspect, sys
sys.stdout.reconfigure(encoding="utf-8")
from UnityPy.enums import ClassIDType
print("UnityPy", UnityPy.__version__ if hasattr(UnityPy,"__version__") else "?")
e=UnityPy.load(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data\resources.assets")
print("files", list(e.files.keys())[:10], len(e.files))
obj=[o for o in e.objects if o.type.name=="MonoBehaviour"][0]
print("obj attrs", [a for a in dir(obj) if not a.startswith("_")])
print("type",obj.type, "path_id", obj.path_id, "assets_file",obj.assets_file.name, "version", obj.assets_file.unity_version)
print("peek_name" , hasattr(obj,"peek_name"))
if hasattr(obj,"peek_name"):
    try: print("name:", obj.peek_name())
    except Exception as ex: print("peek_name err",type(ex).__name__, ex)
print("reader methods", [a for a in dir(obj.reader) if not a.startswith("_")])
print("env methods", [a for a in dir(e) if not a.startswith("_")])
print("script attrs sample:", [a for a in dir(obj.reader) if "script" in a.lower() or "type" in a.lower()])
for o in e.objects:
    if o.type.name=="MonoScript":
        try:
            m=o.read(); print("MonoScript", o.path_id, m.m_Namespace, m.m_ClassName, m.m_AssemblyName, m.m_ExecutionOrder); break
        except Exception as ex: print("script read err",ex); break