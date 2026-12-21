#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读解析 385 个世界 DAT：几何/材质引用/对象类与字符串属性。缓存写系统临时目录。"""
import gzip, importlib.util, json, lzma, os, struct, sys, tempfile, time, traceback
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent; BOOK = HERE.parent
GAME = Path(r"D:\Program Files\CF(2)")
BASE = BOOK.parent / "死亡隧道-KNIFE_DOWNTD-RF035/code/extract"
def load(name):
    spec = importlib.util.spec_from_file_location(name, BASE / (name + ".py")); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m
dat = load("dat_base")
# 旧解析器只把 ptype==0 当字符串；实测不少带标志位的属性也是「u16 长度 + 文本」。
# 这里按数据形状补充识别，原始 DAT 不受影响。
_orig_decode = dat.decode_prop_value
def _decode(ptype, data):
    n = len(data)
    if n >= 2:
        slen = struct.unpack_from("<H", data, 0)[0]
        if slen == n - 2:
            raw = data[2:]
            if all((32 <= b < 127) or b in (0, 9, 10, 13) for b in raw):
                return raw.decode("cp949", errors="replace").rstrip("\x00")
    return _orig_decode(ptype, data)
dat.decode_prop_value = _decode
cache = Path(os.environ.get("CF_SURVEY_CACHE", str(Path(tempfile.gettempdir()) / "cf_map_survey")))
maps = json.loads((cache / "catalog_maps.json").read_text(encoding="utf-8"))
rawcat = json.load(gzip.open(cache / "rez_catalog.json.gz", "rt", encoding="utf-8"))
loc = {(a["archive"].lower(), e["path"].lower()): e for a in rawcat["archives"] if a["layer"] == "rez" for e in a.get("entries", [])}
for m in maps: m["data_offset"] = loc[(m["rez"].lower(), m["entry"].lower())]["data_offset"]
result = []; t0 = time.time()
for i, m in enumerate(maps, 1):
    r = {k: m[k] for k in ("world", "zh", "rez", "group", "size", "entry")}
    with (GAME / "rez" / m["rez"]).open("rb") as fp:
        fp.seek(m["data_offset"]); data = fp.read(m["size"])
    r["disk_size"] = len(data)
    r["magic"] = int.from_bytes(data[:4], "little")
    # 新版世界文件是 LZMA-alone 包装：前 5 字节是属性+字典大小，接着 8 字节是解压长度。
    if r["magic"] != 85:
        try:
            r["lzma_declared_size"] = struct.unpack_from("<Q", data, 5)[0]
            data = lzma.decompress(data, format=lzma.FORMAT_ALONE)
            r["container"] = "lzma-alone"
            r["unpacked_size"] = len(data); r["inner_magic"] = int.from_bytes(data[:4], "little")
            if r["unpacked_size"] != r["lzma_declared_size"]: raise ValueError("unpacked size mismatch")
        except Exception as e:
            r["decompress_error"] = repr(e)
    else:
        r["container"] = "plain"; r["unpacked_size"] = len(data)
    try:
        rd = dat.parse_dat(data)
        mats = defaultdict(int); tex0 = defaultdict(int); effects = defaultdict(int); shaders = defaultdict(int)
        tv = tt = ts = 0; lm_bytes = 0; lm_sections = 0; lightanim_tris = 0
        for n in rd["nodes"]:
            tv += n["vertex_count"]; tt += n["triangle_count"]
            for s in n["sections"]:
                ts += 1; key = s["texture"] or ""; mats[key] += s["triangle_count"]; tex0[s["texture0"] or ""] += s["triangle_count"]; effects[s["tex_effect"] or ""] += s["triangle_count"]; shaders[s["shader"]] += s["triangle_count"]
                if s["lightmap_bytes"]: lm_sections += 1; lm_bytes += s["lightmap_bytes"]
                if s["texture"].lower() == "lightanim_base": lightanim_tris += s["triangle_count"]
        r.update(render_ok=True, version=rd["version"], render_pos=rd["render_pos"], header_offsets=rd["header_offsets"], nodes=len(rd["nodes"]), world_models=rd["world_models"], vertices=tv, triangles=tt, sections=ts, lightanim_tris=lightanim_tris, lightmap_sections=lm_sections, lightmap_bytes=lm_bytes, materials=dict(mats), tex0=dict(tex0), tex_effects=dict(effects), shaders=dict(shaders))
    except Exception as e:
        r.update(render_ok=False, render_error=repr(e))
    try:
        ob = dat.parse_object_block(data)
        cls = Counter(); props_by_class = defaultdict(lambda: defaultdict(Counter)); types = Counter(); other = []
        for o in ob["objects"]:
            c = o["class"]; cls[c] += 1
            for p in o["prop_list"]:
                types[p["type"]] += 1
                v = p["value"]
                if isinstance(v, str): props_by_class[c][p["name"]][v] += 1
                elif isinstance(v, dict): other.append([c,p["name"],v])
        r.update(obj_ok=True, obj_count=ob["count"], obj_extra=ob["extra"], obj_end=ob["end_offset"], classes=dict(cls), str_props={c:{k:dict(v) for k,v in ps.items()} for c,ps in props_by_class.items()}, prop_types=dict(types), other_props=other[:50])
    except Exception as e:
        r.update(obj_ok=False, obj_error=repr(e))
    result.append(r)
    if i % 25 == 0: print(f"{i}/{len(maps)} {time.time()-t0:.1f}s", flush=True)
with gzip.open(cache / "worlds_summary.json.gz", "wt", encoding="utf-8", compresslevel=6) as f: json.dump(result, f, ensure_ascii=False, separators=(",", ":"))
print(json.dumps({"worlds":len(result),"render_ok":sum(bool(r.get("render_ok")) for r in result),"obj_ok":sum(bool(r.get("obj_ok")) for r in result),"render_fail":[r["world"] for r in result if not r.get("render_ok")],"obj_fail":[r["world"] for r in result if not r.get("obj_ok")],"seconds":round(time.time()-t0,1)},ensure_ascii=False))