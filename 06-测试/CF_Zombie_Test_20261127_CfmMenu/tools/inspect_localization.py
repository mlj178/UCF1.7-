import json,sys,collections,re
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
cat=json.loads((D/"localization_catalog.raw.json").read_text(encoding="utf-8"))
print(type(cat),cat.keys(),"entries",len(cat["entries"]))
print("sample keys",cat["entries"][0].keys())
ent=cat["entries"]; print("with zh",sum(bool(e.get("zh")) for e in ent),"en",sum(bool(e.get("en")) for e in ent),"vi/source",sum(bool(e.get("source")) for e in ent))
sites=collections.Counter()
for e in ent:
    for s in e.get("sites",[]) or []: sites[s]+=1
print("top sites",sites.most_common(20))
queries=["Anh Hùng song quắm","Savior","Nữ Anh Hùng song rìu","Quỷ Kiếm Sĩ","Thợ Săn Quỷ","Kiếm Thánh","Nữ Thợ Săn","Quyền Thánh","Nhà Giả Kim","Cơ Giới Sư","Top Master Hero","Subtlety Hero","Nữ Cơ Giới Sư","Master Hero Assassin","Blaze Hero Nezha","Ascetic Hero Savage Fist","Human Hero Terminator","SunWuKong","Sun WuKong","Na Tra","Nezha","Terminator","Savior","GrandTerminator","RedNano","HulkNano","CrazyNano","SmokeNano","AssassinNano","JiangshiNano","ArmoredTerminator","DevilTerminator","SpiderNano","VoidTerminator","QueenTerminator","OutlawTerminator","DarknessTerminator","ViperTerminator","DreadTerminator","PsychoNano","FakeNano","EvilTerminator","DemonTerminator","ArchDevilTerminator"]
for q in queries:
    hits=[e for e in ent if e.get("source")==q or q.lower() in (e.get("source") or "").lower()]
    if hits:
        for e in hits[:3]: print(q,"=>",[(k,e.get(k)) for k in ("source","en","zh") if k in e])
    else: print(q,"=> (no exact/substring source hit)")
print("keys sample with fields", ent[0])