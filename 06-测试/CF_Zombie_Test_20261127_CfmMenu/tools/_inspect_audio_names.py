import pandas as pd,sys,re
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv").fillna("")
res=df[df.source_file=="resources.assets"]
ac=res[res.type=="AudioClip"]
print("AudioClip count",len(ac),"bytes",ac.byte_size.sum())
pat=r"sov|mos|fox|gsg|bope|swat|ixion|voice|_vo_|woman|female|hero|select|character|nano|terminator|zombie|nurse|crazy|hulk"
hits=ac[ac.name.str.contains(pat,case=False,regex=True)]
print("matches",len(hits)); print(", ".join(hits.sort_values("name").name.tolist())[:5000])
print("--- other sources AudioClips ---")
for sf in ["sharedassets1.assets","sharedassets2.assets"]:
    x=df[(df.source_file==sf)&(df.type=="AudioClip")]; print(sf,len(x),", ".join(x.name.tolist())[:2000])
print("--- Texture2D names containing roster terms ---")
tex=res[res.type=="Texture2D"]
h=tex[tex.name.str.contains(r"sov|mos_|fox|gsg|bope|swat|ixion|dx_|woman|female|portrait|角色|葵|零|兰",case=False,regex=True)]
print(len(h),"of",len(tex)); print(", ".join(sorted(h.name.tolist()))[:4000])