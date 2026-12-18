#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Read-only game directory inventory. Writes CSV/JSON under docs/data only."""
import csv, json, os, sys, hashlib, time
from pathlib import Path
from collections import defaultdict, Counter

GAME = Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
DOC = Path(__file__).resolve().parent.parent
DATA = DOC / "data"
DATA.mkdir(exist_ok=True)
sys.stdout.reconfigure(encoding="utf-8")

rows = []
for dp, dns, fns in os.walk(GAME):
    dns.sort(); fns.sort()
    for fn in fns:
        p = Path(dp) / fn
        rel = p.relative_to(GAME).as_posix()
        st = p.stat()
        rows.append({"rel_path": rel, "dir": Path(rel).parts[0], "ext": p.suffix.lower() or "(none)", "bytes": st.st_size, "mtime": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(st.st_mtime))})
rows.sort(key=lambda r: r["rel_path"])
with open(DATA/"file_inventory.csv", "w", newline="", encoding="utf-8-sig") as f:
    w = csv.DictWriter(f, fieldnames=["rel_path","dir","ext","bytes","mtime"])
    w.writeheader(); w.writerows(rows)

by_top = defaultdict(lambda: [0,0])
by_ext = defaultdict(lambda: [0,0])
for r in rows:
    key = r["rel_path"].split("/")[0] if "/" in r["rel_path"] else "(root files)"
    by_top[key][0] += 1; by_top[key][1] += r["bytes"]
    by_ext[r["ext"]][0] += 1; by_ext[r["ext"]][1] += r["bytes"]
summary = {"game_root": str(GAME), "total_files": len(rows), "total_bytes": sum(r["bytes"] for r in rows),
           "by_top": {k:{"files":v[0],"bytes":v[1]} for k,v in sorted(by_top.items(), key=lambda kv:-kv[1][1])},
           "by_ext": {k:{"files":v[0],"bytes":v[1]} for k,v in sorted(by_ext.items(), key=lambda kv:-kv[1][1])}}
(DATA/"inventory_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
print("TOTAL", len(rows), "files", summary["total_bytes"], "bytes")
print("== BY TOP ==")
for k,v in summary["by_top"].items(): print(f"{v['bytes']:>12} {v['files']:>5} {k}")
print("== BY EXT (top 30) ==")
for k,v in list(summary["by_ext"].items())[:30]: print(f"{v['bytes']:>12} {v['files']:>5} {k}")
print("== NON-ASSET/RESOURCE OR INTERESTING FILES ==")
for r in rows:
    if not r["rel_path"].startswith("CrossFire_Data/"): continue
    ext = r["ext"]
    if ext not in (".assets",".resS",".resource"):
        print(f"{r['bytes']:>10} {r['rel_path']}")
