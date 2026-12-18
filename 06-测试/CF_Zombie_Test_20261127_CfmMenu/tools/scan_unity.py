#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Enumerate Unity objects read-only through UnityPy; writes inventory under data/."""
import csv, json, os, sys, time, traceback
from pathlib import Path
from collections import Counter, defaultdict
import UnityPy

GAME = Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
DATA_DIR = GAME / "CrossFire_Data"
DOC = Path(__file__).resolve().parent.parent
DATA = DOC / "data"
sys.stdout.reconfigure(encoding="utf-8")

# MonoScript table from globalgamemanagers.assets
gga = UnityPy.load(str(DATA_DIR/"globalgamemanagers.assets"))
scripts = {}
for o in gga.objects:
    if o.type.name == "MonoScript":
        m = o.read(); scripts[o.path_id] = {"namespace": m.m_Namespace, "class": m.m_ClassName, "assembly": m.m_AssemblyName}
(DATA/"monoscripts.json").write_text(json.dumps(scripts, ensure_ascii=False, indent=1), encoding="utf-8")

files = []
for p in sorted(DATA_DIR.iterdir()):
    if p.is_file() and p.suffix.lower() not in (".ress", ".resource") and p.name not in ("globalgamemanagers.assets",):
        if p.name.startswith(("level", "sharedassets", "resources", "globalgamemanagers")): files.append(p)
for p in sorted((DATA_DIR/"StreamingAssets"/"aa"/"StandaloneWindows64").glob("*.bundle")): files.append(p)

index_rows = []
summary = {"unity_version": None, "files": {}}
mb_scripts_total = Counter()
for p in files:
    t0 = time.time()
    rel = p.relative_to(DATA_DIR).as_posix()
    try:
        env = UnityPy.load(str(p))
    except Exception as e:
        print("LOAD_ERR", rel, e); continue
    tc = Counter(); mb = Counter(); names_by_type = defaultdict(list)
    n = 0
    for o in env.objects:
        tn = o.type.name; n += 1; tc[tn] += 1
        name = None; script = ""
        try:
            if tn == "MonoBehaviour":
                h = o.parse_monobehaviour_head()
                name = h.m_Name; sid = h.m_Script.m_PathID; sc = scripts.get(sid)
                script = (sc["namespace"] + "." + sc["class"]) if sc and sc["namespace"] else (sc["class"] if sc else f"?{sid}")
                mb[script] += 1
            else:
                name = o.peek_name()
        except Exception as e:
            name = f"<ERR:{type(e).__name__}>"
        if isinstance(name, str) and len(name) > 200: name = name[:197] + "..."
        index_rows.append((rel, o.path_id, tn, name or "", script, o.byte_size))
    v = None
    try:
        for o in env.objects:
            v = o.assets_file.unity_version; break
    except Exception: pass
    if v and not summary["unity_version"]: summary["unity_version"] = v
    summary["files"][rel] = {"version": v, "objects": n, "types": dict(tc.most_common()), "monobehaviour_scripts": dict(mb.most_common())}
    mb_scripts_total.update(mb)
    print(f"{rel}: {n} objects, {len(tc)} types, {len(mb)} MB script classes, {time.time()-t0:.1f}s", flush=True)
    if tc.get("MonoBehaviour",0) and len(mb) <= 25:
        print("   MB:", dict(mb.most_common()), flush=True)
    elif mb:
        print("   MB top:", mb.most_common(12), flush=True)

with open(DATA/"unity_object_index.csv", "w", newline="", encoding="utf-8-sig") as f:
    w = csv.writer(f); w.writerow(["source_file","path_id","type","name","script_class","byte_size"]); w.writerows(index_rows)
(DATA/"unity_files_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
(DATA/"monobehaviour_counts_by_script.json").write_text(json.dumps(mb_scripts_total.most_common(), ensure_ascii=False, indent=1), encoding="utf-8")
print("DONE rows", len(index_rows))
