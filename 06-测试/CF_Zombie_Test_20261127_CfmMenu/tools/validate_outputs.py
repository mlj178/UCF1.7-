import re,sys,os
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent
banned=[r"不是[^\n]{0,20}而是",r"并非[^\n]{0,20}而是",r"不在于[^\n]{0,20}而在于",r"说白了",r"说穿了",r"先说结论",r"——",r"�",r"Cuánto",r"Dec苍",r"CS V",r"CFAIA",r"Monо",r"\?\?",r"待校准",r"\?→",r"b53553"]
for f in sorted(D.glob("*.md")):
    t=f.read_text(encoding="utf-8")
    print("==",f.name,"lines",len(t.splitlines()),"chars",len(t),"headings",len(re.findall(r"^#",t,re.M)),"tablesep",len(re.findall(r"^\|\s*-+",t,re.M)))
    for pat in banned:
        ms=list(re.finditer(pat,t))
        if ms:
            for m in ms[:4]:
                s=max(0,m.start()-30); print("   HIT",pat,":",repr(t[s:m.end()+35]))
    # links to local md
    for m in re.finditer(r"\]\(([^)]+\.md)\)",t):
        p=D/m.group(1)
        if not p.exists(): print("   MISSING LINK",m.group(1))
    # heading numbering check
    for line in t.splitlines():
        if re.match(r"^#{1,3} (一、|二、|三、|四、|五、|第一、|第二、)",line): print("   BAD HEADING",line)
# section checks in generated appendix
a=(D/"附录-数据表与对象索引.md").read_text(encoding="utf-8")
print("appendix headings:", [l for l in a.splitlines() if l.startswith("##") or l.startswith("###")][:30])
# csv counts
import csv
for name,expect in [("characters_roster.csv",18),("heroes_catalog.csv",18),("zombie_stages.csv",96),("zombie_utilities.csv",3),("zombie_skill_notices.csv",156),("weapons_all_resources.csv",91),("weapons_catalog_61.csv",61),("weapons_not_in_catalog.csv",30),("weapons_sharedassets2_legacy.csv",7),("damage_rules.csv",61),("maps.csv",12)]:
    rows=list(csv.DictReader(open(D/"data"/name,encoding="utf-8-sig"))); print("CSV",name,len(rows),"OK" if len(rows)==expect else "MISMATCH exp"+str(expect))
    if name.startswith("weapons_") and "legacy" not in name:
        blanks=[(r.get("path_id"),k) for r in rows for k in ("fire_rate","magazine_size","damage_per_bullet") if r.get(k,"")==""]
        if blanks: print("    numeric blanks",blanks[:10])