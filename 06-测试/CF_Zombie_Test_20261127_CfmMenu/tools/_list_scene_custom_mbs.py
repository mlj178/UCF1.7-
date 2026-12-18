import pandas as pd,sys
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv").fillna("")
for sf in [f"level{i}" for i in range(12)]:
    x=df[(df.source_file==sf)&(df.type=="MonoBehaviour")]
    c=x[x.script_class.str.startswith("CF") | x.script_class.str.startswith("cowsins")]
    print("==",sf,"objects",len(df[df.source_file==sf]),"| customMB",len(c)); print("   ",c.script_class.value_counts().to_dict())
print("== sharedassets types ==")
for sf in [f"sharedassets{i}.assets" for i in range(12)]:
    x=df[df.source_file==sf]; print(sf,len(x),x.type.value_counts().to_dict())