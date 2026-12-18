import UnityPy, sys, json
sys.stdout.reconfigure(encoding="utf-8")
D=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data"
e=UnityPy.load(D+r"\globalgamemanagers")
for o in e.objects:
    if o.type.name=="ResourceManager":
        d=o.read_typetree()
        for k,v in d.items():
            if isinstance(v,list): print(k,"list len",len(v), "first", str(v[0])[:500] if v else None)
            elif isinstance(v,dict): print(k,"dict keys",list(v.keys())[:20])
            else: print(k,type(v),v)
