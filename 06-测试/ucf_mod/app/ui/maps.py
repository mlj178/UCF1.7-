#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""地图总表与图文件夹：序号_场景名中文名、map.json / navmesh.bin 的定位。

2026-11-24 目录重构：从 app/控制台.pyw 拆出，方法体原样搬，只换文件位置。
"""


import json
import os
import re
import time

from ui.env import DEPLOY, DEV, MAP_MD, P, map_folder_name, map_row, map_table_rows

# 2026-11-26 启动加速：map.json 的指纹扫描会被调用上百次（每次都要 listdir + json.load），
# 按指纹缓存 5 s；部署/导出刷新最迟 5 s 后就能看到新数据。
_DOC_MEMO = {}
_DOC_TTL = 5.0


def load_maps():
    r"""[(level, 中文名, 指纹)] —— 指纹来自每张图的 map.json（游戏自己扫出来的，不能手猜）。

    一个图文件夹一份：<序号>_<场景><中文名>\map.json。部署端没有数据时退回开发版。
    飓风危城（level9）原生 0 点、没有指纹，运行时就是 n0-0000000000000000。

    2026-11-27：纯面图（原生没有 PointGraph：胜利广场 / 死亡擂台）也列进来，指纹给**空串**。
    它们画不了路点（见 face_maps()），但列出来才看得出来「不是数据丢了」，状态行再说原因。
    """
    out, seen = [], set()
    for root in (DEPLOY, DEV):
        for _rel, path in P.map_files(root):
            try:
                with open(path, "r", encoding="utf-8") as f:
                    doc = json.load(f)
            except (OSError, ValueError):
                continue
            m = doc.get("map") or {}
            lv = str(m.get("level") or "")
            if not lv or lv in seen:
                continue
            fp = str(m.get("fingerprint") or "")
            if not fp and lv == "level9":
                fp = "n0-0000000000000000"
            if not fp:
                fp = ""                       # 没指纹 = 这张图没有点图（下面按纯面图处理）
            seen.add(lv)
            cn, _sc = map_row(lv)             # 中文名以《原版地图数据标准》§2.1 为准（暴风 JSON 里是旧名）
            if fp or os.path.isfile(os.path.join(P.map_dir(root, lv), P.NAVMESH)):
                out.append((lv, cn or str(m.get("label") or m.get("scene") or lv), fp))
    for lv, cn, _nm in face_maps():
        if lv in seen:
            continue
        seen.add(lv)
        out.append((lv, cn, ""))
    out.sort(key=lambda r: int("".join(ch for ch in r[0] if ch.isdigit()) or 0))
    return out


def face_maps():
    r"""[(level, 中文名, 可走面文件)] —— 纯面图：对照表里有、没有 map.json、只有可走面。

    证据（app/tools/data/scan_native_nav.py 直接读游戏场景 + resources.assets）：

        level4  胜利广场  NavMeshGraph · NY_TM_NavMesh     716 顶点 / 976 三角
        level11 死亡擂台  NavMeshGraph · DeathRing_NavMesh  60 顶点 /  94 三角

    这两张图的 A* 里**只有 NavMeshGraph、没有 PointGraph**（不是「0 个点」，是连图对象都没有），
    插件加减点要先有 PointGraph 才能 AddNode，所以画不了路点；人机在这两张图走三角网。
    以前 load_maps 干脆不收它们，界面上就变成「这张图选不了」—— 2026-11-27 用户问的就是这个。
    """
    out = []
    try:
        rows = map_table_rows()               # [(序号, level, 中文名, 场景名)]
    except Exception:                         # noqa: BLE001  表读不了就不列
        return out
    for _no, lv, cn, scene in rows:
        try:
            map_folder_name(lv, scene or "", cn or "")
        except Exception:                     # noqa: BLE001
            continue
        d = P.map_dir(P.MAPS, lv)            # <图>\edit\（旧布局自动退回 <图>\）
        if not os.path.isdir(d):
            continue
        if os.path.isfile(os.path.join(d, "map.json")):
            continue                          # 有点图 = 正常图，不归这里
        if not os.path.isfile(os.path.join(d, P.NAVMESH)):
            continue                          # 连可走面都没有：还没采集，不列
        out.append((lv, cn, P.NAVMESH))
    return out


def _navmesh_name(level):
    r"""可走面在文档 / 日志里的叫法：nm716（716 个网格顶点）；不知道就写 navmesh.bin。"""
    verts = getattr(P, "NATIVE_VERTS", {}).get(str(level or ""))
    return ("nm%d" % verts) if verts else P.NAVMESH


def maps_not_listed(shown_levels):
    r"""[(序号, level, 中文名, 有没有可走面)] —— 对照表里有、但地图下拉里没有的图。

    为什么会有：load_maps 只收「有路点图（map.json + 指纹）」的图，而胜利广场 /
    死亡擂台在场景里原生没有 PointGraph（0 个路点、只有可走面 nm716 / nm60），
    永远导不出 map.json，于是永远不进下拉 —— 不是漏采，是这两张图没路点可编。
    界面上不解释，看起来就像少了两张图（2026-11-21 用户进过胜利广场后问的）。
    """
    shown = set(shown_levels or ())
    out = []
    try:
        rows = map_table_rows()
    except Exception:                     # noqa: BLE001  表读不了就什么都不提示
        return out
    for no, lv, cn, _sc in rows:
        if lv in shown:
            continue
        out.append((no, lv, cn, os.path.isfile(
            os.path.join(P.map_dir(DEV, lv), P.NAVMESH))))
    return out


def find_map_doc(fp):
    r"""(doc, path) —— 按指纹找这张图的 map.json；部署端优先，退回开发版。

    人机路点页用它算节点 / 边 / 出生点数量；不写任何文件。
    """
    if not fp:
        return None, ""
    now = time.time()
    hit = _DOC_MEMO.get(fp)
    if hit and now - hit[0] < _DOC_TTL:
        return hit[1], hit[2]
    for root in (DEPLOY, DEV):
        for _rel, path in P.map_files(root):
            try:
                with open(path, "r", encoding="utf-8") as f:
                    doc = json.load(f)
            except (OSError, ValueError):
                continue
            if str((doc.get("map") or {}).get("fingerprint") or "") == fp:
                _DOC_MEMO[fp] = (now, doc, path)
                return doc, path
    _DOC_MEMO[fp] = (now, None, "")
    return None, ""


def load_scene_counts():
    r"""{level: {jump, crouch, guard, area, tag}} —— 旧「原生可通行空间」表。

    该表已并入《原版地图数据标准》§2.2（列格式不同，本函数读不到就返回空）。
    地图 JSON 是运行期导出（只有 PointGraph + spawn/tag），守卫点/守卫区/蹲点都不在里面，
    读不到时页签按空值显示。
    """
    out = {}
    try:
        with open(MAP_MD, "r", encoding="utf-8") as f:
            lines = f.read().splitlines()
    except OSError:
        return out

    def num(text):
        try:
            return int("".join(ch for ch in str(text) if ch.isdigit()) or 0)
        except ValueError:
            return 0

    for line in lines:
        s = line.strip()
        if not s.startswith("| level"):
            continue
        parts = [x.strip() for x in s.strip("|").split("|")]
        if len(parts) < 11:
            continue
        out[parts[0]] = {
            "name": parts[1], "scene": parts[2],
            "jump": num(parts[3]), "nodelink": num(parts[4]),
            "nodelink2": num(parts[5]), "crouch": num(parts[6]),
            "guard": num(parts[7]), "area": num(parts[8]), "tag": num(parts[9]),
        }
    return out


def map_scene(lv, fp=""):
    r"""地图英文场景名（默认包名前缀用）：maps\*.json 的 scene，缺了查《原版地图数据标准》§2.1。"""
    doc, _p = find_map_doc(fp)
    scene = str(((doc or {}).get("map") or {}).get("scene") or "")
    if not scene:
        scene = str((load_scene_counts().get(lv) or {}).get("scene") or "")
    scene = re.sub(r"[^A-Za-z0-9_-]+", "_", scene).strip("_-")
    return scene or str(lv or "blank")


def folder_alias(name):
    r"""去掉文件夹名的序号前缀：01_TransportShip运输船 → TransportShip运输船。

    只用于认「同一个地图的老文件夹」（没序号/纯英文），名字本身不改。
    """
    return re.sub(r"^\d{2,3}_", "", str(name or ""))


def map_folder(lv, fp=""):
    r"""测试包文件夹名：序号_英文场景名中文名，如 01_TransportShip运输船。

    序号来自《原版地图数据标准》§2.1（map_table 统一读），排序和 maps\NN_中文名.json 一致；
    Windows 支持中英混排，插件的 ANSI 路径在本机（代码页 936）能读中文，
    所以目录用「序号+英文+中文」，包名仍用英文（navcmd / 日志更稳）。
    """
    doc, _p = find_map_doc(fp)
    m = (doc or {}).get("map") or {}
    scene = str(m.get("scene") or "")
    label = str(m.get("label") or "")
    if not scene or not label:
        row = load_scene_counts().get(lv) or {}
        scene = scene or str(row.get("scene") or "")
        label = label or str(row.get("name") or "")
    return map_folder_name(lv, scene, label)


_MAP_ROW = re.compile(r"^\|\s*\d{1,3}\s*\|\s*(level\d+)\s*\|\s*([^|]+?)\s*\|")


_LEVELS_FALLBACK = [
    ("level1", "运输船"), ("level2", "小型工厂"), ("level3", "椰岛之巅"),
    ("level4", "胜利广场"), ("level5", "竞技场"), ("level6", "刀锋寨"),
    ("level7", "沙漠要塞"), ("level8", "生化酒店"), ("level9", "暴风"),
    ("level10", "新寂静村"), ("level11", "死亡擂台"), ("level12", "沙漠灰205"),
    ("level13", "死亡隧道035"),
]


def load_level_table():
    r"""[(level, 中文名)] —— 只读 docs\guide\00-游戏事实与标准-ucf1.7原版地图数据标准.md §2.1 地图总表（唯一权威表）。
    车测传的是 buildIndex，也就是 levelN 的 N，**不是** maps\NN_中文名.json 的序号：
    序号 07 是死亡擂台、它的关卡是 level11，两者不能混。"""
    out = []
    started = False
    try:
        with open(MAP_MD, "r", encoding="utf-8") as f:
            for line in f:
                s = line.strip()
                if not s:
                    if started:
                        break            # 空行 = 第一张表结束（后面还有别的表，不能一起读）
                    continue
                m = _MAP_ROW.match(s)
                if m:
                    started = True
                    out.append((m.group(1), m.group(2).strip()))
                elif started and not s.startswith("|"):
                    break
    except OSError:
        pass
    if len(out) < 5:
        out = list(_LEVELS_FALLBACK)
    out.sort(key=lambda r: int("".join(ch for ch in r[0] if ch.isdigit()) or 0))
    return out
