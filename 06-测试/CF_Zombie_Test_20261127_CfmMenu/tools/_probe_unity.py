import sys, os, json, traceback
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
import UnityPy
from UnityPy.helpers import TypeTreeHelper
G=Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
D=G/"CrossFire_Data"
for rel in ["globalgamemanagers","level0","level1","level2","resources.assets","sharedassets0.assets","sharedassets1.assets","sharedassets11.assets","StreamingAssets/aa/StandaloneWindows64/defaultlocalgroup_assets_all_06753836b7e9ce8a11f35158d0db7c97.bundle"]:
    p=D/rel
    try:
        env=UnityPy.load(str(p))
        vs=sorted({o.assets_file.unity_version for o in env.objects})
        print("====",rel,"version(s)",vs,"objects",len(env.objects))
        from collections import Counter
        c=Counter(o.type.name for o in env.objects)
        print("   ", ", ".join(f"{k}:{v}" for k,v in c.most_common(25)))
        if rel in ("globalgamemanagers",):
            for o in env.objects:
                if o.type.name=="PlayerSettings":
                    d=o.read_typetree(); print("PlayerSettings keys:", list(d.keys())); print("companyName", d.get("companyName"), "productName", d.get("productName"), "buildNumber", d.get("buildNumber"), "bundleVersion", d.get("bundleVersion"))
                    print("activeInputHandler", d.get("activeInputHandler"), "scriptingBackend?", {k:v for k,v in d.items() if "ackend" in k or "Version" in k or "version" in k})
    except Exception as e:
        print("ERR", rel, type(e).__name__, e); traceback.print_exc(limit=2)