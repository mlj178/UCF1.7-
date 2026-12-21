#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""walkgraph.py 的离线自检：解析 / 统计 / 导出 / 合并压缩 / 编辑上限。

跑法：python app/tests/test_walkgraph.py

不碰游戏，不读地图包；全部用临时目录里的合成 walk_graph.txt。
"""
import json
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)
for _p in (os.path.join(UCF_ROOT, "app", "tools", "geo"),):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import walkgraph

GRAPH = """# ucf-walk-graph v1 gap=2.00 dup=0.35 link=6.00 rise=0.60 ny=0.96 sect=8
# N <id> <x> <y> <z>
# E <a> <b> <walk|ray>
N 0 0.000 0.000 0.000
N 1 2.000 0.000 0.000
N 2 2.000 0.000 2.000
N 3 0.000 0.000 2.000
N 4 10.000 0.000 10.000
E 0 1 walk
E 1 2 walk
E 2 3 walk
E 3 0 ray
"""

MAP_JSON = """{"nodes":[{"p":[0,1.14,0]},{"p":[2,1.14,0]}]}"""

PACK = """# ucf-navedit v1 fp=test
grow
node add 0.000 1.480 0.000
node add 2.000 1.480 0.000
edge add 0.000 1.480 0.000 2.000 1.480 0.000
edge add 2.000 1.480 0.000 0.000 1.480 0.000
"""


def write(path, text):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    return path


def check_parse(d):
    p = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    g = walkgraph.parse_graph(p)
    assert len(g["nodes"]) == 5, g["nodes"]
    assert len(g["edges"]) == 4, g["edges"]
    assert g["bad"] == 0, g["bad"]
    assert g["header"]["gap"] == "2.00", g["header"]
    st = walkgraph.graph_stats(g)
    assert st["nodes"] == 5 and st["edges"] == 4, st
    assert st["walk"] == 3 and st["ray"] == 1, st
    assert len(st["comps"]) == 2 and st["largest"] == 4, st
    assert st["iso"] == 1, st
    assert abs(st["max_len"] - 2.0) < 1e-6, st["max_len"]
    txt = walkgraph.stats_text(p, g)
    for s in ("节点  5", "边    4", "连通块 2", "最大 4 / 80.0%", "孤立点 1"):
        assert s in txt, (s, txt)
    print("  OK   解析 / 统计（5 点 4 边，2 块，1 孤立）")


def check_export(d):
    p = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    g = walkgraph.parse_graph(p)
    r = walkgraph.build_pack(g, fp="test")
    assert not r["error"], r["error"]
    assert r["new_nodes"] == 5 and r["new_edges"] == 4, r
    assert r["edits"] == 9, r["edits"]
    text = "\n".join(r["lines"])
    assert text.startswith("# ucf-navedit v1 fp=test"), text
    assert "\ngrow\n" in text, text
    assert "node add 0.000 1.480 0.000" in text, text
    assert "edge add 0.000 1.480 0.000 2.000 1.480 0.000" in text, text
    assert text.count("node add ") == 5, text
    assert text.count("edge add ") == 4, text
    # 一条无向边只写一行：插件收到 edge add 会同时连双向，反向那行以前每次都判重
    assert "edge add 2.000 1.480 0.000 0.000 1.480 0.000" not in text, text
    print("  OK   导出（Y_FIX=1.48，5 点 / 4 条无向边行 / 9 条编辑，无重复反向行）")


def check_merge(d):
    gpath = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    mpath = write(os.path.join(d, "existing.txt"), PACK)
    g = walkgraph.parse_graph(gpath)
    r = walkgraph.build_pack(g, fp="test", merge_path=mpath)
    assert not r["error"], r["error"]
    assert r["new_nodes"] == 3, r
    assert r["new_edges"] == 3, r
    assert r["edits"] == 9, r["edits"]
    text = "\n".join(r["lines"])
    assert text.startswith("# ucf-navedit v1 fp=test\ngrow\n"), text
    # 0 和 1 合并到现有包，0-1 这条已有边不重复写
    assert text.count("node add ") == 5, text
    assert text.count("edge add ") == 4, text
    assert "node add 0.000 1.480 0.000\n" in text, text
    # 现有包的有效节点和第一条无向边保留，旧文件里一来一回的重复行被压成一行
    assert "node add 2.000 1.480 0.000" in text, text
    assert text.count("edge add 0.000 1.480 0.000 2.000 1.480 0.000") == 1, text
    assert "edge add 2.000 1.480 0.000 0.000 1.480 0.000" not in text, text
    print("  OK   合并（2 点复用，0-1 边去重并压缩旧重复行，共 9 条编辑）")


def check_cap(d):
    p = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    g = walkgraph.parse_graph(p)
    r = walkgraph.build_pack(g, fp="test", cap=5)
    assert r["error"] and "超过上限" in r["error"], r
    assert not r["lines"], r["lines"]
    print("  OK   上限（9 > 5 拒绝写出）")


def check_bad(d):
    p = write(os.path.join(d, "bad.txt"), GRAPH + "E 0 99 walk\nE 1 1 ray\n")
    g = walkgraph.parse_graph(p)
    assert len(g["edges"]) == 5, g["edges"]
    st = walkgraph.graph_stats(g)
    assert st["bad_edges"] == 1 and g["bad"] == 1, (st, g["bad"])
    r = walkgraph.build_pack(g, fp="test")
    assert r["error"] and "端点" in r["error"], r
    print("  OK   坏边（端点缺失 1 条，导出拒绝）")


def check_yfix(d):
    p = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    m = write(os.path.join(d, "map.json"), MAP_JSON)
    g = walkgraph.parse_graph(p)
    fix, note = walkgraph.auto_y_fix(g, m)
    assert abs(fix - 1.14) < 1e-6, (fix, note)
    r = walkgraph.build_pack(g, fp="test", y_fix=fix)
    assert not r["error"], r["error"]
    assert r["y_fix"] == 1.14, r
    text = "\n".join(r["lines"])
    assert "node add 0.000 1.140 0.000" in text, text
    print("  OK   Y_FIX 自动（原生 1.14 / 地面 0.00 -> 1.14）")


def check_since(d):
    r"""按次导出：只取「开始走图」那行之后追加的节点 / 边（2026-12-14）。"""
    p = write(os.path.join(d, "walk_graph2.txt"),
              GRAPH + "N 5 4.000 0.000 4.000\nE 4 5 ray\n")
    g = walkgraph.parse_graph(p)
    base = len(GRAPH.rstrip("\n").splitlines())
    assert base == 12, base
    sg = walkgraph.since_graph(g, base)
    assert [n for n, _p in sg["nodes"]] == [5], sg["nodes"]
    assert sg["edges"] == [(4, 5, "ray")], sg["edges"]
    r = walkgraph.build_pack(sg, fp="test")
    assert not r["error"], r["error"]
    assert r["new_nodes"] == 1 and r["new_edges"] == 1 and r["edits"] == 2, r
    text = "\n".join(r["lines"])
    assert "node add 4.000 1.480 4.000" in text, text
    # 老点 4 的坐标从 coords 里补，边仍然连得回去
    assert "edge add 10.000 1.480 10.000 4.000 1.480 4.000" in text, text
    assert "node add 0.000 1.480 0.000" not in text, text
    # 已经导过一次：没有新行
    empty = walkgraph.since_graph(g, base + 2)
    assert not empty["nodes"] and not empty["edges"], empty
    print("  OK   按次导出（只导第 12 行之后的 1 点 / 1 边，老点靠 coords 解析）")


def check_compact_and_limit(d):
    r"""旧包反向边行压缩；真实大小级别累计包超过旧 8192 仍能导出；默认上限与插件一致。"""
    import re
    ucfh = os.path.join(UCF_ROOT, "src", "ucf.h")
    m = re.search(r"#define\s+NAV_ED_MAX\s+(\d+)", open(ucfh, encoding="utf-8", errors="replace").read())
    assert m and int(m.group(1)) == walkgraph.EDIT_CAP, (m.group(1) if m else None, walkgraph.EDIT_CAP)
    assert walkgraph.EDIT_CAP >= 65536, walkgraph.EDIT_CAP
    # 旧版 walkgraph 对每条无向边写两行；再混入重复 node 和重复边。压缩只去掉对插件无意义的冗余。
    old = ["# ucf-navedit v1 fp=compact", "# keep this comment", "grow"]
    for i in range(900):
        old.append("node add %.3f 1.480 0.000" % (i * 3.0))
    old.append("node add 0.000 1.480 0.000")          # 重复节点
    for i in range(899):
        a = "%.3f 1.480 0.000" % (i * 3.0)
        b = "%.3f 1.480 0.000" % ((i + 1) * 3.0)
        old.append("edge add " + a + " " + b)         # 插件默认双向
        old.append("edge add " + b + " " + a)         # 旧版多写的反向重复行
    old_path = write(os.path.join(d, "old_heavy.txt"), "\n".join(old) + "\n")
    base, nodes, edges, edits = walkgraph.read_pack(old_path)
    assert len(nodes) == 900 and len(edges) == 899 and edits == 1799, (len(nodes), len(edges), edits)
    assert sum(1 for x in base if x.startswith("edge add ")) == 899, len(base)
    assert all(x in base for x in ("# ucf-navedit v1 fp=compact", "# keep this comment", "grow"))
    assert len(old) - len(base) == 900, (len(old), len(base))  # 去掉1重复节点+899反向边
    big = ["# ucf-walk-graph v1"]
    for i in range(4500):
        big.append("N %d %.3f 0.000 0.000" % (i, i * 1.0))
    for i in range(4499):
        big.append("E %d %d walk" % (i, i + 1))
    gp = write(os.path.join(d, "big_walk.txt"), "\n".join(big) + "\n")
    g = walkgraph.parse_graph(gp)
    r = walkgraph.build_pack(g, fp="big")
    assert not r["error"], r["error"]
    assert r["new_nodes"] == 4500 and r["new_edges"] == 4499 and r["edits"] == 8999, r
    assert r["edits"] > 8192, r["edits"]
    # 连续把同一段合并三次：已有节点和边都识别，不重复追加，也不应随次数长大。
    mp = write(os.path.join(d, "merged.txt"), "\n".join(r["lines"]) + "\n")
    sizes = []
    for _ in range(3):
        rr = walkgraph.build_pack(g, fp="big", merge_path=mp)
        assert not rr["error"] and rr["new_nodes"] == 0 and rr["new_edges"] == 0, rr
        assert rr["edits"] == 8999, rr
        sizes.append(len(rr["lines"]))
        write(mp, "\n".join(rr["lines"]) + "\n")
    assert sizes == [9002, 9002, 9002], sizes   # 2 行注释 + 1 grow + 4500 点 + 4499 边
    print("  OK   压缩旧重复行（1799 有效 / 旧文件多出 900 行）；8999 条编辑超过旧 8192 仍可导出；重复合并不膨胀")


def check_json(d):
    p = write(os.path.join(d, "walk_graph.txt"), GRAPH)
    out = os.path.join(d, "walk_graph.json")
    rc = walkgraph.main(["json", "--graph", p, "--out", out])
    assert rc == 0, rc
    data = json.load(open(out, encoding="utf-8"))
    assert len(data["nodes"]) == 5, data
    assert len(data["edges"]) == 4, data
    assert data["nodes"][4] == [10.0, 0.0, 10.0], data["nodes"][4]
    print("  OK   JSON（5 点 / 4 边）")


def main():
    print("== walkgraph.py 离线自检 ==")
    with tempfile.TemporaryDirectory(prefix="walkgraph_") as d:
        check_parse(d)
        check_export(d)
        check_merge(d)
        check_cap(d)
        check_bad(d)
        check_yfix(d)
        check_since(d)
        check_compact_and_limit(d)
        check_json(d)
    print("\nOK: walkgraph 全部通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
