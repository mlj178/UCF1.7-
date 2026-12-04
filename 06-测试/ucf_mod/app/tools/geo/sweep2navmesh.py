#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""sweep2navmesh.py - 用游戏里量出来的地面高度表，直接烘一张面（UCFN v2）

输入  <图>\edit\ground_samples.txt   插件「跟随式采样」量出来的地面
                                   （每行 格x 格z 地面y，玩家脚下的真实碰撞面）
       <图>\map.json（可选）          用 map.level / map.scene 找障碍物几何
       workbench-data\geo\<场景>.npz  视觉/碰撞几何（p/i 或 v/f），只读
输出  <out>/<map>.navmesh        UCFN v2；每格自己出面，不再要求四邻都在

2026-11-28：格子边长从数据自己推（--cell > 文件头 cell= > 从数据推）。
以前写死 1.5，把 1 m 的跟随采样数据按 1.5 m 取整，土丘整片叠在一起。

2026-12-03：加「墙面 / 石头排除」（--geo，默认 auto）。
为什么加：跟随采样只记地面的高度，不记墙；1.5 m 的格子把墙两侧的地面
连成一张连续的三角网，A* 的 NavMeshGraph 按「共享边」连三角形，于是墙两侧
共享一条边，规划出一条穿墙直线，人机顶着墙走。
做法：
  1) 从导出的几何里挑「挡路的竖面」：|normal.y| <= --wall-slope、竖高
     >= --wall-min-h、水平最长边 >= --wall-min-xy、3D 面积在
     --wall-min-area ~ --wall-max-area 之间（挡掉细线 / 天空盒 / 巨幅装饰板），
     且高度与站立带
     [地面 + 0.25, 地面 + 1.25] 至少重叠 0.30 m。
  2) 一个格子（四角 + 两条对角线，按 1.5 m 方格）只要和任何一块竖面在 2D
     相交，就整格不烘 —— 可走面停在墙外，墙两侧不再共享格子和边。
     低矮路缘（< 0.3 m）不算墙，人机能迈过去。
  3) 收尾再查一遍**共享边**：极少数墙体刚好压在格线上，边还在。把这条边上
     的一个三角形删掉（数量很少），保证 A* 没有跨墙的边。
  4) 顶点高度只用留下来的格子重算；--max-rise 继续按格高差过滤。
没有几何文件 / --geo none 时行为与旧版完全一样。
"""
import argparse, json, math, os, struct, sys
import numpy as np

CELL = 1.5

# ---- 墙面判定默认值（改之前先看模块注释里的「为什么」）----
WALL_SLOPE = 0.50      # |normal.y| 小于它算竖面（45° 以下才算可走坡）
WALL_MIN_H = 0.35      # 竖面高度小于它不算挡路（路缘 / 小台阶）
WALL_MIN_XY = 0.20     # 水平最短边小于它不算（灯杆 / 细线）
WALL_MIN_AREA = 0.02   # 2D 投影面积下限（细线）
WALL_MAX_AREA = 25.0   # 单块三角面积上限（天空盒 / 巨幅广告牌）
WALL_BAND_LO = 0.25    # 站立带：地面以上 0.25 ~ 1.25 m
WALL_BAND_HI = 1.25
WALL_BAND_MIN = 0.30   # 与站立带至少重叠这么高才算挡路


def read_header_cell(path):
    r"""文件头里写了 cell= 就用它（跟随采样的第一行就写着）。"""
    try:
        for line in open(path, encoding="utf-8", errors="replace"):
            if not line.startswith("#"):
                break
            if "cell=" in line:
                try:
                    return float(line.split("cell=", 1)[1].split()[0])
                except (IndexError, ValueError):
                    return 0.0
    except OSError:
        pass
    return 0.0


def guess_cell(path):
    r"""从数据里推格子边长：取所有点里最小的正间距（1 m 数据 -> 1.0）。"""
    xs, zs = [], []
    for line in open(path, encoding="utf-8", errors="replace"):
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        a = s.split()
        if len(a) < 3:
            continue
        xs.append(float(a[0])); zs.append(float(a[1]))
        if len(xs) > 4000:
            break
    best = 0.0
    for arr in (sorted(set(round(v, 3) for v in xs)), sorted(set(round(v, 3) for v in zs))):
        for p, q in zip(arr, arr[1:]):
            d = q - p
            if 0.05 < d < 5.0 and (best == 0.0 or d < best):
                best = d
    return best or 1.5


def load_sweep(path, ymin=-1e9, ymax=1e9):
    cells = {}
    for line in open(path, encoding="utf-8", errors="replace"):
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        a = s.split()
        if len(a) < 3:
            continue
        x, z, y = float(a[0]), float(a[1]), float(a[2])
        if y < ymin or y > ymax:
            continue
        i = int(round((x - X0) / CELL))
        j = int(round((z - Z0) / CELL))
        cells[(j, i)] = y
    return cells


# --------------------------------------------------------------------------
# 障碍物几何：找 .npz、读顶点/三角形、按「挡路的竖面」筛
# --------------------------------------------------------------------------
def _ucf_root():
    r"""项目根：靠 .ucfroot 标记向上找（本文件在 app/tools/geo/ 里）。"""
    d = os.path.dirname(os.path.abspath(__file__))
    while not os.path.isfile(os.path.join(d, ".ucfroot")) and os.path.dirname(d) != d:
        d = os.path.dirname(d)
    return d


def _map_json_of(sweep):
    r"""<图>\edit\ground_samples.txt -> <图>\map.json（没有就 None）。"""
    d = os.path.dirname(os.path.abspath(sweep))
    for _ in range(3):
        p = os.path.join(d, "map.json")
        if os.path.isfile(p):
            try:
                with open(p, "r", encoding="utf-8") as f:
                    return json.load(f)
            except (OSError, ValueError):
                return None
        d = os.path.dirname(d)
    return None


def find_geo(sweep, map_name=""):
    r"""给 --geo auto 找几何文件。返回 (路径, 为什么没找到)。"""
    geo_dir = os.path.join(_ucf_root(), "workbench-data", "geo")
    if not os.path.isdir(geo_dir):
        return "", "没有 %s" % geo_dir
    cands = []
    j = _map_json_of(sweep) or {}
    m = j.get("map") or {}
    for key in ("level", "scene", "name"):
        v = str(m.get(key) or "").strip()
        if v:
            cands += [v, v.lower()]
    v = str(map_name or "").strip()
    if v:
        cands += [v, v.lower()]
    # map.json 的 name 常是 level9_Nano30_Storm，拆开再试
    for c in list(cands):
        if "_" in c:
            cands += c.split("_")
    seen = set()
    for c in cands:
        c = c.strip()
        if not c or c.lower() in seen:
            continue
        seen.add(c.lower())
        p = os.path.join(geo_dir, c + ".npz")
        if os.path.isfile(p):
            return p, ""
    return "", "geo/ 下没有 %s 的 .npz" % ("/".join(sorted(seen)) or "这张图")


def load_geo(path):
    r"""读 npz：navedit 导出是 p/i，网页瘦身版是 v/f。返回 (pos, tris)。"""
    z = np.load(path, allow_pickle=True)
    keys = set(z.files)
    pos = z["p"] if "p" in keys else z["v"]
    tri = z["i"] if "i" in keys else z["f"]
    pos = np.ascontiguousarray(pos, dtype=np.float64)
    tri = np.ascontiguousarray(tri, dtype=np.int64)
    return pos, tri


def _face_normals(pos, tri):
    a = pos[tri[:, 0]]; b = pos[tri[:, 1]]; c = pos[tri[:, 2]]
    fn = np.cross(b - a, c - a)
    ln = np.linalg.norm(fn, axis=1)
    ln[ln == 0] = 1.0
    return fn / ln[:, None], ln


class Walls(object):
    r"""挡路的竖面：3D 三角形 + 2D 空间索引 + 相交判定。"""

    def __init__(self, pos, tri, bbox, slope=WALL_SLOPE, min_h=WALL_MIN_H,
                 min_xy=WALL_MIN_XY, min_area=WALL_MIN_AREA, max_area=WALL_MAX_AREA):
        self.ready = False
        self.n_total = int(len(tri))
        self.w = np.zeros((0, 3, 3))
        if len(tri) == 0:
            return
        p = pos[tri]                                    # (n,3,3)
        fn, ln = _face_normals(pos, tri)
        ny = np.abs(fn[:, 1])
        area3 = 0.5 * ln
        ys = p[:, :, 1]
        y0 = ys.min(1); y1 = ys.max(1)
        # 2D 投影：竖墙投到俯视图上就是一条线，不能用「投影面积」筛；
        # 用最长水平边判断它有多长（灯杆 / 细线的水平长度很小）。
        q = p[:, :, [0, 2]]
        e01 = np.linalg.norm(q[:, 1] - q[:, 0], axis=1)
        e12 = np.linalg.norm(q[:, 2] - q[:, 1], axis=1)
        e20 = np.linalg.norm(q[:, 0] - q[:, 2], axis=1)
        e_max = np.maximum(np.maximum(e01, e12), e20)
        m = (ny <= float(slope)) & (y1 - y0 >= float(min_h)) & (e_max >= float(min_xy))
        m &= (area3 <= float(max_area)) & (area3 >= float(min_area))
        # 只留采样范围附近的（远处地形/背景不参与）
        cx = q[:, :, 0].mean(1); cz = q[:, :, 1].mean(1)
        pad = 2.0
        m &= (cx >= bbox[0] - pad) & (cx <= bbox[2] + pad) & (cz >= bbox[1] - pad) & (cz <= bbox[3] + pad)
        m &= (y1 >= bbox[4] - 0.5) & (y0 <= bbox[5] + 3.0)
        self.w = p[m]
        self.y0 = y0[m]; self.y1 = y1[m]
        self.n = int(len(self.w))
        if self.n == 0:
            return
        self.ready = True
        self.lo = (bbox[0], bbox[1])
        self.cs = 2.0
        self.grid = {}
        for k in range(self.n):
            t = self.w[k][:, [0, 2]]
            x0, x1 = float(t[:, 0].min()) - 0.8, float(t[:, 0].max()) + 0.8
            z0, z1 = float(t[:, 1].min()) - 0.8, float(t[:, 1].max()) + 0.8
            for ix in range(int(math.floor((x0 - self.lo[0]) / self.cs)) - 1,
                            int(math.floor((x1 - self.lo[0]) / self.cs)) + 2):
                for iz in range(int(math.floor((z0 - self.lo[1]) / self.cs)) - 1,
                                int(math.floor((z1 - self.lo[1]) / self.cs)) + 2):
                    self.grid.setdefault((ix, iz), []).append(k)

    def _cand(self, x0, z0, x1, z1):
        cs = self.cs
        out = set()
        for ix in range(int(math.floor((x0 - self.lo[0]) / cs)),
                        int(math.floor((x1 - self.lo[0]) / cs)) + 1):
            for iz in range(int(math.floor((z0 - self.lo[1]) / cs)),
                            int(math.floor((z1 - self.lo[1]) / cs)) + 1):
                out.update(self.grid.get((ix, iz), ()))
        return out

    @staticmethod
    def _sat(a, b):
        r"""两个 2D 三角形是否相交（SAT；退化三角形按线段处理）。"""
        for t in (a, b):
            for e in range(3):
                px, pz = t[e]; qx, qz = t[(e + 1) % 3]
                ax, az = -(qz - pz), qx - px
                if ax == 0.0 and az == 0.0:
                    continue
                pa = [ax * v[0] + az * v[1] for v in a]
                pb = [ax * v[0] + az * v[1] for v in b]
                # 必须是「穿过去」才算撞墙。只碰到边（墙正好压在格线上）不算，
                # 留给后面的共享边切断；否则整张图的边缘都会被啃掉一圈。
                if max(pa) <= min(pb) + 1e-6 or max(pb) <= min(pa) + 1e-6:
                    return False
        return True

    def hit_tri(self, tri2, y):
        r"""一个三角形（2D 顶点数组 3x2）在高度 y 的站立带里是否撞墙。"""
        if not self.ready:
            return False
        x0 = float(tri2[:, 0].min()); x1 = float(tri2[:, 0].max())
        z0 = float(tri2[:, 1].min()); z1 = float(tri2[:, 1].max())
        lo = y + WALL_BAND_LO; hi = y + WALL_BAND_HI
        for k in self._cand(x0, z0, x1, z1):
            if self.y1[k] < lo + WALL_BAND_MIN or self.y0[k] > hi - WALL_BAND_MIN:
                continue
            if self._sat(tri2, self.w[k][:, [0, 2]]):
                return True
        return False

    def hit_edge(self, ax, az, bx, bz, y):
        r"""一条共享边是否跨过墙（A* 只按共享边连三角形）。"""
        if not self.ready:
            return False
        lo = y + WALL_BAND_LO; hi = y + WALL_BAND_HI
        for k in self._cand(min(ax, bx), min(az, bz), max(ax, bx), max(az, bz)):
            if self.y1[k] < lo + WALL_BAND_MIN or self.y0[k] > hi - WALL_BAND_MIN:
                continue
            t = self.w[k][:, [0, 2]]
            if _pt_in(ax, az, t) or _pt_in(bx, bz, t):
                return True
            for e in range(3):
                cx, cz = t[e]; dx, dz = t[(e + 1) % 3]
                if _seg_cross(ax, az, bx, bz, cx, cz, dx, dz):
                    return True
        return False

    def near_edge(self, ax, az, bx, bz, y, tol=0.08):
        r"""共享边是否贴着墙（墙正好压在格线上、墙尖碰到边）。

        竖墙投到俯视图是零面积的线，hit_edge 的「跨过」判定抓不到「压在上面」，
        但 A* 的边仍然会从这里连过去。这里沿边取 5 个点量到墙线的距离。
        """
        if not self.ready:
            return False
        lo = y + WALL_BAND_LO; hi = y + WALL_BAND_HI
        pts = [(ax + (bx - ax) * f, az + (bz - az) * f) for f in (0.0, 0.25, 0.5, 0.75, 1.0)]
        for k in self._cand(min(ax, bx) - tol, min(az, bz) - tol,
                           max(ax, bx) + tol, max(az, bz) + tol):
            if self.y1[k] < lo + WALL_BAND_MIN or self.y0[k] > hi - WALL_BAND_MIN:
                continue
            t = self.w[k][:, [0, 2]]
            for e in range(3):
                cx, cz = t[e]; dx, dz = t[(e + 1) % 3]
                for px, pz in pts:
                    if _pt_seg_dist(px, pz, cx, cz, dx, dz) <= tol:
                        return True
        return False


def _ori(ax, az, bx, bz, cx, cz):
    return (bx - ax) * (cz - az) - (bz - az) * (cx - ax)


def _seg_cross(ax, az, bx, bz, cx, cz, dx, dz):
    o1 = _ori(ax, az, bx, bz, cx, cz)
    o2 = _ori(ax, az, bx, bz, dx, dz)
    o3 = _ori(cx, cz, dx, dz, ax, az)
    o4 = _ori(cx, cz, dx, dz, bx, bz)
    return o1 * o2 < 0 and o3 * o4 < 0


def _pt_seg_dist(px, pz, ax, az, bx, bz):
    vx, vz = bx - ax, bz - az
    wx, wz = px - ax, pz - az
    L = vx * vx + vz * vz
    t = 0.0 if L < 1e-12 else max(0.0, min(1.0, (wx * vx + wz * vz) / L))
    dx, dz = wx - t * vx, wz - t * vz
    return math.hypot(dx, dz)


def _pt_in(px, pz, t):
    x1, z1 = t[0]; x2, z2 = t[1]; x3, z3 = t[2]
    d = (z2 - z3) * (x1 - x3) + (x3 - x2) * (z1 - z3)
    if abs(d) < 1e-12:
        return False
    a = ((z2 - z3) * (px - x3) + (x3 - x2) * (pz - z3)) / d
    b = ((z3 - z1) * (px - x3) + (x1 - x3) * (pz - z3)) / d
    return a >= -1e-9 and b >= -1e-9 and 1 - a - b >= -1e-9


# --------------------------------------------------------------------------


def _split_wall_components(V, T, walls, tol=0.10):
    r"""把跨墙 / 贴墙的共享边切开：按「没被切的边」给三角形分块，每块各用一份顶点。

    A* 的 NavMeshGraph 只按「两个顶点索引相同的边」连三角形；顶点位置相同但索引
    不同就连不上。所以这里只拆索引，不动几何：面还在墙边，路已经过不去。
    """
    if not walls.ready or len(T) == 0:
        return V, T, 0
    edge = {}
    for ti, (a, b, c) in enumerate(T):
        for p, q in ((a, b), (b, c), (c, a)):
            key = (int(p), int(q)) if p < q else (int(q), int(p))
            edge.setdefault(key, []).append(ti)
    cut = set()
    for (a, b), ts in edge.items():
        if len(ts) != 2:
            continue
        ay = 0.5 * (V[a, 1] + V[b, 1])
        ax, az = float(V[a, 0]), float(V[a, 2])
        bx, bz = float(V[b, 0]), float(V[b, 2])
        if walls.hit_edge(ax, az, bx, bz, float(ay)) or walls.near_edge(
                ax, az, bx, bz, float(ay), tol=tol):
            cut.add((a, b))
    if not cut:
        return V, T, 0
    tparent = list(range(len(T)))
    def tfind(x):
        while tparent[x] != x:
            tparent[x] = tparent[tparent[x]]; x = tparent[x]
        return x
    for (a, b), ts in edge.items():
        if len(ts) == 2 and (a, b) not in cut:
            ra, rb = tfind(ts[0]), tfind(ts[1])
            if ra != rb:
                tparent[ra] = rb
    tcomp = np.array([tfind(i) for i in range(len(T))], dtype=np.int64)
    keymap = {}
    rows = []
    newT = np.zeros_like(T)
    for ti, t in enumerate(T):
        ci = int(tcomp[ti])
        for k in range(3):
            key = (int(t[k]), ci)
            idx = keymap.get(key)
            if idx is None:
                idx = len(rows)
                keymap[key] = idx
                rows.append(V[t[k]])
            newT[ti, k] = idx
    return np.asarray(rows, dtype=np.float32), newT, len(cut)


def _island_filter(V, T, min_tris=8):
    r"""按顶点连通性留岛：三角形数 < min_tris 的碎块不要（顶点一起收掉）。"""
    parent = list(range(len(V)))
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]; a = parent[a]
        return a
    for a, b, c in T:
        for p, q in ((a, b), (b, c)):
            ra, rb = find(p), find(q)
            if ra != rb:
                parent[ra] = rb
    comp = np.array([find(x) for x in range(len(V))])
    tc = comp[T[:, 0]]
    ids, cnt = np.unique(tc, return_counts=True)
    keep = set(ids[cnt >= min_tris])
    m = np.isin(tc, list(keep))
    T = T[m]
    used = np.unique(T)
    remap = -np.ones(len(V), dtype=np.int64)
    remap[used] = np.arange(len(used))
    return V[used], remap[T], len(ids), len(keep)


def main():
    global X0, Z0
    ap = argparse.ArgumentParser()
    ap.add_argument("--sweep", required=True)
    ap.add_argument("--out", default="")
    ap.add_argument("--map", default="")
    # 0 = 自动（1.2 × 格子边长 ≈ 50°）。老默认 0.9 是按 1.5 m 手调的，
    # 会把 31° 以上的斜坡整片丢掉 —— 用户要"可走斜坡"，所以改成跟格子走。
    ap.add_argument("--max-rise", type=float, default=0.0)
    ap.add_argument("--cell", type=float, default=0.0, help="格子边长；不给就读文件头、再不给就从数据推")
    ap.add_argument("--ymin", type=float, default=-1e9)
    ap.add_argument("--ymax", type=float, default=1e9)
    # 墙面 / 石头排除（2026-12-03）
    ap.add_argument("--geo", default="auto",
                    help="障碍物几何 .npz；auto = 按 map.json 的 level/scene 找；none = 不排除")
    ap.add_argument("--wall-slope", type=float, default=WALL_SLOPE, help="|normal.y| 小于它算竖面")
    ap.add_argument("--wall-min-h", type=float, default=WALL_MIN_H, help="竖面最小高度（m）")
    ap.add_argument("--wall-min-xy", type=float, default=WALL_MIN_XY, help="投影最短边下限（m）")
    ap.add_argument("--wall-min-area", type=float, default=WALL_MIN_AREA, help="3D 面积下限（细线剔除）")
    ap.add_argument("--wall-max-area", type=float, default=WALL_MAX_AREA, help="单块三角面积上限")
    ap.add_argument("--wall-granularity", choices=("cell", "tri"), default="cell",
                    help="cell = 整格不烘（默认，面干净）；tri = 只删撞墙的那半个三角形")
    ap.add_argument("--keep-walls", action="store_true", help="调试：不做墙面排除（等同 --geo none）")
    ap.add_argument("--fill", type=int, default=1,
                    help="补洞轮数：把 3/4 或 4/4 邻居同高、且没有墙穿过的空格补上（0 = 关）")
    args = ap.parse_args()

    global CELL
    CELL = args.cell or read_header_cell(args.sweep) or guess_cell(args.sweep)
    if args.max_rise <= 0:
        args.max_rise = round(1.2 * CELL, 3)
    print("cell", CELL, "max_rise", args.max_rise)

    # 原点取数据自己的最小格中心：老扫描是固定 -220/-280，跟随采样是任意位置，
    # 用"最小坐标"当原点两边都不用改数据。
    X0 = Z0 = 0.0
    first = None
    for line in open(args.sweep, encoding="utf-8", errors="replace"):
        s = line.strip()
        if s and not s.startswith("#"):
            a = s.split()
            if len(a) >= 3:
                first = (float(a[0]), float(a[1]))
                break
    if first is None:
        raise SystemExit("empty sweep")
    X0, Z0 = first[0], first[1]
    cells = load_sweep(args.sweep, args.ymin, args.ymax)
    if not cells:
        raise SystemExit("no cells")
    js = [k[0] for k in cells]; ii = [k[1] for k in cells]
    j0, j1 = min(js), max(js); i0, i1 = min(ii), max(ii)
    print("cells", len(cells), "grid", (i1 - i0 + 1), "x", (j1 - j0 + 1))

    # ---- 障碍物 ----
    walls = Walls(np.zeros((0, 3)), np.zeros((0, 3), dtype=np.int64),
                  (X0 + i0 * CELL, Z0 + j0 * CELL, X0 + i1 * CELL, Z0 + j1 * CELL,
                   min(cells.values()), max(cells.values())))
    geo_path = ""
    if args.geo.lower() != "none" and not args.keep_walls:
        if args.geo.lower() == "auto":
            geo_path, why = find_geo(args.sweep, args.map or os.path.basename(
                os.path.dirname(os.path.dirname(os.path.abspath(args.sweep)))))
            if not geo_path:
                print("walls: 没找到几何（%s），这张面不排除墙面" % why)
        else:
            geo_path = args.geo if os.path.isabs(args.geo) else os.path.abspath(args.geo)
        if geo_path:
            if not os.path.isfile(geo_path):
                print("walls: 没有 %s，跳过墙面排除" % geo_path)
            else:
                try:
                    gpos, gtri = load_geo(geo_path)
                    walls = Walls(gpos, gtri,
                                  (X0 + i0 * CELL, Z0 + j0 * CELL, X0 + i1 * CELL, Z0 + j1 * CELL,
                                   min(cells.values()), max(cells.values())),
                                  args.wall_slope, args.wall_min_h, args.wall_min_xy,
                                  args.wall_min_area, args.wall_max_area)
                    print("walls: %s  挡路竖面 %d / 几何三角 %d" % (
                        os.path.basename(geo_path), walls.n, walls.n_total))
                except Exception as exc:      # 几何坏了不能让烘焙整个失败
                    print("walls: 读 %s 失败（%s），跳过墙面排除" % (geo_path, exc))

    # 2026-12-04：采样会在墙边 / 台阶边留下 1 格空档，平面之间因此断开。
    # 补洞只补「三面或四面都是同高度地面、且没有墙穿过」的空格；不向外扩边界。
    def fill_holes(cells, rounds):
        total = 0
        for r in range(rounds):
            add = {}
            dirs = ((1, 0), (-1, 0), (0, 1), (0, -1))
            for (j, i) in list(cells.keys()):
                for dj, di in dirs:
                    k = (j + dj, i + di)
                    if k in cells or k in add:
                        continue
                    ns = [cells[(k[0] + a, k[1] + b)] for a, b in dirs
                          if (k[0] + a, k[1] + b) in cells]
                    need = 3 if walls.ready else 4
                    if len(ns) < need or max(ns) - min(ns) > 0.30:
                        continue
                    y = sorted(ns)[len(ns) // 2]
                    if walls.ready:
                        x0 = X0 + k[1] * CELL; z0 = Z0 + k[0] * CELL
                        t1 = np.array([[x0, z0], [x0 + CELL, z0 + CELL], [x0 + CELL, z0]])
                        t2 = np.array([[x0, z0], [x0, z0 + CELL], [x0 + CELL, z0 + CELL]])
                        if walls.hit_tri(t1, y) or walls.hit_tri(t2, y):
                            continue
                    add[k] = y
            if not add:
                break
            cells.update(add)
            total += len(add)
            print("fill: round %d +%d cells" % (r + 1, len(add)))
        return total

    filled = fill_holes(cells, args.fill) if args.fill > 0 else 0

    # 一格 = 两个三角形（对角线同一套）。撞墙就整格不烘 / 只删那一半。
    # 高度用格子自己量到的 y（不是四角中位数），否则墙顶格会被邻格抬高。
    kept_cells = {}
    dropped = 0
    tri_keep = {}
    if walls.ready:
        for (j, i), y in cells.items():
            x0 = X0 + i * CELL; z0 = Z0 + j * CELL
            x1 = x0 + CELL; z1 = z0 + CELL
            # 与 sweep2navmesh 的三角形顺序一致：(a,c,b) 和 (a,d,c)
            t1 = ((x0, z0), (x1, z1), (x1, z0))
            t2 = ((x0, z0), (x0, z1), (x1, z1))
            b1 = walls.hit_tri(np.array(t1), y)
            b2 = walls.hit_tri(np.array(t2), y)
            if args.wall_granularity == "cell":
                if b1 or b2:
                    dropped += 1
                    continue
                kept_cells[(j, i)] = y
            else:
                if not b1 and not b2:
                    kept_cells[(j, i)] = y
                elif not b1 or not b2:
                    kept_cells[(j, i)] = y
                    tri_keep[(j, i)] = (not b1, not b2)
                else:
                    dropped += 1
    else:
        kept_cells = dict(cells)

    # 顶点高度：只用留下来的格子（四邻命中格的中位数；缺就用最近的那个）
    vh = {}
    for (j, i) in kept_cells:
        for dj in (0, 1):
            for di in (0, 1):
                vh.setdefault((j + dj, i + di), []).append(kept_cells[(j, i)])
    for k, v in vh.items():
        v.sort(); vh[k] = v[len(v) // 2]

    verts = {}
    tris = []
    def vid(k):
        if k not in verts:
            verts[k] = len(verts)
        return verts[k]

    kept = 0
    for (j, i), y in kept_cells.items():
        hs = [vh.get((j, i), y), vh.get((j, i + 1), y), vh.get((j + 1, i + 1), y), vh.get((j + 1, i), y)]
        if max(hs) - min(hs) > args.max_rise:
            continue
        a = vid((j, i)); b = vid((j, i + 1)); c = vid((j + 1, i + 1)); d = vid((j + 1, i))
        want = tri_keep.get((j, i), (True, True))
        if want[0]:
            tris.append((a, c, b))
        if want[1]:
            tris.append((a, d, c))
        kept += 1
    print("cells kept", kept, "verts", len(verts), "tris", len(tris),
          ("| 撞墙丢掉 %d 格" % dropped) if walls.ready else "")

    V = np.zeros((len(verts), 3), dtype=np.float32)
    for (j, i), k in verts.items():
        V[k] = (X0 + i * CELL, vh.get((j, i), 0.0), Z0 + j * CELL)
    T = np.array(tris, dtype=np.int64)

    # ---- 收尾 1：跨墙 / 贴墙的共享边先切一刀（按连通块拆顶点）----
    if walls.ready and len(T):
        V, T, ncut = _split_wall_components(V, T, walls, tol=0.08)
        if ncut:
            print("walls: 跨墙/贴墙共享边 %d 条 -> 顶点 %d" % (ncut, len(V)))
    V, T, n_isl, n_keep = _island_filter(V, T)
    print("islands", n_isl, "->", n_keep, "| verts", len(V), "tris", len(T))
    # ---- 收尾 2：留岛之后再查一次（岛过滤会重排索引，可能漏掉贴墙边）----
    if walls.ready and len(T):
        V, T, ncut = _split_wall_components(V, T, walls, tol=0.12)
        if ncut:
            print("walls: 复查又切 %d 条贴墙边 -> 顶点 %d" % (ncut, len(V)))
            V, T, n_isl, n_keep = _island_filter(V, T)
            print("islands(切后)", n_isl, "->", n_keep, "| verts", len(V), "tris", len(T))
    print("final verts", len(V), "tris", len(T))

    if len(V) == 0 or len(T) == 0:
        raise SystemExit("墙面排除后没有三角形了：检查 --geo / --wall-* 参数")

    out = args.out or os.path.join(os.path.dirname(args.sweep), (args.map or "map") + "_sweep.navmesh")
    head = json.dumps({"map": args.map, "cell": CELL, "verts": int(len(V)), "tris": int(len(T)),
                       "walls": ({"geo": os.path.basename(geo_path), "n": int(walls.n),
                                  "drop": int(dropped)} if walls.ready else None),
                       "fill": int(filled),
                       "bbox": [[float(V[:,0].min()), float(V[:,2].min())],
                                [float(V[:,0].max()), float(V[:,2].max())]]},
                      separators=(",", ":")).encode("utf-8")
    with open(out, "wb") as f:
        f.write(b"UCFN"); f.write(struct.pack("<IIII", 2, len(head), len(V), len(T)))
        f.write(head); f.write(V.astype("<f4").tobytes()); f.write(T.astype("<u4").tobytes())
    print("wrote", out, round(os.path.getsize(out) / 1024.0, 1), "KB")


if __name__ == "__main__":
    main()