import UnityPy, sys, traceback
sys.stdout.reconfigure(encoding="utf-8")
p=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data\resources.assets"
e=UnityPy.load(p)
print("ttg:", e.typetree_generator)
n=0
for o in e.objects:
    if o.type.name=="MonoBehaviour":
        n+=1
        if n>6: break
        print("---",o.path_id,"peek",o.peek_name(),"size",o.byte_size,"class",o.class_id,"scriptid",getattr(o,"serialized_type",None))
        try:
            d=o.read_typetree(); print(" typetree keys", list(d.keys())[:12])
        except Exception as ex: print(" read_typetree err",type(ex).__name__, str(ex)[:200])
        try:
            h=o.parse_monobehaviour_head(); print(" head",type(h),h)
        except Exception as ex: print(" head err",type(ex).__name__,str(ex)[:200])
        try:
            r=o.read(); print(" read",type(r), getattr(r,"m_Script",None), getattr(r,"m_Name",None)); print(" dir",[a for a in dir(r) if not a.startswith("_")][:30])
        except Exception as ex: print(" read err",type(ex).__name__, str(ex)[:200])
print("env assets keys sample")
af=e.assets[0] if isinstance(e.assets,list) else list(e.assets.values())[0]
print(type(af),[a for a in dir(af) if not a.startswith("_")][:80])
print("externals", getattr(af,"externals",None)[:3] if hasattr(af,"externals") else None)
print("types sample", getattr(af,"types",None)[:2] if hasattr(af,"types") else None)