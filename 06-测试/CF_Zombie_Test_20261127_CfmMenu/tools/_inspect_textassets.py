import pandas as pd,sys,json
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv").fillna("")
t=df[df.type=="TextAsset"]
print("TextAssets total",len(t),"bytes",t.byte_size.sum())
print("by source",t.source_file.value_counts().to_dict())
print("names containing localization/cfg/catalog/config..." )
for _,r in t[t.name.str.contains("local|Local|catalog|Catalog|config|Config|cfm|CFM|l10n|L10n|json|table|Table|roster|weapon|Weapon|zombie|Zombie|hero|Hero",regex=True)].sort_values("byte_size",ascending=False).head(80).iterrows(): print(r.source_file,r.path_id,r.byte_size,str(r["name"])[:100])
print("top 40 biggest text assets")
for _,r in t.sort_values("byte_size",ascending=False).head(40).iterrows(): print(r.source_file,r["path_id"],r["byte_size"],r["name"][:100])
print("sample names")
print(t[t.source_file=="resources.assets"].sort_values("path_id").head(30)[["path_id","byte_size","name"]].to_string(index=False))