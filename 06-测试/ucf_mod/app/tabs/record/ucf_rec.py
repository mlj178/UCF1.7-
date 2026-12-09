#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""录制轨迹 -> 路点：抽点、连边、跳链、落盘。

一句话：**节点只从采样里挑，边只连链上相邻两点，跳链只来自插件结算的跳事件。**

数据来源（ucf-trace/3，和「原始轨迹采集」同一套）：

    header {"kind":"rec","schema":"ucf-trace/3","hz":60,"src":"player",
            "fields":["t","dt","x","y","z","g","vy","sp","ct"]}
    样本   {"t":12.345,"dt":0.033,"x":..,"y":..,"z":..,"g":1,"vy":0.02,"sp":0,"ct":0}
           xyz = 玩家脚底世界坐标；g = 是否在地面；ct = 是否按着 Ctrl
    跳事件 {"t":12.9,"ev":"jump","a":[起跳点],"b":[落点],"h":水平跳距,"rise":跳高,
            "air":滞空,"v0":起跳竖直速度,"run":起跳水平速度,"kind":"gap|mount|down|hop",
            "ct":[c0,c1],"ctb":0}
           起跳判据在插件里（vy > 6 m/s），落点用游戏自己的 isGrounded

## 算法（2026-12-05 重写）

0. 丢掉吸附错层的落地帧（_drop_islands）。跳箱子落地那一帧，插件可能把 y 吸附到楼面
   （8.97 的平台写成 3.37）。一串落地帧持续不到 0.4 s、又比前后两层都矮 1 m 以上，
   就当它吸错了，整串丢掉。
1. 抽点（_chain）。按时间走一遍「在地面」的帧，三种情况落一个节点：
   离上一个节点 >= 采样间距（1.5 / 2.5 / 4 / 6 m）；
   折线偏离真实轨迹超过 DEV_MAX（走廊法，把偏得最远的那一帧落成节点）；
   蹲标记翻转（按 Ctrl / 松开的那一帧）。
   节点坐标就是那一帧的采样坐标，不插值、不合并、不平滑。
   跳事件的起跳帧 / 落地帧、蹲段的两个边界、两帧之间竖直跳了 CLIMB_STEP 以上的两端，
   都强制成节点。
2. 连边。链上相邻两点之间一定有一条边，按中间有没有离地帧 / 竖直跳变分类：
   插件结算的跳事件（起跳速度 v0 >= 6 m/s）一律写跳链，长度不裁剪，不设上限；
   v0 < 6 的离地算掉落，落点更低就只写 A->B 单向边；
   没结算到事件的上下层按高差补跳链或单向边；其余是普通双向边。
   落地帧被吸附到下层时，0.27 s 内那个更高的落地帧才是真落点（_event_span）。
3. 落盘。node add（第 5 列蹲标记）、edge add（走路双向）、jump add（跳链）、单向边（掉落）。
   y 统一抬 Y_FIX（半个方框 + 玩家脚底与人机 transform 的高度差）。
4. 岔路（_branches）：链上两点 2.5 m 以内、沿链绕了 8 m 以上 = 同一处走过两遍，
   在复盘图上打黄圈、事件栏写一句。只做提示，落盘照旧按普通边。

## 和旧版相比删掉的东西

* 不按 1.05 m 合并节点。合并会把点挪到 1 m 外，这是「点跑到行动路径之外」的主因。
* 不插值补点，不猜断段收口，不剪孤立点，不按单帧毛刺改写 y。
* 岔路（同一处走过两遍）和蹲（走路蹲 / 跳蹲）照旧记：岔路只在复盘图上打黄圈提示，
  蹲写进 node add 第 5 列和 jump add 第 10~12 列。
* 断口只剩「单帧水平位移 > 15 m」的传送，路线其余部分按构造是连着的。

只做纯计算（不读文件、不碰 tkinter），tests/test_ucf_rec.py 可以离线跑。
**读 jsonl 的部分和采集共用 core/ucf_sample.py**。
"""
import bisect
import math
import os
import sys
import time

try:
    import ucf_sample
except ImportError:          # 单独 import 时（app/core 不在 sys.path）自己找
    sys.path.insert(0, os.path.join(
        os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
        "core"))
    import ucf_sample

# ---- 阈值（改这里；录制页的说明文字跟着这几行写）------------------------
# 采样间距：两个相邻节点之间最多隔多远（3D）。1.5 给窄道 / 拐角多的图，4 是默认。
STEP_OPTIONS = (1.5, 2.5, 4.0, 6.0)
STEP_DEFAULT = 4.0
# 折线偏离真实轨迹超过这个距离就补一个节点。0.5 m 是「肉眼看不出被切角」的量级，
# 再小节点会变密（人机走折线会抖），再大拐角会被切掉。
DEV_MAX = 0.50
# 两个点近于这个距离就算同一个点。必须和插件 nav_find 的 0.35 m 一致：
# 落盘时按它去重，才不会出现「边按坐标找不到点」或者两点抢吸附。
NODE_GAP = 0.35
# 相邻两帧（都算在地面）竖直变化超过它就是「换了一层」：被顶上平台 / 电梯 / 踩斜面。
# 这种位移人机走不过去，按跳链或单向边处理。
CLIMB_STEP = 0.45
# 过渡里落点比起点低过这个高度算「掉落」：只写 A->B，人机走到边上自然下去。
FALL_DY = 0.50
# 插件记跳事件的起跳速度门槛（游戏 JumpPower=10.5，实测 vy 9.5~10.5）。
# 低于它就是走下来的，不写跳链。
JUMP_V0 = 6.0
# 人机跑图时的起跳水平速度（2026-12-06 风暴轨迹实测 7.4~8.8 m/s）。
# 玩家可以慢慢跳（4~7 m/s）跳过去，人机按 8 左右的速度会多飞
# (BOT_RUN - run) * 滞空 米，落点越过录下来的点。复盘里要提示这个差。
BOT_RUN = 8.0
# 连续跳链的接缝：上一跳落点到下一跳起点的水平 / 高差。
# 2026-12-09：只在几乎重合时合并（SEAM_H = NODE_GAP）；否则保留两个节点，
# 中间留一条普通边。之前 2.5 m 合并会把下一跳起点提前 0.7~1.7 m，
# 人机落到叶片上就立刻起跳，没有助跑和转身。
SEAM_H = NODE_GAP
SEAM_V = 0.15
# 跳跃起点前的小点：链上紧挨着起跳帧、比这个距离还近的普通点，直接并到起跳点上。
# 它不是路线的一部分，只是抽点规则在起跳前落下的一个「小的小路点」。
JUMP_STUB = 0.8
# 跳链起点前补普通点：上一节点离起点超过 JUMP_GATE_MIN_EDGE 时，
# 在来路 JUMP_GATE 米处补一个普通点，让「最近节点」在起跳点前 0.2 m 才切过去。
JUMP_GATE = 0.40
JUMP_GATE_MIN_EDGE = 1.0
# 单帧水平位移超过这个 = 传送（换图 / 坐标跳变），那一条边不建。
WARP_STEP = 15.0
# 边长超过这个值在复盘里标一句：人机可能绕不过去。
EDGE_MAX = 4.6
# 静止：连续这么久没位移，复盘里写一句，不加节点。
STATIC_TIME = 2.0
# 蹲走：Ctrl 按着走的连续段，短于这个秒数的不算（轻点一下 Ctrl 不该给点打蹲标记）。
CR_MIN_TIME = 0.20
# 岔路：链上两点水平/竖直都在 BRANCH_NEAR 以内、但沿链绕了 BRANCH_LOOP 以上，
# 说明同一处被走过两遍。只做提示（复盘图上打黄圈），落盘照旧按普通边。
BRANCH_NEAR = 2.5
BRANCH_LOOP = 8.0

# 落盘时把 y 抬多高（2026-12-04 用户要求：录制的点位比脚底高半个方框）。
# 采样是玩家脚底（Transform.position），游戏里路点方框半高 0.14 m（src/ed_vis.c 的
# bs_solid，边长 0.28），原样落盘方框正好一半埋在地面下。抬高半个方框，方框底面贴在
# 采样到的地面上；只改落盘坐标，不动 jsonl 原始样本，跳高 / 落差这些差值也不变。
NODE_LIFT = 0.14
# 2026-12-04：录制采到的玩家脚底 y 比人机实际站位（transform）低 1.34 m。
# 证据：同一处地面，人机轨迹 y=8.22 / 9.65，录制落盘 y=6.87 / 8.27；二楼守卫点
# 是用准星射线放的（15.22~15.47），同一块的录制落点却是 13.87。
# 也就是「玩家采样」和「人机 transform」差一个固定高度。落盘时补上，
# 路点才会落回人机站着的那一层，人机的「最近路点」才可能是跳链起点。
# 2026-12-09 实验：1.34 -> 0.86，Y_FIX 1.48 -> 1.00。
# 目的：节点整体降低 0.48 m，让人机更晚切到跳链起点，减少提前起跳。
# 代价：方框底面会埋进地面约 0.34 m；不行就把 0.86 改回 1.34。
SAMPLE_Y_FIX = 0.86
Y_FIX = NODE_LIFT + SAMPLE_Y_FIX

SWITCHES = (
    ("jump", "自动识别跳跃 / 跳上高台",
     "插件结算的跳事件 -> jump add。关掉就只写普通边，路线照样连着"),
    ("jump_gate", "跳链起点前补普通点",
     "上一节点离起跳点 >1 m 时，在来路 0.4 m 处补一个普通点，"
     "避免人机在两点中点就切到起跳点、提前起跳"),
    ("drop", "自动识别掉落",
     "没有起跳速度的离地（走下去 / 掉下去）-> 一条 A->B 单向边。关掉按普通双向边连"),
    ("branch", "自动识别岔路",
     "同一处走过两遍（2.5 m 内、沿路绕了 8 m 以上）-> 复盘图上打黄圈提示；"
     "落盘照旧按普通边，不影响数据"),
    ("crouch", "识别走路下蹲",
     "Ctrl 蹲着走的那段（>= 0.2 s）落成 node add 第 5 列 1；这里只管记录，"
     "人机跑图时蹲不蹲看上面「人机执行 · 人机蹲走」"),
    ("static", "静止提示",
     "2 s 没位移 -> 复盘里写一句，不加节点"),
)
SW_DEFAULT = {key: True for key, _l, _d in SWITCHES}


# 本模块被 import 的时刻。控制台是常驻进程，改了 ucf_rec.py 不重启就还是旧逻辑 ——
# 2026-11-27 连踩两次（「录进去了但复盘没有跳链」），所以复盘页要能自己发现。
_LOAD_TS = time.time()
_FILE = os.path.abspath(__file__)      # 导入时定死：进程中途换工作目录也不会指错文件


def code_stale():
    r"""磁盘上的 ucf_rec.py 比本进程里加载的这份新 -> 复盘用的是旧逻辑。"""
    try:
        return os.path.getmtime(_FILE) > _LOAD_TS + 0.5
    except OSError:
        return False


def dll_stale():
    r"""run/build/ucf_mod.dll 是不是旧的。

    两种情况都算旧：
      1) 比最新的 ucf_mod-<时间>-<hash>.dll 旧 —— 构建脚本编译完会复制成 ucf_mod.dll，
         游戏开着时这个文件锁着，复制失败，于是「编译成功、游戏还在跑旧 DLL」；
      2) 比 src 下最新的 .c / .h 旧 —— 改了源码压根没编译。
    复盘页按这个提示「游戏跑的是旧插件」。
    """
    try:
        # ucf_rec.py 在 <项目根>/app/tabs/record/ -> 往上 4 层才是项目根
        root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(_FILE))))
        d = os.path.join(root, "run", "build")
        cur = os.path.join(d, "ucf_mod.dll")
        if not os.path.isfile(cur):
            return False
        base_m = os.path.getmtime(cur)
        newest = 0.0
        for name in os.listdir(d):
            if name.startswith("ucf_mod-") and name.endswith(".dll"):
                newest = max(newest, os.path.getmtime(os.path.join(d, name)))
        src = os.path.join(root, "src")
        for name in os.listdir(src):
            if name.endswith(".c") or name.endswith(".h"):
                newest = max(newest, os.path.getmtime(os.path.join(src, name)))
        return newest > base_m + 5.0
    except OSError:
        return False


def norm_switch(sw):
    out = dict(SW_DEFAULT)
    if isinstance(sw, dict):
        for key in out:
            if key in sw:
                out[key] = bool(sw[key])
    return out


def dist2(a, b):
    return math.hypot(a[0] - b[0], a[2] - b[2])


def dist3(a, b):
    r"""三维距离：上下层两个点水平只差 1 m 也不能当成同一个点。"""
    return math.sqrt((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2)


def _pos(s):
    return (s["x"], s["y"], s["z"])


# ---------------------------------------------------------------- 解析（实现见 core/ucf_sample.py）
def parse_lines(lines):
    r"""jsonl 行 -> 玩家样本（按 t 排序、0.002 s 内去重；人机行不混进来）。

    和「开发者选项 -> 原始轨迹采集」读的是同一个函数（core/ucf_sample.player_rows），
    所以同一份文件在两个页面给出的样本数一定一样。
    """
    return ucf_sample.player_rows(lines)


def parse_events(lines):
    r"""jsonl 行 -> 插件结算的跳事件（按 t 排序）。"""
    return ucf_sample.jump_rows(lines)


def parse_rec(lines):
    r"""一次读全套：-> (样本, 跳事件)。控制台录制页用这个。"""
    lines = list(lines)
    return parse_lines(lines), parse_events(lines)


def parse_bots(lines):
    r"""人机样本（k="b"）-> 按 id 分组的列表。

    会话选了「人机 / 全部」时每台 10 Hz 一行：
    t / id / xyz / g / vy / spd / j(空中) / en(有敌人) / act(行为名|分隔) / tgt(闲逛目标)。
    人机样本只写日志、不进路点。
    """
    return ucf_sample.bots_by_id(lines)


def _grounded(s):
    if s.get("g") is not None:
        return s["g"] == 1
    return True          # 1 版没有 g：整条都当走路（只在读旧文件时退化）


def _ct_of(e):
    r"""事件里的蹲信息 -> (ct0, ct1, ctb)。

    插件写的原始事件是 "ct":[c0,c1] + "ctb"；ucf_sample.jump() 解析后是 ct0/ct1/ctb。
    两种都要认（测试 / 手工构造的事件只给其中一种）。
    """
    c0, c1 = e.get("ct0"), e.get("ct1")
    if c0 is None or c1 is None:
        try:
            c0, c1 = float(e["ct"][0]), float(e["ct"][1])
        except (KeyError, TypeError, ValueError, IndexError):
            c0, c1 = -1.0, -1.0
    return float(c0), float(c1), (1 if e.get("ctb") else 0)


def _kind(h, dy, v0, air=0.0):
    r"""跳事件的种类，只用来显示（建不建跳链只看 v0，不看这里）。

    插件（ed_sample.c jr_line）写的 kind 和这里一套判据：
      水平 < 0.5 m                   -> hop（原地小跳）
      没有起跳速度（v0 < 6 m/s）      -> down（走下来 / 掉下去）
      落点比起点高 0.5 m 以上         -> mount（跳上高台）
      其余（含主动跳、落点略低）       -> gap（跨过去）
    """
    if h < 0.5:
        return "hop"
    if v0 < JUMP_V0:
        return "down"
    if dy > 0.5:
        return "mount"
    return "gap"


def detect_events(samples):
    r"""没有事件行时的兜底识别（读旧文件 / 插件没结算时）。

    判据和插件一样：竖直速度 > 6 m/s 起跳，落地（g 由假变真）结算。
    1 版文件没有 vy，就用相邻两帧的位移算。
    """
    if len(samples) < 6:
        return []
    out = []
    i = 1
    while i < len(samples) - 3:
        dt = samples[i]["t"] - samples[i - 1]["t"]
        if dt <= 0.0005:
            i += 1
            continue
        v = samples[i].get("vy")
        if v is None or abs(v) < 0.01:
            v = (samples[i]["y"] - samples[i - 1]["y"]) / dt
        if v <= JUMP_V0:
            i += 1
            continue
        k = i
        apex = samples[i]["y"]
        while k + 1 < len(samples):
            vy = samples[k + 1].get("vy")
            if vy is None:
                d = samples[k + 1]["t"] - samples[k]["t"]
                vy = (samples[k + 1]["y"] - samples[k]["y"]) / d if d > 0.0005 else 0.0
            k += 1
            apex = max(apex, samples[k]["y"])
            if _grounded(samples[k]) and (samples[k]["t"] - samples[i]["t"]) > 0.06:
                break
            if samples[k]["t"] - samples[i]["t"] > 3.0:
                break
        A, B = samples[i - 1], samples[k]
        h = math.hypot(B["x"] - A["x"], B["z"] - A["z"])
        dy = B["y"] - A["y"]
        air = B["t"] - A["t"]
        out.append({"t": B["t"], "a": (A["x"], A["y"], A["z"]), "b": (B["x"], B["y"], B["z"]),
                    "h": h, "rise": apex - A["y"], "air": air,
                    "v0": v, "run": 0.0, "kind": _kind(h, dy, v, air), "est": True,
                    "ct0": -1.0, "ct1": -1.0, "ctb": 0})
        i = k + 1
    return out


# ---------------------------------------------------------------- 几何
def _seg_dev(p, a, b):
    r"""点到线段 ab 的距离（3D）。用来判断这一段直线能不能代表轨迹。"""
    ax, ay, az = a
    dx, dy, dz = b[0] - ax, b[1] - ay, b[2] - az
    L2 = dx * dx + dy * dy + dz * dz
    if L2 < 1e-12:
        return dist3(p, a)
    t = ((p[0] - ax) * dx + (p[1] - ay) * dy + (p[2] - az) * dz) / L2
    t = max(0.0, min(1.0, t))
    return dist3(p, (ax + dx * t, ay + dy * t, az + dz * t))


def _drop_islands(samples, max_t=0.40, dy=1.0):
    r"""丢掉「比前后两层都矮、活不过 0.4 s」的落地帧串 —— 吸附到下层地面的那些帧。

    实测（风暴 2026-12-04 17:20 那次，跳箱子）：玩家在一摞箱子上一级一级跳，
    每一级的落地帧 y 都被吸附到楼面（3.37），下一帧又回到箱顶（6.87 / 8.97 / 11.07）。
    这些帧留在链上会多出「掉下去又跳上来」的竖向链，人机照着跳就是 5.6 m、7.7 m 的跳链，
    同时把落地的那一跳算成「跳下」，跳链整条丢掉。
    判据：这串落地帧持续不到 max_t 秒，且比前后两层都矮 dy 以上（只抓「吸附到下面」，
    不碰「跳上箱子后马上又跳」那种正常的高处短停留）。只丢这些帧，x/z 和其它帧一概不动。
    """
    gidx = [i for i, s in enumerate(samples) if s.get("g")]
    if len(gidx) < 3:
        return samples, 0
    # 分层：相邻落地帧高差 <= 0.30 m 算同一层（台阶、斜坡会连成一层）
    runs = []
    for k, i in enumerate(gidx):
        y = samples[i]["y"]
        if runs and abs(y - samples[gidx[runs[-1][1]]]["y"]) <= 0.30:
            runs[-1][1] = k
        else:
            runs.append([k, k])
    bad = set()
    for r in range(1, len(runs) - 1):
        k0, k1 = runs[r]
        t0, t1 = samples[gidx[k0]]["t"], samples[gidx[k1]]["t"]
        y = samples[gidx[k0]]["y"]
        y0 = samples[gidx[runs[r - 1][1]]]["y"]
        y2 = samples[gidx[runs[r + 1][0]]]["y"]
        if (t1 - t0) <= max_t and y < y0 - dy and y < y2 - dy:
            bad.update(gidx[k0:k1 + 1])
    if not bad:
        return samples, 0
    return [s for i, s in enumerate(samples) if i not in bad], len(bad)


def _clean_crouch(samples, ct):
    r"""短的蹲段就地抹掉（ct 里 1 改成 0）；返回够长的蹲段 [{"t0","t1","dur","len","p"}]。

    轻点一下 Ctrl、上下台阶蹭出来的零星一帧都不该给路点打蹲标记。
    p = 这段的起点，复盘图上打点用。
    """
    out = []
    i, n = 0, len(ct)
    while i < n:
        if not ct[i]:
            i += 1
            continue
        j = i
        while j < n and ct[j]:
            j += 1
        dur = samples[j - 1]["t"] - samples[i]["t"]
        if dur + 1e-9 < CR_MIN_TIME:
            for k in range(i, j):
                ct[k] = 0
        else:
            ln = 0.0
            for k in range(i + 1, j):
                ln += dist2(_pos(samples[k - 1]), _pos(samples[k]))
            out.append({"t0": samples[i]["t"], "t1": samples[j - 1]["t"], "dur": dur,
                        "len": ln, "p": _pos(samples[i])})
        i = j
    return out


def _event_span(samples, e):
    r"""跳事件 -> (起跳帧下标, 落地帧下标)，两端都取**落地帧**。

    落地 = 事件时间之后第一个落地帧；起跳 = 它之前滞空窗内离事件 a 最近的落地帧。
    只认落地帧：空中那些帧的 y 会被游戏吸附到下层地面（实测 8.97 的平台写成 3.37），
    拿来当端点就会把「跳上平台」算成「跳下 5.6 m」。
    找不到就返回 (None, None)，这一跳按普通过渡处理。
    """
    n = len(samples)
    if n < 2:
        return None, None
    t = float(e.get("t") or 0.0)
    i1 = -1
    for i in range(n):
        if samples[i]["t"] >= t - 1e-6 and _grounded(samples[i]):
            i1 = i
            break
    if i1 < 0:
        return None, None
    i0 = -1
    a = e.get("a")
    if isinstance(a, (list, tuple)) and len(a) == 3:
        air = max(0.0, float(e.get("air") or 0.0))
        lo = t - air - 0.35
        best, bd = -1, 1e9
        for i in range(i1 - 1, -1, -1):
            if samples[i]["t"] < lo:
                break
            if not _grounded(samples[i]):
                continue
            d = dist3(_pos(samples[i]), a)
            if d < bd:
                bd, best = d, i
        i0 = best
    if i0 < 0:
        for i in range(i1 - 1, -1, -1):
            if _grounded(samples[i]):
                i0 = i
                break
    # 落地那一帧常被吸附到下层（射线从箱子里打空，直接打到楼面），过一两帧才回到真高度。
    # 0.27 s 内出现比它高 1 m 以上的落地帧，就当那才是真落点。
    seen = 0
    for k in range(i1 + 1, min(i1 + 10, n)):
        if not _grounded(samples[k]):
            continue
        seen += 1
        if samples[k]["y"] - samples[i1]["y"] > 1.0:
            i1 = k
            break
        if samples[k]["y"] < samples[i1]["y"] - 1.0:
            break
        if seen >= 3:          # 连着三帧都在这一层：落点没被吸附错，别往后推
            break
    if i0 < 0 or i1 <= i0:
        return None, None
    return i0, i1


def _chain(samples, walk, ct, forced, step):
    r"""按时间挑节点 -> [样本下标]。

    三条落点规则：离上一个节点 >= step；折线偏离轨迹 > DEV_MAX；蹲标记翻转。
    forced（跳事件端点）一定落点。

    偏差判定：先把候选帧攒着，每来一帧就量一遍「已有候选到 last->这一帧 这条弦」的最远距离，
    超过 DEV_MAX 就把最远的那个候选落成节点。等价于在轨迹外面套一条 DEV_MAX 宽的走廊，
    走廊拐不动了就补一个点。节点永远是真实采样帧。
    """
    chain = []
    last = -1
    seg = []
    for i in range(len(samples)):
        if not walk[i] and i not in forced:
            continue
        if last < 0:
            chain.append(i)
            last = i
            continue
        q = _pos(samples[last])
        if i in forced or ct[i] != ct[last] or dist3(_pos(samples[i]), q) >= step:
            chain.append(i)
            last = i
            seg = []
            continue
        seg.append(i)
        p = _pos(samples[i])
        worst, wi = -1.0, -1
        for x in seg:
            d = _seg_dev(_pos(samples[x]), q, p)
            if d > worst:
                worst, wi = d, x
        if worst > DEV_MAX:
            chain.append(wi)
            last = wi
            seg = [x for x in seg if x > wi]
    # 最后一个落地帧也要是节点：路线终点就是录制停下的地方
    if last >= 0:
        tail = -1
        for i in range(len(samples) - 1, last, -1):
            if walk[i] or i in forced:
                tail = i
                break
        if tail > last and dist3(_pos(samples[tail]), _pos(samples[last])) >= NODE_GAP:
            chain.append(tail)
    return chain


def _collapse(samples, chain, forced):
    r"""链上相邻两点近于 NODE_GAP 就只留一个（优先留跳事件端点）。"""
    out = []
    for i in chain:
        if out and dist3(_pos(samples[i]), _pos(samples[out[-1]])) < NODE_GAP:
            if i in forced and out[-1] not in forced:
                out[-1] = i
            continue
        out.append(i)
    return out


def _prune_jump_stubs(samples, chain, ct, jumps, stub=JUMP_STUB):
    r"""去掉跳跃起点前那个「小的路点」 -> (新链, 去掉的个数)。

    2026-12-06 用户要求：录制的跳点前面不要再冒出一个小点。链上紧挨着起跳帧、
    距离比 JUMP_STUB 还近的普通点，并到起跳点上（删前一个点，保留起跳点本身，
    起跳坐标一点不动）。三种点不删：
      * 第一个点（路线起点）；
      * 跳链端点（上一跳落点 → 下一跳起点的缝，交给 _merge_jump_seams 处理，
        那里会把下一跳起点挪到落点上）；
      * 蹲点（蹲的起止边界有意义，删了人机会晚蹲）。
    """
    if not jumps:
        return chain, 0
    ends = set()
    for j in jumps:
        ends.add(j["i0"])
        ends.add(j["i1"])
    drop = set()
    for j in jumps:
        try:
            p = chain.index(j["i0"])
        except ValueError:
            continue
        if p <= 1:
            continue
        q = chain[p - 1]
        if q in ends or ct[q]:
            continue
        if dist3(_pos(samples[q]), _pos(samples[j["i0"]])) > stub:
            continue
        drop.add(q)
    if not drop:
        return chain, 0
    return [i for i in chain if i not in drop], len(drop)


def _add_jump_gate_nodes(samples, walk, chain, jumps):
    r"""在跳链起点前来路 0.4 m 补一个普通点。

    人机的 near 是「最近节点」，上一节点 P 到起跳点 A 的中点就会切到 A。
    P-A 超过 1 m 时，提前量太大（最大可到 P-A 的一半）。在 A 前来路
    0.4 m 补 Q，near 切到 A 的位置就变成 Q-A 的中点，即 A 前 0.2 m。

    只处理走路边（中间没有离地帧、没有 CLIMB_STEP 以上的台阶）；
    跳链 A->B 不动，只加普通点/普通边。返回 (新 chain, 补点数)。
    """
    inserts = set()
    for j in jumps:
        if float((j.get("e") or {}).get("v0") or 0.0) < JUMP_V0:
            continue          # 掉落/走下台阶，不是跳链起点
        ka = bisect.bisect_right(chain, j["i0"]) - 1
        if ka <= 0 or chain[ka] != j["i0"]:
            continue
        p, a = chain[ka - 1], chain[ka]
        pa, aa = _pos(samples[p]), _pos(samples[a])
        if dist2(pa, aa) <= JUMP_GATE_MIN_EDGE:
            continue
        # 只处理普通走路边；跳/掉/台阶边不补
        walkable = True
        for x in range(p + 1, a):
            if not walk[x]:
                walkable = False
                break
        if walkable:
            for x in range(p, a):
                if (walk[x] and walk[x + 1]
                        and abs(samples[x + 1]["y"] - samples[x]["y"]) > CLIMB_STEP):
                    walkable = False
                    break
        if not walkable:
            continue
        best = None
        for x in range(p + 1, a):
            d = dist2(_pos(samples[x]), aa)
            if d < NODE_GAP or d > JUMP_GATE + 0.20:
                continue
            err = abs(d - JUMP_GATE)
            if best is None or err < best[0]:
                best = (err, x)
        if best is not None:
            inserts.add(best[1])
    if not inserts:
        return chain, 0
    new = sorted(set(chain) | inserts)
    return new, len(new) - len(chain)


def _static_spans(samples, sw):
    r"""连续 2 s 水平没位移的段落（只提示，不加节点）。"""
    out = []
    if not sw["static"]:
        return out
    n = len(samples)
    i = 0
    while i < n:
        j = i
        while j + 1 < n:
            if math.hypot(samples[j + 1]["x"] - samples[j]["x"],
                          samples[j + 1]["z"] - samples[j]["z"]) > 0.06:
                break
            j += 1
        dur = samples[j]["t"] - samples[i]["t"]
        if dur >= STATIC_TIME:
            out.append({"p": _pos(samples[i]), "t": dur})
        i = j + 1
    return out


def _branches(pos, sw):
    r"""岔路候选：同一处被走过两遍。

    链上第 i 个点和第 j 个点（隔了至少 3 个点）三维距离 <= BRANCH_NEAR，
    但沿链走过去的里程 >= BRANCH_LOOP —— 中间绕了一大圈又回到原处。
    每个 i 只记一次。只做复盘提示：落盘照旧按普通边，不额外建跳链 / 单向边。
    """
    out = []
    if not sw["branch"]:
        return out
    n = len(pos)
    if n < 5:
        return out
    acc = [0.0]
    for k in range(n - 1):
        acc.append(acc[-1] + dist3(pos[k], pos[k + 1]))
    for i in range(n):
        for j in range(i + 3, n):
            if acc[j] - acc[i] < BRANCH_LOOP:
                continue
            if dist3(pos[i], pos[j]) <= BRANCH_NEAR:
                out.append({"p": pos[i], "pi": i, "gap": acc[j] - acc[i]})
                break
    return out


def _merge_jump_seams(out):
    r"""把「上一跳落点」和「下一跳起点」中间几乎重合的缝合并成一个节点。

    只在水平 <= SEAM_H（NODE_GAP 0.35 m）、竖直 <= SEAM_V 时合并；超过就
    保留两个节点，中间那条普通边走/跑就是人机的助跑和转身距离。
    2026-12-09 风暴实测：2.5 m 合并会把下一跳起点提前 0.7~1.7 m，人机
    落到叶片上立刻起跳，带着上一跳的方向飞出去。

    返回合并次数；out 原地改：jumps / links / pieces 的坐标一起改写，
    pieces 里合并后相邻的重复点会塌掉，nodes / edges 重新按结果算。
    """
    jumps = out.get("jumps") or []
    if len(jumps) < 2:
        return 0
    merged = 0

    def same(a, b):
        return dist3(a, b) < 1e-6

    def replace(old, new):
        for j in out.get("jumps") or []:
            if same(j.get("a"), old):
                j["a"] = new
            if same(j.get("b"), old):
                j["b"] = new
        for ln in out.get("links") or []:
            if same(ln.get("a"), old):
                ln["a"] = new
            if same(ln.get("b"), old):
                ln["b"] = new
        for d in out.get("drops") or []:
            if same(d.get("a"), old):
                d["a"] = new
            if same(d.get("b"), old):
                d["b"] = new
        for pc in out.get("pieces") or []:
            pc["nodes"] = [new if same(p, old) else p for p in pc.get("nodes") or []]
        for br in out.get("branches") or []:
            if same(br.get("p"), old):
                br["p"] = new

    for i in range(len(jumps) - 1):
        prev, cur = jumps[i], jumps[i + 1]
        a, b = prev.get("b"), cur.get("a")
        if not a or not b or same(a, b):
            continue
        if dist2(a, b) > SEAM_H or abs(a[1] - b[1]) > SEAM_V:
            continue
        replace(b, a)
        merged += 1

    if not merged:
        return 0

    # 合并后相邻重复点塌掉，walk 下标跟着重排
    for pc in out.get("pieces") or []:
        nodes, crouch, mapping = [], [], {}
        old_nodes = pc.get("nodes") or []
        old_crouch = pc.get("crouch") or [False] * len(old_nodes)
        for idx, p in enumerate(old_nodes):
            if nodes and same(p, nodes[-1]):
                mapping[idx] = len(nodes) - 1
                if idx < len(old_crouch) and old_crouch[idx]:
                    crouch[-1] = True
                continue
            mapping[idx] = len(nodes)
            nodes.append(p)
            crouch.append(bool(old_crouch[idx]) if idx < len(old_crouch) else False)
        walk = []
        for i, j in pc.get("walk") or []:
            ni, nj = mapping.get(i), mapping.get(j)
            if ni is None or nj is None or ni == nj:
                continue
            walk.append((ni, nj))
        pc["nodes"] = nodes
        pc["walk"] = walk
        pc["crouch"] = crouch

    # 去掉零长度 link，重算节点 / 边 / 蹲点计数
    out["links"] = [ln for ln in out.get("links") or []
                    if dist3(ln["a"], ln["b"]) >= 1e-6]
    out["jumps"] = [j for j in out.get("jumps") or []
                    if dist3(j["a"], j["b"]) >= 1e-6]
    for j in out["jumps"]:
        j["h"] = dist2(j["a"], j["b"])
        j["l3"] = dist3(j["a"], j["b"])
    for ln in out["links"]:
        if ln.get("kind") == "jump":
            ln["h"] = dist2(ln["a"], ln["b"])
            ln["l3"] = dist3(ln["a"], ln["b"])
    out["nodes"] = sum(len(pc.get("nodes") or []) for pc in out.get("pieces") or [])
    out["edges"] = (sum(len(pc.get("walk") or []) for pc in out.get("pieces") or [])
                    + len(out["links"]))
    out["crouch_nodes"] = sum(1 for pc in out.get("pieces") or []
                              for c in pc.get("crouch") or [] if c)
    out["issues"].append(
        "合并 %d 处几乎重合的跳链接缝（≤%.2f m）" % (merged, SEAM_H))
    return merged


# ---------------------------------------------------------------- 主分析
def analyse(samples, step=STEP_DEFAULT, sw=None, events=None):
    r"""轨迹 -> 一条有序节点链 + 跳链 / 掉落 + 问题清单。

    events 给了就用插件结算的（准），没给才用 detect_events 兜底。
    返回的 pieces 是链上「连续普通边」的几段（画图用），links 是跳链 / 掉落。
    """
    sw = norm_switch(sw)
    step = max(0.5, float(step or STEP_DEFAULT))
    out = {
        "ok": False, "why": "", "step": step, "sw": sw,
        "samples": len(samples or []), "duration": 0.0, "dist": 0.0,
        "pieces": [], "links": [], "jumps": [], "drops": [], "branches": [],
        "crouch_spans": [], "crouch_nodes": 0, "statics": [],
        "issues": [], "nodes": 0, "edges": 0, "gaps": [],
        "long_edges": 0, "max_dev": 0.0, "warp": 0, "spikes": 0,
        "est": False, "inferred": 0, "jump_gates": 0,
    }
    samples = [dict(s) for s in (samples or [])]
    if len(samples) < 6:
        out["why"] = "样本太少（可能游戏没进图，或插件不是带录制接口的版本）"
        return out
    if events is None:
        events = detect_events(samples)
        out["est"] = True
    events = [e for e in (events or []) if e and e.get("a") and e.get("b")]
    events.sort(key=lambda e: e["t"])

    # ---- 0. 吸附错层的落地帧先丢掉，后面全部按这一份采样算 ----
    samples, spikes = _drop_islands(samples)
    out["samples"] = len(samples)
    out["spikes"] = spikes
    n = len(samples)
    out["duration"] = samples[-1]["t"] - samples[0]["t"]
    for a, b in zip(samples, samples[1:]):
        h = math.hypot(b["x"] - a["x"], b["z"] - a["z"])
        if h <= WARP_STEP:
            out["dist"] += h
        else:
            out["warp"] += 1

    # ---- 1. 每一帧算不算「在地面走」：插件给的 g 为准 ----
    walk = [_grounded(s) for s in samples]

    # ---- 2. 跳事件 -> 起跳帧 / 落地帧；中间一律算空中 ----
    jumps = []
    for e in events:
        i0, i1 = _event_span(samples, e)
        if i0 is None:
            continue
        for k in range(i0 + 1, i1):
            walk[k] = False
        jumps.append({"i0": i0, "i1": i1, "e": e, "t": float(e.get("t") or 0.0)})

    # ---- 3. 蹲：空中不算蹲，短于 CR_MIN_TIME 的抹掉 ----
    ct = [int(s.get("ct") or 0) if walk[i] else 0 for i, s in enumerate(samples)]
    if sw["crouch"]:
        out["crouch_spans"] = _clean_crouch(samples, ct)
    else:
        ct = [0] * n

    # ---- 4. 抽点：一条链，节点全是真实采样帧 ----
    forced = set()
    for j in jumps:
        forced.add(j["i0"])
        forced.add(j["i1"])
    # 蹲段的两个边界也落成节点：人机要在进蹲段前蹲下、走完最后一步才站起来。
    # 出蹲的那一帧本身还蹲着（ct=1），落盘带第 5 列，蹲的范围才不早退。
    for i in range(n):
        if not ct[i]:
            continue
        if i == 0 or not ct[i - 1]:
            forced.add(i)
        if i == n - 1 or not ct[i + 1]:
            forced.add(i)
    # 两帧都落地却竖直跳了 CLIMB_STEP 以上（被顶上平台 / 电梯 / 踩斜面）：两端都落成节点。
    # 少了这一步，补出来的跳链会从上一个采样点量起，比真实的起落点长出一大截。
    for i in range(n - 1):
        if (walk[i] and walk[i + 1]
                and abs(samples[i + 1]["y"] - samples[i]["y"]) > CLIMB_STEP):
            forced.add(i)
            forced.add(i + 1)
    chain = _collapse(samples, _chain(samples, walk, ct, forced, step), forced)
    # 跳跃起点前的小点并到起跳点上：用户要的是「跳点前面不要多一个路点」
    chain, stubs = _prune_jump_stubs(samples, chain, ct, jumps)
    gates = 0
    if sw["jump_gate"] and sw["jump"]:
        chain, gates = _add_jump_gate_nodes(samples, walk, chain, jumps)
    out["jump_gates"] = gates
    if len(chain) < 2:
        out["why"] = "重采样后不到 2 个节点：走得太短，或采样没进来"
        return out
    pos = [_pos(samples[i]) for i in chain]

    # 跳事件落在链上的哪两个相邻点之间
    jump_at = {}
    for j in jumps:
        ka = bisect.bisect_right(chain, j["i0"]) - 1
        kb = bisect.bisect_left(chain, j["i1"])
        if ka < 0 or kb >= len(chain) or kb - ka != 1:
            continue          # 端点被并成同一个点：这一跳退化，按普通过渡处理
        jump_at[ka] = j

    # ---- 5. 连边：链上相邻两点一定有一条边 ----
    walk_pair = set()
    links, gaps = [], []
    long_edges = 0
    for k in range(len(chain) - 1):
        i, m = chain[k], chain[k + 1]
        a, b = pos[k], pos[k + 1]
        h, d3 = dist2(a, b), dist3(a, b)
        if h > WARP_STEP:
            gaps.append({"a": a, "b": b, "d": d3})
            continue
        if h > EDGE_MAX:
            long_edges += 1
        # 中间有没有离地帧 / 竖直跳变（同层走路的斜率不算）
        airborne = False
        for x in range(i + 1, m):
            if not walk[x]:
                airborne = True
                break
        steep = False
        if not airborne:
            for x in range(i, m):
                if (walk[x] and walk[x + 1]
                        and abs(samples[x + 1]["y"] - samples[x]["y"]) > CLIMB_STEP):
                    steep = True
                    break
        ev = jump_at[k]["e"] if k in jump_at else None
        v0 = float(ev.get("v0") or 0.0) if ev else 0.0
        dy = b[1] - a[1]
        if ev is not None and v0 >= JUMP_V0:
            # 插件结算的起跳：一律建跳链，长度不裁剪
            c0, c1, cb = _ct_of(ev)
            rec = {"t": jump_at[k]["t"], "a": a, "b": b, "h": h, "l3": d3,
                   "rise": float(ev.get("rise") or 0.0),
                   "air": float(ev.get("air") or 0.0),
                   "v0": v0, "run": float(ev.get("run") or 0.0),
                   "kind": _kind(h, dy, v0, ev.get("air")),
                   "ct0": c0, "ct1": c1, "ctb": cb,
                   "est": bool(ev.get("est")),
                   "oneway": dy < -FALL_DY}
            if sw["jump"]:
                out["jumps"].append(rec)
                links.append({"kind": "jump", "a": a, "b": b, "h": h, "l3": d3,
                              "oneway": rec["oneway"], "ct0": c0, "ct1": c1, "ctb": cb})
            else:
                walk_pair.add(k)
            continue
        if ev is None and not (airborne or steep):
            walk_pair.add(k)
            continue
        # 没有起跳速度 / 没结算到事件：落点低就是掉下去，其余按跳上去处理
        if dy < -FALL_DY:
            rec = {"t": samples[m]["t"], "a": a, "b": b, "drop": -dy, "hurt": -dy >= 6.0,
                   "small": -dy < 2.0, "kind": "fall"}
            if sw["drop"]:
                out["drops"].append(rec)
                links.append({"kind": "fall", "a": a, "b": b, "h": h, "l3": d3,
                              "oneway": True})
            else:
                walk_pair.add(k)
            continue
        out["inferred"] += 1
        rec = {"t": samples[m]["t"], "a": a, "b": b, "h": h, "rise": dy,
               "air": max(0.0, samples[m]["t"] - samples[i]["t"]),
               "v0": 0.0, "run": 0.0,
               "kind": "mount" if dy > 0.5 else "gap", "l3": d3,
               "ct0": -1.0, "ct1": -1.0, "ctb": 0, "est": True, "oneway": False}
        if sw["jump"]:
            out["jumps"].append(rec)
            links.append({"kind": "jump", "a": a, "b": b, "h": h, "l3": d3,
                          "oneway": False, "ct0": -1.0, "ct1": -1.0, "ctb": 0})
        else:
            walk_pair.add(k)

    # ---- 6. 折线偏离：每一段中间那些落地帧到弦的最远距离 ----
    worst = 0.0
    for k in range(len(chain) - 1):
        i, m = chain[k], chain[k + 1]
        if m - i < 2:
            continue
        a, b = pos[k], pos[k + 1]
        for x in range(i + 1, m):
            if not walk[x]:
                continue
            d = _seg_dev(_pos(samples[x]), a, b)
            if d > worst:
                worst = d
    out["max_dev"] = worst

    # ---- 7. 画图 / 落盘用的分段：连续普通边连成一段 ----
    pieces = []
    run = [0]
    for k in range(len(chain) - 1):
        if k in walk_pair:
            run.append(k + 1)
        else:
            pieces.append(run)
            run = [k + 1]
    pieces.append(run)
    out["pieces"] = [{"nodes": [pos[k] for k in run],
                      "walk": [(i, i + 1) for i in range(len(run) - 1)],
                      "crouch": [bool(ct[chain[k]]) for k in run]} for run in pieces]
    out["links"] = links
    out["gaps"] = gaps
    out["long_edges"] = long_edges
    out["nodes"] = len(chain)
    out["edges"] = (len(chain) - 1) - len(gaps)
    out["crouch_nodes"] = sum(1 for k in range(len(chain)) if ct[chain[k]])
    out["branches"] = _branches(pos, sw)
    out["statics"] = _static_spans(samples, sw)
    out["ok"] = out["nodes"] >= 2

    # ---- 7.5 跳链接缝：只合并几乎重合的点；超过就保留落点和下一跳起点两个节点，
    # 中间那条普通边就是人机的助跑/转身距离，避免它落到叶片上立刻起跳。
    _merge_jump_seams(out)

    # ---- 8. 问题清单：只说人要看的那几句 ----
    iss = out["issues"]
    if spikes:
        iss.append("丢掉 %d 帧吸附错层的落地帧（夹在两层中间、活不过 0.4 s）" % spikes)
    if stubs:
        iss.append("跳跃起点前 %d 个近点（< %.1f m）并到起跳点上，跳点前面不再多一个路点"
                   % (stubs, JUMP_STUB))
    if out.get("jump_gates"):
        iss.append("在 %d 个跳链起点前来路 %.1f m 补了普通点（避免人机在中点就起跳）"
                   % (out["jump_gates"], JUMP_GATE))
    if gaps:
        iss.append("路线有 %d 处瞬移断开（单帧水平 %.0f m 以上）：这里不连线，"
                   "重录这一段或手动补一条边" % (len(gaps), WARP_STEP))
    if long_edges:
        iss.append("%d 条边长于 %.1f m：人机可能绕不过去" % (long_edges, EDGE_MAX))
    if worst > DEV_MAX + 0.01:
        iss.append("折线离真实轨迹最远 %.2f m（设定 %.2f m）：两帧之间跨了大台阶"
                   % (worst, DEV_MAX))
    if out["inferred"]:
        iss.append("%d 处上下层没有跳事件（跳没结算到，或走上去 / 掉下去）："
                   "已按高差补成跳链 / 单向边" % out["inferred"])
    for d in out["drops"]:
        if d["hurt"]:
            iss.append("落差 %.1f m（> 6 m）可能摔伤" % d["drop"])
    if out["branches"]:
        iss.append("%d 处岔路候选（同一处走过两遍）：只标黄提示，落盘照旧按普通边"
                   % len(out["branches"]))
    if out["statics"]:
        iss.append("静止 %d 段：采样照常，没有多出来的节点" % len(out["statics"]))
    if out["crouch_nodes"]:
        iss.append("%d 个路点是蹲着走的（node add 第 5 列 1）" % out["crouch_nodes"])
    # 2026-12-06：起跳速度比人机跑图慢太多的跳，人机会飞过头。
    # 风暴 20:50 那组实测：玩家 4.3~6.7 m/s，人机 7.4~8.8，第一跳多飞 2 m 多，
    # 落点越过跳链节点；连续跳链的落点又是下一跳起点，误差一直累积。
    slow = []
    for j in out["jumps"]:
        if j.get("est") or j.get("run", 0.0) <= 0.1:
            continue
        extra = (BOT_RUN - j["run"]) * max(0.2, j.get("air", 0.0))
        if extra >= 0.8:
            slow.append((j["run"], extra))
    if slow:
        rlo, rhi = min(s[0] for s in slow), max(s[0] for s in slow)
        elo, ehi = min(s[1] for s in slow), max(s[1] for s in slow)
        rtxt = ("%.1f" % rlo) if abs(rhi - rlo) < 0.05 else ("%.1f~%.1f" % (rlo, rhi))
        etxt = ("%.1f" % elo) if abs(ehi - elo) < 0.05 else ("%.1f~%.1f" % (elo, ehi))
        iss.append("%d 跳的起跳速度只有 %s m/s（人机跑图约 %.0f m/s）："
                   "按人机速度这几跳会多飞 %s m，落点会越过你录的点；"
                   "想让落点对得上，录这几跳时助跑到 7.5~8.5 m/s"
                   % (len(slow), rtxt, BOT_RUN, etxt))
    return out


def summary(result):
    r"""一行字：时长 / 距离 / 节点 / 事件（控制台复盘标题用）。"""
    if not result or not result.get("ok"):
        return (result or {}).get("why") or "没有可复盘的数据"
    return ("%d 分 %02d 秒 · %.1f m · %d 节点 / %d 边 · 跳 %d / 落 %d / 岔 %d%s%s%s" % (
        int(result["duration"] // 60), int(result["duration"] % 60),
        result["dist"], result["nodes"], result["edges"],
        len(result["jumps"]), len(result["drops"]), len(result.get("branches") or []),
        (" · 蹲 %d" % result["crouch_nodes"]) if result.get("crouch_nodes") else "",
        (" · 断 %d" % len(result.get("gaps") or [])) if result.get("gaps") else "",
        (" · 偏离 %.2f m" % result["max_dev"]) if result.get("max_dev", 0.0) > 0.25 else ""))


def _fmt(p):
    return "%.3f %.3f %.3f" % (p[0], p[1], p[2])


def _lift(p):
    r"""落盘坐标：脚底采样 -> 抬 Y_FIX，和 _fmt 配对用。"""
    return (p[0], p[1] + Y_FIX, p[2])


def save_lines(result, allow_both=True):
    r"""复盘结果 -> 包 txt 的增量行（只增不覆盖；去重由调用方做）。

    走路的边双向；跳链 = jump add + 双向普通边（edge add，参数默认 0.0 / 0.5 = 游戏原生跳链的值）；
    净下落的跳 / 掉落只 A->B（edge out）。跳链长度不裁剪（2026-11-27 用户要求），能不能跳进游戏看。

    jump add 的列：A(3) B(3) needSpeed accuracy direction ct0 ct1 ctb
    ct0 / ct1 = 空中开始 / 结束蹲（相对起跳秒，-1 = 没蹲 / 蹲到落地）；
    ctb = 起跳那一帧是否已经蹲着。插件进图时读这三列（ed_nav.c nav_edit_load），
    就算不认也不会报错 —— 老插件只读前 9 列。

    node add 第 5 列可选：1 = 这个路点是蹲着走的（见 analyse 的蹲走识别）；
    没蹲的点不写第 5 列，老文件照旧读得回来。

    落盘坐标统一抬 Y_FIX（半个路点方框 + 脚底与人机 transform 的高度差）。
    跳高 / 落差不受影响（两端一起抬）。
    """
    lines = []
    if not result or not result.get("ok"):
        return lines
    seen_nodes = {}          # 节点键 -> 那一行在 lines 里的下标（补蹲标记要用）
    crouch_at = set()
    for piece in result["pieces"]:
        for p, c in zip(piece["nodes"], piece.get("crouch") or []):
            if c:
                crouch_at.add("%.3f|%.3f|%.3f" % (p[0], p[1], p[2]))

    def add_node(p):
        key = "%.2f|%.2f|%.2f" % (p[0], p[1], p[2])
        crouch = "%.3f|%.3f|%.3f" % (p[0], p[1], p[2]) in crouch_at
        if key in seen_nodes:
            # 同一个节点第二次出现：只有蹲标记可能不一样，补在原来那一行上
            i = seen_nodes[key]
            if crouch and not lines[i].endswith(" 1"):
                lines[i] += " 1"
            return
        seen_nodes[key] = len(lines)
        line = "node add " + _fmt(_lift(p))
        if crouch:
            line += " 1"
        lines.append(line)

    for piece in result["pieces"]:
        for p in piece["nodes"]:
            add_node(p)
    for piece in result["pieces"]:
        for i, j in piece["walk"]:
            a, b = piece["nodes"][i], piece["nodes"][j]
            lines.append("edge add %s %s" % (_fmt(_lift(a)), _fmt(_lift(b))))
            lines.append("edge add %s %s" % (_fmt(_lift(b)), _fmt(_lift(a))))
    for link in result["links"]:
        a, b = link["a"], link["b"]
        add_node(a)
        add_node(b)
        if link["kind"] == "jump":
            # 2026-12-04 用户要求：按游戏原生跳链的参数写 0.0 / 0.5。
            # needSpeed=0.0：站着也能跳（>0 时人机不助跑，会顶着墙走）；
            # accuracy=0.5：方向判据 dot >= 2*0.5-1 = 0（不限制方向）。
            # 要放开某一条，直接改包里那一行的这两个数。
            line = "jump add %s %s 0.0 0.5 0" % (_fmt(_lift(a)), _fmt(_lift(b)))
            line += " %.2f %.2f %d" % (float(link.get("ct0", -1.0)),
                                       float(link.get("ct1", -1.0)),
                                       1 if link.get("ctb") else 0)
            lines.append(line)
        edge_a = _fmt(_lift(a))
        edge_b = _fmt(_lift(b))
        # 2026-12-09：跳链默认双向 —— edge add = A<->B，去程跳、回程走。
        # 净下落的跳 / 掉落只留 A->B（edge out）：下去能走，从低处走回高处不成立。
        if link["kind"] == "jump" and allow_both and not link.get("oneway"):
            lines.append("edge add %s %s" % (edge_a, edge_b))
        else:
            lines.append("edge out %s %s" % (edge_a, edge_b))
    return lines


def dedupe_lines(lines, existing_text, near=NODE_GAP):
    r"""把增量行和包 txt 现有内容比对：节点落在 near 米内就不再写一遍。

    near = NODE_GAP(0.35)，和插件 nav_find 的匹配半径一致：两点比这更近，对插件就是
    同一个点，再写一行只会制造抢吸附的近点对。被去掉的节点坐标会被改写到保留下来的
    节点上，边 / 跳链一起改写，否则端点对不上、边会被静默丢掉。

    2026-12-04：以前这里是 1.05 m（MERGE_NEAR），比插件半径大 3 倍，
    新录的点会被吸到 1 m 外的老点上 —— 用户看到的「点跑到行动路径之外」。
    """
    nodes, edges, jumps = [], set(), set()
    for raw in (existing_text or "").splitlines():
        s = raw.strip()
        if not s or s.startswith("#"):
            continue
        bits = s.split()
        if len(bits) >= 5 and bits[0] == "node" and bits[1] == "add":
            try:
                nodes.append((float(bits[2]), float(bits[3]), float(bits[4])))
            except ValueError:
                pass
        elif len(bits) >= 8 and bits[0] == "edge" and bits[1] in ("add", "out", "in"):
            try:
                edges.add(_edge_key((float(bits[2]), float(bits[3]), float(bits[4])),
                                    (float(bits[5]), float(bits[6]), float(bits[7]))))
            except ValueError:
                pass
        elif len(bits) >= 8 and bits[0] == "jump" and bits[1] == "add":
            try:
                jumps.add(_edge_key((float(bits[2]), float(bits[3]), float(bits[4])),
                                    (float(bits[5]), float(bits[6]), float(bits[7]))))
            except ValueError:
                pass

    out = []
    batch = []
    snap = {}

    def node_key(p):
        return (round(p[0], 3), round(p[1], 3), round(p[2], 3))

    def nearest(q):
        best, bd = None, near
        for r in nodes + batch:
            d = dist3(q, r)
            if d <= bd:
                bd, best = d, r
        return best

    def snap_pt(q):
        if node_key(q) in snap:
            return snap[node_key(q)]
        r = nearest(q)
        return r if r is not None else q

    for ln in lines or []:
        bits = ln.split()
        if len(bits) >= 5 and bits[0] == "node" and bits[1] == "add":
            try:
                p = (float(bits[2]), float(bits[3]), float(bits[4]))
            except ValueError:
                continue
            k = node_key(p)
            q = nearest(p)
            if q is not None:
                snap[k] = q
                continue
            batch.append(p)
            out.append(ln)
        elif len(bits) >= 5 and bits[0] == "jump" and bits[1] == "add":
            try:
                a = (float(bits[2]), float(bits[3]), float(bits[4]))
                b = (float(bits[5]), float(bits[6]), float(bits[7]))
            except (ValueError, IndexError):
                continue
            a, b = snap_pt(a), snap_pt(b)
            if dist3(a, b) < NODE_GAP:
                continue
            key = _edge_key(a, b)
            if key in jumps:
                continue
            jumps.add(key)
            # 保留可选参数（needSpeed / accuracy / direction / 蹲），只改写端点
            line = "jump add %s %s" % (_fmt(a), _fmt(b))
            if len(bits) > 8:
                line += " " + " ".join(bits[8:])
            out.append(line)
        elif len(bits) >= 8 and bits[0] == "edge" and bits[1] == "add":
            try:
                a = (float(bits[2]), float(bits[3]), float(bits[4]))
                b = (float(bits[5]), float(bits[6]), float(bits[7]))
            except ValueError:
                continue
            a, b = snap_pt(a), snap_pt(b)
            if dist3(a, b) < NODE_GAP:
                continue
            key = _edge_key(a, b)
            if key in edges:
                continue
            edges.add(key)
            out.append("edge add %s %s" % (_fmt(a), _fmt(b)))
    return out


def upgrade_crouch(existing_text, result, near=NODE_GAP):
    r"""重录同一条路线时，给草稿里**已有**的 node add 补上第 5 列蹲标记。

    为什么需要：dedupe_lines 只增不改 —— 点已经在包里时不会再写一行，
    新录到的蹲标记就跟着那行一起被丢掉。
    这里按坐标（<= near）找命中的已有行，只在行尾补 " 1"：
    **坐标一个字符都不动**，不重新格式化 —— 否则行里别的参数、备份对比都会冒出
    无意义的差异。已经带第 5 列的行不再动。
    返回 (新文本, 补了几行)。
    """
    if not existing_text or not result:
        return existing_text, 0
    pts = []
    for piece in result.get("pieces") or []:
        for p, c in zip(piece.get("nodes") or [], piece.get("crouch") or []):
            if c:
                pts.append(p)
    if not pts:
        return existing_text, 0
    out, n = [], 0
    for raw in existing_text.splitlines(True):
        bits = raw.split()
        if len(bits) == 5 and bits[0] == "node" and bits[1] == "add":
            try:
                p = (float(bits[2]), float(bits[3]), float(bits[4]))
            except ValueError:
                out.append(raw)
                continue
            if any(dist3(p, _lift(q)) <= near for q in pts):   # 行里是抬过的坐标，比之前先抬
                body = raw.rstrip("\r\n")
                out.append(body + " 1" + raw[len(body):])
                n += 1
                continue
        out.append(raw)
    return "".join(out), n


def _edge_key(a, b):
    return ("%.1f,%.1f,%.1f>%.1f,%.1f,%.1f"
            % (a[0], a[1], a[2], b[0], b[1], b[2]))
