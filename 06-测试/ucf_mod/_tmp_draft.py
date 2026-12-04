#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""录制轨迹 -> 路点：抽点、连边、跳链、落盘。

一句话：**节点只从采样里挑，边只连链上相邻两点，跳链只来自插件结算的跳事件。**

数据来源（ucf-trace/3，和「原始轨迹采集」同一套）：

    header {"kind":"rec","schema":"ucf-trace/3","hz":30,"src":"player",
            "fields":["t","dt","x","y","z","g","vy","sp","ct"]}
    样本   {"t":12.345,"dt":0.033,"x":..,"y":..,"z":..,"g":1,"vy":0.02,"sp":0,"ct":0}
           xyz = 玩家脚底世界坐标；g = 是否在地面；ct = 是否按着 Ctrl
    跳事件 {"t":12.9,"ev":"jump","a":[起跳点],"b":[落点],"h":水平跳距,"rise":跳高,
            "air":滞空,"v0":起跳竖直速度,"run":起跳水平速度,"kind":"gap|mount|down|hop",
            "ct":[c0,c1],"ctb":0}
           起跳判据在插件里（vy > 6 m/s），落点用游戏自己的 isGrounded

## 算法（2026-12-04 重写）

1. 抽点。按时间走一遍采样，只挑「在地面」的帧当节点，三种情况落一个点：
   离上一个节点 >= 采样间距（1.5 / 2.5 / 4 / 6 m）；
   折线偏离真实轨迹超过 DEV_MAX（走廊法，把偏得最远的那一帧落成节点）；
   蹲标记翻转（按 Ctrl / 松开的那一帧）。
   节点坐标就是那一帧的采样坐标，不插值、不合并、不平滑。跳事件的起跳帧和落地帧强制成节点。
2. 连边。链上相邻两点之间一定有一条边，中间有离地帧或者竖直跳变时按高差分类：
   上升 / 同高 = 跳链；下降超过 FALL_DY = 只写 A->B 的单向边（走下去 / 掉下去）。
   插件结算的跳事件一律写跳链，长度不裁剪，只在超过游戏 3.0 m 上限时提一句。
3. 落盘。node add（第 5 列蹲标记）、edge add（走路双向）、jump add（跳链）、单向边（掉落）。
   y 统一抬 Y_FIX（半个方框 + 玩家脚底与人机 transform 的高度差）。

## 和旧版相比删掉的东西

* 不按 1.05 m 合并节点。合并会把点挪到 1 m 外，这是「点跑到行动路径之外」的主因。
* 不插值补点，不猜断段收口，不剪孤立点，不识别岔路，不按单帧毛刺改写 y。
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
# 两个点近于这个距离就算同一个点。**必须和插件 nav_find 的 0.35 m 一致**：
# 落盘时按它去重，才不会出现「边按坐标找不到点」或者两点抢吸附。
NODE_GAP = 0.35
# 上一跳落点和下一跳起点近于这个距离就并成一个点（连续跳的落点就是下一跳起点）。
# 远一点的各留各的精确坐标，不牺牲真实跳距。
CHAIN_GAP = 0.60
# 相邻两帧（都算在地面）竖直变化超过它就是「换了一层」：被顶上平台 / 电梯 / 踩斜面。
# 这种位移人机走不过去，按跳链或单向边处理。
CLIMB_STEP = 0.45
# 过渡里落点比起点低过这个高度算「掉落」：只写 A->B，人机走到边上自然下去。
FALL_DY = 0.50
# 插件记跳事件的起跳速度门槛（游戏 JumpPower=10.5，实测 vy 9.5~10.5）。
# 低于它就是走下来的，不写跳链。
JUMP_V0 = 6.0
# 游戏 Bot_JumpLink 的硬上限（原生最长 2.91 m，超过会「触发但跳不过去」）。
# 这里只用来提示，不裁剪数据。
JUMP_LEN_MAX = 3.0
# 单帧水平位移超过这个 = 传送（换图 / 坐标跳变），那一条边不建。
WARP_STEP = 15.0
# 边长超过这个值在复盘里标一句：人机可能绕不过去。
EDGE_MAX = 4.6
# 静止：连续这么久没位移，复盘里写一句，不加节点。
STATIC_TIME = 2.0
# 蹲走：Ctrl 按着走的连续段，短于这个秒数的不算（轻点一下 Ctrl 不该给点打蹲标记）。
CR_MIN_TIME = 0.20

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
SAMPLE_Y_FIX = 1.34
Y_FIX = NODE_LIFT + SAMPLE_Y_FIX

KIND_CN = {"gap": "跨缺口", "mount": "跳上高台", "down": "跳下", "hop": "原地小跳",
           "fall": "掉落"}

SWITCHES = (
    ("jump", "自动识别跳跃 / 跳上高台",
     "插件结算的跳事件 -> jump add。关掉就只写普通边，路线照样连着"),
    ("drop", "自动识别掉落",
     "没有起跳速度的离地（走下去 / 掉下去）-> 一条 A->B 单向边。"
     "关掉按普通双向边连"),
    ("crouch", "识别走路下蹲",
     "Ctrl 蹲着走的那段（>= 0.2 s）落成 node add 第 5 列 1；这里只管记录，"
     "人机跑图时蹲不蹲看下面「人机执行 · 人机蹲走」"),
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


def _pkey(p):
    r"""点 -> 可哈希键（坐标四舍五入到 1 mm）。点有时是 tuple、有时是 JSON 读出来的 list。"""
    return (round(p[0], 3), round(p[1], 3), round(p[2], 3))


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
      水平 < 0.5 m                     -> hop（原地小跳）
      没有起跳速度（v0 < 6 m/s）        -> down（走下来 / 掉下去）
      落点比起点高 0.5 m 以上           -> mount（跳上高台）
      其余（含主动跳、落点略低）         -> gap（跨过去）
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


def _drop_spikes(samples, dy=1.0, win=2):
    r"""单帧高度毛刺整帧丢掉。

    实测：跳上高台那一帧，插件把落点结算在旧的矮平面上（差 2 m 以上），下一帧又回到真高度。
    这种帧留在链上会多出「上一下又下来」两个竖向节点，看着就是路径之外的点。
    判据：前后各 win 帧里有一对同层（高差 <= 0.30 m）的落地样本，
    而这一帧和两边都差 > dy。只丢这一帧，不改别的帧的坐标。
    """
    n = len(samples)
    if n < 5:
        return samples, 0
    out, drop = [], 0
    for i, s in enumerate(samples):
        if i < win or i >= n - win or not s.get("g"):
            out.append(s)
            continue
        hit = False
        for k in range(1, win + 1):
            j, m = samples[i - k], samples[i + k]
            if not (j.get("g") and m.get("g")):
                continue
            if (abs(j["y"] - m["y"]) <= 0.30
                    and abs(s["y"] - j["y"]) > dy and abs(s["y"] - m["y"]) > dy):
                hit = True
                break
        if hit:
            drop += 1
        else:
            out.append(s)
    return out, drop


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
    r"""跳事件 -> (起跳帧下标, 落地帧下标)。

    落地帧按事件时间找；起跳帧在滞空时间内按坐标找（插件写的 a 就是那一帧的位置）。
    找不到就返回 (None, None)，这一跳不建链。
    """
    n = len(samples)
    if n < 2:
        return None, None
    t = float(e.get("t") or 0.0)
    i1 = min(range(n), key=lambda i: abs(samples[i]["t"] - t))
    a = e.get("a")
    i0 = max(0, i1 - 1)
    if isinstance(a, (list, tuple)) and len(a) == 3:
        air = max(0.0, float(e.get("air") or 0.0))
        lo = t - air - 0.35
        best, bd = i0, 1e9
        for i in range(i1 - 1, -1, -1):
            if samples[i]["t"] < lo:
                break
            d = dist3(_pos(samples[i]), a)
            if d < bd:
                bd, best = d, i
        i0 = best
    if i1 <= i0:
        return None, None
    return i0, i1


def _chain(samples, walk, ct, forced, step):
    r"""按时间挑节点 -> [样本下标]。

    三条落点规则：离上一个节点 >= step；折线偏离轨迹 > DEV_MAX（走廊法）；
    蹲标记翻转。forced（跳事件端点）一定落点。
    """
    chain = []
    last = -1
    anchor = -1
    for i in range(len(samples)):
        if not walk[i] and i not in forced:
            continue
        p = _pos(samples[i])
        if last < 0:
            chain.append(i)
            last = i
            continue
        q = _pos(samples[last])
        if i in forced or ct[i] != ct[last] or dist3(p, q) >= step:
            chain.append(i)
            last = i
            anchor = -1
            continue
        if anchor < 0:
            anchor = i
            continue
        if _seg_dev(p, q, _pos(samples[anchor])) > DEV_MAX:
            chain.append(anchor)
            last = anchor
            anchor = i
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
        "pieces": [], "links": [], "jumps": [], "drops": [],
        "crouch_spans": [], "crouch_nodes": 0, "statics": [],
        "issues": [], "nodes": 0, "edges": 0, "gaps": [],
        "long_edges": 0, "max_dev": 0.0, "warp": 0, "spikes": 0,
        "est": False, "inferred": 0,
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

    # ---- 0. 单帧高度毛刺先丢掉，后面一切都按这一份采样算 ----
    samples, spikes = _drop_spikes(samples)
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
    chain = _collapse(samples, _chain(samples, walk, ct, forced, step), forced)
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
            continue                      # 端点被并成同一个点：这一跳退化，按普通过渡处理
        jump_at[ka] = j

    # ---- 5. 连边：链上相邻两点一定要有一条边 ----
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
        if k in jump_at:
            ev = jump_at[k]["e"]
            c0, c1, cb = _ct_of(ev)
            kind = _kind(h, b[1] - a[1], float(ev.get("v0") or 0.0), ev.get("air"))
            rec = {"a": a, "b": b, "h": h, "l3": d3,
                   "rise": float(ev.get("rise") or 0.0),
                   "air": float(ev.get("air") or 0.0),
                   "v0": float(ev.get("v0") or 0.0),
                   "run": float(ev.get("run") or 0.0),
                   "kind": kind, "ct0": c0, "ct1": c1, "ctb": cb,
                   "est": bool(ev.get("est")),
                   "oneway": (b[1] - a[1]) < -FALL_DY}
            if sw["jump"]:
                out["jumps"].append(rec)
                links.append({"kind": "jump", "a": a, "b": b, "h": h, "l3": d3,
                              "oneway": rec["oneway"]})
            else:
                walk_pair.add(k)
            continue
        # 中间有没有离地帧 / 竖直跳变（同层走路的斜率不算）
        airborne = False
        for x in range(i + 1, m):
            if not walk[x]:
                airborne = True
                break
        steep = False
        if not airborne:
            for x in range(i, m):
                if walk[x] and walk[x + 1] and abs(samples[x + 1]["y"] - samples[x]["y"]) > CLIMB_STEP:
                    steep = True
                    break
        if not (airborne or steep):
            walk_pair.add(k)
            continue
        # 没有跳事件的过渡：落点高 / 差不多高 = 跳上去（或没结算到的跳），
        # 落点低 = 走下去 / 掉下去
        dy = b[1] - a[1]
        t0, t1 = samples[i]["t"], samples[m]["t"]
        if dy < -FALL_DY:
            rec = {"a": a, "b": b, "drop": -dy, "hurt": -dy >= 6.0, "small": -dy < 2.0,
                   "kind": "fall", "l3": d3, "h": h}
            if sw["drop"]:
                out["drops"].append(rec)
                links.append({"kind": "fall", "a": a, "b": b, "h": h, "l3": d3,
                              "oneway": True})
            else:
                walk_pair.add(k)
            continue
        out["inferred"] += 1
        rec = {"a": a, "b": b, "h": h, "rise": dy, "air": max(0.0, t1 - t0),
               "v0": 0.0, "run": 0.0, "kind": _kind(h, dy, 0.0), "l3": d3,
               "ct0": -1.0, "ct1": -1.0, "ctb": 0, "est": True, "oneway": False}
        if sw["jump"]:
            out["jumps"].append(rec)
            links.append({"kind": "jump", "a": a, "b": b, "h": h, "l3": d3,
                          "oneway": False})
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
    out["statics"] = _static_spans(samples, sw)
    out["ok"] = out["nodes"] >= 2

    # ---- 8. 问题清单：只说人要看的那几句 ----
    iss = out["issues"]
    if spikes:
        iss.append("丢掉 %d 帧高度毛刺（前后两帧同高、这一帧跳了 1 m 以上）" % spikes)
    if gaps:
        iss.append("路线有 %d 处瞬移断开（单帧水平 %.0f m 以上）：这里不连线，"
                   "重录这一段或手动补一条边" % (len(gaps), WARP_STEP))
    if long_edges:
        iss.append("%d 条边长于 %.1f m：人机可能绕不过去" % (long_edges, EDGE_MAX))
    if worst > DEV_MAX + 0.01:
        iss.append("折线离真实轨迹最远 %.2f m（比设定的 %.2f m 大）："
                   "多半是两帧之间跨了大台阶" % (worst, DEV_MAX))
    for j in out["jumps"]:
        if j["l3"] > JUMP_LEN_MAX:
            iss.append("第 %.1f s 这一跳 3D %.2f m，超过游戏跳链上限 %.1f m："
                       "人能跳过去，人机大概率跳不过去（数据按你的实际起落点写）"
                       % (j["a"] and j.get("t", 0.0), j["l3"], JUMP_LEN_MAX))
    for d in out["drops"]:
        if d["hurt"]:
            iss.append("落差 %.1f m（> 6 m）可能摔伤" % d["drop"])
    if out["statics"]:
        iss.append("静止 %d 段：采样照常，没有多出来的节点" % len(out["statics"]))
    if out["crouch_nodes"]:
        iss.append("%d 个路点是蹲着走的（node add 第 5 列 1）" % out["crouch_nodes"])
    return out
