import UnityPy, sys, json
from collections import Counter
sys.stdout.reconfigure(encoding="utf-8")
D=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data"
e=UnityPy.load(D+r"\globalgamemanagers.assets")
c=Counter(o.type.name for o in e.objects)
print("gga objects",len(e.objects),dict(c.most_common(20)))
scripts={}
for o in e.objects:
    if o.type.name=="MonoScript":
        m=o.read(); scripts[o.path_id]={"namespace":m.m_Namespace,"class":m.m_ClassName,"assembly":m.m_AssemblyName}
print("scripts",len(scripts))
(Path:=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"/"monoscripts.json").write_text(json.dumps(scripts,ensure_ascii=False,indent=2),encoding="utf-8")
print("309",scripts.get(309))
names=Counter((v["namespace"]+"."+v["class"]) for v in scripts.values()); print("unique",len(names)); print(list(names.items())[:25])
e2=UnityPy.load(D+r"\globalgamemanagers")
for o in e2.objects:
    print("GGM",o.type.name,o.path_id,o.byte_size)
    if o.type.name in ("BuildSettings","GraphicsSettings","QualitySettings","PlayerSettings","MonoManager"):
        try:
            d=o.read_typetree(); print("  keys",list(d.keys())[:30]); 
            if o.type.name=="BuildSettings": print("  scenes",d.get("scenes")); print("  buildTags", str(d)[:1000])
            if o.type.name=="GraphicsSettings": print("  customRenderPipeline",d.get("m_CustomRenderPipeline"), "srp", str(d.get("m_SRPDefaultSettings"))[:500])
            if o.type.name=="MonoManager": print("  assemblyNames",str(d)[:1200])
        except Exception as ex: print("  ERR",type(ex).__name__,str(ex)[:150])