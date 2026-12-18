import pandas as pd,sys,re
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv").fillna("")
ta=df[(df.type=="TextAsset")&(df.source_file=="resources.assets")]
def cls(n):
    if len(n)==64 and re.fullmatch("[0-9a-f]+",n): return "hash64"
    if n.startswith("Pose_"): return "Pose_*"
    if n.startswith("M-"): return "M-*"
    if n.startswith("CFQQ_") or "Demon" in n: return "CFQQ_Demon*"
    if n.startswith("CF_"): return "CF_*"
    return "other:"+n
from collections import Counter
g=Counter(cls(n) for n in ta.name); print({k:v for k,v in g.items() if not k.startswith("other:")})
print("OTHER names:")
for k,v in sorted(g.items()):
    if k.startswith("other:"):
        row=ta[ta.name==k[6:]].iloc[0]; print(" ",row.path_id,row.byte_size,k[6:])
print("CF* rows",ta[ta.name.str.startswith("CF_")][["path_id","byte_size","name"]].to_string(index=False))