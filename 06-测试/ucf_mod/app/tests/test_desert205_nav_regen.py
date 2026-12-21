#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：沙漠灰205人机点图重建 + 人数交还原生（2026-12-20）。

跑法：python app/tests/test_desert205_nav_regen.py

背景：旧图 3 m 八邻域、含 4.24 m 斜边，人机在起点节点附近反复被拉回、绕圈；插件又在大厅
预加 8 个 ClientData，叠在游戏原生按页面总人数生成的人机上，页面设 16 时实际 23 只。
验收：草稿/成品是同一张 2.0 m 四邻域图（3266 点 / 6044 边），单连通、全部横纵边且长度受控；
插件不再调用 GenerateBotClient，运行配置 auto_bots205=0。"""
import collections
import hashlib
import json
import math
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, '.ucfroot')) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
MAP = os.path.join(ROOT, 'data', 'maps', '12_Desert205沙漠灰205')
FAIL = []


def check(cond, what):
    print(('  OK   ' if cond else '  !!   ') + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(ROOT, rel), 'r', encoding='utf-8', errors='replace') as f:
        return f.read()


def load_graph(path):
    nodes = []
    idx = {}
    edges = []
    for line in open(path, encoding='utf-8'):
        s = line.strip()
        if s.startswith('node add '):
            p = tuple(round(float(v), 3) for v in s.split()[2:5])
            idx[p] = len(nodes)
            nodes.append(p)
        elif s.startswith('edge add '):
            a = tuple(round(float(v), 3) for v in s.split()[2:5])
            b = tuple(round(float(v), 3) for v in s.split()[5:8])
            assert a in idx and b in idx, ('edge endpoint missing', a, b)
            edges.append((idx[a], idx[b]))
    return nodes, edges


print('[1] 新点图几何与连通性')
draft = os.path.join(MAP, 'edit', 'output', 'n0-0000000000000205.txt')
final = os.path.join(MAP, 'final', 'n0-0000000000000205.txt')
nodes, edges = load_graph(draft)
check(len(nodes) == 3266, '节点 3266（实际 %d）' % len(nodes))
check(len(edges) == 6044, '有向边记录 6044（实际 %d）' % len(edges))
adj = collections.defaultdict(set)
bad_dir = bad_len = 0
max_h = max_l = 0.0
for i, j in edges:
    a, b = nodes[i], nodes[j]
    dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    h = math.hypot(dx, dz)
    L = math.sqrt(h * h + dy * dy)
    if h >= 0.35 and abs(dx) > 1e-4 and abs(dz) > 1e-4:
        bad_dir += 1
    if h < 0.349 or h > 2.5001 or L > 2.5001:
        bad_len += 1
    max_h, max_l = max(max_h, h), max(max_l, L)
    adj[i].add(j)
    adj[j].add(i)
check(bad_dir == 0, '无斜向/不规则边（违规 %d）' % bad_dir)
check(bad_len == 0, '水平/3D 边长均 ≤2.5 m（违规 %d；实测最大 H=%.3f L=%.3f）' % (bad_len, max_h, max_l))
check(all(len(adj[i]) >= 1 for i in range(len(nodes))), '无孤立节点')
seen = {0}
stack = [0]
while stack:
    u = stack.pop()
    for v in adj[u]:
        if v not in seen:
            seen.add(v)
            stack.append(v)
check(len(seen) == len(nodes), '单连通分量覆盖全部节点（%d/%d）' % (len(seen), len(nodes)))
sha = hashlib.sha256(open(draft, 'rb').read()).hexdigest().upper()
check(sha == 'D44BDEDF698E105E6238AC5A2CD02349F43EABFFA69005BBE93E14011B479C76', '草稿 SHA256 为本次验收图')
check(open(draft, 'rb').read() == open(final, 'rb').read(), '成品与草稿逐字节一致')
for rel in ('edit/map.json', 'final/map.json'):
    m = json.load(open(os.path.join(MAP, rel), encoding='utf-8'))
    check(m['counts']['nodes'] == 3266 and m['counts']['edges'] == 6044 and m['map']['node_count'] == 3266 and m['map']['edge_count'] == 6044, rel + ' 点数/边数已更新')
mf = json.load(open(os.path.join(MAP, 'edit', 'manifest.json'), encoding='utf-8'))
check('3266' in mf.get('note', '') and '6044' in mf.get('note', ''), 'manifest 记录新图规模')

print('[2] 生成器默认值防回归')
gen = open(os.path.join(os.path.dirname(ROOT), 'RF205-沙漠灰迁移', 'code', 'nav', 'generate_routes.py'), encoding='utf-8').read()
check(bool(re.search(r"add_argument\('--spacing'[^\n]*default=2\.0\)", gen)), '生成器默认 spacing=2.0')
check(bool(re.search(r"add_argument\('--max-edge'[^\n]*default=2\.5\)", gen)), '生成器默认 max-edge=2.5')
check("add_argument('--diagonals',action='store_true'" in gen and "if args.diagonals else []" in gen, '斜边改为显式开关，默认关闭')

print('[3] 沙漠灰人数交还原生，不再叠加')
plugin = read('src/plugin.c')
check('try_auto_bots205' not in plugin and 'static void try_auto' not in plugin, '插件已移除 auto bot 预生成函数与调用')
check('gen_bot_fn fn = (gen_bot_fn)((char*)GA + 0x00B25B80u)' not in plugin, '插件不再调用 UI_GameRoom.GenerateBotClient(0xB25B80)')
check('native room total count is authoritative' in plugin, '旧配置非 0 时只记 ignored 日志')
cfg = json.load(open(os.path.join(ROOT, 'run', 'runtime', 'ucf_mod.json'), encoding='utf-8'))
check(cfg.get('auto_bots205', 0) == 0, '运行配置 auto_bots205=0')

if FAIL:
    print('\nFAILED %d: %s' % (len(FAIL), FAIL))
    raise SystemExit(1)
print('\nALL OK')