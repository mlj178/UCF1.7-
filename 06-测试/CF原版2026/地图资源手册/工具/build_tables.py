#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把只读扫描缓存整理成给小白查的 CSV。输出到系统临时目录，再由交付步骤复制进 数据 目录。"""
import csv, gzip, json, os, re, tempfile
from collections import Counter, defaultdict
from pathlib import Path
cache = Path(os.environ.get("CF_SURVEY_CACHE", str(Path(tempfile.gettempdir()) / "cf_map_survey")))
out = Path(os.environ.get("CF_SURVEY_OUT", str(cache / "export"))); out.mkdir(parents=True, exist_ok=True)
W = json.load(gzip.open(cache / "worlds_summary.json.gz", "rt", encoding="utf-8"))
D = json.load(gzip.open(cache / "rez_catalog.json.gz", "rt", encoding="utf-8"))
G = Path(D["game"]); A = [a for a in D["archives"] if a["status"] == "ok"]
idx = defaultdict(list)
for a in A:
    for e in a.get("entries", []): idx[e["path"].replace(chr(92), "/").lower()].append((a, e))
def norm(raw): return raw.strip().strip(chr(34)).strip(chr(39)).strip().replace(chr(92), "/").lstrip("/").lower()
def write_csv(name, header, rows):
    p = out / name
    with p.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f, lineterminator="\n"); w.writerow(header); w.writerows(rows)
    print(name, len(rows), "rows", p.stat().st_size, "bytes")
# 1. 地图总索引
world_arc_files = {a["archive"].lower(): a for a in A if a["layer"] == "rez"}
catmaps = {m["world"]: m for m in json.loads((cache / "catalog_maps.json").read_text(encoding="utf-8"))}
h1 = ["世界标识","中文名","玩法分类","上线时间_原地图表","所在REZ","包内路径","DAT磁盘字节","归档磁盘字节","归档内封装","解压后字节","内层版本","几何可解析","渲染节点","顶点记录","三角面记录","其中LightAnim光照通道三角面","材质段","烘焙光照段","烘焙光照字节","物体总数","Light对象","DirLight对象","StaticSunLight对象","GameStartPoint","DemoSkyWorldModel","PolyGrid","SoundPoint","SpecialFX","ScaleSprite","Door","同包非DAT条目数","可定位材质路径数","未定位材质路径数","天空材质路径数"]
rows1 = []
for r in W:
    ok = bool(r.get("render_ok")); cls = r.get("classes", {})
    resolved = missing = sky = 0
    for k in r.get("materials", {}):
        s = norm(k)
        if not s or s == "lightanim_base": continue
        if idx.get(s):
            resolved += 1
            if s.startswith("texfx/sky/"): sky += 1
        else: missing += 1
    arc = world_arc_files[r["rez"].lower()]
    ver = str(r.get("version", r.get("inner_magic", ""))) + ("" if ok else "（仅对象区解析成功）")
    pack = "LZMA-alone → 内层原始数据" if r.get("container") == "lzma-alone" else "直接存放"
    rows1.append([r["world"], r["zh"], r["group"], catmaps[r["world"]].get("date", ""), r["rez"], r["entry"], r["disk_size"], arc["archive_bytes"], pack, r.get("unpacked_size", r["disk_size"]), ver, "是" if ok else "否", r.get("nodes", ""), r.get("vertices", ""), r.get("triangles", ""), r.get("lightanim_tris", ""), r.get("sections", ""), r.get("lightmap_sections", ""), r.get("lightmap_bytes", ""), r.get("obj_count", ""), cls.get("Light", 0), cls.get("DirLight", 0), cls.get("StaticSunLight", 0), cls.get("GameStartPoint", 0), cls.get("DemoSkyWorldModel", 0), cls.get("PolyGrid", 0), cls.get("SoundPoint", 0), cls.get("SpecialFX", 0), cls.get("ScaleSprite", 0), cls.get("Door", 0), sum(1 for e in arc["entries"] if not e["path"].lower().endswith(".dat")), resolved if ok else "", missing if ok else "", sky if ok else ""])
write_csv("地图总索引.csv", h1, rows1)
# 2. 材质引用明细
h2 = ["世界标识","中文名","所在REZ","原始引用名_大小写保留","规范化名","目标类型","定位状态","目标所在层","目标REZ","目标包内路径","文件字节","涉及三角面记录","用途提示"]
rows2 = []
for r in W:
    if not r.get("render_ok"): continue
    agg = {}
    for raw, tris in r.get("materials", {}).items():
        s = norm(raw)
        if not s or s == "lightanim_base": continue
        if s not in agg: agg[s] = [raw, 0]
        if raw != agg[s][0] and raw not in agg[s][0].split(" | "): agg[s][0] += " | " + raw
        agg[s][1] += tris
    for s, (raws, tris) in sorted(agg.items()):
        hits = idx.get(s); ext = s.rsplit(".", 1)[-1].upper() if "." in s.rsplit("/", 1)[-1] else "(无扩展名)"
        if s.startswith("texfx/sky/"): hint = "天空盒/环境反射用贴图"
        elif "/alpha" in "/" + s or s.startswith("map2/alpha"): hint = "透明或不可见辅助材质，按实际用途判断"
        elif "advertis" in s: hint = "广告贴图"
        elif ext == "SPR": hint = "精灵/特效/水面描述文件"
        elif ext == "DTX": hint = "场景表面或物件材质贴图"
        else: hint = "按目标类型判断"
        if hits:
            for a, e in hits: rows2.append([r["world"], r["zh"], r["rez"], raws, s, ext, "已定位", a["layer"], a["archive"], e["path"], e["size"], tris, hint])
        else: rows2.append([r["world"], r["zh"], r["rez"], raws, s, ext, "未定位", "", "", "", "", tris, hint])
write_csv("材质引用明细.csv", h2, rows2)
# 3. 世界对象直连音频路径
h3 = ["世界标识","中文名","对象类","属性","原始路径","规范化路径","出现次数","定位状态","实际文件_相对CF根目录","文件字节"]
rows3 = []
loose_actual = {p.relative_to(G).as_posix().lower(): p.relative_to(G).as_posix() for p in (G / "rez" / "Snd2").rglob("*") if p.is_file()}
for r in W:
    for cls, ps in r.get("str_props", {}).items():
        for pn, vs in ps.items():
            if not (pn.lower() == "soundpath" or pn == "Custom_SoundName_Activating"): continue
            agg = {}
            for raw, n in vs.items():
                s = norm(raw)
                if not s.endswith(".wav"): continue
                if s not in agg: agg[s] = [raw, 0]
                agg[s][1] += n
            for s, (raw, n) in sorted(agg.items()):
                rel = s[4:] if s.startswith("rez/") else s
                # 原路径按大小写不敏感在松散 Snd2 目录中核对
                shown = loose_actual.get("rez/" + rel.lower())
                actual = G / shown if shown else None
                found = actual is not None and actual.is_file() and actual.stat().st_size > 0
                rows3.append([r["world"], r["zh"], cls, pn, raw, s, n, "已定位" if found else "按原路径未找到", shown.replace("/", "\\") if found else "", actual.stat().st_size if found else ""])
write_csv("地图直连音频路径.csv", h3, rows3)
print("export dir:", out)