# -*- coding: utf-8 -*-
"""梯子体检：climb 行生成的竖直节点链，能不能真的连上点图（2026-12-11）。

用法：
    python app/tools/data/check_climbs.py "<图目录>"
    python app/tools/data/check_climbs.py "<图目录>/edit/markers.txt"

它做的事和游戏里 ed_nav.c 的 climb_build_nodes 一样：
    1. 每行 climb 生成 N 个竖直节点（步长 step，顶端钳到 p.y+h），相邻双向连；
    2. 底端 / 顶端各找 2.5 m 内最近的可走点（找不到再退到 1.5 m 内）当接地点；
    3. 把这些边和文件里的 node add / edge add 合在一起，看连通性。

判据（人机能走的前提）：
    - 一个梯子的顶端要接得上下一个梯子的底端（竖直差 <= 0.30 m，水平 <= 1.5 m）；
    - 整条链的最低端要接得上地面点图（2.5 m 内有点）；
    - 最上面那个梯子的顶端要接到平台（竖直差 <= 0.50 m，水平 <= 1.5 m）；
      差 0.9 m 这种就是「F8 通、人机爬不上去」，得把高度补上。

只读，不碰游戏。退出码：0 = 没发现阻断问题；1 = 有阻断问题。
"""
import argparse
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)

STEP_GAP = 0.30      # 两个梯子首尾允许的最大竖直差（人机一步能跨过）
TOP_STEP = 0.50      # 梯子顶端到平台允许的最大竖直差
ANCHOR_R = 2.5       # 和 climb_find_anchor 一致
ANCHOR_FALLBACK = 1.5
MATCH = 0.35         # 游戏里 nav_find 的匹配半径
SAME = 0.02          # 同一坐标的去重半径


def parse_nav(path):
    nodes, edges = [], []
    for raw in open(path, encoding="utf-8", errors="replace"):
        t = raw.split()
        if not t or t[0].startswith("#"):
            continue
        if t[0] == "node" and len(t) >= 5:
            nodes.append((float(t[2]), float(t[3]), float(t[4])))
        elif t[0] == "edge" and len(t) >= 8:
            edges.append(((float(t[2]), float(t[3]), float(t[4])),
                          (float(t[5]), float(t[6]), float(t[7]))))
    return nodes, edges


def parse_climbs(path):
    out = []
    for raw in open(path, encoding="utf-8", errors="replace"):
        t = raw.split()
        if len(t) >= 10 and t[0] == "climb":
            out.append({
                "x": float(t[1]), "y": float(t[2]), "z": float(t[3]),
                "yaw": float(t[4]), "w": float(t[5]), "h": float(t[6]),
                "d": float(t[7]), "step": float(t[8]),
            })
    return out


def pick_nav(path):
    """markers.txt 同级目录里那个点图草稿（n0-….txt / 指纹.txt）。"""
    if os.path.isfile(path) and path.endswith(".txt") and not path.endswith("markers.txt"):
        return os.path.abspath(path)
    d = os.path.dirname(os.path.abspath(path))
    cand = [f for f in sorted(os.listdir(d))
            if f.endswith(".txt") and f not in ("markers.txt", "nogen.txt")
            and not f.startswith("_") and ".bak" not in f]
    return os.path.join(d, cand[0]) if cand else ""


def nearest(pool, pt, maxd, skip=()):
    best, bd = -1, maxd * maxd
    for i, q in enumerate(pool):
        if i in skip:
            continue
        d = (pt[0] - q[0]) ** 2 + (pt[1] - q[1]) ** 2 + (pt[2] - q[2]) ** 2
        if d < bd:
            bd, best = d, i
    return best, (math.sqrt(bd) if best >= 0 else None)


class Graph(object):
    def __init__(self):
        self.p = []
        self.adj = {}
        self.kind = []       # "file" / "climb#n"

    def add(self, pt, kind):
        self.p.append(pt)
        self.kind.append(kind)
        self.adj[len(self.p) - 1] = set()
        return len(self.p) - 1

    def edge(self, a, b):
        if a < 0 or b < 0 or a == b:
            return
        self.adj[a].add(b)
        self.adj[b].add(a)

    def comp(self, start):
        seen, stack = {start}, [start]
        while stack:
            x = stack.pop()
            for y in self.adj[x]:
                if y not in seen:
                    seen.add(y)
                    stack.append(y)
        return seen


def main():
    ap = argparse.ArgumentParser(description="梯子体检：climb 行生成的节点链接不接得上点图")
    ap.add_argument("path", help="图目录，或 <图>/edit/markers.txt")
    args = ap.parse_args()

    markers = args.path
    if os.path.isdir(markers):
        for cand in (os.path.join(markers, "edit", "output", "markers.txt"),
                     os.path.join(markers, "edit", "markers.txt"),
                     os.path.join(markers, "markers.txt")):
            if os.path.isfile(cand):
                markers = cand
                break
    if not os.path.isfile(markers):
        print("找不到 markers.txt：%s" % markers)
        return 2
    nav = pick_nav(markers)
    if not nav or not os.path.isfile(nav):
        print("找不到点图草稿（和 markers.txt 同目录的 *.txt）")
        return 2

    nodes, edges = parse_nav(nav)
    climbs = parse_climbs(markers)
    print("=" * 78)
    print("markers : %s" % markers)
    print("点图    : %s" % nav)
    print("  文件里 node add %d 行 · edge add %d 行 · climb %d 行"
          % (len(nodes), len(edges), len(climbs)))
    if not climbs:
        print("没有梯子，nothing to check")
        return 0

    g = Graph()
    for p in nodes:
        g.add(p, "file")
    for _a, _b in edges:
        ia, _ = nearest(g.p, _a, MATCH)
        ib, _ = nearest(g.p, _b, MATCH)
        if ia >= 0 and ib >= 0:
            g.edge(ia, ib)

    problems = []
    chain_tops = []
    for ci, c in enumerate(climbs, 1):
        n = int(math.floor(c["h"] / c["step"])) + 1
        if c["h"] - (n - 1) * c["step"] > 0.25:
            n += 1
        n = max(n, 2)
        idxs = []
        for i in range(n):
            y = c["y"] + i * c["step"]
            if y > c["y"] + c["h"]:
                y = c["y"] + c["h"]
            idxs.append(g.add((c["x"], y, c["z"]), "climb#%d" % ci))
        for i in range(n - 1):
            g.edge(idxs[i], idxs[i + 1])

        def anchor(pt):
            own = set(idxs)
            a, d = nearest(g.p, pt, ANCHOR_R, skip=own)
            if a < 0:
                a, d = nearest(g.p, pt, ANCHOR_FALLBACK, skip=own)
                if a >= 0:
                    return a, d, "只接上 1.5 m 内的点（2.5 m 内没有）"
            return a, d, ""

        ab, db, nb = anchor(g.p[idxs[0]])
        at, dt, nt = anchor(g.p[idxs[-1]])
        g.edge(idxs[0], ab)
        g.edge(idxs[-1], at)
        chain_tops.append((ci, idxs, at, dt))

        def fmt(i):
            return "无" if i < 0 else "点(%.2f %.2f %.2f)" % g.p[i]

        last = (ci == len(climbs))
        print("  梯子 #%-2d y=%7.2f..%7.2f  节点 %d  底接点 %s  顶接点 %s"
              % (ci, c["y"], c["y"] + c["h"], n,
                 fmt(ab) if ab >= 0 else "没有（2.5 m 内没有可走点）",
                 fmt(at) if at >= 0 else ("没有（2.5 m 内没有可走点）" if last
                                          else "留给下一个梯子接（见下面竖直差）")))
        if ab < 0:
            problems.append("梯子 #%d 底端 2.5 m 内没有路点：人机上不了这个梯子" % ci)
        if last and at < 0:
            problems.append("最上面那个梯子 #%d 顶端 2.5 m 内没有路点：爬上去下不来" % ci)
        if last and at >= 0:
            dy_t = g.p[at][1] - g.p[idxs[-1]][1]
            if abs(dy_t) > TOP_STEP:
                problems.append("最上面那个梯子 #%d 的顶端离接点还差 %.2f m（>%.2f）："
                                "A* 会通，人机跨不上去，把高度补上" % (ci, dy_t, TOP_STEP))
        if nt:
            print("        注意：%s" % nt)
        if nb:
            print("        注意：%s" % nb)
        # 下一个梯子的底端和这个的顶端差多少
        if ci < len(climbs):
            nxt = climbs[ci]
            gap = abs(nxt["y"] - (c["y"] + c["h"]))
            horiz = math.hypot(nxt["x"] - c["x"], nxt["z"] - c["z"])
            dyaw = abs((nxt["yaw"] - c["yaw"] + 180.0) % 360.0 - 180.0)
            print("        下一个梯子底端 %.2f，竖直差 %.2f m，水平 %.2f m，朝向差 %.0f°"
                  % (nxt["y"], gap, horiz, dyaw))
            if horiz > 0.30 or dyaw > 5.0:
                print("        注意：和下面这根不在一根竖线上（路点菜单准星对准上一根顶端再按 5，会自动对齐）")
            if gap > STEP_GAP:
                problems.append("梯子 #%d 顶端和梯子 #%d 底端差 %.2f m（>%.2f）："
                                "中间断了，人机爬到顶下不来" % (ci, ci + 1, gap, STEP_GAP))
            if horiz > 1.5:
                problems.append("梯子 #%d 和 #%d 水平错开 %.2f m：接不上" % (ci, ci + 1, horiz))

    # 连通性：整条链 + 最底下的接点，看是否同一个分量
    first = climbs[0]
    gi, _d = nearest(g.p, (first["x"], first["y"], first["z"]), ANCHOR_R)
    if gi >= 0:
        comp = g.comp(gi)
        tops = [t for _ci, _idxs, t, _d in chain_tops if t >= 0]
        top_ladder = chain_tops[-1]
        top_ok = top_ladder[2] >= 0 and top_ladder[2] in comp
        print("-" * 78)
        print("  从梯子 #1 底端（%.2f %.2f %.2f）出发的连通块：%d 个点"
              % (g.p[gi][0], g.p[gi][1], g.p[gi][2], len(comp)))
        print("  最上面的接点在同一块里：%s" % ("是" if top_ok else "否"))
        if not top_ok:
            problems.append("梯子链和平台的接点不在同一个连通块：F8 会说没连通")

    print("-" * 78)
    if problems:
        print("发现问题 %d 条：" % len(problems))
        for i, p in enumerate(problems, 1):
            print("  %d) %s" % (i, p))
        return 1
    print("没发现阻断问题：竖直链、底/顶接点、梯子之间的接缝都在容差内")
    return 0


if __name__ == "__main__":
    sys.exit(main())
