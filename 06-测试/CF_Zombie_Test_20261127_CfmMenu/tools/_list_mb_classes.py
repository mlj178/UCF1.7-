import pandas as pd, json, sys
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv")
mb=df[(df.source_file=="resources.assets")&(df.type=="MonoBehaviour")]
g=mb.groupby("script_class").agg(count=("path_id","size"),bytes=("byte_size","sum")).sort_values("bytes",ascending=False)
print("classes",len(g))
print(g.to_string())
print("=== all files non-resource MB custom scripts ===")
for sf in df.source_file.unique():
    if sf.startswith("level") or sf=="sharedassets1.assets" or sf=="sharedassets2.assets":
        x=df[(df.source_file==sf)&(df.type=="MonoBehaviour")]
        cc=x[x.script_class.str.match(r"^(CF|cowsins\.[A-Z]|\?|TMPro|UnityEngine\.UI\.(Image|Button|Toggle|RawImage))")==False]
        if len(cc): print(sf, cc.script_class.value_counts().to_dict())