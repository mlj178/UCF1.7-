#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Aggregate inventory and object counts for documentation (read-only derived data)."""
import csv,json,sys
from pathlib import Path
from collections import Counter,defaultdict
sys.stdout.reconfigure(encoding="utf-8")
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"
inv=json.loads((DATA/"inventory_summary.json").read_text(encoding="utf-8"))
print("TOTAL",inv["total_files"],round(inv["total_bytes"]/1024/1024,2),"MiB",inv["total_bytes"])
for k,v in list(inv["by_top"].items()): print(" top",k,v["files"],round(v["bytes"]/1024/1024,2),"MiB")
print("ext:",[(k,v["files"],round(v["bytes"]/1024/1024,2)) for k,v in list(inv["by_ext"].items())[:14]])
idx=list(csv.DictReader(open(DATA/"unity_object_index.csv",encoding="utf-8-sig")))
cc=Counter(r["type"] for r in idx); print("objects",len(idx),"types",len(cc)); print(cc.most_common(40))
# cs counts
P=DOC/"evidence"/"decompiled"/"Assembly-CSharp"; cs=list(P.rglob("*.cs")); print("Assembly-CSharp cs",len(cs))
def cnt(sub): return len(list((P/sub).glob("*.cs"))) if (P/sub).exists() else len(list(P.glob(sub)))
for sub in ["CFBots","CFHUD","CFMaps","CFPort","CFQQWorkshop","CFZombiePort","CFAssault","cowsins","cowsins.Settings","cowsins.Settings.UI","Properties"]: print("  ",sub,cnt(sub))
print("root cs",len(list(P.glob("*.cs"))))
# total audio clip / etc by file
print("AudioClip counts:",[(sf,sum(1 for r in idx if r["source_file"]==sf and r["type"]=="AudioClip")) for sf in ["resources.assets","sharedassets1.assets","sharedassets2.assets","sharedassets3.assets","sharedassets4.assets","sharedassets6.assets","sharedassets7.assets","sharedassets8.assets","sharedassets9.assets","sharedassets10.assets","sharedassets11.assets"]])
for sf in ["resources.assets","sharedassets1.assets","sharedassets2.assets"]:
    x=[r for r in idx if r["source_file"]==sf]
    for t in ["Texture2D","Sprite","AudioClip","Mesh","Material","TextAsset","AnimationClip","GameObject"]:
        y=[r for r in x if r["type"]==t]; print(sf,t,len(y),"declared bytes",sum(int(r["byte_size"]) for r in y))
# textasset names classes
ta=[r for r in idx if r["type"]=="TextAsset"]
def classify(n):
    if n=="Catalog": return "localization Catalog JSON"
    if n=="CFNanoHeroFXBindings": return "CFNanoHeroFXBindings JSON"
    if n=="CFZombieNativeSockets": return "CFZombieNativeSockets JSON"
    if n.startswith("Pose_"): return "Pose_* binary"
    if len(n)==64 and all(c in "0123456789abcdef" for c in n): return "64-hex-name binary"
    if n.startswith("CF_") and n.endswith("_TDM"): return "map-named JSON"
    if n.isdigit() or n.startswith("resources_"): return "numeric-named"
    return "other:"+n
c=Counter(classify(r["name"]) for r in ta); print("TextAsset groups",len(c)); print(c.most_common(30))
other=[(r["name"],r["byte_size"]) for r in ta if classify(r["name"]).startswith("other:") or classify(r["name"]).startswith("numeric")]; print("other sample",other[:30])
# map json names
print("TDM json",[(r["name"],r["byte_size"]) for r in ta if r["name"].startswith("CF_") and r["name"].endswith("_TDM")])