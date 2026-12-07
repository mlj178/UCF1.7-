#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""自检：3D 雾层 / 背景板 / 半透明贴图的遮挡修复。

三件事：
1. 静态检查 navview.html 里的 geoChunkMode / 雾层开关 / NPOT 分支；
2. 用现有 workbench-data/geo 的 bin + 贴图，按同一套规则算出应该隐藏的块；
3. 确认修复点只命中雾/背景板/光幕，不误伤普通地形（level1 甲板、level7 沙地等）。

跑法：python tests/test_workbench_geo_fog.py
"""
import json
import os
import re
import struct

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)
PROJ = UCF_ROOT

FOG_RE = re.compile(r"(fog|cloud|sky|backdrop|volume|mist|haze|atmos)", re.I)


def read(rel):
    with open(os.path.join(PROJ, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def load_bin(level):
    p = os.path.join(PROJ, "workbench-data", "geo", "web", level + ".bin")
    b = open(p, "rb").read()
    magic, ver, jl = struct.unpack("<III", b[:12])
    assert magic == 0x47464355 and ver == 2, level + " 不是 UCFG v2"
    h = json.loads(b[12:12 + jl].decode("utf-8"))
    nv, nt = h["nverts"], h["ntris"]
    off = 12 + jl
    off += (4 - off % 4) % 4
    pos = np.frombuffer(b, dtype="<f4", count=nv * 3, offset=off).reshape(nv, 3)
    off += nv * 12 + nv * 3
    off += (4 - off % 4) % 4
    off += nv * 8
    off += (4 - off % 4) % 4
    tris = np.frombuffer(b, dtype="<u4", count=nt * 3, offset=off)
    return h, pos, tris


_alpha_cache = {}


def alpha_stats(level, fname):
    key = (level, fname)
    if key in _alpha_cache:
        return _alpha_cache[key]
    p = os.path.join(PROJ, "workbench-data", "geo", "tex", level, fname)
    im = Image.open(p).convert("RGBA")
    a = np.asarray(im)[:, :, 3]
    st = (float(a.mean()), float((a < 250).mean()))
    _alpha_cache[key] = st
    return st


def modes(level):
    """和 navview.html 的 geoChunkMode 同一套规则。"""
    h, pos, tris = load_bin(level)
    texs = h.get("tex") or []
    out = []
    for i, ch in enumerate(h["chunks"]):
        t = texs[ch["tex"]] if 0 <= ch.get("tex", -1) < len(texs) else {}
        tf = t.get("file", "") if isinstance(t, dict) else ""
        label = (ch.get("name") or "") + " " + tf
        if FOG_RE.search(label):
            out.append(("hide", ch, tf, "fog"))
            continue
        if ch.get("alpha"):
            out.append(("clip", ch, tf, "alpha flag"))
            continue
        if not tf:
            out.append(("opaque", ch, tf, "no tex"))
            continue
        mean, low = alpha_stats(level, tf)
        if low < 0.02:
            out.append(("opaque", ch, tf, "opaque tex"))
            continue
        s = ch["start"] * 3
        t3 = tris[s:s + ch["count"] * 3]
        if len(t3):
            pts = pos[np.unique(t3)]
            area = float((pts[:, 0].max() - pts[:, 0].min()) *
                         (pts[:, 2].max() - pts[:, 2].min()))
        else:
            area = 0.0
        if area > 30000 and mean < 140 and ch["count"] < 800:
            out.append(("hide", ch, tf, "large alpha backdrop"))
        elif area > 5000 and mean < 40 and ch["count"] < 500:
            out.append(("hide", ch, tf, "light shaft"))
        else:
            out.append(("clip", ch, tf, "alpha texture"))
    return out


def main():
    navview = read(os.path.join("app", "workbench", "web", "navview.html"))
    exporter = read(os.path.join("docs", "guide", "工作台3D灰模和贴图-地图3D资源导出",
                                 "代码", "scene_export2web.py"))

    # 前端
    for key in ("function geoChunkMode", "FOG_CHUNK_RE", "texAlpha", "showFog",
                "function textureAlphaStats", "function buildGeoChunkMeta",
                "isPow2", "CLAMP_TO_EDGE", "隐藏雾层"):
        assert key in navview, "navview.html 丢了 " + key
    assert 'id="c3-fog"' in navview, "3D 工具条没有「雾层」开关"
    assert "mode === \"hide\"" in navview, "渲染循环没有跳过 hide 块"

    # 导出器：以后重新导出时不再把雾/背景板当不透明
    for key in ("FOG_RE", "_fog_like", "alphaMean", "large alpha backdrop", "light shaft"):
        assert key in exporter, "scene_export2web.py 丢了 " + key

    # 数据：只命中雾/背景板/光幕
    expect_hide = {
        "level7": ["nano_fog"],
        "level9": ["nano30_quake_301", "nano30_quake_049"],
        "level10": ["nano_dawnvillage_fog"],
        "level11": ["td_death_ring_light"],
    }
    for level, names in expect_hide.items():
        hidden = [ch.get("name", "").lower() for m, ch, _t, _r in modes(level) if m == "hide"]
        for name in names:
            assert any(name in h for h in hidden), "%s 没有隐藏 %s（实际 %s）" % (level, name, hidden)
        print("%-8s hide %d: %s" % (level, len(hidden), ", ".join(hidden)))

    # 不应误伤：普通地形/甲板/沙地
    for level, names in {
        "level1": ["tship_012"],          # 栏杆/围挡：只 clip，不整块隐藏
        "level7": ["nano_port114"],       # 沙地/地形
        "level10": ["nano_dawnvillage_014"],
    }.items():
        got = {ch.get("name", "").lower(): m for m, ch, _t, _r in modes(level)}
        for name in names:
            hit = [v for k, v in got.items() if name in k]
            assert hit and all(v != "hide" for v in hit), "%s 误隐藏了 %s" % (level, name)

    # level9 的 NPOT 贴图：以前会 generateMipmap 失败，现在走 CLAMP_TO_EDGE
    for f in ("chengge.png", "chengge_3.png"):
        p = os.path.join(PROJ, "workbench-data", "geo", "tex", "level9", f)
        im = Image.open(p)
        w, h = im.size
        assert (w & (w - 1)) or (h & (h - 1)), f + " 现在不是 NPOT 了，测试前提变了"
    print("OK: 3D 雾层/背景板隐藏 + 半透明贴图 alpha clip + NPOT 贴图 + 不误伤普通地形")


if __name__ == "__main__":
    main()
