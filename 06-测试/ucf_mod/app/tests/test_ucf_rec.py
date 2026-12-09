#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""ucf_rec.py 的离线自检：造几条合成轨迹，钉住「简化版」录制的几条硬规矩。

2026-12-04 录制算法重写成一条链，这个文件跟着重写，钉的是这四条：

1. 节点只从采样帧里挑 —— 每个节点的坐标必须能在原始样本里逐字找到（不插值 / 不合并 / 不平滑）。
2. 链上相邻两点一定有一条边 —— 没有「断口」，人机不会走到一半停住。
3. 插件结算的跳事件（v0 >= 6 m/s）一律写成跳链，长度不裁剪、不按上限拒绝；v0 < 6 的离地算掉落，只写单向边。
4. 落地帧被吸附到下层（跳箱子时射线从箱子里打空）要按真落点算，不能把跳算成跳下。

另外覆盖：蹲走 / 蹲跳的列、静止提示、开关关掉后的行为、去重半径、插桩检查（C 侧蹲走链路）。
跑法：python tests/test_ucf_rec.py
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)      # 项目根：靠 .ucfroot 标记，本文件搬到哪都对
for _p in (HERE, os.path.join(UCF_ROOT, "app", "core"), os.path.join(UCF_ROOT, "app"),
           os.path.join(UCF_ROOT, "app", "tabs", "record")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import ucf_rec


def s(t, x, y, z, g=1, vy=0.0, sp=0, ct=0):
    return {"t": round(t, 3), "dt": 0.033, "x": round(x, 3), "y": round(y, 3),
            "z": round(z, 3), "g": g, "vy": vy, "sp": sp, "ct": ct}


def walk(out, t0, x0, x1, y, speed=5.0, step=0.033, z=0.0):
    r"""沿 x 走一段：**含终点**（终点那一帧就是下一次起跳前最后一帧，跳事件的 a 就是它）。"""
    n = max(1, int(abs(x1 - x0) / (speed * step)))
    for i in range(n + 1):
        out.append(s(t0 + i * step, x0 + (x1 - x0) * i / n, y, z))
    return t0 + n * step


def arc(out, t0, x0, x1, y0, y1, z0=0.0, z1=None, n=12, v0=10.0, ct=None):
    r"""空中那几帧：水平 (x0,z0)->(x1,z1)，高度 y0->y1 带一点抛物线。"""
    if z1 is None:
        z1 = z0
    for i in range(n):
        u = i / float(n - 1)
        y = y0 + (y1 - y0) * u + 0.8 * (1 - abs(2 * u - 1))
        out.append(s(t0 + i * 0.033, x0 + (x1 - x0) * u, y, z0 + (z1 - z0) * u,
                     g=0, vy=v0 if i == 0 else 4.0,
                     ct=0 if ct is None else ct(i)))
    return t0 + n * 0.033


def all_nodes(res):
    return [n for pc in res["pieces"] for n in pc["nodes"]]


def assert_on_samples(res, samples):
    r"""每个节点都必须原样出现在采样里（钉住「不插值、不合并、不漂移」）。"""
    src = [(x["x"], x["y"], x["z"]) for x in samples]
    bad = []
    for n in all_nodes(res):
        if not any(abs(n[0] - q[0]) < 1e-6 and abs(n[1] - q[1]) < 1e-6
                   and abs(n[2] - q[2]) < 1e-6 for q in src):
            bad.append(n)
    assert not bad, "有节点不在采样里（插值 / 漂移了）：%s" % bad[:3]


def assert_connected(res):
    r"""链上每一对相邻节点都要有边：walk 边 + 跳链/掉落边 = 节点数 - 1 - 断口数。"""
    n = res["nodes"]
    walk_edges = sum(len(pc["walk"]) for pc in res["pieces"])
    real = walk_edges + len(res["links"])
    assert real == n - 1 - len(res["gaps"]), (
        "链断了：%d 节点 / %d 条 walk 边 / %d 条 link / %d 个断口"
        % (n, walk_edges, len(res["links"]), len(res["gaps"])))


# ------------------------------------------------------------------ 场景
def build():
    r"""平地 30 m -> 跳上箱子(+1.9) -> 走 -> 6 m 跨跳 -> 走 -> 跳下 4 m -> 走 -> 静止 2.5 s。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 30.0, 0.0)
    t = arc(samples, t, 30.0, 31.2, 0.0, 1.9, n=12, v0=10.5)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [30.0, 0.0, 0.0], "b": [31.2, 1.9, 0.0],
                   "h": 1.2, "rise": 1.9, "air": 0.4, "v0": 10.5, "run": 3.0,
                   "kind": "mount"})
    t = walk(samples, t, 31.2, 45.0, 1.9)
    t = arc(samples, t, 45.0, 51.0, 1.9, 1.9, n=16, v0=10.5)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [45.0, 1.9, 0.0], "b": [51.0, 1.9, 0.0],
                   "h": 6.0, "rise": 1.4, "air": 0.8, "v0": 10.5, "run": 8.0,
                   "kind": "gap"})
    t = walk(samples, t, 51.0, 60.0, 1.9)
    # 跳下 4 m：起跳速度 0 = 不是跳，是掉下去
    t = arc(samples, t, 60.0, 60.8, 1.9, -2.1, n=14, v0=0.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [60.0, 1.9, 0.0], "b": [60.8, -2.1, 0.0],
                   "h": 0.8, "rise": 0.2, "air": 0.46, "v0": 0.0, "run": 1.8,
                   "kind": "down"})
    t = walk(samples, t, 60.8, 70.0, -2.1)
    for i in range(75):
        samples.append(s(t + i * 0.033, 70.0, -2.1, 0.0))
    return samples, events


def build_two_close_jumps():
    r"""两跳只隔 0.5 m：接缝不合并，保留两个节点和中间普通边。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 10.0, 0.0)
    t = arc(samples, t, 10.0, 12.7, 0.0, 1.2, z0=0.0, z1=0.4, n=10, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [10.0, 0.0, 0.0], "b": [12.7, 1.2, 0.4],
                   "h": 2.73, "rise": 1.2, "air": 0.33, "v0": 10.0, "run": 9.0,
                   "kind": "mount"})
    for i in range(6):
        u = i / 5.0
        samples.append(s(t + i * 0.033, 12.7 + 0.5 * u, 1.2, 0.4 + 0.1 * u))  # 落地后走 0.5 m
    t += 6 * 0.033
    t = arc(samples, t, 13.2, 15.4, 1.2, 2.8, z0=0.5, z1=0.75, n=10, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [13.2, 1.2, 0.5], "b": [15.4, 2.8, 0.75],
                   "h": 2.22, "rise": 1.6, "air": 0.33, "v0": 10.0, "run": 4.0,
                   "kind": "mount"})
    walk(samples, t, 15.4, 24.0, 2.8, z=0.75)
    return samples, events


def build_mergeable_seam():
    r"""上一跳落点 -> 下一跳起点只隔 0.5 m：不再合并，保留两个节点。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 10.0, 0.0)
    t = arc(samples, t, 10.0, 12.7, 0.0, 1.2, z0=0.0, z1=0.4, n=10, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [10.0, 0.0, 0.0], "b": [12.7, 1.2, 0.4],
                   "h": 2.73, "rise": 1.2, "air": 0.33, "v0": 10.0, "run": 9.0,
                   "kind": "mount"})
    for i in range(6):
        u = i / 5.0
        samples.append(s(t + i * 0.033, 12.7 + 0.5 * u, 1.2, 0.4 + 0.1 * u))
    t += 6 * 0.033
    t = arc(samples, t, 13.2, 14.5, 1.2, 2.2, z0=0.5, z1=0.6, n=10, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [13.2, 1.2, 0.5], "b": [14.5, 2.2, 0.6],
                   "h": 1.31, "rise": 1.0, "air": 0.33, "v0": 10.0, "run": 4.0,
                   "kind": "mount"})
    walk(samples, t, 14.5, 22.0, 2.2, z=0.6)
    return samples, events


def build_long_jump_chain():
    r"""连续三跳 3.6 / 3.9 / 4.4 m，跳之间走 1.1 / 1.6 m：接缝不合并，保留助跑边。

    复刻风暴 2026-12-09 的现场：落点 -> 下一跳起点 0.7~1.7 m，
    不合并，人机先走这段再起跳。
    """
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 2.0, 0.0)
    t = arc(samples, t, 2.0, 5.6, 0.0, 1.2, n=12, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [2.0, 0.0, 0.0], "b": [5.6, 1.2, 0.0],
                   "h": 3.6, "rise": 1.2, "air": 0.4, "v0": 10.0, "run": 8.0,
                   "kind": "gap"})
    t = walk(samples, t, 5.6, 6.7, 1.2)          # 落点 -> 下一跳起点 1.1 m
    t = arc(samples, t, 6.7, 10.6, 1.2, 2.6, n=12, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [6.7, 1.2, 0.0], "b": [10.6, 2.6, 0.0],
                   "h": 3.9, "rise": 1.4, "air": 0.4, "v0": 10.0, "run": 8.0,
                   "kind": "gap"})
    t = walk(samples, t, 10.6, 12.2, 2.6)        # 1.6 m
    t = arc(samples, t, 12.2, 16.6, 2.6, 4.2, n=12, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [12.2, 2.6, 0.0], "b": [16.6, 4.2, 0.0],
                   "h": 4.4, "rise": 1.6, "air": 0.4, "v0": 10.0, "run": 8.0,
                   "kind": "gap"})
    walk(samples, t, 16.6, 26.0, 4.2)
    return samples, events


def build_long_jump():
    r"""一跳 5.9 m：长度不裁剪、不提示，照样建跳链。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 20.0, 0.0)
    t = arc(samples, t, 20.0, 25.7, 0.0, 1.2, z0=0.0, z1=1.0, n=18, v0=10.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [20.0, 0.0, 0.0], "b": [25.7, 1.2, 1.0],
                   "h": 5.79, "rise": 1.2, "air": 0.59, "v0": 10.0, "run": 9.0,
                   "kind": "gap"})
    walk(samples, t, 25.7, 34.0, 1.2, z=1.0)
    return samples, events


def build_small_drop():
    r"""走下 0.735 m 的小落差：没有起跳速度，只写 A->B 单向边。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 12.0, 0.0)
    t = arc(samples, t, 12.0, 12.6, 0.0, -0.735, n=6, v0=0.0)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [12.0, 0.0, 0.0], "b": [12.6, -0.735, 0.0],
                   "h": 0.6, "rise": 0.1, "air": 0.2, "v0": 0.0, "run": 1.5,
                   "kind": "down"})
    walk(samples, t, 12.6, 22.0, -0.735)
    return samples, events


def build_crouch_jump():
    r"""6.93 m 蹲跳，落点低 0.735 m：主动起跳（v0=9.5）-> 跳链，蹲的起止写进第 10~12 列。"""
    samples, events = [], []
    t = walk(samples, 0.0, -2.0, 4.88, 9.9)
    n = 23
    for i in range(n):
        u = i / float(n - 1)
        y = 9.9 + 1.925 * (1 - (2 * u - 1) ** 2) - 0.735 * u
        samples.append(s(t + i * 0.033, 4.88 + 6.93 * u, y, -39.05, g=0,
                         vy=9.5 if i == 0 else 5.0, sp=1 if i == 0 else 0,
                         ct=1 if u > 0.6 else 0))
    t += n * 0.033
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [4.88, 9.9, -39.05], "b": [11.81, 9.165, -39.03],
                   "h": 6.93, "rise": 1.925, "air": 0.73, "v0": 9.5, "run": 8.2,
                   "kind": "gap", "ct": [0.57, -1.0], "ctb": 0})
    walk(samples, t, 11.81, 18.0, 9.165)
    return samples, events


def build_jump_down():
    r"""从高台跳下去：净下落 8.7 m，但确实是起跳（v0=9.5）——照样建跳链，只留单向。"""
    samples, events = [], []
    t = walk(samples, 0.0, -2.0, 4.0, 9.9)
    n = 20
    for i in range(n):
        u = i / float(n - 1)
        y = 9.9 + 1.9 * (1 - (2 * u - 1) ** 2) - 8.71 * u
        samples.append(s(t + i * 0.033, 4.0 + 9.88 * u, y, 0.0,
                         g=0, vy=9.5 if i == 0 else -5.0, sp=1 if i == 0 else 0))
    t += n * 0.033
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [4.0, 9.9, 0.0], "b": [13.88, 1.19, 0.0],
                   "h": 9.88, "rise": 1.917, "air": 1.2, "v0": 9.5, "run": 8.8,
                   "kind": "gap"})
    walk(samples, t, 13.88, 22.0, 1.19)
    return samples, events


def build_branch():
    r"""走 20 m 出去，横移 1.5 m，再沿原路走回来：同一处被走过两遍 = 岔路候选。"""
    samples = []
    t = walk(samples, 0.0, 0.0, 20.0, 0.0)
    for i in range(6):                       # 横向挪到 z = 1.5
        u = i / 5.0
        samples.append(s(t + i * 0.033, 20.0, 0.0, 1.5 * u))
    t += 6 * 0.033
    walk(samples, t, 20.0, 0.0, 0.0, z=1.5)  # 沿 z = 1.5 走回来
    return samples, []


def build_walk_crouch():
    r"""30 m 直路：x 6~13.5 蹲着走（约 1.5 s），x 22 附近手滑按了两帧 Ctrl（不算）。"""
    samples = []
    step = 0.033
    n = int(30.0 / (5.0 * step))
    for i in range(n + 1):
        x = 30.0 * i / float(n)
        samples.append(s(i * step, x, 0.0, 0.0, ct=1 if 6.0 <= x <= 13.5 else 0))
    for k in (int(0.73 * n), int(0.73 * n) + 1):
        samples[k]["ct"] = 1
    return samples, []


def build_climb_pop():
    r"""落地后一帧人已经在高台上（中间没有离地帧）：断成两层 + 一条补出来的跳链。"""
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 8.0, 0.0)
    t = arc(samples, t, 8.0, 9.2, 0.0, 1.9, n=12, v0=10.5)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [8.0, 0.0, 0.0], "b": [9.2, 1.9, 0.0],
                   "h": 1.2, "rise": 1.9, "air": 0.4, "v0": 10.5, "run": 3.0,
                   "kind": "mount"})
    t = walk(samples, t, 9.2, 10.1, 1.9)
    samples.append(s(t, 10.3, 1.9, 0.0))
    t += 0.033
    samples.append(s(t, 10.5, 4.2, 0.0))
    t += 0.033
    walk(samples, t, 10.5, 14.0, 4.2)
    return samples, events


def build_bad_landing():
    r"""跳上箱子，落地那一帧 y 被吸附到楼面（2026-12-04 17:20 那次的真实毛病）。

    落地帧写 0.00，下一帧才回到箱顶 2.00。以前这一跳会被算成「落在原处」，
    再过一帧又多一条 2 m 的竖向链。现在落点要按下一帧算，跳距还是 2.0。
    """
    samples, events = [], []
    t = walk(samples, 0.0, 0.0, 8.0, 0.0)
    t = arc(samples, t, 8.0, 9.0, 0.0, 2.0, n=12, v0=10.5)
    events.append({"t": round(t, 3), "ev": "jump",
                   "a": [8.0, 0.0, 0.0], "b": [9.0, 0.0, 0.0],
                   "h": 1.0, "rise": 2.0, "air": 0.4, "v0": 10.5, "run": 2.0,
                   "kind": "mount"})
    samples.append(s(t, 9.0, 0.0, 0.0))            # 吸附错层的那一帧
    t += 0.033
    samples.append(s(t, 9.05, 2.0, 0.0))           # 下一帧回到箱顶
    t += 0.033
    walk(samples, t, 9.05, 14.0, 2.0)
    return samples, events


# ------------------------------------------------------------------ 检查
def check_bots():
    r"""录制文件也要能分出玩家 / 人机：解析不混、界面有计数、控制台真的把 who 发给插件。"""
    head = {"kind": "rec", "schema": "ucf-trace/3", "who": "all", "hz": 30,
            "fields": ["t", "dt", "x", "y", "z", "g", "vy", "sp", "ct"]}
    lines = [
        json.dumps(head),
        json.dumps({"t": 0.0, "k": "p", "dt": 0.0, "x": 0.0, "y": 0.0, "z": 0.0,
                    "g": 1, "vy": 0.0, "sp": 0, "ct": 0}),
        json.dumps({"t": 0.1, "k": "b", "id": "a", "x": 1.0, "y": 0.0, "z": 0.0,
                    "g": 1, "vy": 0.0, "spd": 4.0, "j": 0, "en": 0, "act": "Move"}),
        json.dumps({"t": 0.2, "k": "b", "id": "a", "x": 1.2, "y": 0.0, "z": 0.0,
                    "g": 1, "vy": 0.0, "spd": 4.0, "j": 0, "en": 0, "act": "Move"}),
        json.dumps({"t": 0.15, "k": "b", "id": "b", "x": 5.0, "y": 0.0, "z": 0.0,
                    "g": 1, "vy": 0.0, "spd": 3.0, "j": 0, "en": 0, "act": "Chase"}),
    ]
    bots = ucf_rec.parse_bots(lines)
    assert sorted(bots) == ["a", "b"], bots.keys()
    assert [len(bots["a"]), len(bots["b"])] == [2, 1], bots
    samples, events = ucf_rec.parse_rec(lines)
    assert len(samples) == 1 and not events, (len(samples), events)
    print("parse_bots: a=2 b=1；玩家样本 1（人机不混进路点）")

    with open(os.path.join(UCF_ROOT, "app", "tabs", "record", "tab.py"),
              "r", encoding="utf-8") as f:
        tab = f.read()
    assert "self.rec_bots = {}" in tab, "录制页没初始化人机计数（会 AttributeError）"
    assert "ucf_rec.parse_bots(lines)" in tab, "录制页没解析人机行"
    assert '"who": self.rec_who_active' in tab, "录制开始没把 who 发给插件"
    assert "def rec_bot_stats" in tab and "人机 %d 台 / %d 条" in tab, \
        "录制页没显示人机台数 / 条数"


def check_crouch_c():
    r"""蹲走的三处实现要一起在：录制写第 5 列 / 插件读写第 5 列 / 人机路过时蹲。"""
    def src(name):
        with open(os.path.join(UCF_ROOT, "src", name), "r", encoding="utf-8") as f:
            return f.read()

    nav = src("ed_nav.c")
    assert "node add %.3f %.3f %.3f 1" in nav, "nav_save 没把蹲标记写回第 5 列"
    assert '"node %15s %f %f %f %f"' in nav, "nav_edit_load 没读第 5 列"
    assert "e.crouch = (ncw >= 5" in nav, "第 5 列没落到 NAVED.crouch"
    assert "static int nav_apply_crouch(P g)" in nav and "nav_apply_crouch(g);" in nav, \
        "进图后没有按坐标登记蹲点（nav_apply_all 里没调用）"
    assert "int cw_has(P nd)" in nav, "没有 cw_has（人机侧查表用）"
    sample = src("ed_sample.c")
    assert "void crouch_walk_tick(void)" in sample, "缺 crouch_walk_tick"
    assert "cw_has(nnd)" in sample and "0xF0" in sample, \
        "crouch_walk_tick 没查蹲点 / 没写 Bot.crouchEndTime(0xF0)"
    assert "crouch_walk_tick();" in src("ed_core.c"), "主循环没调用 crouch_walk_tick"
    assert "bot_crouchwalk" in src("cfg.c"), "配置表里没有 bot_crouchwalk"
    assert "e->crouch = 0" in src("ed_undo.c"), "nav_push 没清蹲标记（手加的点会带脏值）"
    print("crouch C 侧：写第 5 列 / 读回来 / 建表 / 路过时蹲 全在")


def main():
    check_bots()

    # ---- 主轨迹：走 / 跳上箱子 / 跨 6 m / 跳下 4 m / 静止 ----
    samples, events = build()
    res = ucf_rec.analyse(samples, step=4.0, events=events)
    print("summary:", ucf_rec.summary(res))
    print("nodes=%d edges=%d jumps=%d drops=%d gaps=%d spikes=%d" % (
        res["nodes"], res["edges"], len(res["jumps"]), len(res["drops"]),
        len(res["gaps"]), res["spikes"]))
    for i in res["issues"]:
        print("  issue:", i)
    assert res["ok"], res.get("why")
    assert not res["gaps"], res["gaps"]
    # 2026-12-06：这一跳 run=3.0 m/s（人机跑图约 8），复盘要提示「人机会飞过头」。
    assert any("起跳速度" in i for i in res["issues"]), res["issues"]
    assert_connected(res)
    assert_on_samples(res, samples)
    # 两条真跳（mount + 6 m 跨跳），一条掉落（v0=0 的 4 m）
    assert len(res["jumps"]) == 2, [(j["l3"], j["kind"]) for j in res["jumps"]]
    j = [x for x in res["jumps"] if x["kind"] == "mount"][0]
    assert abs(j["l3"] - 2.25) < 0.15, j
    assert len(res["drops"]) == 1 and abs(res["drops"][0]["drop"] - 4.0) < 0.3, res["drops"]
    assert len(res["statics"]) >= 1, res["statics"]
    assert res["nodes"] >= 10, res["nodes"]

    lines = ucf_rec.save_lines(res)
    text = "\n".join(lines)
    assert "node add " in text and "edge add " in text
    assert text.count("jump add") == 2, "两跳两条 jump add"
    # 2026-12-09：普通跳链默认双向（edge add 一次就同时有 A->B / B->A）
    ja = (j["a"][0], j["a"][1] + ucf_rec.Y_FIX, j["a"][2])
    jb = (j["b"][0], j["b"][1] + ucf_rec.Y_FIX, j["b"][2])
    assert ("edge add %.3f %.3f %.3f %.3f %.3f %.3f" % (ja[0], ja[1], ja[2], jb[0], jb[1], jb[2])) in text
    assert text.count("node add") == res["nodes"], (text.count("node add"), res["nodes"])
    # 落盘 y = 采样 y + Y_FIX（半个方框 + 脚底与人机 transform 的差）
    p0 = res["pieces"][0]["nodes"][0]
    n0 = [l for l in lines if l.startswith("node add")][0].split()
    assert abs(float(n0[3]) - (p0[1] + ucf_rec.Y_FIX)) < 1e-3, (n0, p0)
    print("save lines: %d（node %d / edge %d / jump %d）" % (
        len(lines), text.count("node add"), text.count("edge add"), text.count("jump add")))

    # 去重：同一份再存一遍不该冒出新行
    extra = ucf_rec.dedupe_lines(lines, text)
    assert not extra, "第二次保存不该再冒出行：%s" % extra[:3]
    print("dedupe: 第二次保存 0 行")

    # 开关：关掉跳跃 -> 没有跳链，但路线还是连着的
    sw = dict(ucf_rec.SW_DEFAULT)
    sw["jump"] = False
    r2 = ucf_rec.analyse(samples, step=4.0, sw=sw, events=events)
    assert not r2["jumps"] and not any(l.startswith("jump") for l in ucf_rec.save_lines(r2))
    assert_connected(r2)
    sw = dict(ucf_rec.SW_DEFAULT)
    sw["drop"] = False
    r3 = ucf_rec.analyse(samples, step=4.0, sw=sw, events=events)
    assert not r3["drops"], r3["drops"]
    assert_connected(r3)
    print("switch off jump / drop -> ok（路线仍然连成一条链）")

    # 采样间距：越大节点越少，节点始终在采样上
    counts = []
    for st in ucf_rec.STEP_OPTIONS:
        r = ucf_rec.analyse(samples, step=st, events=events)
        assert_on_samples(r, samples)
        assert_connected(r)
        counts.append(r["nodes"])
    print("step", "/".join("%g" % x for x in ucf_rec.STEP_OPTIONS), "-> nodes", counts)
    assert counts[0] >= counts[1] >= counts[2] >= counts[3], counts

    # 没有事件时（旧文件兜底）也不能崩
    r4 = ucf_rec.analyse(samples, step=4.0)
    print("no-events fallback -> jumps=%d est=%s" % (len(r4["jumps"]), r4.get("est")))
    assert r4["ok"]

    # 旧格式（1 版）样本也能读
    legacy = [{"t": i * 0.05, "x": i * 0.25, "y": 1.6, "z": 0.0, "gy": 0.0, "sp": 0, "ct": 0}
              for i in range(80)]
    r5 = ucf_rec.analyse(legacy, step=4.0)
    assert r5["ok"], r5.get("why")
    print("legacy v1 rows -> nodes=%d" % r5["nodes"])

    # ---- 两跳只隔 0.5 m：接缝不合并，保留两个节点和中间普通边 ----
    s2, e2 = build_two_close_jumps()
    r6 = ucf_rec.analyse(s2, step=1.5, events=e2)
    l3 = sorted(round(j["l3"], 2) for j in r6["jumps"])
    print("two close jumps -> links %d %s" % (len(r6["jumps"]), l3))
    assert len(r6["jumps"]) == 2, r6["issues"]
    assert abs(l3[0] - 2.73) < 0.2 and abs(l3[1] - 2.98) < 0.2, l3
    first_end = tuple(round(v, 2) for v in r6["jumps"][0]["b"])
    second_start = tuple(round(v, 2) for v in r6["jumps"][1]["a"])
    assert first_end == (12.7, 1.2, 0.4), first_end
    assert second_start == (13.2, 1.2, 0.5), second_start
    assert first_end != second_start, (first_end, second_start)
    assert not any("合并" in i for i in r6["issues"]), r6["issues"]
    assert r6["jump_gates"] == 0, r6["jump_gates"]   # 上一节点离起点 <=1 m，不补
    assert_connected(r6)

    # ---- 落点 -> 下一跳起点 0.5 m：不再合并，保留两个节点 ----
    s8, e8 = build_mergeable_seam()
    r8 = ucf_rec.analyse(s8, step=1.5, events=e8)
    print("mergeable seam -> jumps %s issues %s" % (
        [round(j["l3"], 2) for j in r8["jumps"]], r8["issues"]))
    assert len(r8["jumps"]) == 2, r8["issues"]
    first_end = tuple(round(v, 2) for v in r8["jumps"][0]["b"])
    second_start = tuple(round(v, 2) for v in r8["jumps"][1]["a"])
    assert first_end == (12.7, 1.2, 0.4), first_end
    assert second_start == (13.2, 1.2, 0.5), second_start
    assert first_end != second_start, (first_end, second_start)
    assert not any("合并" in i for i in r8["issues"]), r8["issues"]
    assert r8["jump_gates"] == 0, r8["jump_gates"]
    assert_connected(r8)
    assert_on_samples(r8, s8)
    lines8 = ucf_rec.save_lines(r8)
    assert sum(1 for l in lines8 if l.startswith("node add")) == r8["nodes"], (
        "落盘节点数应和结果一致")
    assert sum(1 for l in lines8 if l.startswith("jump add")) == 2, lines8

    # ---- 5.9 m 长跳：照样建链，不按跳链上限提示 ----
    s3, e3 = build_long_jump()
    r7 = ucf_rec.analyse(s3, step=1.5, events=e3)
    print("long jump -> links %d gaps %d" % (len(r7["jumps"]), len(r7["gaps"])))
    assert len(r7["jumps"]) == 1 and not r7["gaps"], (r7["jumps"], r7["gaps"])
    assert not any("跳链上限" in i for i in r7["issues"]), r7["issues"]
    # run=9.0：和人机跑图速度相当，不该报「飞过头」
    assert not any("起跳速度" in i for i in r7["issues"]), r7["issues"]

    # ---- 连续长跳 + 1~1.6 m 接缝：不合并，保留助跑边 ----
    s7, e7 = build_long_jump_chain()
    r7b = ucf_rec.analyse(s7, step=4.0, events=e7)
    print("long jump chain -> jumps %s issues %s" % (
        [round(j["l3"], 2) for j in r7b["jumps"]], r7b["issues"]))
    assert len(r7b["jumps"]) == 3, r7b["issues"]
    assert not any("合并" in i for i in r7b["issues"]), r7b["issues"]
    starts = [round(j["a"][0], 2) for j in r7b["jumps"]]
    assert starts == [2.0, 6.7, 12.2], starts
    assert round(r7b["jumps"][1]["a"][0], 2) != round(r7b["jumps"][0]["b"][0], 2), r7b["jumps"]
    assert round(r7b["jumps"][2]["a"][0], 2) != round(r7b["jumps"][1]["b"][0], 2), r7b["jumps"]
    assert all(j["l3"] > 3.0 for j in r7b["jumps"]), (
        "长跳照写", [round(j["l3"], 2) for j in r7b["jumps"]])
    assert not any("跳链上限" in i for i in r7b["issues"]), r7b["issues"]
    assert_connected(r7b)
    assert_on_samples(r7b, s7)
    assert sum(1 for l in ucf_rec.save_lines(r7b) if l.startswith("jump add")) == 3
    # 起跳点前补普通点：3 个起点各补 1 个，跳链端点不动
    assert r7b["jump_gates"] == 3, r7b["jump_gates"]
    assert any("补了普通点" in i for i in r7b["issues"]), r7b["issues"]
    gate_nodes = [p for pc in r7b["pieces"] for p in pc["nodes"]]
    for j in r7b["jumps"]:
        assert any(0.30 < ucf_rec.dist2(p, j["a"]) < 0.60 for p in gate_nodes), j["a"]
    sw_gate = dict(ucf_rec.SW_DEFAULT)
    sw_gate["jump_gate"] = False
    r7c = ucf_rec.analyse(s7, step=4.0, events=e7, sw=sw_gate)
    assert r7c["jump_gates"] == 0 and r7c["nodes"] == r7b["nodes"] - 3, (
        r7c["jump_gates"], r7c["nodes"], r7b["nodes"])

    # ---- 跳跃起点前 0.6 m 的小点：并到起跳点上（跳点坐标不动） ----
    S = [s(i * 0.033, i * 0.1, 0.0, 0.0) for i in range(80)]
    ct0 = [0] * len(S)
    J = [{"i0": 40, "i1": 60}]
    ch = [0, 34, 40, 60]              # 34 -> 40 是 0.6 m 的小点
    ch2, n2 = ucf_rec._prune_jump_stubs(S, ch, ct0, J)
    print("jump stub -> removed %d chain %s" % (n2, ch2))
    assert n2 == 1 and ch2 == [0, 40, 60], (n2, ch2)
    # 起跳帧前面的点是上一跳落点（跳链端点）：不动，接缝不合并时由普通边连接
    ch3, n3 = ucf_rec._prune_jump_stubs(
        S, ch, ct0, [{"i0": 34, "i1": 40}, {"i0": 40, "i1": 60}])
    assert n3 == 0 and ch3 == ch, (n3, ch3)
    # 蹲点：不动（蹲的起止边界有意义）
    ct1 = list(ct0)
    ct1[34] = 1
    ch4, n4 = ucf_rec._prune_jump_stubs(S, ch, ct1, J)
    assert n4 == 0 and ch4 == ch, (n4, ch4)
    # 第一个点：不动（路线起点）
    ch5, n5 = ucf_rec._prune_jump_stubs(S, [0, 40, 60], ct0, [{"i0": 0, "i1": 40}])
    assert n5 == 0 and ch5 == [0, 40, 60], (n5, ch5)

    # ---- 小落差（v0=0）只写单向边 ----
    s4, e4 = build_small_drop()
    r9 = ucf_rec.analyse(s4, step=4.0, events=e4)
    print("small drop -> drops %d" % len(r9["drops"]))
    assert len(r9["drops"]) == 1 and r9["drops"][0]["small"], r9["drops"]
    assert_connected(r9)
    txt9 = "\n".join(ucf_rec.save_lines(r9))
    a9, b9 = r9["drops"][0]["a"], r9["drops"][0]["b"]
    a9 = (a9[0], a9[1] + ucf_rec.Y_FIX, a9[2])
    b9 = (b9[0], b9[1] + ucf_rec.Y_FIX, b9[2])
    one = "edge out %.3f %.3f %.3f %.3f %.3f %.3f" % (a9[0], a9[1], a9[2], b9[0], b9[1], b9[2])
    add_ab = "edge add %.3f %.3f %.3f %.3f %.3f %.3f" % (a9[0], a9[1], a9[2], b9[0], b9[1], b9[2])
    add_ba = "edge add %.3f %.3f %.3f %.3f %.3f %.3f" % (b9[0], b9[1], b9[2], a9[0], a9[1], a9[2])
    assert one in txt9, "掉落应写 edge out（只 A->B）"
    assert add_ab not in txt9 and add_ba not in txt9, "掉落不该写双向 edge add"

    # ---- 从高台跳下去（v0=9.5）：是跳，就写跳链，只留单向 ----
    s6, e6 = build_jump_down()
    r11 = ucf_rec.analyse(s6, step=4.0, events=e6)
    print("jump down -> jumps %d drops %d oneway %s" % (
        len(r11["jumps"]), len(r11["drops"]),
        [j["oneway"] for j in r11["jumps"]]))
    assert len(r11["jumps"]) == 1 and not r11["drops"], (r11["jumps"], r11["drops"])
    assert r11["jumps"][0]["oneway"], r11["jumps"]
    assert_connected(r11)

    # ---- 蹲跳：事件带 ct -> jump add 第 10~12 列 ----
    s5, e5 = build_crouch_jump()
    r10 = ucf_rec.analyse(s5, step=4.0, events=e5)
    assert len(r10["jumps"]) == 1, r10["issues"]
    cj = r10["jumps"][0]
    assert abs(cj["ct0"] - 0.57) < 1e-6 and cj["ct1"] < 0 and cj["ctb"] == 0, cj
    line10 = [l for l in ucf_rec.save_lines(r10) if l.startswith("jump add")][0]
    assert line10.endswith(" 0.57 -1.00 0"), line10
    assert cj["oneway"], cj
    print("crouch jump -> %s" % line10)

    # ---- 岔路：同一处走过两遍要能标出来，且不影响落盘 ----
    s10, e10 = build_branch()
    r16 = ucf_rec.analyse(s10, step=4.0, events=e10)
    print("branch -> %d 处 · %s" % (len(r16["branches"]), ucf_rec.summary(r16)))
    assert r16["ok"] and r16["branches"], r16["issues"]
    assert any("岔路" in i for i in r16["issues"]), r16["issues"]
    sw = dict(ucf_rec.SW_DEFAULT)
    assert sw["branch"], "岔路识别默认要开"
    sw["branch"] = False
    r17 = ucf_rec.analyse(s10, step=4.0, sw=sw, events=e10)
    assert not r17["branches"], r17["branches"]
    # 岔路只是提示：开关两边落盘的节点 / 边数要一样
    assert (r16["nodes"], r16["edges"]) == (r17["nodes"], r17["edges"]), (
        r16["nodes"], r16["edges"], r17["nodes"], r17["edges"])

    # ---- 走路蹲：Ctrl 按着走的那段落到路点上 ----
    s7, e7 = build_walk_crouch()
    r12 = ucf_rec.analyse(s7, step=4.0, events=e7)
    print("walk crouch -> spans=%d nodes=%d summary=%s" % (
        len(r12["crouch_spans"]), r12["crouch_nodes"], ucf_rec.summary(r12)))
    assert r12["ok"] and len(r12["crouch_spans"]) == 1, r12["crouch_spans"]
    sp = r12["crouch_spans"][0]
    assert sp["dur"] >= 1.3 and abs(sp["t0"] - 1.2) < 0.2, sp
    assert 1.4 <= sp["len"] <= 8.0, sp
    assert r12["crouch_nodes"] >= 2, r12["crouch_nodes"]
    lines12 = ucf_rec.save_lines(r12)
    marked = [l for l in lines12 if l.startswith("node add ") and l.endswith(" 1")]
    assert len(marked) == r12["crouch_nodes"], (len(marked), r12["crouch_nodes"])
    for l in lines12:
        if l.startswith("node add "):
            bits = l.split()
            assert len(bits) in (5, 6), l
    xs = [float(l.split()[2]) for l in marked]
    assert min(xs) >= 5.5 and max(xs) <= 14.0, sorted(xs)
    assert any(abs(x - 6.0) < 1.2 for x in xs), sorted(xs)      # 蹲段两头都要有点
    assert any(abs(x - 13.5) < 1.2 for x in xs), sorted(xs)
    assert not any(21.5 <= x <= 22.5 for x in xs), sorted(xs)    # 手滑两帧不算
    assert not ucf_rec.dedupe_lines(lines12, "\n".join(lines12)), "蹲标记不该让去重失效"
    plain = "\n".join(l[:-2] if l.endswith(" 1") else l for l in lines12) + "\n"
    up, n_up = ucf_rec.upgrade_crouch(plain, r12)
    assert n_up == len(marked), (n_up, len(marked))
    up2, n2 = ucf_rec.upgrade_crouch(up, r12)
    assert n2 == 0 and up2 == up, "已经带标记的行不该重复加"
    sw = dict(ucf_rec.SW_DEFAULT)
    assert sw["crouch"], "走路下蹲默认要开"
    sw["crouch"] = False
    r13 = ucf_rec.analyse(s7, step=4.0, sw=sw, events=e7)
    assert r13["crouch_nodes"] == 0 and r13["crouch_spans"] == [], r13["crouch_spans"]
    print("walk crouch -> %d 点带蹲 / upgrade %d 行 / 开关关掉 0 点" % (
        len(marked), n_up))

    # ---- 落地后一帧人已经在高台上：不留墙面点，补一条跳链接住 ----
    s8, e8 = build_climb_pop()
    r14 = ucf_rec.analyse(s8, step=1.5, events=e8)
    print("climb pop -> nodes %d edges %d jumps %d gaps %d" % (
        r14["nodes"], r14["edges"], len(r14["jumps"]), len(r14["gaps"])))
    assert not r14["gaps"], r14["gaps"]
    assert_connected(r14)
    assert_on_samples(r14, s8)
    mid = [n for n in all_nodes(r14) if 10.2 <= n[0] <= 10.6 and 2.2 < n[1] < 3.9]
    assert not mid, "跳变中间不该有节点（会落在墙面上）：%s" % mid
    st = [j for j in r14["jumps"] if j["a"][1] < 2.5 and j["b"][1] > 3.9]
    assert len(st) == 1, [(j["a"], j["b"]) for j in r14["jumps"]]
    print("climb pop -> 墙面无点 / 无断口 / 补的跳链 %.2f m" % st[0]["l3"])

    # ---- 落地帧被吸附到楼面：落点要按下一帧算 ----
    s9, e9 = build_bad_landing()
    r15 = ucf_rec.analyse(s9, step=2.5, events=e9)
    print("bad landing -> jumps %s" % [(round(j["l3"], 2), round(j["b"][1] - j["a"][1], 2))
                                       for j in r15["jumps"]])
    assert len(r15["jumps"]) == 1, [(j["a"], j["b"]) for j in r15["jumps"]]
    jl = r15["jumps"][0]
    assert abs(jl["b"][1] - 2.0) < 0.05 and abs(jl["a"][1]) < 0.05, jl
    assert_connected(r15)
    assert_on_samples(r15, s9)
    ys = [n[1] for n in all_nodes(r15)]
    assert max(ys) < 2.5, "不该多出楼面那一层的点：%s" % ys

    # 控制台是常驻进程：这个模块刚从磁盘加载，code_stale() 必须是 False
    assert ucf_rec.code_stale() is False, "刚加载的模块不该被判成旧代码"

    check_crouch_c()
    print("OK: ucf_rec 自检通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
