#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描 CF(2) 的 REZ 目录表，缓存写到系统临时目录，供后续生成速查表。"""
import gzip, importlib.util, json, os, sys, tempfile, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
BOOK = HERE.parent
GAME = Path(r"D:\Program Files\CF(2)")
PARSER = BOOK.parent / "死亡隧道-KNIFE_DOWNTD-RF035/code/extract/rez_compat.py"
spec = importlib.util.spec_from_file_location("rez_compat", PARSER)
rez = importlib.util.module_from_spec(spec); spec.loader.exec_module(rez)
# 扫描缓存放在系统临时目录，不写游戏目录，也不把大体积中间文件塞进文档目录。
out = Path(os.environ.get("CF_SURVEY_CACHE", str(Path(tempfile.gettempdir()) / "cf_map_survey")))
out.mkdir(parents=True, exist_ok=True)
archives, errors = [], []
t0 = time.time()
paths = []
for layer in ["rez"] + [f"rez{i}" for i in range(2, 8)]:
    d = GAME / layer
    if d.is_dir():
        paths += sorted([p for p in d.iterdir() if p.is_file() and p.suffix.lower() == ".rez"], key=lambda p: p.name.lower())
for n, p in enumerate(paths, 1):
    rel = p.relative_to(GAME).as_posix()
    rec = {"layer": p.parent.name, "archive": p.name, "rel": rel, "archive_bytes": p.stat().st_size}
    if rec["archive_bytes"] == 0:
        rec.update(status="empty", files=0, dirs=0); archives.append(rec); continue
    try:
        header, dirs, files = rez.parse_archive(p)
        rec.update(status="ok", version=header["version"], files=len(files), dirs=len(dirs), expanded_bytes=sum(f["size"] for f in files), entries=files)
    except Exception as e:
        rec.update(status="error", error=repr(e)); errors.append((rel, repr(e)))
    archives.append(rec)
    if n % 50 == 0: print(f"scanned {n}/{len(paths)} {time.time()-t0:.1f}s", flush=True)
with gzip.open(out / "rez_catalog.json.gz", "wt", encoding="utf-8", compresslevel=6) as f:
    json.dump({"game": str(GAME), "archives": archives}, f, ensure_ascii=False, separators=(",", ":"))
print(json.dumps({"archives": len(archives), "ok": sum(a["status"]=="ok" for a in archives), "empty": sum(a["status"]=="empty" for a in archives), "error": errors[:20], "entries": sum(a.get("files",0) for a in archives), "expanded_bytes": sum(a.get("expanded_bytes",0) for a in archives), "seconds": round(time.time()-t0,1)}, ensure_ascii=False))