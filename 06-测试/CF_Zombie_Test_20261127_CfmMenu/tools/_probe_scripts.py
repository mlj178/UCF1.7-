import UnityPy, sys
from collections import Counter
sys.stdout.reconfigure(encoding="utf-8")
p=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data\resources.assets"
e=UnityPy.load(p)
c=Counter(o.type.name for o in e.objects)
print("TYPES", len(c), dict(c))
for o in e.objects:
    if o.type.name=="MonoScript": print("MS", o.path_id, o.assets_file.name)
print("first MB head pointers")
for o in e.objects:
    if o.type.name=="MonoBehaviour":
        h=o.parse_monobehaviour_head(); sp=h.m_Script; print(o.path_id, o.type_id, "fileid",sp.m_FileID,"pid",sp.m_PathID, "name", h.m_Name[:20]); break
print("externals of resources:")
af=[v for v in e.assets][0] if isinstance(e.assets,dict) else e.assets[0]
print(type(e.assets), len(e.files))
for k,v in e.files.items():
    print("file",k, type(v), [a for a in dir(v) if not a.startswith("_")][:25])
    af0=v if isinstance(v,list) else v
    try: print("externals", [str(x.path) if hasattr(x,"path") else str(x) for x in af0.externals])
    except Exception as ex: print("no externals", ex)