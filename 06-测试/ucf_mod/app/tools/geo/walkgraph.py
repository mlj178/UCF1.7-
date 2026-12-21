#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""walkgraph.py - 手动走图采点（walk_graph.txt）的离线统计 / 导出 / JSON

输入  <图>\edit\walk_graph\walk_graph.txt     ucf-walk-graph v1
        N <id> <x> <y> <z>        y = 地面高度（米）
        E <a> <b> <walk|ray>      无向边，a < b
输出  stats    节点 / 边 / 连通块 / 分层 / bbox
      export   点图包（node add / edge add，可自动按 map.json 校准 Y_FIX，可合并并压缩现有包，编辑行上限与插件 NAV_ED_MAX 同步）
      json     给三维查看器

跑法：
  python app/tools/geo/walkgraph.py stats --graph "<图>\edit\walk_graph\walk_graph.txt"
  python app/tools/geo/walkgraph.py export --graph ... --fp <指纹> --map-json <edit\map.json> --merge <现有包> --out <edit\walk_graph_<指纹>.txt>
  python app/tools/geo/walkgraph.py json --graph ... --out <edit\walk_graph\walk_graph.json>
"""
import argparse
import json
import math
import os
import sys

#: 导出时把地面 y 抬多高：半个路点方框 0.14 + 玩家脚底与人机 transform 的差 1.34
Y_FIX = 1.48
#: 节点判重半径，和插件 nav_find 的吸附半径一致
NODE_GAP = 0.35
#: 点图包编辑行上限（src/ucf.h NAV_ED_MAX）。2026-12-19：8192 只够沙漠灰第一段，
#: 第二段累计到 8214 条就整体拒绝。插件和导出器一起放宽到 65536，测试核对两边一致。
EDIT_CAP = 65536
KINDS = ("walk", "ray")


def _floats(bits, n):
    try:
        return tuple(float(v) for v in bits[:n])
    except (TypeError, ValueError):
        return None


def parse_graph(path):
    r"""读 ucf-walk-graph v1。坏行只计数，不打断；边端点缺节点的留给统计去报。"""
    header = {}
    nodes = []
    edges = []
    node_line = []
    edge_line = []
    seen = set()
    bad = 0
    line_no = 0
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            line_no += 1
            s = line.strip()
            if not s:
                continue
            if s.startswith("#"):
                for tok in s[1:].split():
                    if "=" in tok:
                        k, v = tok.split("=", 1)
                        header[k] = v
                continue
            bits = s.split()
            if bits[0] == "N" and len(bits) >= 5:
                try:
                    nid = int(bits[1])
                except ValueError:
                    bad += 1
                    continue
                p = _floats(bits[2:5], 3)
                if p is None or nid in seen:
                    bad += 1
                    continue
                seen.add(nid)
                nodes.append((nid, p))
                node_line.append(line_no)
            elif bits[0] == "E" and len(bits) >= 3:
                try:
                    a, b = int(bits[1]), int(bits[2])
                except ValueError:
                    bad += 1
                    continue
                kind = bits[3] if len(bits) > 3 and bits[3] in KINDS else "ray"
                if a == b:
                    bad += 1
                    continue
                edges.append((a, b, kind))
                edge_line.append(line_no)
            else:
                bad += 1
    return {"header": header, "nodes": nodes, "edges": edges, "bad": bad,
            "node_line": node_line, "edge_line": edge_line}


def since_graph(g, base):
    r"""只保留第 base 行之后追加的节点 / 边（本次走图）。

    base = 点「开始走图」那一刻 walk_graph.txt 的行数。旧节点的坐标留在 coords 里，
    给本次新增的 ray 边解析端点用（新点连到老点的捷径仍然要连）。
    """
    coords = {nid: p for nid, p in g["nodes"]}
    nl = g.get("node_line") or []
    el = g.get("edge_line") or []
    nodes = [n for n, ln in zip(g["nodes"], nl) if ln > base]
    edges = [e for e, ln in zip(g["edges"], el) if ln > base]
    out = dict(g)
    out.update({"nodes": nodes, "edges": edges, "coords": coords, "since": base})
    return out


def _index(nodes):
    return {nid: i for i, (nid, _p) in enumerate(nodes)}


def _dist(a, b):
    return math.sqrt((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2)


def components(nodes, edges):
    r"""并查集分块。返回 (块列表, 有效边数)；块按大小降序，块内是节点下标。"""
    idx = _index(nodes)
    parent = list(range(len(nodes)))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    used = 0
    for a, b, _k in edges:
        ia = idx.get(a)
        ib = idx.get(b)
        if ia is None or ib is None:
            continue
        used += 1
        ra, rb = find(ia), find(ib)
        if ra != rb:
            parent[rb] = ra
    groups = {}
    for i in range(len(nodes)):
        groups.setdefault(find(i), []).append(i)
    return sorted(groups.values(), key=lambda g: (-len(g), min(g))), used


def graph_stats(g):
    r"""统计用的数：边数、度、连通块、分层、bbox。导出和 stats 命令共用。"""
    nodes, edges = g["nodes"], g["edges"]
    idx = _index(nodes)
    n = len(nodes)
    deg = [0] * n
    walk = ray = bad_edges = 0
    max_len = 0.0
    length = 0.0
    for a, b, kind in edges:
        ia, ib = idx.get(a), idx.get(b)
        if ia is None or ib is None:
            bad_edges += 1
            continue
        deg[ia] += 1
        deg[ib] += 1
        if kind == "walk":
            walk += 1
        else:
            ray += 1
        d = _dist(nodes[ia][1], nodes[ib][1])
        length += d
        if d > max_len:
            max_len = d
    comps, _used = components(nodes, edges)
    largest = len(comps[0]) if comps else 0
    iso = sum(1 for d in deg if d == 0)
    if n:
        xs = [p[0] for _i, p in nodes]
        ys = [p[1] for _i, p in nodes]
        zs = [p[2] for _i, p in nodes]
        bbox = (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))
    else:
        bbox = None
    layers = {}
    for _i, p in nodes:
        layers[int(math.floor(p[1] + 0.5))] = layers.get(int(math.floor(p[1] + 0.5)), 0) + 1
    return {
        "nodes": n, "edges": len(edges) - bad_edges, "walk": walk, "ray": ray,
        "bad_edges": bad_edges, "comps": comps, "largest": largest,
        "iso": iso, "deg": deg, "max_len": max_len, "length": length,
        "bbox": bbox, "layers": layers,
    }


def _pct(part, whole):
    return (100.0 * part / whole) if whole else 0.0


def stats_text(path, g):
    st = graph_stats(g)
    out = []
    out.append("文件  %s" % path)
    h = g["header"]
    if h:
        keys = ("gap", "dup", "link", "rise", "ny", "sect")
        bits = ["%s=%s" % (k, h[k]) for k in keys if k in h]
        if bits:
            out.append("头    " + " ".join(bits))
    out.append("节点  %d" % st["nodes"])
    out.append("边    %d（walk %d / ray %d；端点缺失 %d；坏行 %d）"
               % (st["edges"], st["walk"], st["ray"], st["bad_edges"], g["bad"]))
    if st["nodes"]:
        out.append("连通块 %d（最大 %d / %.1f%%；孤立点 %d；平均度 %.1f）"
                   % (len(st["comps"]), st["largest"],
                      _pct(st["largest"], st["nodes"]), st["iso"],
                      (2.0 * st["edges"] / st["nodes"])))
        out.append("最长边 %.2f m · 总边长 %.1f m" % (st["max_len"], st["length"]))
        b = st["bbox"]
        out.append("bbox  x[%.1f, %.1f] z[%.1f, %.1f] y[%.1f, %.1f]"
                   % (b[0], b[1], b[4], b[5], b[2], b[3]))
        layers = sorted(st["layers"].items(), key=lambda kv: (-kv[1], kv[0]))
        if layers:
            out.append("分层  " + " · ".join("%d m: %d" % (y, c) for y, c in layers[:8]))
        if len(st["comps"]) > 1:
            for k, comp in enumerate(st["comps"][:8], 1):
                p = g["nodes"][comp[0]][1]
                out.append("块 #%d  %d 点  代表 (%.1f, %.1f, %.1f)"
                           % (k, len(comp), p[0], p[1], p[2]))
            if len(st["comps"]) > 8:
                out.append("…其余 %d 块" % (len(st["comps"]) - 8))
    return "\n".join(out)


# ---- 导出 grow 包 ---------------------------------------------------------

def _pack_node(line):
    bits = line.split()
    if len(bits) < 5:
        return None
    return _floats(bits[2:5], 3)


def _pack_edge(line):
    bits = line.split()
    if len(bits) < 8:
        return None
    a = _floats(bits[2:5], 3)
    b = _floats(bits[5:8], 3)
    if a is None or b is None:
        return None
    return (a, b)


def _pkey(p):
    return (round(p[0], 3), round(p[1], 3), round(p[2], 3))


def _ekey(a, b):
    ka, kb = _pkey(a), _pkey(b)
    return (ka, kb) if ka <= kb else (kb, ka)


def read_pack(path):
    r"""读现有包并压成规范形式：头 / grow / keep / 其他指令原样保留，node add 去重，
    无向 edge add 每对只留一行。

    插件对 `edge add A B` 会同时建 A<->B 两个方向；旧版 walkgraph 每对又写了一来一回
    两行，反向那行每次都被插件判重（日志「edge add 是重复行」）。原样保留这些重复行，
    每装一段，文件就白涨一倍边行，最后把固定上限撑爆。这里去掉的只是对插件完全等价的
    重复行，节点顺序、第一条边、其他命令都不变。"""
    lines = []
    nodes = []
    edges = set()
    seen_nodes = set()
    edits = 0
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            s = line.rstrip("\n\r")
            t = s.strip()
            if t.startswith("node add "):
                p = _pack_node(t)
                if p is not None:
                    key = _pkey(p)
                    if key in seen_nodes:
                        continue
                    seen_nodes.add(key)
                    nodes.append(p)
                lines.append(s)
                edits += 1
            elif t.startswith("edge add "):
                e = _pack_edge(t)
                if e is not None:
                    key = _ekey(e[0], e[1])
                    if key in edges:
                        continue
                    edges.add(key)
                lines.append(s)
                edits += 1
            elif t.startswith("jump add "):
                lines.append(s)
                edits += 1
            else:
                lines.append(s)
    return lines, nodes, edges, edits


def _median(vals):
    if not vals:
        return None
    s = sorted(vals)
    n = len(s)
    return s[n // 2] if (n % 2) else (s[n // 2 - 1] + s[n // 2]) / 2.0


def auto_y_fix(g, map_json):
    r"""按这张图的原生点层算 Y_FIX：原生中位 y - 走图地面中位 y。

    走图节点记的是地面高度；人机点图节点在原生点那一层。固定 1.48 是按
    storm 量的，运输船实测 1.14；直接写 1.48 会高 0.34，正好卡在 nav_find
    的 0.35 m 吸附半径边缘。
    """
    ys = [p[1] for _nid, p in g["nodes"]]
    if not ys:
        return Y_FIX, "没有节点，用默认"
    try:
        with open(map_json, "r", encoding="utf-8", errors="replace") as f:
            data = json.load(f)
    except (OSError, ValueError) as exc:
        return Y_FIX, "读不了 map.json（%s），用默认" % exc
    nys = []
    for n in (data.get("nodes") or []):
        p = n.get("p") if isinstance(n, dict) else None
        if isinstance(p, (list, tuple)) and len(p) >= 2:
            try:
                nys.append(float(p[1]))
            except (TypeError, ValueError):
                pass
    if not nys:
        return Y_FIX, "map.json 没有 nodes，用默认"
    gy = _median(ys)
    ny = _median(nys)
    fix = round(ny - gy, 2)
    if not (0.5 <= fix <= 2.5):
        return Y_FIX, "原生/地面差 %.2f m 不合理，用默认" % fix
    return fix, "原生中位 %.2f / 地面中位 %.2f" % (ny, gy)


def build_pack(g, fp="auto", merge_path="", cap=EDIT_CAP, y_fix=Y_FIX):
    r"""走图 -> grow 包行。返回 dict：lines / new_nodes / new_edges / edits / error。"""
    st = graph_stats(g)
    known = set((g.get("coords") or {}).keys())
    if known:
        bad = sum(1 for a, b, _k in g["edges"] if a not in known or b not in known)
    else:
        bad = st["bad_edges"]
    if bad:
        return {"lines": [], "new_nodes": 0, "new_edges": 0, "edits": 0,
                "error": "有 %d 条边的端点不在节点表里，先修 walk_graph.txt" % bad}
    base = []
    existing_nodes = []
    existing_edges = set()
    edits = 0
    if merge_path:
        base, existing_nodes, existing_edges, edits = read_pack(merge_path)
        if not base:
            return {"lines": [], "new_nodes": 0, "new_edges": 0, "edits": 0,
                    "error": "合并包是空的：%s" % merge_path}
    else:
        base = ["# ucf-navedit v1 fp=%s" % (fp or "auto"),
                "# walk: %d 点 / %d 边（%d walk / %d ray）"
                % (st["nodes"], st["edges"], st["walk"], st["ray"]),
                "grow"]
        edits = 0
    new_nodes = []
    new_edges = []
    new_edge_set = set()
    coord_of = {}
    added = []            # 新节点坐标，边改写时直接查
    for nid, p in g["nodes"]:
        q = (p[0], p[1] + y_fix, p[2])
        hit = None
        for old in existing_nodes + added:
            if _dist(q, old) <= NODE_GAP:
                hit = old
                break
        if hit is None:
            added.append(q)
            new_nodes.append("node add %.3f %.3f %.3f" % q)
            hit = q
        coord_of[nid] = hit
    # 本次走图只导新点，但边可能连到老点：老点坐标从 coords 里补，不重复写 node add
    for nid, p in (g.get("coords") or {}).items():
        if nid not in coord_of:
            coord_of[nid] = (p[0], p[1] + y_fix, p[2])

    for a, b, _kind in g["edges"]:
        qa, qb = coord_of.get(a), coord_of.get(b)
        if qa is None or qb is None or _pkey(qa) == _pkey(qb):
            continue
        key = _ekey(qa, qb)
        if key in existing_edges or key in new_edge_set:
            continue
        new_edge_set.add(key)
        # 一条无向边只写一行：插件对 edge add 默认 dir=0，会同时连双向。
        # 旧版把 A->B / B->A 都写出来，后一行必是重复行，还会随每次安装累积。
        new_edges.append("edge add %.3f %.3f %.3f %.3f %.3f %.3f" % (qa + qb))

    total = edits + len(new_nodes) + len(new_edges)
    if total > cap:
        return {"lines": [], "new_nodes": len(new_nodes), "new_edges": len(new_edges),
                "edits": total,
                "error": "输出包 %d 条编辑，超过上限 %d：降扇区 / 连边半径，或分块导出"
                         % (total, cap)}
    lines = list(base)
    # 合并包末尾可能没有空行；直接接新行，插件按行读，不受影响
    lines.extend(new_nodes)
    lines.extend(new_edges)
    return {"lines": lines, "new_nodes": len(new_nodes), "new_edges": len(new_edges),
            "edits": total, "y_fix": y_fix, "error": ""}


def default_out(graph_path):
    d = os.path.dirname(os.path.dirname(os.path.abspath(graph_path)))   # <图>\edit\input
    return os.path.join(d, "walk_pack.txt")


def cmd_stats(args):
    g = parse_graph(args.graph)
    print(stats_text(args.graph, g))
    st = graph_stats(g)
    return 0 if st["nodes"] else 1


def cmd_export(args):
    g = parse_graph(args.graph)
    if args.since_line > 0:
        full = graph_stats(g)
        if full["bad_edges"]:
            print("!! 有 %d 条边的端点不在节点表里，先修 walk_graph.txt" % full["bad_edges"])
            return 2
        g = since_graph(g, args.since_line)
        if not g["nodes"] and not g["edges"]:
            print("!! 第 %d 行之后没有新采的点：这次走图没记到东西" % args.since_line)
            return 3
    y_fix = args.y_fix
    if y_fix <= 0.0 and args.map_json:
        y_fix, y_note = auto_y_fix(g, args.map_json)
    elif y_fix <= 0.0:
        y_fix, y_note = Y_FIX, "默认（没给 map.json）"
    else:
        y_note = "命令行指定"
    r = build_pack(g, fp=args.fp, merge_path=args.merge, cap=args.cap, y_fix=y_fix)
    if r["error"]:
        print("!! " + r["error"])
        return 2
    print("Y_FIX %.2f（%s）" % (y_fix, y_note))
    out = args.out or default_out(args.graph)
    d = os.path.dirname(os.path.abspath(out))
    if d:
        os.makedirs(d, exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(r["lines"]) + "\n")
    print("新增节点 %d · 新增无向边行 %d · 包内编辑 %d / %d"
          % (r["new_nodes"], r["new_edges"], r["edits"], args.cap))
    print("写出 %s（%d 行，%.1f KB）"
          % (out, len(r["lines"]), os.path.getsize(out) / 1024.0))
    return 0


def cmd_json(args):
    g = parse_graph(args.graph)
    idx = _index(g["nodes"])
    nodes = [[p[0], p[1], p[2]] for _nid, p in g["nodes"]]
    edges = []
    for a, b, kind in g["edges"]:
        ia, ib = idx.get(a), idx.get(b)
        if ia is not None and ib is not None:
            edges.append([ia, ib, kind])
    data = {"nodes": nodes, "edges": edges}
    out = args.out or os.path.join(os.path.dirname(os.path.abspath(args.graph)),
                                   "walk_graph.json")
    d = os.path.dirname(os.path.abspath(out))
    if d:
        os.makedirs(d, exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("写出 %s（%d 点 / %d 边）" % (out, len(nodes), len(edges)))
    return 0


def main(argv=None):
    ap = argparse.ArgumentParser(description="手动走图采点 walk_graph.txt 的离线工具")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p = sub.add_parser("stats", help="统计节点 / 边 / 连通块 / 分层")
    p.add_argument("--graph", required=True)
    p.set_defaults(func=cmd_stats)

    p = sub.add_parser("export", help="导出 grow 点图包")
    p.add_argument("--graph", required=True)
    p.add_argument("--fp", default="auto")
    p.add_argument("--merge", default="", help="现有 <指纹>.txt；给定时输出完整包")
    p.add_argument("--out", default="")
    p.add_argument("--cap", type=int, default=EDIT_CAP)
    p.add_argument("--map-json", default="", help="<图>\\edit\\map.json，用来校准 Y_FIX")
    p.add_argument("--y-fix", type=float, default=0.0, help="手动指定 Y_FIX；0 = 自动 / 默认")
    p.add_argument("--since-line", type=int, default=0,
                   help="只导出这一行之后追加的点（本次走图）；0 = 全部")
    p.set_defaults(func=cmd_export)

    p = sub.add_parser("json", help="导出三维查看器 JSON")
    p.add_argument("--graph", required=True)
    p.add_argument("--out", default="")
    p.set_defaults(func=cmd_json)

    args = ap.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
