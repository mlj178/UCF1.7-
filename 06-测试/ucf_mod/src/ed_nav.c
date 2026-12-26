/* ed_nav.c - A* 点图读写、grow/keep、边过滤、底图快照、套用编辑清单、落盘
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_nav.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static NAVBASENODE* g_navBase;

static int  g_navBaseN;

static P    g_navBaseG;

static char g_navBaseFp[48];

/* connections 数组的强根。
 * 只写 connections 字段 + GC 写屏障，在 138 点/105 边这种大图上仍然会在旧图
 * 销毁时崩在 PointNode.ClearConnections：屏障保证“字段→数组”，但数组里
 * Connection.node 的引用和旧图生命周期在 Unity 卸载时很脆。
 * 这里给每个 nodeIndex 的当前 connections 数组保留一个 gchandle，等下一次
 * 同一槽位换数组时再释放；数组在旧图销毁期间绝不会被 GC 回收。
 * 代价是每张图最多 786 个句柄；退出时统一释放，换图后同一槽位换数组时
 * 会在 nav_conn_bind 里释放旧句柄。 */
static unsigned g_connRoot[NAV_MAXN];

static int g_pgSynthetic;   /* 1 = 本图的 PointGraph 是插件现场补的（纯面图：胜利广场 / 死亡擂台） */

static int g_pgNmDropped;   /* 1 = 已经摘掉可走面（一张图只摘一次） */

static int g_nedZeroTicks;  /* 0 节点图连续帧计数（grow 放行前要等 5 帧） */
/* 2026-12-26：路线先安装、可走面后到时置 1。面网一就绪就补接面网与抬点，
 * 不让一次超时把 39 条点面连接永久留在未建状态；换图 / 重装时重算。 */
static int g_nedLateSurface;
static unsigned g_baseSig;  /* 连接表签名：抓底图快照前要求连续若干帧不变 */
static int g_baseSigN;
/* grow 空白底图：把 PointGraph 的 nodes 数组整个换掉、nodeCount 归零，
 * 原数组用 GC 句柄存住，还原时换回来。不再逐个禁用 786 个原生点（那会卡一下）。 */
static P g_growArr;
static int g_growArrN;
static unsigned g_growArrRoot;
static int g_growSwapped;

static char g_nedFp[48];

static int g_nedBaseN;

static int g_rmN;

/* ---- 编辑清单的落盘/读取（每张图一个文件） ----
 * 指纹只算「进图时的原生点数」：grow 新建的点会把 nav_count 变大，
 * 要是也算进去，重新应用 / 切回正式版时指纹就变了，文件反而找不到。 */
static P g_fpGraph;

static int g_fpBaseN = -1;        /* <0 = 还不知道；0 = 空图（0 点图也合法） */


/* ---- 套用编辑清单（运行期改图的唯一安全写法）-------------------------
 * A* 的 PathHandler.pathNodes 只在 AstarPath.Awake → InitializePathProcessor
 * (0x104477A0) 里按「进图那一刻的节点数」分配一次，Scan() 和节点增减都不会重建。
 * 所以运行期绝对不能：
 *   1) 换掉 nodes 数组 / 增长 nodeCount —— 新 nodeIndex 超出 pathNodes 长度，
 *      寻路线程 PointNode.Open → GetPathNode(idx) 抛 IndexOutOfRangeException，
 *      A* 打 "Unhandled exception during pathfinding. Terminating." 后寻路线程永久
 *      停摆；之后 Seeker.StartPath 永不返回，Bot.OnPathComplete 不再触发，
 *      Bot.Update 第一行 Move() 只能沿旧方向走 —— 就是「复活后只会直直走」。
 *   2) 给被删的点写 nodeIndex = -1 —— Bot.gNode_Nearset(+0x88) / Bot.path(+0x80)
 *      等还指着它的引用一旦被 Open，GetPathNode(-1 → 0xFFFFFFFF) 同样越界炸线程。
 * 现在的做法（A* 自己的软删除语义，nodes 数组和 nodeIndex 全程不动）：
 *   删点 = 标不可走（GetNearest 用 NNConstraint.Default，constrainWalkability=1，
 *          会跳过不可走点）+ 摘掉活点里指向它的边；
 *   加点 = 复用被删掉的槽位（nodeIndex 保持原值）。
 */
static unsigned char g_navDead[NAV_MAXN];   /* 本次套用里被标死的槽位 */

static int g_navDeadN;

/* 手动接面网（nodelink add x y z）：同一张图只建一次，重套不重复建。 */
#define NLSEEN_MAX 64
static V3 g_nlSeenP[NLSEEN_MAX];
static int g_nlSeenN;
/* 手动接面网行（nodelink add x y z [tx ty tz]）：和 node/edge/jump 一样落盘，
 * 但不进 g_ned，所以撤销栈不会把它当成边去反做。
 * 2026-12-04：多存一组可选的目标坐标。带目标时，重进图只连这个目标附近的面网节点，
 * 不再按「离路点最近」去猜（B 线就是被 4.8 m 那块小面片抢走的）。 */
static V3 g_manual[NLSEEN_MAX];
static V3 g_manualT[NLSEEN_MAX];
static unsigned char g_manualTOn[NLSEEN_MAX];
static int g_manualN;
/* F2「接面网」两步状态：第一步选路点，第二步选面网 */
static V3 g_nlPickP;
static int g_nlPickOn;
/* 2026-12-06：这个点的旧 nodelink 行没连上（图里还是蓝线），这次接成功后要替掉它。
 * g_nlReplaceP = 旧行的坐标（第一步选点时记下；第二歩可能把点 y 吸到面，
 * 用吸附后的坐标去删旧行会差出几十厘米，删不掉）。 */
static int g_nlReplace;
static V3  g_nlReplaceP;

/* 跨图连接用游戏自带的 NodeLink 组件：OnPostScan 里自动注册，
 * 不会像 AddConnection 那样图一重建就丢。 */
static P g_nlType;

/* 可视化用：插件自己建的 NodeLink 两端。只记插件建的（storm / 没有原生 NodeLink 的图），
 * 原生 NodeLink 是场景组件，不在这里。 */
#define NL_VIS_MAX 2048
static V3 g_nlVisA[NL_VIS_MAX], g_nlVisB[NL_VIS_MAX];
static int g_nlVisN;
static void nav_nl_vis_add(V3 a, V3 b) {
  if (g_nlVisN < NL_VIS_MAX) { g_nlVisA[g_nlVisN] = a; g_nlVisB[g_nlVisN] = b; g_nlVisN++; }
}
int nav_nodelink_vis_count(void) { return g_nlVisN; }
int nav_nodelink_vis_get(int i, V3* a, V3* b) {
  if (i < 0 || i >= g_nlVisN || !a || !b) return 0;
  *a = g_nlVisA[i]; *b = g_nlVisB[i];
  return 1;
}

/* 2026-12-12：插件建的 NodeLink 场景对象。删接面网时只摘连接不够——场景里
 * 那条绿线还在（可视化扫的就是组件），必须把 UCF_NodeLink / UCF_NodeLinkEnd
 * 一起销毁。p/q = 起点（路点）/ 终点（面网），建的时候记一笔。 */
typedef struct { V3 p, q; P go, end, nl; } NLGO;
static NLGO g_nlGo[NLSEEN_MAX];
static int g_nlGoN;

/* ---- 本文件内部用的前置声明 ---- */
static P nav_arr(P g);
static void nav_conn_bind(P nd, P nc);
static int nav_conn_clear(P nd);
static int edge_blocked(V3 a, V3 b);
static int nav_ray_filter(P g);
static void nav_edge(P g, P a, P b, int on);
static void nav_fp(char* out, int cap);
static int nav_tok(const char* line, const char* tok);
static int nav_zero_grow_ready(void);
static void nav_edit_load(const char* path);
static void nav_base_free(void);
static void nav_base_take(P g);
static int nav_is_dead(P nd);
static int nav_conn_filter_dead(P nd);
static int nav_revive_slot(P g, const V3* p);
static int nav_grow_enabled(void);
static int nav_pg_test(void);
static P nav_grow_node(P g, const V3* p);
static P nodelink_type(void);
static int make_nodelink(V3 a, V3 b);
static P hg_obj(void);
static int node_area(P node);
static void area_report(const char* tag);
static int nav_floodfill(const char* tag);
static int nav_manual_seen(const V3* p);
static void nav_manual_seen_add(const V3* p);
static void nav_manual_seen_drop(const V3* p);
static int nav_manual_line_has(const V3* p);
static int nav_manual_line_drop(const V3* p);
static int nav_manual_line_drop_target(const V3* p, const V3* q);
static int nav_pick_nodelink(V3* outP, V3* outQ, const char* who, const char* failMsg);
static int nav_point_has_foreign_link(P pn);
static int nav_route_linked_point(P g, int start, V3* outP, P* outForeign);
static void nav_move_edits(const V3* oldp, const V3* newp);
static int nav_apply_nodelinks(P g);
static int nav_apply_edges_ex(P g, int refresh);
static int nav_apply_grow(P g);
static int nav_apply_core(P g);
static int nav_apply_all(P g);
static int nav_pick_menu(const char* who, const char* failMsg);
static void nav_sel_a(void);

void nav_conn_roots_release(void) {
  int i;
  if (!x_gchandle_free) return;
  for (i = 0; i < NAV_MAXN; i++) {
    if (g_connRoot[i]) {
      x_gchandle_free((P)g_connRoot[i]);
      g_connRoot[i] = 0;
    }
  }
}
int nav_count(P g) { return g ? *(int*)((char*)g + 0xEC) : 0; }
static P nav_arr(P g) { return g ? *(P*)((char*)g + 0xE8) : 0; }
P nav_node(P g, int i) {
  P arr = nav_arr(g);
  if (!arr || i < 0 || i >= nav_count(g)) return 0;
  return *(P*)((char*)arr + 0x10 + i * 4);
}
void nav_pos(P nd, V3* p) {
  p->x = (float)*(int*)((char*)nd + 0x14) * 0.001f;
  p->y = (float)*(int*)((char*)nd + 0x18) * 0.001f;
  p->z = (float)*(int*)((char*)nd + 0x1C) * 0.001f;
}
void nav_put_pos(P nd, const V3* p) {
  /* 2026-12-06：float -> Int3（毫米）必须四舍五入，不能 (int) 截断。
   * 实测：x87 下 3.382f * 1000 是 3381.99997，截断成 3381，比面网节点低 1 mm，
   * 0 误差的 nodelink 重进图后就永远连不上（日志「点 y=3381 / 面 y=3382」）。 */
  *(int*)((char*)nd + 0x14) = (int)lroundf(p->x * 1000.0f);
  *(int*)((char*)nd + 0x18) = (int)lroundf(p->y * 1000.0f);
  *(int*)((char*)nd + 0x1C) = (int)lroundf(p->z * 1000.0f);
}
/* 节点 y 的 Int3 毫米值。nodelink 的“0 误差”按这个比较，不用 float。 */
static int nav_y_mm(P nd) {
  if (!nd || !pr_readable((char*)nd + 0x18, 4)) return 0;
  return *(int*)((char*)nd + 0x18);
}
float nav_d2(const V3* a, const V3* b) {
  float dx = a->x - b->x, dy = a->y - b->y, dz = a->z - b->z;
  return dx * dx + dy * dy + dz * dz;
}
int nav_walk(P nd) { return (int)(*(unsigned*)((char*)nd + 0x0C) & 1u); }
void nav_set_walk(P nd, int on) {
  unsigned f = *(unsigned*)((char*)nd + 0x0C);
  *(unsigned*)((char*)nd + 0x0C) = on ? (f | 1u) : (f & ~1u);
}
/* 最近的可走节点；maxd<=0 表示不限距离 */
int nav_find(P g, const V3* p, float maxd) {
  int i, best = -1;
  float bestd = (maxd > 0.0f) ? maxd * maxd : 1e18f;
  for (i = 0; i < nav_count(g); i++) {
    P nd = nav_node(g, i);
    V3 q;
    float d;
    if (!nd || !nav_walk(nd)) continue;
    nav_pos(nd, &q);
    d = nav_d2(p, &q);
    if (d < bestd) { bestd = d; best = i; }
  }
  return best;
}
int nav_find_any(P g, const V3* p, float maxd) {
  int i, best = -1;
  float bestd = (maxd > 0.0f) ? maxd * maxd : 1e18f;
  for (i = 0; i < nav_count(g); i++) {
    P nd = nav_node(g, i);
    V3 q;
    float d;
    if (!nd) continue;
    nav_pos(nd, &q);
    d = nav_d2(p, &q);
    /* 死点被挪到地下：还没超出容差就再按原高度试一次，撤销/重套才找得到它 */
    if (d >= bestd && !nav_walk(nd)) {
      V3 q2 = q;
      q2.y += NAV_DEAD_DY;
      d = nav_d2(p, &q2);
    }
    if (d < bestd) { bestd = d; best = i; }
  }
  return best;
}
/* 连接表签名：节点数稳定不代表连接铺完了。PointGraph.ConnectNodes 是协程，
 * 快照拍在半张连接表上，运行中 base_restore 会把原版路网写成单向 / 缺边，
 * 人机 GetNearest 全 -1（2026-12-05 运输船实测：还原后 vis edges 1391 -> 2769，
 * 15 只人机 near=-1）。抓快照前要求签名连续若干帧不变。 */
static unsigned nav_conn_sig(P g) {
  int i, n = nav_count(g);
  unsigned h = 2166136261u;
  for (i = 0; i < n; i++) {
    P c = 0;
    int cn = nav_conn_get(nav_node(g, i), &c), j;
    h = (h ^ (unsigned)cn) * 16777619u;
    for (j = 0; j < cn; j++) {
      P o = *(P*)((char*)c + 0x10 + j * 12);
      int idx = (o && mem_ok(o, 0x28)) ? *(int*)((char*)o + 0x08) : -1;
      h = (h ^ (unsigned)idx) * 16777619u;
    }
  }
  return h;
}
/* AstarPath.isScanning（bool，0x6C）。游戏可能用协程 ScanAsync 分帧铺连接，
 * 主线程每帧只推一段；节点数稳定、isScanning 还是 1 时不能拍快照。 */
static int astar_scanning(void) {
  P a = navfix_astar();
  if (!a || !mem_ok(a, 0x70)) return 0;
  return *(unsigned char*)((char*)a + 0x6C) ? 1 : 0;
}
/* grow 空白底图：不逐点禁用，直接把 nodes 数组换成空数组。
 * 原数组/点数存进 g_growArr*，用 GC 句柄强根；原生连接表一个字节都不动，
 * 所以还原也是 O(1)，不会再有“运行中还原写坏路网”的问题。
 * 返回交换出去的原生点数；0 = 换不了（没有 array_new / gchandle），上层退回旧路。 */
static int nav_grow_swap(P g) {
  P arr, cls, empty;
  if (!g || g_growSwapped || !x_array_new || !x_gchandle_new ||
      !x_class_get_element_class) return 0;
  arr = *(P*)((char*)g + 0xE8);
  if (!arr) return 0;
  cls = x_class_get_element_class(*(P*)arr);   /* 数组 → PointNode 元素类 */
  if (!cls) return 0;
  empty = x_array_new(cls, 0);
  if (!empty) return 0;
  g_growArr = arr;
  g_growArrN = *(int*)((char*)g + 0xEC);
  g_growArrRoot = x_gchandle_new(arr, 0);
  if (!g_growArrRoot) { g_growArr = 0; g_growArrN = 0; return 0; }
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(g, (char*)g + 0xE8, empty);
  else *(P*)((char*)g + 0xE8) = empty;
  *(int*)((char*)g + 0xEC) = 0;
  g_growSwapped = 1;
  nav_refresh(g);                       /* 查找树清空 */
  elog("naved: grow blank base: nodes array swapped out (%d -> 0)", g_growArrN);
  return g_growArrN;
}
/* 把原数组换回来（切包 / 回原版）。新加的点在空数组里，换回后自然没人引用。 */
static void nav_grow_unswap(P g) {
  if (!g || !g_growSwapped) return;
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(g, (char*)g + 0xE8, g_growArr);
  else *(P*)((char*)g + 0xE8) = g_growArr;
  *(int*)((char*)g + 0xEC) = g_growArrN;
  if (g_growArrRoot && x_gchandle_free) x_gchandle_free((P)g_growArrRoot);
  g_growArrRoot = 0;
  g_growArr = 0;
  g_growArrN = 0;
  g_growSwapped = 0;
  nav_refresh(g);
  elog("naved: grow blank base restored (nodes array swapped back)");
}
/* 换图时丢掉句柄，不再碰旧图。 */
static void nav_grow_swap_free(void) {
  if (g_growArrRoot && x_gchandle_free) x_gchandle_free((P)g_growArrRoot);
  g_growArrRoot = 0;
  g_growArr = 0;
  g_growArrN = 0;
  g_growSwapped = 0;
}
/* 空白画布：grow 草稿已套用。可视化只画用户自己加的点，其余图层全关。 */
int nav_blank_canvas(void) {
  return g_nedGrow && !g_nedKeep && g_packName[0] && g_nedApplied;
}
/* 找「被删掉的那个点」：死点会被挪到地下 NAV_DEAD_DY，重套一次可能多挪一次，
 * 而 nav_find_any 只补一次高度。撤销删点必须找对原来的槽位 —— 找错就等于把别的
 * 死点搬过来（原来的点还是回不来）。这里按整数倍高度逐个试。 */
int nav_find_dead_at(P g, const V3* p) {
  int i, k, n;
  if (!g) return -1;
  n = nav_count(g);
  for (k = 0; k <= 4; k++) {
    V3 q = *p;
    float best = 0.35f * 0.35f;
    int bestI = -1;
    q.y -= (float)k * NAV_DEAD_DY;
    for (i = 0; i < n; i++) {
      P nd = nav_node(g, i);
      V3 r;
      float d;
      if (!nd || nav_walk(nd)) continue;
      nav_pos(nd, &r);
      d = nav_d2(&q, &r);
      if (d < best) { best = d; bestI = i; }
    }
    if (bestI >= 0) return bestI;
  }
  return -1;
}

int nav_conn_get(P nd, P* out) {
  P c;
  int n;
  if (!nd || !mem_ok(nd, 0x28)) return -1;
  c = *(P*)((char*)nd + 0x20);
  if (!c) return 0;
  if (!mem_ok(c, 0x10)) return -1;
  n = *(int*)((char*)c + 0x0C);
  if (n < 0 || n > NAV_CONN_MAX) return -1;
  if (n && !mem_ok((char*)c + 0x10, (size_t)n * 12)) return -1;
  if (out) *out = c;
  return n;
}
int nav_conn_has(P nd, P other) {
  P c = 0;
  int n, i;
  if (!other) return 0;
  n = nav_conn_get(nd, &c);
  if (n <= 0) return 0;
  for (i = 0; i < n; i++)
    if (*(P*)((char*)c + 0x10 + i * 12) == other) return 1;
  return 0;
}
/* 把 nd.connections 换成 nc，并让 nc 一直有强根。
 * 先写字段（写屏障），再释放该槽位的旧句柄；旧数组即使马上被 GC 看到也不会
 * 在 ClearConnections 里变成悬空指针。nc=0 表示恢复成 null。 */
static void nav_conn_bind(P nd, P nc) {
  int idx;
  unsigned old = 0, h = 0;
  if (!nd) return;
  idx = *(int*)((char*)nd + 0x08);
  if (idx >= 0 && idx < NAV_MAXN) {
    old = g_connRoot[idx];
    if (nc && x_gchandle_new) h = x_gchandle_new(nc, 0);
  }
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(nd, (char*)nd + 0x20, nc);
  else *(P*)((char*)nd + 0x20) = nc;
  if (idx >= 0 && idx < NAV_MAXN) {
    g_connRoot[idx] = h;
    if (old && old != h && x_gchandle_free) x_gchandle_free((P)old);
  } else if (h && x_gchandle_free) {
    x_gchandle_free((P)h);
  }
}
/* add=1 连边 / add=0 断边；返回 1 表示有改动 */
int nav_conn_set(P nd, P other, int add) {
  P c = 0;
  int n, i, cnt = 0;
  P nc;
  V3 pa, pb;
  unsigned cost;
  if (!nd || !other || nd == other || !g_connCls || !x_array_new) return 0;
  n = nav_conn_get(nd, &c);
  if (n < 0) return 0;              /* 数据坏了：宁可不连，也不越界写 */
  if (add) {
    if (nav_conn_has(nd, other)) return 0;
    nav_pos(nd, &pa); nav_pos(other, &pb);
    cost = (unsigned)(sqrtf(nav_d2(&pa, &pb)) * 1000.0f + 0.5f);
    if (cost < 1u) cost = 1u;
    nc = x_array_new(g_connCls, (unsigned)(n + 1));
    if (!nc) return 0;
    if (n) memcpy((char*)nc + 0x10, (char*)c + 0x10, (size_t)n * 12);
    *(P*)((char*)nc + 0x10 + n * 12) = other;
    *(unsigned*)((char*)nc + 0x14 + n * 12) = cost;
    *(unsigned char*)((char*)nc + 0x18 + n * 12) = 0xFF;
  } else {
    if (!nav_conn_has(nd, other)) return 0;
    nc = x_array_new(g_connCls, (unsigned)(n - 1));
    if (!nc) return 0;
    for (i = 0; i < n; i++) {
      P t = *(P*)((char*)c + 0x10 + i * 12);
      if (t == other) continue;
      *(P*)((char*)nc + 0x10 + cnt * 12) = t;
      *(unsigned*)((char*)nc + 0x14 + cnt * 12) = *(unsigned*)((char*)c + 0x14 + i * 12);
      *(unsigned char*)((char*)nc + 0x18 + cnt * 12) = *(unsigned char*)((char*)c + 0x18 + i * 12);
      cnt++;
    }
  }
  nav_conn_bind(nd, nc);
  return 1;
}
static int nav_conn_clear(P nd) {
  P nc;
  if (!nd || !g_connCls || !x_array_new) return 0;
  nc = x_array_new(g_connCls, 0);
  if (!nc) return 0;
  nav_conn_bind(nd, nc);
  return 1;
}
/* 新建一个点；返回槽位下标，失败 -1。
 * 运行期**绝不增长 nodes 数组**：A* 的 PathHandler.pathNodes 只在 AstarPath.Awake
 * 里按「进图那一刻的节点数」分配（0x104477A0，之后 Scan 也不重建）。append 出来的点
 * nodeIndex 会超出 pathNodes 长度，寻路线程在 PointNode.Open → GetPathNode(idx) 里
 * 直接 IndexOutOfRangeException，A* 打 "Unhandled exception during pathfinding.
 * Terminating." 后寻路线程永久停摆 —— 人机从此拿不到 path，Bot.Update 第一行的
 * Move() 只能沿旧方向直着走（2026-11-16 的「复活后只会直走」就是这个）。
 * 所以这里复用第一个「不可走」的槽位：改坐标 + 标可走 + 清连接，nodeIndex 保持不变。 */
int nav_add_node(P g, const V3* p) {
  int i, n = nav_count(g);
  if (!g || !g_connCls || !x_array_new) return -1;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    if (!nd || nav_walk(nd)) continue;
    nav_set_walk(nd, 1);
    nav_put_pos(nd, p);
    nav_conn_clear(nd);
    return i;
  }
  /* 2026-11-19 更正：PathHandler 不是进图时一次分配——它按节点创建懒增长，
   * 786 不是上限。这里仍然只借槽位（稳妥路径）；要真·新增节点用 grow/keep 包，
   * 见 nav_apply_grow（必须在 PathProcessor.Lock(true) 窗口里建点）。
   * 这条日志 ~5 s 内只打一次：真正的反馈走屏幕中央 toast（toast_show）。 */
  {
    static unsigned lastMs;
    unsigned now = GetTickCount();
    if (!lastMs || now - lastMs > 5000) {
      lastMs = now;
      elog("naved: add refused: no free slot (graph full, %d nodes) - delete a node first, "
           "or use a grow pack (真·新增节点)", n);
    }
  }
  return -1;
}
void nav_refresh(P g) {
  if (g && g_ga) ((void (*)(P))RVA(R_PG_REBUILD))(g);
  g_visDirty = 1;
}

/* 2026-12-02 23:20 用户要求：删除"跨空边"检查。
 * 手画的落差边（一头高、一头低）中间本来就悬空，会被当成断口删掉；
 * 录制和路点编辑共用同一份数据，不做这个检查。 */

static int edge_blocked(V3 a, V3 b) {
  V3 o, d;
  float len;
  char hit[96];
  o.x = a.x; o.y = a.y + 0.9f; o.z = a.z;
  d.x = b.x - a.x; d.y = b.y - a.y + 0.9f - 0.9f; d.z = b.z - a.z;
  len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
  if (len < 0.2f) return 0;
  d.x /= len; d.y /= len; d.z /= len;
  if (((raycast_t)RVA(R_RAYCAST))(o, d, hit, len - 0.15f, 1, 0)) return 1;
  return 0;
}

/* 视线过滤删掉的边，同时从编辑清单里摘掉。
 * 不摘的话保存或下次进图会把已经过滤掉的穿墙边重新写回图里。 */
static int nav_drop_edge_edit(const V3* pa, const V3* pb) {
  int i, w = 0, dropped = 0;
  for (i = 0; i < g_nedN; i++) {
    NAVED e = g_ned[i];
    if (e.kind == EADD &&
        ((nav_d2(&e.a, pa) < 0.1225f && nav_d2(&e.b, pb) < 0.1225f) ||
         (nav_d2(&e.a, pb) < 0.1225f && nav_d2(&e.b, pa) < 0.1225f))) {
      dropped++;
      continue;
    }
    g_ned[w++] = e;
  }
  g_nedN = w;
  if (dropped) editor_dirty_nav();
  return dropped;
}

static int nav_ray_filter(P g) {
  int n = nav_count(g), i, j, removed = 0, kept = 0, dropped = 0;
  if (!g || n <= 0) return 0;
  g_rmN = 0;
  for (i = 0; i < n && g_rmN < 4096; i++) {
    P nd = nav_node(g, i), c = 0;
    int cn;
    if (!nd) continue;
    cn = nav_conn_get(nd, &c);
    if (cn <= 0) continue;
    for (j = 0; j < cn && g_rmN < 4096; j++) {
      P other = *(P*)((char*)c + 0x10 + j * 12);
      V3 pa, pb;
      if (!other) continue;
      if (*(int*)((char*)other + 0x08) < i) continue;   /* 每对只测一次 */
      nav_pos(nd, &pa); nav_pos(other, &pb);
      /* 跳链的 A->B 边不能按视线删：跳跃本来就是跨过箱子/缺口，
       * 直线被挡是常态。删了 A* 排不出相邻节点，跳链一次都不会触发。 */
      if (edge_blocked(pa, pb)) {
        if (jump_seen(&pa, &pb) || jump_seen(&pb, &pa)) { kept++; continue; }
        g_rmA[g_rmN] = nd; g_rmB[g_rmN] = other; g_rmN++;
      }
    }
  }
  for (i = 0; i < g_rmN; i++) {
    V3 pa, pb;
    if (nav_conn_set(g_rmA[i], g_rmB[i], 0)) removed++;
    nav_conn_set(g_rmB[i], g_rmA[i], 0);
    nav_pos(g_rmA[i], &pa);
    nav_pos(g_rmB[i], &pb);
    dropped += nav_drop_edge_edit(&pa, &pb);
  }
  if (kept) elog("xray: 跳链边被挡但保留 %d 条", kept);
  if (dropped) elog("xray: 穿墙边 %d 条已从清单移除（Ctrl+S 落盘，否则下次进图会再删一遍）", dropped);
  return removed;
}

/* 彻底断开一个节点（不可走 + 清连接 + 清别人的反向引用） */
void nav_kill_node(P g, P nd) {
  int i, n = nav_count(g);
  V3 p;
  nav_set_walk(nd, 0);
  nav_conn_clear(nd);
  /* 就地删掉的点也挪走：游戏取脚下最近节点不看可走性，留在原地会挡人机的路。
   * 撤销时 nav_undo 会把坐标写回来。 */
  nav_pos(nd, &p);
  p.y -= NAV_DEAD_DY;
  nav_put_pos(nd, &p);
  for (i = 0; i < n; i++) {
    P q = nav_node(g, i);
    if (q && q != nd && nav_conn_has(q, nd)) nav_conn_set(q, nd, 0);
  }
}
static void nav_edge(P g, P a, P b, int on) {
  if (a && b && a != b) {
    nav_conn_set(a, b, on);
    nav_conn_set(b, a, on);
    nav_refresh(g);
  }
}
/* 2026-12-19：新增沙漠灰205 是 0 原生点图，普通公式只剩 n0-…0000，会和飓风危城
 * 及控制台登记的 n0-…0205 冲突，导致 pack 的 grow 文件永远读不到。按本图唯一的
 * MapManager.SP_BL[0]（源 DAT GameStartPoint0 换算 60.889,16.226,-15.753，8 个点）
 * 认图，返回控制台/地图数据已登记的固定指纹。必须在 grow 交换数组前判断，grow 后
 * 保存才不会再变回 n0-…0000。 */
static int nav_is_desert205(void) {
  P mm = 0, arr;
  int n;
  float x, y, z;
  if (!g_mmInstField || !x_field_static_get_value) return 0;
  x_field_static_get_value(g_mmInstField, &mm);
  if (!mm || !mem_ok(mm, 0x18)) return 0;
  arr = *(P*)((char*)mm + 0x10);
  if (!arr || !mem_ok(arr, 0x10)) return 0;
  n = *(int*)((char*)arr + 0xC);
  if (n != 8 || !mem_ok((char*)arr + 0x10, 16)) return 0;
  x = *(float*)((char*)arr + 0x10); y = *(float*)((char*)arr + 0x14); z = *(float*)((char*)arr + 0x18);
  return x > 60.0f && x < 61.8f && y > 15.8f && y < 16.7f && z > -16.4f && z < -15.1f;
}

/* 2026-12-25：死亡隧道035（level13）同样是 0 原生点图，地图数据登记的运行期指纹是
 * n0-…0350（不是普通公式对空图算出的 n0-…0000）。native 只有 NavMeshGraph，编辑时
 * 插件现场补的 PointGraph 是 0 点；不先认图的话 nav_zero_grow_ready 会去找不存在的
 * …0000.txt，grow 草稿永远不加载，加点落到借槽位分支（0 个点可借）被拒。
 * 按 MapManager.SP_BL 的入口层出生点认图：本图 8 个潜伏者出生点 x∈[-8,8]、
 * z∈[-13,12]、y≈184.41 m，别的地图出生层没有这个高度。扫整个数组，出生点标记
 * 新增的点排在前面、或套用标记后数组被换掉，都仍能找到原生入口点。 */
static int nav_is_knife035(void) {
  P mm = 0, arr;
  int n, i;
  if (!g_mmInstField || !x_field_static_get_value) return 0;
  x_field_static_get_value(g_mmInstField, &mm);
  if (!mm || !mem_ok(mm, 0x18)) return 0;
  arr = *(P*)((char*)mm + 0x10);              /* SP_BL */
  if (!arr || !mem_ok(arr, 0x10)) return 0;
  n = *(int*)((char*)arr + 0xC);
  if (n < 1 || n > 256) return 0;
  for (i = 0; i < n; i++) {
    char* e = (char*)arr + 0x10 + i * 16;     /* 16 B：Vector3 position + 朝向 */
    float x, y, z;
    if (!mem_ok(e, 16)) break;
    x = *(float*)e; y = *(float*)(e + 4); z = *(float*)(e + 8);
    if (x > -16.0f && x < 16.0f && y > 184.0f && y < 184.8f &&
        z > -16.0f && z < 16.0f) return 1;
  }
  return 0;
}

static void nav_fp(char* out, int cap) {
  P g = navfix_point_graph();
  unsigned long long xr = 0;
  int i, n = nav_count(g);
  if (nav_is_desert205()) { snprintf(out, (size_t)cap, "n0-0000000000000205"); return; }
  if (nav_is_knife035()) { snprintf(out, (size_t)cap, "n0-0000000000000350"); return; }
  /* grow 把原生数组换出去了：指纹仍然按原数组算，否则保存一次就变成 n68-…。 */
  if (g_growSwapped && g_growArr) {
    n = g_growArrN;
    for (i = 0; i < n; i++) {
      P nd = *(P*)((char*)g_growArr + 0x10 + i * 4);
      V3 p;
      if (!nd) continue;
      nav_pos(nd, &p);
      xr ^= pt_hash(&p, 0);
    }
    sprintf(out, "n%d-%016llx", n, xr);
    (void)cap;
    return;
  }
  /* 原生点数由 nav_edit_tick 在「图稳定」那一刻记下来（g_fpBaseN），这里只截断：
   * grow 新建的点不参与指纹，否则文件名会从 n786-… 变成 n786+N-…。 */
  if (g && g_fpBaseN >= 0 && n > g_fpBaseN) n = g_fpBaseN;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    V3 p;
    if (!nd) continue;
    /* grow 会把禁用掉的原生点挪到地下，指纹要用快照里的原版坐标，否则换了值 */
    if (g_navBase && g_navBaseG == g && i < g_navBaseN) p = g_navBase[i].pos;
    else nav_pos(nd, &p);
    xr ^= pt_hash(&p, 0);
  }
  sprintf(out, "n%d-%016llx", n, xr);
  (void)cap;
}
/* 整行 token：line 以 tok 开头，后面就是行尾或空白（防止 "grown" 之类误判）。 */
static int nav_tok(const char* line, const char* tok) {
  size_t n = strlen(tok);
  return !strncmp(line, tok, n) &&
         (line[n] == 0 || line[n] == ' ' || line[n] == '\r' || line[n] == '\n');
}
/* 只看文件头：grow / blank 吗（keep 不算）。grow 走数组交换，不需要连接快照。 */
static int nav_file_is_grow(const char* path) {
  FILE* f;
  char line[128];
  int r = 0;
  if (!path || !path[0]) return 0;
  f = fopen(path, "r");
  if (!f) return 0;
  while (fgets(line, sizeof line, f)) {
    if (nav_tok(line, "grow") || nav_tok(line, "blank")) { r = 1; break; }
    if (nav_tok(line, "keep")) break;
  }
  fclose(f);
  return r;
}

/* 0 节点图（飓风危城）：只有空白地图（grow）能套——它不需要原生槽位。
 * 进图初期图可能还没扫出来，所以只在「有草稿 + 文件里有 grow/keep」时放行，
 * 其它 0 节点情况继续等下一帧。
 * 2026-11-29：编辑中（UCF_PACK）和成品（UCF_NAV_SEARCH）两档都认 —— 成品档先按指纹
 * 去 <图>\final\ 找文件，找到就把图名当包名，后面的 grow 链路照旧。 */
static int nav_zero_grow_ready(void) {
  char path[MAX_PATH], line[64];
  FILE* f;
  int grow = 0;
  if (!g_navDir[0]) return 0;
  nav_fp(g_nedFp, sizeof(g_nedFp));
  if (g_navSearch) {
    if (!g_nedPath[0]) {
      char folder[160] = {0};
      if (!nav_find_fp_file(g_packRoot, g_navSub, g_nedFp, g_nedPath, sizeof g_nedPath,
                            folder, sizeof folder)) return 0;
      /* 只补包名给 grow 链路用；g_mapDirName 留给 nav_edit_tick 的成品分支去设，
       * 那边设完会调 mk_set_path() 把 markers 路径指到 <图>\edit\ —— 这里先设了
       * 那边就会因为「图名没变」跳过，markers 不会指到这张图。 */
      /* 2026-12-26：g_nedPath 在这里就写定，nm_load_tick 的 nav_map_dir 从它反推
       * 成品目录，所以不用等安装阶段写 g_mapDirName。 */
      if (!g_packName[0]) snprintf(g_packName, sizeof g_packName, "%s", folder);
    }
    snprintf(path, sizeof path, "%s", g_nedPath);
  } else {
    if (!g_packName[0]) return 0;
    sprintf(path, "%s\\%s.txt", g_navDir, g_nedFp);
  }
  f = fopen(path, "r");
  if (!f) return 0;
  while (fgets(line, sizeof line, f)) {
    if (nav_tok(line, "grow") || nav_tok(line, "keep") || nav_tok(line, "blank")) {
      grow = 1;
      break;
    }
  }
  fclose(f);
  return grow;
}
/* 当前成品目录是否附带了可走面文件。飓风危城有 navmesh.bin，进图后由 nm_load_tick
 * 在主线程加载并扫描；点图路线必须等这套可走面就绪，才能建点面接面网和抬点。 */
static int nav_final_has_navmesh(void) {
  char dir[MAX_PATH], path[MAX_PATH + 24];
  char* slash;
  /* g_nedPath 已由 nav_zero_grow_ready 按当前图指纹找到，形如
   * <根>\<图>\final\n0-....txt。同级 final 目录里找 navmesh.bin / navmesh_auto.bin。
   * 不依赖 g_mapDirName：它要到后面的正常安装分支才写入，首拍仍为空。 */
  if (!g_nedPath[0]) return 0;
  snprintf(dir, sizeof dir, "%s", g_nedPath);
  slash = strrchr(dir, '\\');
  if (!slash) return 0;
  *slash = 0;
  snprintf(path, sizeof path, "%s\\navmesh.bin", dir);
  if (GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES) return 1;
  snprintf(path, sizeof path, "%s\\navmesh_auto.bin", dir);
  return GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES;
}
/* 返回 1 = 写成功（含「没有点图改动 → 删掉文件」），0 = 被拒 / 失败。
 * 2026-11-25 起只由 editor_save_all（Ctrl+S）和控制台 cmd=save 调用。 */
int nav_save(void) {
  FILE* f;
  int i, session = 0;
  int blank = g_nedBlank && g_packName[0];
  int keep = g_nedKeep && g_packName[0];
  if (!g_nedPath[0]) { elog("naved: save skipped (no edit file for this map)"); return 0; }
  /* 四版纪律：正式版 nav\ 只允许控制台从 ② 开发版推过来，游戏内不许直接写 ③。
   * 想边玩边改就先选一个测试包（④ packs），或去网页编辑器改 ②。 */
  if (g_navReadOnly) {
    if (!g_saveWarned) {
      g_saveWarned = 1;
      elog("naved: save blocked - this launch is read-only (UCF_NAV_READONLY)");
    }
    return 0;
  }
  /* 只统计真正会落盘的条目：会话级的贴地 / 删自加点辅助条目不算数 */
  for (i = 0; i < g_nedN; i++)
    if (g_ned[i].kind == NMOVE || g_ned[i].kind == NPOPADD) session++;
  if (g_nedN - session <= 0 && !blank && !keep && g_manualN <= 0) { DeleteFileA(g_nedPath); return 1; }
  f = fopen(g_nedPath, "w");
  if (!f) { elog("naved: save failed %s", g_nedPath); return 0; }
  fprintf(f, "# ucf-navedit v1 fp=%s\n", g_nedFp);
  if (blank) fprintf(f, "grow\n");   /* 空白地图 = grow（不再写 blank 兼容行） */
  if (keep) fprintf(f, "keep\n");    /* keep 自带 grow 语义，不写 grow */
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    /* NMOVE / NPOPADD 是会话级的撤销辅助条目，不写盘：
     * 贴地本来就没有 move 格式（文件只认坐标），删掉自己加的点则只该少一条 node add。 */
    if (e->kind == NMOVE || e->kind == NPOPADD) continue;
    if (e->kind == NADD) {
      /* 2026-12-03：蹲着走过来的路点写满 5 列，否则游戏里 Ctrl+S 一次蹲标记就没了。 */
      if (e->crouch)
        fprintf(f, "node add %.3f %.3f %.3f 1\n", e->a.x, e->a.y, e->a.z);
      else
        fprintf(f, "node add %.3f %.3f %.3f\n", e->a.x, e->a.y, e->a.z);
    }
    else if (e->kind == NDEL)
      fprintf(f, "node del %.3f %.3f %.3f\n", e->a.x, e->a.y, e->a.z);
    else if (e->kind == NMOVEP)
      fprintf(f, "node move %.3f %.3f %.3f %.3f %.3f %.3f\n",
              e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z);
    else if (e->kind == JADD) {
      /* 2026-11-25：needSpeed / accuracy / direction 不是默认值时一起写回。
       * 否则文件里调好的「0 0.5 0」只要在游戏内保存一次就退回 0 / 1.0（站着不跳）。
       * 2026-11-27：带蹲信息的跳要写满 12 列，否则游戏里保存一次蹲信息就没了。 */
      if (e->jctb >= 0)
        fprintf(f, "jump add %.3f %.3f %.3f %.3f %.3f %.3f %.2f %.2f %d %.2f %.2f %d\n",
                e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z,
                (e->jspeed >= 0.0f) ? e->jspeed : 0.0f,
                (e->jacc >= 0.0f) ? e->jacc : 0.5f, e->jdir,
                e->jct0, e->jct1, e->jctb);
      else if (e->jspeed >= 0.0f || e->jacc >= 0.0f || e->jdir != 0)
        fprintf(f, "jump add %.3f %.3f %.3f %.3f %.3f %.3f %.2f %.2f %d\n",
                e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z,
                e->jspeed, e->jacc, e->jdir);
      else
        fprintf(f, "jump add %.3f %.3f %.3f %.3f %.3f %.3f\n",
                e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z);
    }
    else {
      const char* verb = "add";
      if (e->kind == EDEL) verb = e->dir == 1 ? "delout" : (e->dir == 2 ? "delin" : "del");
      else if (e->dir == 1) verb = "out";
      else if (e->dir == 2) verb = "in";
      fprintf(f, "edge %s %.3f %.3f %.3f %.3f %.3f %.3f\n",
              verb, e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z);
    }
  }
  for (i = 0; i < g_manualN; i++) {
    fprintf(f, "nodelink add %.3f %.3f %.3f", g_manual[i].x, g_manual[i].y, g_manual[i].z);
    if (g_manualTOn[i])
      fprintf(f, " %.3f %.3f %.3f", g_manualT[i].x, g_manualT[i].y, g_manualT[i].z);
    fprintf(f, "\n");
  }
  fclose(f);
  elog("naved: saved %d edits -> %s%s%s%s%s", g_nedN - session, g_nedPath,
       blank ? " (blank base)" : "", (blank && g_nedGrow) ? " [grow]" : "",
       keep ? " [keep native]" : "",
       session ? "（本次会话的贴地/删自加点辅助条目不落盘）" : "");
  return 1;
}
/* ---- 成品路线后台预解析（2026-12-26）-----------------------------------
 * 每次进图都从磁盘 fopen/fgets/sscanf 几万行，慢盘还会放大。成品文件在进程存活
 * 期间不变：用户身份启动时由后台线程把 final\*\n*.txt 全部读好、解析成 NAVED 表。
 * 主线程按路径命中后只做 memcpy，不再在游戏加载页/进图瞬间读盘和逐个 sscanf。
 * 这是纯 C 数据，不碰任何 Unity/IL2CPP 对象；真正写寻路图仍由主线程执行。 */
typedef struct NAVPRECACHE {
  struct NAVPRECACHE* next;
  char path[MAX_PATH];
  int n, blank, grow, keep, overflow;
  NAVED* ed;
  int manualN;
  V3 manual[NLSEEN_MAX];
  V3 manualT[NLSEEN_MAX];
  unsigned char manualTOn[NLSEEN_MAX];
  char* raw;                     /* 只读文本缓存（markers.txt）；路线节点为0 */
  size_t rawLen;
} NAVPRECACHE;

static NAVPRECACHE* volatile g_preCache;
static const NAVPRECACHE* nav_precache_find(const char* path);

static void nav_precache_free(NAVPRECACHE* p) {
  if (!p) return;
  free(p->ed);
  free(p->raw);
  free(p);
}

/* 整文件读入后台内存，给主线程 markers 加载直接用现成文本。 */
static char* nav_precache_read_raw(const char* path, size_t* out_len) {
  FILE* f;
  long sz;
  size_t got;
  char* buf;
  if (out_len) *out_len = 0;
  f = fopen(path, "rb");
  if (!f) return 0;
  if (fseek(f, 0, SEEK_END) != 0) { fclose(f); return 0; }
  sz = ftell(f);
  if (sz < 0 || sz > 8 * 1024 * 1024) { fclose(f); return 0; }
  rewind(f);
  buf = (char*)malloc((size_t)sz + 1);
  if (!buf) { fclose(f); return 0; }
  got = fread(buf, 1, (size_t)sz, f);
  fclose(f);
  buf[got] = 0;
  if (out_len) *out_len = got;
  return buf;
}

/* ed_markers.c：按完整路径取后台已读好的只读文本；没有缓存或开发模式返回 NULL。 */
const char* nav_precache_raw(const char* path, size_t* out_len) {
  const NAVPRECACHE* p = nav_precache_find(path);
  if (out_len) *out_len = 0;
  if (!p || !p->raw) return 0;
  if (out_len) *out_len = p->rawLen;
  return p->raw;
}

static const NAVPRECACHE* nav_precache_find(const char* path) {
  NAVPRECACHE* p;
  if (!path || !path[0]) return 0;
  p = g_preCache;                          /* published once, never mutated afterwards */
  for (; p; p = p->next)
    if (!_stricmp(p->path, path)) return p;
  return 0;
}

/* 与 nav_edit_load 的原始 sscanf 规则逐行一致；只写传入的独立缓冲区。 */
static int nav_precache_parse(const char* path, NAVPRECACHE* o) {
  FILE* f = fopen(path, "r");
  char line[256];
  if (!f) return 0;
  o->ed = (NAVED*)calloc((size_t)NAV_ED_MAX, sizeof(NAVED));
  if (!o->ed) { fclose(f); return 0; }
  while (fgets(line, sizeof(line), f)) {
    NAVED e;
    int n = 0, ncw = 0, jdir = 0, jctb = -1;
    float x, y, z, x2, y2, z2, jspeed = -1.0f, jacc = -1.0f, cw = 0.0f;
    float tx = 0.0f, ty = 0.0f, tz = 0.0f;
    float jct0 = -1.0f, jct1 = -1.0f;
    char k1[16];
    memset(&e, 0, sizeof e);
    e.jspeed = -1.0f; e.jacc = -1.0f; e.jct0 = -1.0f; e.jct1 = -1.0f; e.jctb = -1;
    if (line[0] == '#' || line[0] == '\n') continue;
    if (nav_tok(line, "grow") || nav_tok(line, "blank")) { o->grow = 1; o->blank = 1; continue; }
    if (nav_tok(line, "keep")) { o->keep = 1; o->grow = 1; continue; }
    memset(&e, 0, sizeof(e));
    if (nav_tok(line, "node move")) {
      if (sscanf(line, "node move %f %f %f %f %f %f", &x, &y, &z, &x2, &y2, &z2) != 6) continue;
      e.kind = NMOVEP; e.a.x = x; e.a.y = y; e.a.z = z; e.b.x = x2; e.b.y = y2; e.b.z = z2;
    } else if ((ncw = sscanf(line, "node %15s %f %f %f %f", k1, &x, &y, &z, &cw)) >= 4) {
      e.kind = (k1[0] == 'a') ? NADD : NDEL; e.a.x = x; e.a.y = y; e.a.z = z;
      e.crouch = (ncw >= 5 && cw >= 0.5f) ? 1 : 0;
    } else if (sscanf(line, "edge %15s %f %f %f %f %f %f", k1, &x, &y, &z, &x2, &y2, &z2) == 7) {
      e.kind = (k1[0] == 'a' || k1[0] == 'o' || k1[0] == 'i') ? EADD : EDEL;
      e.dir = (k1[0] == 'o' || !strcmp(k1, "delout")) ? 1 : ((k1[0] == 'i' || !strcmp(k1, "delin")) ? 2 : 0);
      e.a.x = x; e.a.y = y; e.a.z = z; e.b.x = x2; e.b.y = y2; e.b.z = z2;
    } else if ((n = sscanf(line, "jump %15s %f %f %f %f %f %f %f %f %d %f %f %d", k1, &x, &y, &z, &x2, &y2, &z2, &jspeed, &jacc, &jdir, &jct0, &jct1, &jctb)) >= 7) {
      if (k1[0] != 'a') continue;
      e.kind = JADD; e.a.x = x; e.a.y = y; e.a.z = z; e.b.x = x2; e.b.y = y2; e.b.z = z2;
      e.jspeed = (n >= 8) ? jspeed : -1.0f; e.jacc = (n >= 9) ? jacc : -1.0f; e.jdir = (n >= 10) ? jdir : 0;
      e.jct0 = (n >= 11) ? jct0 : -1.0f; e.jct1 = (n >= 12) ? jct1 : -1.0f; e.jctb = (n >= 13) ? jctb : -1;
    } else if ((n = sscanf(line, "nodelink %15s %f %f %f %f %f %f", k1, &x, &y, &z, &tx, &ty, &tz)) >= 4) {
      if (k1[0] == 'a' && o->manualN < NLSEEN_MAX) {
        o->manual[o->manualN].x = x; o->manual[o->manualN].y = y; o->manual[o->manualN].z = z;
        o->manualTOn[o->manualN] = 0;
        if (n >= 7) { o->manualT[o->manualN].x = tx; o->manualT[o->manualN].y = ty; o->manualT[o->manualN].z = tz; o->manualTOn[o->manualN] = 1; }
        o->manualN++;
      }
      continue;
    } else continue;
    if (o->n < NAV_ED_MAX) o->ed[o->n++] = e; else o->overflow++;
  }
  fclose(f);
  if (o->keep) o->blank = 0;
  return 1;
}

static DWORD WINAPI nav_precache_worker(LPVOID unused) {
  unsigned long long t0 = ucf_perf_us(), ta;
  NAVPRECACHE* head = 0;
  char pat[MAX_PATH], sub[MAX_PATH], route[MAX_PATH];
  WIN32_FIND_DATAA fd, fr;
  HANDLE h, hr;
  int files = 0, edits = 0;
  const char* subname;
  (void)unused;
  if (!g_packRoot[0] || !g_navSearch || !ucf_user_mode()) return 0;
  subname = g_navSub[0] ? g_navSub : "final";
  if (_stricmp(subname, "final") != 0) return 0;
  snprintf(pat, sizeof pat, "%s\\*", g_packRoot);
  h = FindFirstFileA(pat, &fd);
  if (h == INVALID_HANDLE_VALUE) return 0;
  do {
    if (!(fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) continue;
    if (fd.cFileName[0] == '.') continue;
    snprintf(sub, sizeof sub, "%s\\%s\\%s", g_packRoot, fd.cFileName, subname);
    snprintf(pat, sizeof pat, "%s\\n*.txt", sub);
    hr = FindFirstFileA(pat, &fr);
    if (hr == INVALID_HANDLE_VALUE) continue;
    do {
      NAVPRECACHE* p;
      if (fr.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
      snprintf(route, sizeof route, "%s\\%s", sub, fr.cFileName);
      p = (NAVPRECACHE*)calloc(1, sizeof(NAVPRECACHE));
      if (!p) continue;
      snprintf(p->path, sizeof p->path, "%s", route);
      ta = ucf_perf_us();
      if (nav_precache_parse(route, p)) {
        p->next = head;
        head = p;
        files++;
        edits += p->n;
        if (ucf_perf_enabled())
          ucf_perf_log("precache.ready file=%s edits=%d ms=%.3f", route, p->n, (double)(ucf_perf_us() - ta) / 1000.0);
      } else nav_precache_free(p);
    } while (FindNextFileA(hr, &fr));
    FindClose(hr);
    /* markers 的 GameObject/组件创建必须在主线程，但文件内容可以提前整读；
     * 主线程 load_file 命中后不再 fopen/fgets，直接从内存逐行解析。 */
    {
      size_t rawLen = 0;
      char* raw;
      snprintf(route, sizeof route, "%s\\markers.txt", sub);
      raw = nav_precache_read_raw(route, &rawLen);
      if (raw) {
        NAVPRECACHE* mp = (NAVPRECACHE*)calloc(1, sizeof(NAVPRECACHE));
        if (mp) {
          snprintf(mp->path, sizeof mp->path, "%s", route);
          mp->raw = raw;
          mp->rawLen = rawLen;
          mp->next = head;
          head = mp;
          if (ucf_perf_enabled()) ucf_perf_log("precache.raw file=%s bytes=%zu", route, rawLen);
        } else free(raw);
      }
    }
  } while (FindNextFileA(h, &fd));
  FindClose(h);
  InterlockedExchangePointer((PVOID volatile*)&g_preCache, (PVOID)head);
  if (ucf_perf_enabled())
    ucf_perf_log("precache.done files=%d edits=%d total_ms=%.3f", files, edits, (double)(ucf_perf_us() - t0) / 1000.0);
  return 0;
}

void nav_precache_start(void) {
  if (!g_packRoot[0] || !g_navSearch || !ucf_user_mode()) return;
  if (_stricmp(g_navSub[0] ? g_navSub : "final", "final") != 0) return;
  if (ucf_perf_enabled()) ucf_perf_log("precache.start root=%s sub=%s", g_packRoot, g_navSub);
  CreateThread(0, 0, nav_precache_worker, 0, 0, 0);
}

static void nav_edit_load(const char* path) {
  const NAVPRECACHE* pre = nav_precache_find(path);
  FILE* f;
  char line[256];
  int overflow = 0;
  g_redoN = 0;
  g_cjN = 0;                 /* 换图 / 重载清单：节点指针全变了，蹲跳表作废重登记 */
  g_jpN = 0;                 /* 跳链端点表同理 */
  g_nlSeenN = 0;             /* 手动接面网：换清单要重新建 */
  if (pre) {
    /* 后台已经解析好：只把现成记录拷进原有工作区，随后仍走同一套套用/撤销逻辑。 */
    g_nedN = pre->n;
    if (g_nedN > NAV_ED_MAX) g_nedN = NAV_ED_MAX;
    if (g_nedN > 0) memcpy(g_ned, pre->ed, (size_t)g_nedN * sizeof(NAVED));
    g_nedBlank = pre->blank;
    g_nedGrow = pre->grow;
    g_nedKeep = pre->keep;
    g_manualN = pre->manualN;
    if (g_manualN > NLSEEN_MAX) g_manualN = NLSEEN_MAX;
    if (g_manualN > 0) {
      memcpy(g_manual, pre->manual, (size_t)g_manualN * sizeof(V3));
      memcpy(g_manualT, pre->manualT, (size_t)g_manualN * sizeof(V3));
      memcpy(g_manualTOn, pre->manualTOn, (size_t)g_manualN);
    }
    if (ucf_perf_enabled()) ucf_perf_log("precache.hit edits=%d path=%s", g_nedN, path);
    elog("naved: loaded %d edits from %s%s%s%s", g_nedN, path,
         g_nedBlank ? " (blank base)" : "", g_nedKeep ? " [keep native]" : "", " [preloaded]");
    if (pre->overflow)
      elog("naved: WARNING 编辑清单超出容量 %d，后 %d 条没有载入（导出包与插件上限需同步）",
           NAV_ED_MAX, pre->overflow);
    return;
  }
  g_nedN = 0;
  g_manualN = 0;
  g_nedBlank = 0;
  g_nedGrow = 0;
  g_nedKeep = 0;
  if (ucf_perf_enabled()) ucf_perf_log("precache.miss path=%s", path);
  f = fopen(path, "r");
  if (!f) return;
  while (fgets(line, sizeof(line), f)) {
    NAVED e;
    int n = 0, ncw = 0, jdir = 0, jctb = -1;
    float x, y, z, x2, y2, z2, jspeed = -1.0f, jacc = -1.0f, cw = 0.0f;
    float tx = 0.0f, ty = 0.0f, tz = 0.0f;
    float jct0 = -1.0f, jct1 = -1.0f;
    char k1[16];
    memset(&e, 0, sizeof e);
    e.jspeed = -1.0f;
    e.jacc = -1.0f;
    e.jct0 = -1.0f;
    e.jct1 = -1.0f;
    e.jctb = -1;
    if (line[0] == '#' || line[0] == '\n') continue;
    /* 空白地图（grow）：原生点全禁 + AddNode 新建，文件里的 node add / edge add
     * 就是进图后的全部路线。旧的 blank 写法等价于 grow（借槽位那套已经删掉了），
     * 照旧认，老包和网页编辑器写的文件不用改。只有测试包才允许替换底图。 */
    if (nav_tok(line, "grow") || nav_tok(line, "blank")) {
      g_nedGrow = 1;
      g_nedBlank = 1;
      continue;
    }
    /* keep：原版底图 + 增量——原生点默认保留；node add 新建，node del 删原生点，
     * node move 挪原生点（2026-12-05 起删 / 改也落盘）。 */
    if (nav_tok(line, "keep")) {
      g_nedKeep = 1;
      g_nedGrow = 1;
      continue;
    }
    memset(&e, 0, sizeof(e));
    /* node move：把一个路点从原坐标 a 挪到新坐标 b（2026-12-05）。
     * keep 包靠它把「移动点位」的改动落盘；增量 / 成品也认。 */
    if (nav_tok(line, "node move")) {
      if (sscanf(line, "node move %f %f %f %f %f %f",
                 &x, &y, &z, &x2, &y2, &z2) != 6) continue;
      e.kind = NMOVEP;
      e.a.x = x; e.a.y = y; e.a.z = z;
      e.b.x = x2; e.b.y = y2; e.b.z = z2;
    } else if ((ncw = sscanf(line, "node %15s %f %f %f %f", k1, &x, &y, &z, &cw)) >= 4) {
      e.kind = (k1[0] == 'a') ? NADD : NDEL;
      e.a.x = x; e.a.y = y; e.a.z = z;
      /* 2026-12-03：第 5 列 = 蹲走（1 = 这个点是蹲着走过来的）。老文件没有第 5 列 = 普通点。 */
      e.crouch = (ncw >= 5 && cw >= 0.5f) ? 1 : 0;
    } else if (sscanf(line, "edge %15s %f %f %f %f %f %f", k1, &x, &y, &z, &x2, &y2, &z2) == 7) {
      e.kind = (k1[0] == 'a' || k1[0] == 'o' || k1[0] == 'i') ? EADD : EDEL;
      e.dir = (k1[0] == 'o' || !strcmp(k1, "delout")) ? 1 :
              ((k1[0] == 'i' || !strcmp(k1, "delin")) ? 2 : 0);
      e.a.x = x; e.a.y = y; e.a.z = z;
      e.b.x = x2; e.b.y = y2; e.b.z = z2;
    } else if ((n = sscanf(line, "jump %15s %f %f %f %f %f %f %f %f %d %f %f %d",
                            k1, &x, &y, &z, &x2, &y2, &z2,
                            &jspeed, &jacc, &jdir, &jct0, &jct1, &jctb)) >= 7) {
      /* 跳跃链接：起点 A（人机跑到这里起跳）-> 落点 B（踩箱子 / 上层平台）。
       * 可选三个参数（2026-11-25 为对照实验加的，不写就是老行为）：
       *   needSpeed  accuracy  direction(0=沿A->B / 1=正上 / 2=前上)
       * 只在点铺好之后建，见 nav_apply_jumps。 */
      if (k1[0] != 'a') continue;
      e.kind = JADD;
      e.a.x = x; e.a.y = y; e.a.z = z;
      e.b.x = x2; e.b.y = y2; e.b.z = z2;
      e.jspeed = (n >= 8) ? jspeed : -1.0f;
      e.jacc   = (n >= 9) ? jacc   : -1.0f;
      e.jdir   = (n >= 10) ? jdir  : 0;
      /* 2026-11-27：第 11~13 列是蹲（老文件没有 = 未知，-1） */
      e.jct0 = (n >= 11) ? jct0 : -1.0f;
      e.jct1 = (n >= 12) ? jct1 : -1.0f;
      e.jctb = (n >= 13) ? jctb : -1;
    } else if ((n = sscanf(line, "nodelink %15s %f %f %f %f %f %f",
                           k1, &x, &y, &z, &tx, &ty, &tz)) >= 4) {
      /* nodelink add <点> [<目标面网点>]：老文件只有前 4 个数，按“最近”处理 */
      if (k1[0] == 'a' && g_manualN < NLSEEN_MAX) {
        g_manual[g_manualN].x = x;
        g_manual[g_manualN].y = y;
        g_manual[g_manualN].z = z;
        g_manualTOn[g_manualN] = 0;
        if (n >= 7) {
          g_manualT[g_manualN].x = tx;
          g_manualT[g_manualN].y = ty;
          g_manualT[g_manualN].z = tz;
          g_manualTOn[g_manualN] = 1;
        }
        g_manualN++;
      }
      continue;
    } else {
      continue;
    }
    if (g_nedN < NAV_ED_MAX) g_ned[g_nedN++] = e;
    else overflow++;
  }
  fclose(f);
  if (g_nedKeep) g_nedBlank = 0;   /* keep 与 blank 互斥：残留的 blank/grow 行不能把它降级 */
  elog("naved: loaded %d edits from %s%s%s", g_nedN, path,
       g_nedBlank ? " (blank base)" : "", g_nedKeep ? " [keep native]" : "");
  if (overflow)
    elog("naved: WARNING 编辑清单超出容量 %d，后 %d 条没有载入（导出包与插件上限需同步）",
         NAV_ED_MAX, overflow);
}
/* 按 dir 只改一个方向（0 双向 / 1 A->B / 2 B->A）。
 * 返回值：有没有真的改到连接。 */
int nav_conn_apply(P g, const NAVED* e, int on) {
  int ia, ib, ch = 0;
  if (!g || !e) return 0;
  ia = nav_find(g, &e->a, 0.35f);
  ib = nav_find(g, &e->b, 0.35f);
  if (ia < 0 || ib < 0) return 0;
  if (e->dir == 1) {
    ch = nav_conn_set(nav_node(g, ia), nav_node(g, ib), on);
  } else if (e->dir == 2) {
    ch = nav_conn_set(nav_node(g, ib), nav_node(g, ia), on);
  } else {
    ch |= nav_conn_set(nav_node(g, ia), nav_node(g, ib), on);
    ch |= nav_conn_set(nav_node(g, ib), nav_node(g, ia), on);
  }
  return ch;
}
/* 只处理 edge 条目；返回真正改变的条数。
 * refresh=1 时照旧走 PointGraph.Rebuild（原生图 / 增量包）；
 * grow 传 0：Rebuild 会按距离重新连出一堆自动边，盖掉刚套的录制边。 */
static int nav_apply_edges_ex(P g, int refresh) {
  int i, ok = 0, bad = 0;
  unsigned long long et0 = ucf_perf_us(), et1 = et0;
  int seen = 0;
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    if (e->kind != EADD && e->kind != EDEL) continue;
    seen++;
    if (ucf_perf_enabled() && (seen % 512) == 0) {
      et1 = ucf_perf_us();
      ucf_perf_log("edges.progress seen=%d ok=%d bad=%d at_edit=%d ms=%.3f", seen, ok, bad, i, (double)(et1 - et0) / 1000.0);
    }
    if (nav_conn_apply(g, e, e->kind == EADD)) { ok++; continue; }
    /* 2026-12-04：以前只打总数，看不出是哪一条没落上。现在逐条打，
     * 并把两端各自解析到的节点号打出来：-1 = 这个坐标在图上找不到点。
     * 另一种「没生效」是连接本来就在（重套包时的重复行），节点号会 >= 0。 */
    {
      int ia = nav_find(g, &e->a, 0.35f), ib = nav_find(g, &e->b, 0.35f);
      if (bad < 12) {
        /* 两种「没生效」要分清：端点找不到点（真断） vs 这一对已经连过（重复行）。
         * 文件里 edge add 一次就写双向，所以反向那行必然是重复行，不是断口。 */
        if (ia >= 0 && ib >= 0)
          elog("naved: edge %s 是重复行（idx%d<->idx%d 已经连过，双向一次就写好）",
               e->kind == EADD ? "add" : "del", ia, ib);
        else
          elog("naved: edge %s 真的没落上：A=(%.3f %.3f %.3f)->idx%d B=(%.3f %.3f %.3f)->idx%d"
               "（idx=-1 = 这个坐标在图上找不到点）",
               e->kind == EADD ? "add" : "del",
               e->a.x, e->a.y, e->a.z, ia, e->b.x, e->b.y, e->b.z, ib);
      }
    }
    bad++;
  }
  if (bad) elog("naved: %d 条 edge 行没产生新连接（上面逐条写了是重复行还是真没落上）", bad);
  if (ok && refresh) nav_refresh(g);
  if (ucf_perf_enabled() && seen) {
    et1 = ucf_perf_us();
    ucf_perf_log("edges.scan done seen=%d ok=%d bad=%d ms=%.3f refresh=%d", seen, ok, bad, (double)(et1 - et0) / 1000.0, refresh);
  }
  return ok;
}
int nav_apply_edges(P g) { return nav_apply_edges_ex(g, g_nedGrow ? 0 : 1); }

/* ---- 成品 grow 地图的批量连边（2026-12-26）------------------------------
 * 旧路径逐条调用 nav_conn_set：每条边两端都用 nav_find 线性扫全图，
 * 每加一条又分配一个新的托管 Connection[] 并换根。沙漠灰实测 6172 行耗 284 ms。
 * 新节点的毫米坐标和路线文件里的 node add 对齐：先建开放寻址表直接定位端点
 * （个别坐标不匹配的边仍退回 nav_find，保持原来的 ±0.35 m 语义），
 * 在原生堆上按节点汇总有向边，最后给每个节点只分配/挂接一次连接数组。
 * 只用于刚由 AddNode 新建出全部节点的纯 grow 初始安装；其它图照旧。 */
typedef struct { int* to; unsigned* cost; int n, cap; } NAVBATCHADJ;

static unsigned nav_mm_mix(int x, int y, int z) {
  unsigned h = 2166136261u;
  h = (h ^ (unsigned)x) * 16777619u;
  h = (h ^ (unsigned)y) * 16777619u;
  h = (h ^ (unsigned)z) * 16777619u;
  h ^= h >> 16;
  return h;
}

static int nav_batch_add(NAVBATCHADJ* a, int to, unsigned cost) {
  int i, nc;
  int* nt;
  unsigned* nw;
  for (i = 0; i < a->n; i++) if (a->to[i] == to) return 0;
  if (a->n >= a->cap) {
    nc = a->cap ? a->cap * 2 : 4;
    nt = (int*)realloc(a->to, (size_t)nc * sizeof(int));
    if (!nt) return 0;
    a->to = nt;
    nw = (unsigned*)realloc(a->cost, (size_t)nc * sizeof(unsigned));
    if (!nw) return 0;
    a->cost = nw;
    a->cap = nc;
  }
  a->to[a->n] = to;
  a->cost[a->n] = cost;
  a->n++;
  return 1;
}

static int nav_batch_del(NAVBATCHADJ* a, int to) {
  int i;
  for (i = 0; i < a->n; i++) {
    if (a->to[i] != to) continue;
    if (i + 1 < a->n) {
      memmove(a->to + i, a->to + i + 1, (size_t)(a->n - i - 1) * sizeof(int));
      memmove(a->cost + i, a->cost + i + 1, (size_t)(a->n - i - 1) * sizeof(unsigned));
    }
    a->n--;
    return 1;
  }
  return 0;
}

static int nav_apply_edges_grow_batch(P g, int n) {
  unsigned long long bt0 = ucf_perf_us(), bt_plan = 0, bt_install = 0;
  int* slots = 0; int* kx = 0; int* ky = 0; int* kz = 0; unsigned char* live = 0;
  NAVBATCHADJ* adj = 0;
  int cap = 1, mask, i, j, ok = 0, bad = 0, seen = 0, dirs = 0, installed = 0, failed = 0;
  if (!g || n <= 0 || !g_connCls || !x_array_new) return -1;
  while (cap < n * 2) cap <<= 1;
  if (cap > 131072) return -1;
  mask = cap - 1;
  slots = (int*)calloc((size_t)cap, sizeof(int));
  kx = (int*)calloc((size_t)n, sizeof(int));
  ky = (int*)calloc((size_t)n, sizeof(int));
  kz = (int*)calloc((size_t)n, sizeof(int));
  live = (unsigned char*)calloc((size_t)n, 1);
  adj = (NAVBATCHADJ*)calloc((size_t)n, sizeof(NAVBATCHADJ));
  if (!slots || !kx || !ky || !kz || !live || !adj) goto fail_setup;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    unsigned h;
    if (!nd) continue;
    kx[i] = *(int*)((char*)nd + 0x14);
    ky[i] = *(int*)((char*)nd + 0x18);
    kz[i] = *(int*)((char*)nd + 0x1C);
    if (!nav_walk(nd)) continue;
    live[i] = 1;
    h = nav_mm_mix(kx[i], ky[i], kz[i]) & (unsigned)mask;
    while (slots[h]) {
      int q = slots[h] - 1;
      if (kx[q] == kx[i] && ky[q] == ky[i] && kz[q] == kz[i]) break; /* keep lowest index */
      h = (h + 1) & (unsigned)mask;
    }
    if (!slots[h]) slots[h] = i + 1;
  }
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int ia, ib, changed = 0;
    unsigned cost;
    float dx, dy, dz;
    if (e->kind != EADD && e->kind != EDEL) continue;
    seen++;
    {
      int key[2][3]; int k, t;
      const V3* pts[2] = { &e->a, &e->b };
      int ids[2] = { -1, -1 };
      for (k = 0; k < 2; k++) {
        key[k][0] = (int)lroundf(pts[k]->x * 1000.0f);
        key[k][1] = (int)lroundf(pts[k]->y * 1000.0f);
        key[k][2] = (int)lroundf(pts[k]->z * 1000.0f);
        t = (int)(nav_mm_mix(key[k][0], key[k][1], key[k][2]) & (unsigned)mask);
        for (;;) {
          int q = slots[t];
          if (!q) break;
          q--;
          if (live[q] && kx[q] == key[k][0] && ky[q] == key[k][1] && kz[q] == key[k][2]) { ids[k] = q; break; }
          t = (t + 1) & mask;
        }
        if (ids[k] < 0) ids[k] = nav_find(g, pts[k], 0.35f);
      }
      ia = ids[0]; ib = ids[1];
    }
    if (ia < 0 || ib < 0 || ia == ib) {
      if (bad < 12)
        elog("naved: edge %s 真的没落上：A=(%.3f %.3f %.3f)->idx%d B=(%.3f %.3f %.3f)->idx%d（批量索引）",
             e->kind == EADD ? "add" : "del", e->a.x, e->a.y, e->a.z, ia, e->b.x, e->b.y, e->b.z, ib);
      bad++;
      continue;
    }
    dx = (float)(kx[ib] - kx[ia]) * 0.001f;
    dy = (float)(ky[ib] - ky[ia]) * 0.001f;
    dz = (float)(kz[ib] - kz[ia]) * 0.001f;
    cost = (unsigned)(sqrtf(dx * dx + dy * dy + dz * dz) * 1000.0f + 0.5f);
    if (cost < 1u) cost = 1u;
    if (e->kind == EADD) {
      if (e->dir == 0 || e->dir == 1) changed |= nav_batch_add(&adj[ia], ib, cost);
      if (e->dir == 0 || e->dir == 2) changed |= nav_batch_add(&adj[ib], ia, cost);
    } else {
      if (e->dir == 0 || e->dir == 1) changed |= nav_batch_del(&adj[ia], ib);
      if (e->dir == 0 || e->dir == 2) changed |= nav_batch_del(&adj[ib], ia);
    }
    if (changed) ok++;
    else {
      if (bad < 12)
        elog("naved: edge %s 是重复行（idx%d<->idx%d 已经连过/已不存在，批量索引）",
             e->kind == EADD ? "add" : "del", ia, ib);
      bad++;
    }
    if (ucf_perf_enabled() && (seen % 1024) == 0) {
      bt_plan = ucf_perf_us();
      ucf_perf_log("edges.batch.progress seen=%d ok=%d bad=%d ms=%.3f", seen, ok, bad, (double)(bt_plan - bt0) / 1000.0);
    }
  }
  bt_plan = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("edges.batch.plan ms=%.3f seen=%d ok=%d bad=%d", (double)(bt_plan - bt0) / 1000.0, seen, ok, bad);
  for (i = 0; i < n; i++) {
    P nd, nc;
    char* dst;
    if (!adj[i].n) continue;                 /* cleared earlier: already owns an empty Connection[] */
    nd = nav_node(g, i);
    if (!nd) { failed += adj[i].n; continue; }
    nc = x_array_new(g_connCls, (unsigned)adj[i].n);
    if (!nc || *(int*)((char*)nc + 0x0C) != adj[i].n) { failed += adj[i].n; continue; }
    dst = (char*)nc + 0x10;
    for (j = 0; j < adj[i].n; j++) {
      P other = nav_node(g, adj[i].to[j]);
      if (!other) { failed++; continue; }
      *(P*)(dst + j * 12) = other;
      *(unsigned*)(dst + j * 12 + 4) = adj[i].cost[j];
      *(unsigned char*)(dst + j * 12 + 8) = 0xFF;
      dirs++;
    }
    nav_conn_bind(nd, nc);
    installed++;
  }
  bt_install = ucf_perf_us();
  if (bad) elog("naved: %d 条 edge 行没产生新连接（批量安装，同上逐条说明）", bad);
  if (failed) elog("naved: batch install incomplete: %d directed entries failed", failed);
  if (ucf_perf_enabled()) {
    ucf_perf_log("edges.batch.install ms=%.3f nodes=%d directed=%d failed=%d", (double)(bt_install - bt_plan) / 1000.0, installed, dirs, failed);
    ucf_perf_log("edges.batch.done total_ms=%.3f seen=%d ok=%d bad=%d directed=%d", (double)(bt_install - bt0) / 1000.0, seen, ok, bad, dirs);
  }
  for (i = 0; i < n; i++) { free(adj[i].to); free(adj[i].cost); }
  free(adj); free(slots); free(kx); free(ky); free(kz); free(live);
  return failed ? 0 : ok;
fail_setup:
  if (adj) for (i = 0; i < n; i++) { free(adj[i].to); free(adj[i].cost); }
  free(adj); free(slots); free(kx); free(ky); free(kz); free(live);
  return -1;
}



/* ---- 原生底图快照 / 还原 ------------------------------------------------
 * 控制台在游戏运行中切包时，先把图还原成进图时的样子，再套新包。
 * 连接只记 (nodeIndex,cost,shape)，不记 PointNode 指针：场景重建后点对象会换新，
 * 按 index 还原才不会把旧内存写进新图。 */
static void nav_base_free(void) {
  int i;
  if (g_navBase) {
    for (i = 0; i < g_navBaseN; i++) free(g_navBase[i].conn);
    free(g_navBase);
  }
  g_navBase = 0;
  g_navBaseN = 0;
  g_navBaseG = 0;
  g_navBaseFp[0] = 0;
}

/* 第一次改动之前调用；同一张图只拍一次。 */
static void nav_base_take(P g) {
  char fp[48];
  int i, n;
  if (!g) return;
  n = nav_count(g);
  if (n < 0 || n > NAV_MAXN) return;
  nav_fp(fp, sizeof fp);
  /* 快照只收原生点：grow 新建出来的点不属于「底图」，不能写进快照，
   * 否则切包/回正式版时会把它们当成原生点复活。0 点图也拍一份空快照，
   * 这样「回正式版」能把 grow 出来的点全部收回。 */
  if (g_fpBaseN >= 0 && n > g_fpBaseN) n = g_fpBaseN;
  if (g_navBase && g_navBaseG == g && g_navBaseN == n && !strcmp(g_navBaseFp, fp)) return;
  nav_base_free();
  g_navBase = (NAVBASENODE*)calloc((size_t)(n > 0 ? n : 1), sizeof(NAVBASENODE));
  if (!g_navBase) { elog("naved: base snapshot alloc failed (%d nodes)", n); return; }
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i), c = 0;
    NAVBASENODE* s = &g_navBase[i];
    int cn, j;
    if (!nd) { s->cn = -1; continue; }
    s->walk = (unsigned char)(nav_walk(nd) ? 1 : 0);
    nav_pos(nd, &s->pos);
    cn = nav_conn_get(nd, &c);
    if (cn < 0) { s->cn = -1; continue; }
    s->cn = cn;
    if (!cn) continue;
    s->conn = (unsigned char*)malloc((size_t)cn * 12);
    if (!s->conn) { s->cn = 0; continue; }   /* 没内存就按空连接还原，宁可少边不越界 */
    for (j = 0; j < cn; j++) {
      P o = *(P*)((char*)c + 0x10 + j * 12);
      int idx = -1;
      unsigned cost = *(unsigned*)((char*)c + 0x14 + j * 12);
      unsigned char shape = *(unsigned char*)((char*)c + 0x18 + j * 12);
      if (o && mem_ok(o, 0x28)) idx = *(int*)((char*)o + 0x08);
      memcpy(s->conn + j * 12, &idx, 4);
      memcpy(s->conn + j * 12 + 4, &cost, 4);
      s->conn[j * 12 + 8] = shape;
    }
  }
  g_navBaseN = n;
  g_navBaseG = g;
  strcpy(g_navBaseFp, fp);
  /* 2026-12-26：这里曾为一行健康统计调用 nav_conn_stats：对 786 个原生点做
   * O(n²) 两两配对，每对又经 mem_ok 反复 VirtualQuery。运输船用户进图实测
   * 单是这份只写日志的统计就让游戏主线程卡了 13.49 秒（ucf_perf.log）。
   * 快照本体只线性复制每点的连接；运行时不再计算任何健康统计。 */
  elog("naved: base snapshot taken (%d nodes)", n);
}

/* 还原成快照（原生底图）。返回 1 = 已还原。 */
int nav_base_restore(P g) {
  int i, n, lockId = 0;
  P pp;
  if (!g) return 0;
  /* grow 用数组交换套的：换回原数组就完事。原生连接表从来没动过，
   * 不需要逐点还原，也不会出现“写回半张连接表”的问题。 */
  if (g_growSwapped) {
    P pp = nav_pp();
    int lockId = 0;
    if (pp) lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
    nav_grow_unswap(g);
    if (pp) ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
    return 1;
  }
  n = nav_count(g);
  /* grow 之后 n > 快照点数：快照仍是前 g_navBaseN 个节点的原生状态，
   * 超出部分（我们自己新建的）在下面统一标死。 */
  if (!g_navBase || g_navBaseG != g || n < g_navBaseN) return 0;
  if (!g_connCls || !x_array_new) {
    elog("naved: restore skipped (connection class unavailable)");
    return 0;
  }
  /* 2026-12-05：还原会重写 786 个连接表并重建查找树。以前这段没锁，寻路线程
   * 可能正读着旧表 / 树建到一半，实测还原后 15 只人机 GetNearest 全 -1。
   * 和 grow 加点一样，整段放进 PathProcessor.Lock。 */
  pp = nav_pp();
  if (pp) lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
  for (i = 0; i < g_navBaseN; i++) {
    P nd = nav_node(g, i);
    NAVBASENODE* s = &g_navBase[i];
    if (!nd) continue;
    nav_set_walk(nd, s->walk ? 1 : 0);
    nav_put_pos(nd, &s->pos);
    if (s->cn < 0) { nav_conn_bind(nd, 0); continue; }
    if (s->cn == 0) {
      P nc0 = x_array_new(g_connCls, 0);
      if (nc0) nav_conn_bind(nd, nc0);
      continue;
    }
    {
      int j, v = 0;
      P nc;
      for (j = 0; j < s->cn; j++) {
        int idx;
        memcpy(&idx, s->conn + j * 12, 4);
        if (idx >= 0 && idx < n && nav_node(g, idx)) v++;
      }
      nc = x_array_new(g_connCls, (unsigned)v);
      if (!nc) continue;
      v = 0;
      for (j = 0; j < s->cn; j++) {
        int idx;
        P o;
        memcpy(&idx, s->conn + j * 12, 4);
        o = (idx >= 0 && idx < n) ? nav_node(g, idx) : 0;
        if (!o) continue;
        *(P*)((char*)nc + 0x10 + v * 12) = o;
        memcpy((char*)nc + 0x14 + v * 12, s->conn + j * 12 + 4, 4);
        *(unsigned char*)((char*)nc + 0x18 + v * 12) = s->conn[j * 12 + 8];
        v++;
      }
      nav_conn_bind(nd, nc);
    }
  }
  /* grow / keep 加出来的点不在快照里：标死 + 断边 + 挪到地下。
   * 只标死不够：GetNearest 不看可走性，留在原地会一直抢人机起点；
   * 画面上也会留一片红点（2026-12-05 运输船重套后 60 个死点浮在原地）。 */
  for (i = g_navBaseN; i < n; i++) {
    P ex = nav_node(g, i);
    V3 p;
    if (!ex) continue;
    nav_set_walk(ex, 0);
    nav_conn_clear(ex);
    nav_pos(ex, &p);
    p.y -= NAV_DEAD_DY;
    nav_put_pos(ex, &p);
  }
  g_navDeadN = 0;
  nav_refresh(g);
  if (pp) ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
  elog("naved: base restored (%d native nodes%s)",
       g_navBaseN, (n > g_navBaseN) ? ", extra grow nodes disabled" : "");
  return 1;
}

/* 撤销「删点」用：只把这一个点的原始连接从底图快照搬回来，别的点不动。
 * 删点时 nav_kill_node 会清掉自己的连接表 + 摘掉别人的反向引用，只把 walk/坐标
 * 写回来是不够的（点回来了、线全没了）。搬完再由 nav_apply_edges 把清单里剩下的
 * EADD/EDEL 重新校正一遍（用户加的边 / 断的边就不会被底图覆盖）。
 * 返回 0 = 没有可用快照（grow 之后图换了、或者根本没拍过）。 */
int nav_base_restore_conns(P g, int idx) {
  int i, j, n, v = 0;
  NAVBASENODE* s;
  P nd, nc;
  if (!g || !g_navBase || g_navBaseG != g) return 0;
  n = nav_count(g);
  if (idx < 0 || idx >= g_navBaseN || idx >= n) return 0;
  if (!g_connCls || !x_array_new) return 0;
  nd = nav_node(g, idx);
  if (!nd) return 0;
  s = &g_navBase[idx];
  if (s->cn < 0) return 0;
  for (j = 0; j < s->cn; j++) {
    int k;
    memcpy(&k, s->conn + j * 12, 4);
    if (k >= 0 && k < n && k != idx && nav_node(g, k)) v++;
  }
  nc = x_array_new(g_connCls, (unsigned)v);
  if (!nc) return 0;
  v = 0;
  for (j = 0; j < s->cn; j++) {
    int k;
    P o;
    memcpy(&k, s->conn + j * 12, 4);
    o = (k >= 0 && k < n && k != idx) ? nav_node(g, k) : 0;
    if (!o) continue;
    *(P*)((char*)nc + 0x10 + v * 12) = o;
    memcpy((char*)nc + 0x14 + v * 12, s->conn + j * 12 + 4, 4);
    *(unsigned char*)((char*)nc + 0x18 + v * 12) = s->conn[j * 12 + 8];
    v++;
  }
  nav_conn_bind(nd, nc);
  /* 别人的反向引用：底图里有 idx 的，把那条补回来 */
  for (i = 0; i < g_navBaseN && i < n; i++) {
    NAVBASENODE* t = &g_navBase[i];
    P o = nav_node(g, i);
    if (!o || o == nd || t->cn <= 0) continue;
    for (j = 0; j < t->cn; j++) {
      int k;
      memcpy(&k, t->conn + j * 12, 4);
      if (k == idx) { nav_conn_set(o, nd, 1); break; }
    }
  }
  return 1;
}

static int nav_is_dead(P nd) {
  int idx;
  if (!nd) return 0;
  idx = *(int*)((char*)nd + 0x08);
  if (idx < 0 || idx >= g_navDeadN) return 0;   /* 不认识的槽位：当作活的 */
  return g_navDead[idx];
}
/* 只保留「目标点在本次套用后仍然可走」的连接（不动 nodeIndex、不动 nodes 数组） */
static int nav_conn_filter_dead(P nd) {
  P c = 0;
  int n, i, cnt = 0;
  P nc;
  if (!g_connCls || !x_array_new) return 0;
  n = nav_conn_get(nd, &c);
  if (n < 0) { nav_conn_clear(nd); return 1; }      /* 坏表：清空，别再往下用 */
  if (n == 0) return 0;
  for (i = 0; i < n; i++) {
    P o = *(P*)((char*)c + 0x10 + i * 12);
    if (o && mem_ok(o, 0x28) && !nav_is_dead(o)) cnt++;
  }
  if (cnt == n) return 0;                           /* 没有死边：不重新分配 */
  nc = x_array_new(g_connCls, (unsigned)cnt);
  if (!nc) return 0;
  cnt = 0;
  for (i = 0; i < n; i++) {
    P o = *(P*)((char*)c + 0x10 + i * 12);
    if (!o || !mem_ok(o, 0x28) || nav_is_dead(o)) continue;
    *(P*)((char*)nc + 0x10 + cnt * 12) = o;
    *(unsigned*)((char*)nc + 0x14 + cnt * 12) = *(unsigned*)((char*)c + 0x14 + i * 12);
    *(unsigned char*)((char*)nc + 0x18 + cnt * 12) = *(unsigned char*)((char*)c + 0x18 + i * 12);
    cnt++;
  }
  nav_conn_bind(nd, nc);
  return 1;
}
/* 把一个被删掉的槽位借出来当新点用（nodeIndex 保持原值，nodes 数组不动） */
static int nav_revive_slot(P g, const V3* p) {
  int i, n = g_navDeadN;
  for (i = 0; i < n; i++) {
    P nd;
    if (!g_navDead[i]) continue;
    g_navDead[i] = 0;
    nd = nav_node(g, i);
    if (!nd) continue;
    nav_set_walk(nd, 1);
    nav_put_pos(nd, p);
    nav_conn_clear(nd);
    return i;
  }
  return -1;
}
/* ---- grow：空白地图 = 原生点全禁 + 真正新建节点 ------------------------
 * 不再借原生槽位（借槽位永远受原生点数限制，运输船 786 点就是天花板）。
 * grow 不动原生点的数量：原生点照样全部标死，然后用 PointGraph.AddNode 新建节点，
 * nodeIndex 直接超过原生数量。数量只受 NAV_MAXN（20000）和内存限制。
 *
 * 2026-11-16「append 之后只会直走」的真正原因不是数组不能长，而是建点没在阻塞窗口：
 * PathProcessor.InitializeNode 第一件事就是 queue.AllReceiversBlocked 检查，
 * 不满足就抛异常；节点于是「有 nodeIndex、没进 handler」，寻路线程在
 * PointNode.Open -> GetPathNode(idx) 越界，A* 停摆。Lock(true) 会一直等到线程停。
 *
 * 已知边界（step 1 故意不做，日志里写清楚）：
 *   - 节点只增不减：同一张图只新建一次；要重来得重进图（场景重建后图从原生点重扫）。
 *   - 边仍按坐标 ±0.35 m 匹配，点位不能比这个容差更近。 */
P nav_pp(void) {
  P a = navfix_astar();
  return a ? *(P*)((char*)a + 0x88) : 0;      /* AstarPath.pathProcessor @0x88 */
}
static int nav_grow_enabled(void) {
  char v[8];
  if (GetEnvironmentVariableA("UCF_NAVGROW", v, sizeof v) > 0 && v[0] == '0') return 0;
  return 1;
}
/* 2026-11-27：给纯面图现场补 PointGraph 的试验开关（车测/命令行用；正常靠「选了测试包」触发） */
static int nav_pg_test(void) {
  static int cached = -1;
  char v[8];
  if (cached >= 0) return cached;
  cached = (GetEnvironmentVariableA("UCF_PG_TEST", v, sizeof v) > 0 && v[0] == '1');
  return cached;
}
static P nav_grow_node(P g, const V3* p) {
  /* 和 nav_put_pos 一样四舍五入：AddNode 的 y 和后面 nav_y_mm 读到的必须一致。 */
  return ((P (*)(P, int, int, int, void*))RVA(R_PG_ADD_NODE))(
      g, (int)lroundf(p->x * 1000.0f), (int)lroundf(p->y * 1000.0f),
      (int)lroundf(p->z * 1000.0f), 0);
}
/* 菜单里手建跳链：不做速度/方向要求（needSpeed 0 / accuracy 0 / 方向沿 A->B） */
int make_jump_link(V3 a, V3 b) { return make_jump_link_ex(a, b, -1.0f, -1.0f, 0); }

/* 这条跳链本次进图建过没有（按起终点坐标比对） */
int jump_seen(const V3* a, const V3* b) {
  int i;
  for (i = 0; i < g_jumpSeenN; i++)
    if (nav_d2(&g_jumpSeenA[i], a) < 1e-4f && nav_d2(&g_jumpSeenB[i], b) < 1e-4f) return 1;
  return 0;
}
/* 撤销跳点：把「本次建过」的记录一起摘掉。不摘的话重读包时 nav_apply_jumps
 * 会以为已经建过而跳过，用户撤销过的跳链就再也回不来了。 */
void jump_unsee(const V3* a, const V3* b) {
  int i, j = 0;
  for (i = 0; i < g_jumpSeenN; i++) {
    if (nav_d2(&g_jumpSeenA[i], a) < 1e-4f && nav_d2(&g_jumpSeenB[i], b) < 1e-4f) continue;
    g_jumpSeenA[j] = g_jumpSeenA[i];
    g_jumpSeenB[j] = g_jumpSeenB[i];
    j++;
  }
  g_jumpSeenN = j;
}

/* 套用文件里的 jump add 行：必须晚于点/边全部生效（OnLatePostScan 要按坐标找节点）。
 * 按坐标去重：同一张图重套包时只补新建的跳链，已建过的跳过。 */
int nav_apply_jumps(P g) {
  int i, made = 0, bad = 0, fixed = 0;
  if (!g) return 0;
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int ia, ib;
    if (e->kind != JADD) continue;
    if (jump_seen(&e->a, &e->b)) continue;
    /* 体检（和 tools/check_jumps.py 同一套判据）：太短 / 端点没路点 / 两端同一个点，
     * 这三种跳链人机永远不会用，建出来只会白占 GameObject 和 linkDic。 */
    if (nav_d2(&e->a, &e->b) < 2.25f) { bad++; continue; }
    ia = nav_find(g, &e->a, 1.0f);
    ib = nav_find(g, &e->b, 1.0f);
    if (ia < 0 || ib < 0 || ia == ib) { bad++; continue; }
    if (e->jctb >= 0 && e->jct0 >= 0.0f)
      elog("naved: jump (%.2f %.2f %.2f)->(%.2f %.2f %.2f) 带蹲: 空中蹲 [%.2f, %.2f] s, 起跳时蹲=%d",
           e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z, e->jct0, e->jct1, e->jctb);
    if (!make_jump_link_ex(e->a, e->b, e->jspeed, e->jacc, e->jdir)) continue;
    /* 2026-12-03 用户要求：只有录制时真的蹲过的跳链才登记。
     * jctb >= 0 且 jct0 >= 0 才算「录到了蹲」；没蹲过的（含老文件没有第 10~12 列）
     * 不登记，crouch_jump_tick 就不会让它们蹲。 */
    if (e->jctb >= 0 && e->jct0 >= 0.0f)
      cj_remember(nav_node(g, ia), &e->a.x, e->jct0, e->jct1);
    if (g_jpN < JP_MAX) {
      g_jpA[g_jpN] = nav_node(g, ia);
      g_jpB[g_jpN] = nav_node(g, ib);
      g_jpN++;
    }
    made++;
    if (g_jumpSeenN < JSEEN_MAX) {
      g_jumpSeenA[g_jumpSeenN] = e->a;
      g_jumpSeenB[g_jumpSeenN] = e->b;
      g_jumpSeenN++;
    }
    /* 跳链只在路径里「起点节点 -> 落点节点」相邻时才插跳跃段，
     * 这两点之间没有边的话 A* 永远排不出来，跳链一次都不会触发。 */
    if (!nav_conn_has(nav_node(g, ia), nav_node(g, ib))) {
      nav_conn_set(nav_node(g, ia), nav_node(g, ib), 1);
      fixed++;
    }
  }
  if (made) elog("naved: %d jump link(s) created from pack (+%d A->B edge)", made, fixed);
  if (bad) elog("naved: %d jump line(s) skipped: 两端都要是路点、不能同一个点、长度 >= 1.5 m"
                " (python tools/check_jumps.py 可体检包文件)", bad);
  /* grow 不能 Rebuild：会把刚补的 A->B 和录制边一起冲掉。 */
  if (fixed && !g_nedGrow) nav_refresh(g);
  return made;
}

/* 套用手动接面网（nodelink add x y z）：点图/面网都就绪后，每个点连最近面网。
 * 2026-12-04 用户要求：点图与面网之间不再自动连，只剩这里（草稿里的行）和
 * F2「建立路径 → 接面网」（现场点）。
 * 2026-12-06 用户要求：点/面 y 必须完全相等，按 GraphNode.position 的 Int3
 * 毫米值比较；差 1 mm 也不连。 */
static int nav_apply_nodelinks(P g) {
  int i, made = 0, bad = 0, seen = 0;
  if (!g || !navfix_our_navmesh_ready()) return 0;
  for (i = 0; i < g_manualN; i++) {
    V3 p0 = g_manual[i];
    P pn, nm;
    V3 p, q;
    float d = 0.0f;
    int ia;
    if (nav_manual_seen(&p0)) { seen++; continue; }
    ia = nav_find(g, &p0, 0.35f);
    if (ia < 0) {
      elog("nmlink-manual: 跳过了，点 (%.3f %.3f %.3f) 不在图上", p0.x, p0.y, p0.z);
      bad++;
      continue;
    }
    pn = nav_node(g, ia);
    nav_pos(pn, &p);
    /* 带目标的行：只认存下来的那块面；老行仍按离路点最近的面找 */
    nm = g_manualTOn[i]
           ? navfix_nearest_navmesh_node(&g_manualT[i], 1.5f, &d)
           : navfix_nearest_navmesh_node(&p, 4.0f, &d);
    if (!nm) {
      elog("nmlink-manual: 跳过了，点 (%.2f %.2f %.2f) 附近 1.5 m 内没有面网节点"
           "（目标 %.2f %.2f %.2f）", p.x, p.y, p.z,
           g_manualTOn[i] ? g_manualT[i].x : p.x + 4.0f,
           g_manualTOn[i] ? g_manualT[i].y : p.y,
           g_manualTOn[i] ? g_manualT[i].z : p.z);
      bad++;
      continue;
    }
    nav_pos(nm, &q);
    /* 2026-12-06：nodelink 要求点/面高度 0 误差，按 GraphNode.position 的
     * Int3 毫米值比较（float 只做显示，避免 3.420000 这种舍入误判）。 */
    {
      int pymm = nav_y_mm(pn), qymm = nav_y_mm(nm), dymm = pymm - qymm;
      if (dymm < 0) dymm = -dymm;
      if (dymm != 0) {
        elog("nmlink-manual: 跳过了，点 y=%d mm / 面 y=%d mm，高差 %d mm（要求 0）",
             pymm, qymm, dymm);
        bad++;
        continue;
      }
    }
    /* 2026-12-04：点↔面这条线**不做视线检查**了。理由是实测里它是误杀：
     * 记录点比人机实际站位低 1.3 m 左右，0.9 m 高的射线正好从楼板里穿过去，
     * 二楼的守卫平台因此每次都连不上（20:58 那次：建了 1 条 / 失败 1 条）。
     * NodeLink 是人机寻路图里的一条边，本来就不要求直线通视。 */
    {
      /* 2026-12-04：建完必须验证「这个点节点上真的多了边」。
       * 以前只看组件建没建出来 —— 图里没连上也会算成功，控制台/游戏里显示「已接面网」。 */
      int c0 = nav_conn_get(pn, 0);
      if (!make_nodelink(p, q)) {
        elog("nmlink-manual: 跳过了，NodeLink 组件建不出来（看上一行）");
        bad++;
      } else if (nav_conn_get(pn, 0) <= c0) {
        elog("nmlink-manual: NodeLink 建出来了但没挂到点 (%.2f %.2f %.2f) 上，算失败",
             p.x, p.y, p.z);
        bad++;
      } else {
        made++;
        nav_manual_seen_add(&p);
      }
    }
  }
  if (made) {
    g_visDirty = 1;
    elog("nmlink-manual: 建了 %d 条接面网（已建 %d / 失败 %d）", made, seen, bad);
  } else if (seen) {
    elog("nmlink-manual: 已有 %d 条接面网，无新增", seen);
  } else if (bad) {
    elog("nmlink-manual: %d 条没连上（点不在图上 / 4m 内无面网 / 点面 y 不是 0 误差 / 被挡）", bad);
  }
  return made;
}

/* F2「建立路径 → 接面网」：两步。
 *   第一次按 5：准星选一个路点（只记下来，不建）。
 *   第二次按 5：准星对准要接的那块面，连它最近的面网节点，并写一条带目标坐标的 nodelink 行。
 * 这样不会再被“离路点最近的小面片”抢走（B 线 4.8 m 那块 9.2 ㎡ 就是这么接错的）。 */
void nav_link_manual(void) {
  P g = navfix_point_graph(), pn, nm;
  V3 p, q, t;
  float d = 0.0f;
  int ia;
  if (!g) { toast_bad("这里没有点图"); return; }
  if (!navfix_our_navmesh_ready()) {
    toast_bad("面网还没就绪：地图页「可走面接入寻路」要开");
    elog("nmlink-manual: navmesh not ready");
    return;
  }
  if (g_nlPickOn) {
    int snapped = 0;
    /* 第二步：准星打到的面 → 离它最近的面网节点 */
    if (!cam_point(&t)) { toast_bad("准星没打到面：对着要接的地面/平台再按 5"); return; }
    {
      int ia0 = nav_find(g, &g_nlPickP, 0.60f);
      pn = (ia0 >= 0) ? nav_node(g, ia0) : 0;
    }
    if (!pn) { toast_bad("选中的路点不在图上：重选路点"); return; }
    nm = navfix_nearest_navmesh_node(&t, 5.0f, &d);
    if (nm) nav_pos(nm, &q);
    /* 2026-12-06：nodelink 要求点/面高度 0 误差（Int3 毫米完全相等）。
     * 准星打到别的层时，按准星 x/z + 路点 y 在 2.5 m 内重找；只有 y 完全相等才用。 */
    if (!nm || nav_y_mm(nm) != nav_y_mm(pn)) {
      V3 t2;
      P nm2;
      float d2 = 0.0f;
      t2.x = t.x;
      t2.y = g_nlPickP.y;
      t2.z = t.z;
      nm2 = navfix_nearest_navmesh_node(&t2, 2.5f, &d2);
      if (nm2 && nav_y_mm(nm2) == nav_y_mm(pn)) {
        nav_pos(nm2, &q);
        nm = nm2;
        d = d2;
        elog("nmlink-manual: 准星打到的面在别的层，按路点那一层重找（y=%d mm）",
             nav_y_mm(pn));
      }
    }
    if (!nm) { toast_bad("准星 5 m 内没有面网节点，换个位置再按 5"); return; }
    if (nav_y_mm(nm) != nav_y_mm(pn)) {
      int pymm = nav_y_mm(pn), qymm = nav_y_mm(nm), dymm = pymm - qymm;
      if (dymm < 0) dymm = -dymm;
      /* 2026-12-06：鼠标只选面，0.5 m 内的表面差由插件把路点 y 吸到这块面，
       * 再按 0 误差建线。超过 0.5 m 视为选错层，不自动搬点（4.8 平台 vs
       * 3.4 下层会自动把点搬到楼下，反而把路线弄坏）。 */
      if (dymm <= 500) {
        V3 oldp, np;
        int own = 0, i;
        nav_pos(pn, &oldp);
        np = oldp;
        np.y = q.y;
        for (i = 0; i < g_nedN; i++)
          if (g_ned[i].kind == NADD && nav_d2(&g_ned[i].a, &oldp) < 0.1225f) { own = 1; break; }
        nav_move_edits(&oldp, &np);
        nav_put_pos(pn, &np);
        if (!own && g_nedN < NAV_ED_MAX) {
          NAVED e;
          memset(&e, 0, sizeof(e));
          e.kind = NMOVEP;
          e.a = oldp;
          e.b = np;
          g_ned[g_nedN++] = e;
        }
        g_nlPickP = np;
        snapped = 1;
        editor_dirty_nav();
        g_visDirty = 1;
        elog("nmlink-manual: 点 y 自动吸到面（%d mm -> %d mm，差 %d mm），按 0 误差连接",
             pymm, nav_y_mm(pn), dymm);
      } else {
        toast_bad("路点 y=%.3f / 面 y=%.3f，高差 %d mm > 500 mm：疑似跨层，"
                  "换同一层的面；不会自动把点搬上/搬下", g_nlPickP.y, q.y, dymm);
        elog("nmlink-manual: 高差 %d mm 没连（路点 y=%d mm，面 y=%d mm，>500 mm 不自动吸）",
             dymm, pymm, qymm);
        return;
      }
    }
    /* 2026-12-04：菜单这条也**不再做视线检查**。
     * 记录点比人机实际站位低约 1.3 m，射线从点上 0.9 m 出发正好穿在楼板里，
     * 二楼平台每次都被误判成「被挡住」。NodeLink 是寻路图里的边，不要求通视。 */
    {
      float dx = g_nlPickP.x - q.x, dy = g_nlPickP.y - q.y, dz = g_nlPickP.z - q.z;
      float len = sqrtf(dx * dx + dy * dy + dz * dz);
      if (len > 8.0f) {
        toast_bad("路点离这块面 %.1f m（>8 m），太远了，换近一点的面", len);
        return;
      }
    }
    {
      /* 2026-12-04：先记下点节点原有的连接数，建完再数一遍。
       * 只多 0 条 = 图里根本没连上，必须提示失败，不能显示「已接面网」。
       * 2026-12-06：pn 在上面按坐标找过，这里直接用。 */
      int c0 = nav_conn_get(pn, 0);
      int c1;
      if (!make_nodelink(g_nlPickP, q)) {
        toast_bad("建 NodeLink 失败（看日志）");
        elog("nmlink-manual: NodeLink 组件建不出来");
        return;
      }
      c1 = nav_conn_get(pn, 0);
      if (c1 <= c0) {
        toast_bad("NodeLink 建了，但图上没挂到路点 (%.1f,%.1f,%.1f)：换个更近的面再按 5",
                  g_nlPickP.x, g_nlPickP.y, g_nlPickP.z);
        elog("nmlink-manual: NodeLink created but no new edge on point (%.2f %.2f %.2f)",
             g_nlPickP.x, g_nlPickP.y, g_nlPickP.z);
        return;
      }
    }
    nav_manual_seen_add(&g_nlPickP);
    /* 2026-12-06：上次没连上的旧行现在替掉（用户取消时不会走到这里，旧行保住）。 */
    if (g_nlReplace) {
      int dropped = nav_manual_line_drop(&g_nlReplaceP);
      g_nlReplace = 0;
      if (dropped) elog("nmlink-manual: 替掉 %d 条没连上的旧 nodelink 行", dropped);
    }
    /* 2026-12-04：接完立刻重算连通块，并把「点在哪块 / 面在哪块」写进提示。
     * 用户连了十几次都「不在一块图上」，是因为这张图有两层重叠的可走面
     * （6.88 的地面 + 8.31 的台子），准星打到哪层就接到哪层，人机却在另一层。
     * 有了这两个区域号，一眼能看出接对没接对。 */
    nav_floodfill("manual");
    elog("nmlink-manual: 接好后的连通块：点 area=%d / 面 area=%d",
         nav_node_area(pn), nav_node_area(nm));
    if (g_manualN < NLSEEN_MAX) {
      g_manual[g_manualN] = g_nlPickP;
      g_manualT[g_manualN] = q;
      g_manualTOn[g_manualN] = 1;
      g_manualN++;
    }
    editor_dirty_nav();          /* Ctrl+S 才落盘 */
    g_visDirty = 1;
    toast_ok("已接面网：点 y=%.3f / 面 y=%.3f / 高差 0 mm%s；area %d↔%d；Ctrl+S 保存",
             g_nlPickP.y, q.y, snapped ? "（点已自动吸到面）" : "",
             nav_node_area(pn), nav_node_area(nm));
    elog("nmlink-manual: point (%.2f %.2f %.2f) y=%d mm -> picked navmesh (%.2f %.2f %.2f) y=%d mm, dy=0 (require 0) d=%.2f",
         g_nlPickP.x, g_nlPickP.y, g_nlPickP.z, nav_y_mm(pn),
         q.x, q.y, q.z, nav_y_mm(nm), d);
    g_nlPickOn = 0;
    return;
  }
  /* 第一步：选路点 */
  g_nlReplace = 0;
  ia = nav_pick_menu("nodelink", "准星没压住路点");
  if (ia < 0) return;
  pn = nav_node(g, ia);
  nav_pos(pn, &p);
  /* 2026-12-06：行在 ≠ 图里连上了。旧行可能因为点/面 y 差 1 mm、面网重烘、
   * 目标节点没了而没建成（可视化还是蓝线）。这种旧行不再要求「删行重进图」：
   * 这次接成功后直接替掉；只有真的连着（紫线）才拦。 */
  if (nav_point_has_foreign_link(pn)) {
    toast_bad("这个点已经接上面网了（紫线）；要换目标先删草稿里的 nodelink 行");
    elog("nmlink-manual: point (%.2f %.2f %.2f) already linked to navmesh", p.x, p.y, p.z);
    return;
  }
  if (nav_manual_line_has(&p)) {
    g_nlReplace = 1;
    g_nlReplaceP = p;
    toast_ok("这个点上次的接面网没连上（蓝线）：对准面网按 5 会替掉旧行");
    elog("nmlink-manual: point (%.2f %.2f %.2f) has a stale nodelink line; relink will replace it",
         p.x, p.y, p.z);
  }
  g_nlPickP = p;
  g_nlPickOn = 1;
  toast_ok("已选路点 (%.1f %.1f %.1f)：再把准星对准要接的面网按 5；Esc 取消",
           p.x, p.y, p.z);
  elog("nmlink-manual: picked point (%.2f %.2f %.2f), waiting for target surface",
       p.x, p.y, p.z);
}

/* Esc / 换项 / 关菜单：取消只按了第一步的接面网。返回 1 = 真的取消了。 */
int nav_link_cancel(void) {
  if (!g_nlPickOn) return 0;
  g_nlPickOn = 0;
  g_nlReplace = 0;
  elog("nmlink-manual: cancelled (no target picked)");
  return 1;
}

/* ---- 删除接面网（2026-12-12 用户要求）-----------------------------------
 * 用户原话：「路点菜单中没有删除接面网的菜单，nodelink 有的时候也需要删除，给一个删除入口。」
 * 入口放在「路线 → 删除连线 / 跳链 / 接面网」。准星对准绿线或线的起点路点都行：
 *   1) 先按绿线采样找最近的一条（和选路点同一个垂直距离判据）；
 *   2) 线没压中再退回按路点方块选；
 *   3) 只摘这条线对应的「点↔面」连接，同一点上的其它接面网不动；
 *   4) 插件建的连 UCF_NodeLink / UCF_NodeLinkEnd 一起销毁，草稿里的 nodelink add 行
 *      按「起点 + 目标」精确删掉；
 *   5) 地图原生的 NodeLink 没有草稿行，只把 deleteConnection 打开并 Apply，本次会话
 *      断开，重进图会恢复（toast 里写明）。 */
static int nav_pick_nodelink(V3* outP, V3* outQ, const char* who, const char* failMsg) {
  P g = navfix_point_graph();
  V3 o, d;
  int i, best = -1;
  float bestPerp = 1.0e9f, bestT = 1.0e9f;
  if (!g) { toast_bad("这里没有点图（不在房间里？）"); return 0; }
  if (!cam_xray(&o, &d)) {
    elog("%s: no camera / no crosshair ray", who);
    toast_bad("取不到准星射线（相机没就绪）");
    return 0;
  }
  nav_nodelink_vis_refresh();          /* 先按场景里的 NodeLink 重建端点表 */
  for (i = 0; i < g_nlVisN; i++) {
    V3 a = g_nlVisA[i], b = g_nlVisB[i];
    float len = sqrtf(nav_d2(&a, &b));
    int steps, s;
    if (len < 0.05f) continue;
    steps = (int)(len / 0.5f);
    if (steps < 1) steps = 1;
    if (steps > 40) steps = 40;
    for (s = 0; s <= steps; s++) {
      float f = (float)s / (float)steps;
      V3 q;
      float vx, vy, vz, t, perp2, perp, tol;
      q.x = a.x + (b.x - a.x) * f;
      q.y = a.y + (b.y - a.y) * f;
      q.z = a.z + (b.z - a.z) * f;
      vx = q.x - o.x; vy = q.y - o.y; vz = q.z - o.z;
      t = vx * d.x + vy * d.y + vz * d.z;
      if (t < 0.25f) continue;
      perp2 = vx * vx + vy * vy + vz * vz - t * t;
      if (perp2 < 0.0f) perp2 = 0.0f;
      perp = sqrtf(perp2);
      tol = 0.45f + 0.02f * t;
      if (tol > 3.0f) tol = 3.0f;
      if (perp > tol) continue;
      if (perp < bestPerp - 1.0e-4f || (perp <= bestPerp + 1.0e-4f && t < bestT)) {
        bestPerp = perp;
        bestT = t;
        best = i;
      }
    }
  }
  if (best >= 0) {
    V3 a = g_nlVisA[best], b = g_nlVisB[best];
    int ia = nav_find_any(g, &a, 0.35f);   /* 死点上的旧接面网也要能删 */
    int ib = nav_find_any(g, &b, 0.35f);
    if (ia >= 0 && ib < 0) { *outP = a; *outQ = b; return 1; }
    if (ib >= 0 && ia < 0) { *outP = b; *outQ = a; return 1; }
    if (ia >= 0 && ib >= 0) {
      /* 两头都贴着路点：可能真是「两点相连」，也可能是面网那头刚好贴着别的路点。
       * 先看这两点之间有没有直接连线：有 = 点图连线，不是接面网；
       * 没有再看谁那边有一条跨图连接，目标就在另一头附近。 */
      V3 ap, bp, op;
      P A = nav_node(g, ia), B = nav_node(g, ib), f = 0, cons = 0;
      int cn, k;
      float bd = 1.0f;
      nav_pos(A, &ap);
      nav_pos(B, &bp);
      if (!nav_conn_has(A, B) && !nav_conn_has(B, A)) {
        f = 0; bd = 1.0f;
        cn = nav_conn_get(A, &cons);
        for (k = 0; k < cn; k++) {
          P on = *(P*)((char*)cons + 0x10 + k * 12);
          float d;
          if (!on || on == A || !mem_ok(on, 0x10)) continue;
          nav_pos(on, &op);
          if (nav_find_any(g, &op, 0.05f) >= 0) continue;   /* 连的是路点 */
          d = nav_d2(&op, &bp);
          if (d < bd) { bd = d; f = on; }
        }
        if (f) { *outP = ap; nav_pos(f, outQ);
          elog("%s: 面网那头贴着另一个路点，按连接表认出来了", who); return 1; }
        f = 0; bd = 1.0f;
        cn = nav_conn_get(B, &cons);
        for (k = 0; k < cn; k++) {
          P on = *(P*)((char*)cons + 0x10 + k * 12);
          float d;
          if (!on || on == B || !mem_ok(on, 0x10)) continue;
          nav_pos(on, &op);
          if (nav_find_any(g, &op, 0.05f) >= 0) continue;
          d = nav_d2(&op, &ap);
          if (d < bd) { bd = d; f = on; }
        }
        if (f) { *outP = bp; nav_pos(f, outQ);
          elog("%s: 面网那头贴着另一个路点，按连接表认出来了", who); return 1; }
      }
      toast_bad("这条接面网两端都是路点（点图连线），用「点图连线（A-B）」那项删");
      elog("%s: nodelink both ends are point nodes", who);
      return 0;
    }
    toast_bad("这条接面网两端都不在点图上，这个入口只删「路点→面网」");
    elog("%s: nodelink neither end is a point node", who);
    return 0;
  }
  /* 绿线没压中：退回按起点路点选（线太细 / 被墙挡时也能删） */
  i = nav_pick_menu(who, failMsg);
  if (i < 0) return 0;
  {
    V3 p, op, rp;
    P pn = nav_node(g, i), cons, rf = 0;
    int n, k, ri;
    nav_pos(pn, &p);
    n = nav_conn_get(pn, &cons);
    for (k = 0; k < n; k++) {
      P on = *(P*)((char*)cons + 0x10 + k * 12);
      if (!on || !mem_ok(on, 0x10) || on == pn) continue;
      nav_pos(on, &op);
      if (nav_find_any(g, &op, 0.05f) >= 0) continue;   /* 连的是路点，不是面网 */
      *outP = p;
      *outQ = op;
      return 1;
    }
    /* 2026-12-13：紫色是「整条路线里有点接了面网」的标记，用户常常压住的是路线中间
     * 的点。沿连线找真正接了面网的那个点，别直接报「没接到面网」让人以为颜色骗人。 */
    ri = nav_route_linked_point(g, i, &rp, &rf);
    if (ri >= 0 && rf) {
      nav_pos(rf, &op);
      *outP = rp;
      *outQ = op;
      elog("%s: 准星点在紫色路线里、自己没接面网，沿路线找到 #%d 那条", who, ri);
      return 1;
    }
    toast_bad("这条路线上没有接面网（紫色只表示同一段路线里有点接了面网）");
    elog("%s: point has no foreign connection", who);
  }
  return 0;
}

/* 面网节点那边不能用 nav_conn_set：它按 +0x8 的 nodeIndex 把新数组记进
 * g_connRoot[NAV_MAXN]，面网节点的索引可能超出这个表，句柄会被当场释放，
 * 连接数组失去强根。这里走游戏自己的 GraphNode.RemoveConnection。 */
static int nav_remove_conn_via_api(P nd, P other) {
  P cls, m = 0;
  void* exc = 0;
  void* args[1];
  int depth = 0;
  if (!nd || !other || !x_class_get_method_from_name || !x_runtime_invoke) return 0;
  cls = *(P*)nd;
  while (cls && depth++ < 8) {
    m = x_class_get_method_from_name(cls, "RemoveConnection", 1);
    if (m) break;
    cls = x_class_get_parent ? x_class_get_parent(cls) : 0;
  }
  if (!m) {
    elog("nodelink-del: GraphNode.RemoveConnection 没找到（类 %p）", (void*)cls);
    return 0;
  }
  args[0] = other;
  x_runtime_invoke(m, nd, args, &exc);
  if (exc) {
    elog("nodelink-del: GraphNode.RemoveConnection 抛异常");
    return 0;
  }
  return 1;
}

/* 2026-12-13：接面网只挂在路线的某一端，用户对着紫色连线的中间按「删除接面网」，
 * 那个点本身当然没有跨图连接，旧逻辑就报「这个点没有接到面网」，删不掉。
 * 这里沿着点图连线（只走点到点的连接）把整条路线的点都翻一遍，找到真正接了面网的
 * 那个点返回。0.05 m 认节点，认不出 = 面网那头。 */
static int nav_route_linked_point(P g, int start, V3* outP, P* outForeign) {
  static int q[4096];
  static unsigned char seen[4096];
  int qn = 0, qh = 0, n;
  if (!g || start < 0) return -1;
  n = nav_count(g);
  if (n <= 0 || n > 4096) return -1;
  memset(seen, 0, (size_t)n);
  q[qn++] = start;
  seen[start] = 1;
  while (qh < qn && qn < 4096) {
    P nd = nav_node(g, q[qh++]), cons = 0;
    int cn, j;
    V3 p;
    if (!nd) continue;
    cn = nav_conn_get(nd, &cons);
    if (cn <= 0) continue;
    nav_pos(nd, &p);
    for (j = 0; j < cn; j++) {
      P o = *(P*)((char*)cons + 0x10 + j * 12);
      V3 op;
      int oi;
      if (!o || o == nd || !mem_ok(o, 0x10)) continue;
      nav_pos(o, &op);
      oi = nav_find_any(g, &op, 0.05f);
      if (oi < 0) {                      /* 不在点图里 = 面网节点 */
        if (outP) *outP = p;
        if (outForeign) *outForeign = o;
        return q[qh - 1];
      }
      if (oi < n && !seen[oi]) { seen[oi] = 1; q[qn++] = oi; }
    }
  }
  return -1;
}

void nav_nodelink_delete_here(void) {
  P g = navfix_point_graph();
  V3 p, q;
  P pn, cons;
  int ia, n, i, j, removed = 0, lines = 0, ngo = 0, native = 0;
  if (!g) { toast_bad("这里没有点图（不在房间里？）"); return; }
  if (!nav_pick_nodelink(&p, &q, "nodelink-del",
                         "准星对准接面网绿线（或它的起点路点）再按 5")) return;
  ia = nav_find_any(g, &p, 0.35f);
  if (ia < 0) { toast_bad("这条接面网的起点不在点图上"); return; }
  pn = nav_node(g, ia);

  /* 只摘「这个点 → q 最近那颗面网点」这一条。q 对不上时，如果这个点只有
   * 一条跨图连接，也认它（老线 / 面网点重烘后坐标会差一点）。 */
  {
    P found = 0;
    float bestd = 1.0f;                 /* 1.0 m 内取最近，不把旁边那条也删掉 */
    n = nav_conn_get(pn, &cons);
    for (i = 0; i < n; i++) {
      P on = *(P*)((char*)cons + 0x10 + i * 12);
      V3 op;
      float d2;
      if (!on || !mem_ok(on, 0x10)) continue;
      if (*(P*)on == *(P*)pn) continue;
      nav_pos(on, &op);
      d2 = nav_d2(&op, &q);
      if (d2 <= bestd) { bestd = d2; found = on; }
    }
    if (found) {
      int a = nav_conn_set(pn, found, 0);
      int b = nav_remove_conn_via_api(found, pn);   /* 双向线两边都要摘；面网侧走游戏 API */
      if (a || b) removed++;
      else elog("nodelink-del: 连接表里两边都没有这条边（可能已经断过）");
      if (a && !b) elog("nodelink-del: 点侧已断，面网侧没断开（可能留一条单向边）");
    }
  }
  if (!removed) {
    int foreign = 0, last = -1;
    n = nav_conn_get(pn, &cons);
    for (i = 0; i < n; i++) {
      P on = *(P*)((char*)cons + 0x10 + i * 12);
      if (!on || !mem_ok(on, 0x10)) continue;
      if (*(P*)on == *(P*)pn) continue;
      foreign++;
      last = i;
    }
    if (foreign == 1) {
      P on = *(P*)((char*)cons + 0x10 + last * 12);
      int a = nav_conn_set(pn, on, 0);
      int b = nav_remove_conn_via_api(on, pn);
      if (a || b) removed++;
      elog("nodelink-del: target mismatch, removed the only foreign link on the point");
    }
  }

  lines = nav_manual_line_drop_target(&p, &q);
  /* 这个点如果还有别的接面网行，别把「已建过」标记摘掉：图重扫时会把剩下那条
   * 再建一遍，变成重复绿线。 */
  if (!nav_manual_line_has(&p)) nav_manual_seen_drop(&p);

  /* 地图原生的：没有草稿行可摘。打开 deleteConnection 再 Apply，本会话不会再被
   * OnPostScan 加回来；没写 nodelink del 行，重进图仍是原样。
   * 插件建的那些也在场景里，按 g_nlGo.nl 认出来跳过，留到下一步销毁。 */
  {
    P t = nodelink_type(), arr;
    arr = t ? ((find_objs_t)RVA(R_FINDOBJS))(t, 1, 0) : 0;
    if (arr) {
      int n2 = *(int*)((char*)arr + 0x0C);
      if (n2 < 0) n2 = 0;
      if (n2 > 4096) n2 = 4096;
      for (i = 0; i < n2; i++) {
        P c = *(P*)((char*)arr + 0x10 + i * 4), end;
        V3 a, b;
        int k, ours = 0;
        if (!c || !mem_ok(c, 0x28) || !uobj_live(c)) continue;
        if (*(unsigned char*)((char*)c + 0x29)) continue;
        for (k = 0; k < g_nlGoN; k++)
          if (g_nlGo[k].nl == c) { ours = 1; break; }
        if (ours) continue;                 /* 插件建的：下一步销毁，不走原生标记 */
        end = *(P*)((char*)c + 0x20);
        if (!end || !mem_ok(end, 0x10) || !uobj_live(end)) continue;
        if (!comp_pos(c, &a)) continue;
        ((get_pos_t)RVA(R_GET_POS_INJ))(end, &b, 0);
        /* 原生的起止方向不固定：组件在哪头都认，别只认 start = 路点 */
        if (!((nav_d2(&a, &p) <= 0.1225f && nav_d2(&b, &q) <= 2.25f) ||
              (nav_d2(&b, &p) <= 0.1225f && nav_d2(&a, &q) <= 2.25f))) continue;
        *(unsigned char*)((char*)c + 0x29) = 1;    /* deleteConnection */
        ((void (*)(P, void*))RVA(R_NL_APPLY))(c, 0);
        native++;
      }
    }
  }

  /* 插件建的：连场景对象一起销毁（只摘连接的话绿线还在） */
  for (i = 0, j = 0; i < g_nlGoN; i++) {
    int match = (nav_d2(&g_nlGo[i].p, &p) <= 0.1225f && nav_d2(&g_nlGo[i].q, &q) <= 2.25f) ||
                (nav_d2(&g_nlGo[i].q, &p) <= 0.1225f && nav_d2(&g_nlGo[i].p, &q) <= 2.25f);
    if (match) {
      if (g_nlGo[i].go && uobj_live(g_nlGo[i].go))
        ((destroy_t)RVA(R_DESTROY))(g_nlGo[i].go, 0);
      if (g_nlGo[i].end && uobj_live(g_nlGo[i].end))
        ((destroy_t)RVA(R_DESTROY))(g_nlGo[i].end, 0);
      ngo++;
      continue;
    }
    if (j != i) g_nlGo[j] = g_nlGo[i];
    j++;
  }
  g_nlGoN = j;

  if (!removed && !lines && !ngo && !native) {
    toast_bad("这条接面网已经断了：没有可删的连接、草稿行或场景对象");
    elog("nodelink-del: nothing removed at (%.2f %.2f %.2f) -> (%.2f %.2f %.2f)",
         p.x, p.y, p.z, q.x, q.y, q.z);
    return;
  }
  nav_refresh(g);                           /* 点的连接表换了：重建最近点索引 */
  nav_floodfill("nodelink del");
  nav_nodelink_vis_refresh();
  if (lines || ngo) editor_dirty_nav();     /* 只有原生删除不改草稿，不点亮未保存 */
  g_visDirty = 1;
  elog("nodelink-del: point (%.2f %.2f %.2f) -> target (%.2f %.2f %.2f) "
       "removed=%d lines=%d plugin=%d native=%d",
       p.x, p.y, p.z, q.x, q.y, q.z, removed, lines, ngo, native);
  toast_ok("已删接面网：点 (%.1f %.1f %.1f) ↔ 面 (%.1f %.1f %.1f) · 断 %d 边 · 删 %d 行%s · Ctrl+S 保存",
           p.x, p.y, p.z, q.x, q.y, q.z, removed, lines,
           (native && !ngo) ? "（原生：本次会话断开，重进图恢复）" : "");
}

/* ---- 移动点位（2026-12-04 用户要求）-------------------------------------
 * F2「移动点位」：准星选一个点图节点，之后 8/2/4/6 水平、7/9 升降，每步 0.1 m。
 * 同一位置 0.35 m 内的节点一起动（普通路点 + 跳跃点端点常常是同一个位置）。
 * 同步改：A* 节点坐标、g_ned 里的 node/edge/jump 坐标、nodelink 行、跳链场景物体、NodeLink 场景物体。
 * 生根数据改了但点图空间索引不一定立刻刷新，最终以 Ctrl+S 落盘 + 重进图为准。
 *
 * 2026-12-05：移动落盘成 node move（a = 移之前，b = 移之后）。原生点没有自己的
 * node add，靠这一行才能在重进图 / 重套后回到新位置；自己加的点直接改 node add 坐标，
 * 不再多写一行。一次移动整段算一步撤销。 */
#define MOVE_MAXN 16
static P  g_moveNodes[MOVE_MAXN];
static int g_moveNodeN;
static V3 g_moveP;
static V3 g_moveOrig;       /* 进入移动模式时的位置：node move 的原坐标 */
static int g_moveOwn;       /* 移的是自己 node add 出来的点：只改那条坐标，不写 move */
static int g_movePushed;    /* 这次移动已经建过一行 node move */
static int g_moveEntry;     /* 那一行在 g_ned 里的下标（后续按键更新落点） */
static int g_moveOn;

int nav_move_active(void) { return g_moveOn; }

static void nav_move_edits(const V3* oldp, const V3* newp) {
  int i;
  for (i = 0; i < g_nedN; i++) {
    /* 移动记录本身是历史（一条 = 一次移动），不改写：连续两次移动会各自留一行，
     * 重进图按顺序套；改 a/b 会把撤销链弄乱。 */
    if (g_ned[i].kind == NMOVE || g_ned[i].kind == NMOVEP) continue;
    if (nav_d2(&g_ned[i].a, oldp) < 0.1225f) g_ned[i].a = *newp;
    if (nav_d2(&g_ned[i].b, oldp) < 0.1225f) g_ned[i].b = *newp;
  }
  for (i = 0; i < g_manualN; i++)
    if (nav_d2(&g_manual[i], oldp) < 0.1225f) g_manual[i] = *newp;
  for (i = 0; i < g_nlSeenN; i++)
    if (nav_d2(&g_nlSeenP[i], oldp) < 0.1225f) g_nlSeenP[i] = *newp;
  for (i = 0; i < g_jumpSeenN; i++) {
    if (nav_d2(&g_jumpSeenA[i], oldp) < 0.1225f) g_jumpSeenA[i] = *newp;
    if (nav_d2(&g_jumpSeenB[i], oldp) < 0.1225f) g_jumpSeenB[i] = *newp;
  }
}

/* 跳链场景物体：起点就是组件所在的 GO，落点是 Link.endTransform。
 * 方向只在原本就是 A->B 的时候重算，竖直/前上方向保持不动。 */
static void nav_move_jump_gos(const V3* oldp, const V3* newp) {
  P arr;
  int n, i, j;
  if (!g_jumpType) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_jumpType, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n > 200) n = 200;
  for (i = 0; i < n; i++) {
    P c = *(P*)((char*)arr + 0x10 + i * 4);
    P links, go, tr;
    V3 sp;
    int ln;
    if (!c || !comp_pos(c, &sp)) continue;
    links = *(P*)((char*)c + 0x24);
    if (!links) continue;
    ln = *(int*)((char*)links + 0x0C);
    go = ((get_go_t)RVA(R_GETGO))(c, 0);
    tr = get_tr(go);
    for (j = 0; j < ln && j < 8; j++) {
      P endTr = *(P*)((char*)links + 0x10 + j * 28);
      V3 ep, sp2, ep2;
      float dx, dy, dz, len;
      float ox, oy, oz, odl;
      if (!uobj_live(endTr)) continue;
      ((get_pos_t)RVA(R_GET_POS_INJ))(endTr, &ep, 0);
      if (nav_d2(&sp, oldp) < 0.1225f) {
        if (tr) ((set_pos_t)RVA(R_SET_POS))(tr, *newp, 0);
        sp2 = *newp; ep2 = ep;
      } else if (nav_d2(&ep, oldp) < 0.1225f) {
        ((set_pos_t)RVA(R_SET_POS))(endTr, *newp, 0);
        sp2 = sp; ep2 = *newp;
      } else {
        continue;
      }
      dx = ep2.x - sp2.x; dy = ep2.y - sp2.y; dz = ep2.z - sp2.z;
      len = sqrtf(dx * dx + dy * dy + dz * dz);
      if (len < 0.001f) continue;
      ox = *(float*)((char*)links + 0x20 + j * 28);
      oy = *(float*)((char*)links + 0x24 + j * 28);
      oz = *(float*)((char*)links + 0x28 + j * 28);
      odl = ox * dx / len + oy * dy / len + oz * dz / len;
      if (odl > 0.95f) {                 /* 原本就是沿 A->B 才改 */
        *(float*)((char*)links + 0x20 + j * 28) = dx / len;
        *(float*)((char*)links + 0x24 + j * 28) = dy / len;
        *(float*)((char*)links + 0x28 + j * 28) = dz / len;
      }
    }
  }
}

/* NodeLink 场景物体（绿线）和可视化端点表跟着动；A* 连接是按节点指针建的，不用重连。 */
static void nav_move_nodelink_gos(const V3* oldp, const V3* newp) {
  P t = nodelink_type(), arr;
  int n, i;
  if (!t) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(t, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n > 200) n = 200;
  for (i = 0; i < n; i++) {
    P c = *(P*)((char*)arr + 0x10 + i * 4);
    P end, go, tr;
    V3 sp, ep;
    if (!c || !comp_pos(c, &sp)) continue;
    end = *(P*)((char*)c + 0x20);
    go = ((get_go_t)RVA(R_GETGO))(c, 0);
    tr = get_tr(go);
    if (nav_d2(&sp, oldp) < 0.1225f && tr)
      ((set_pos_t)RVA(R_SET_POS))(tr, *newp, 0);
    if (end && uobj_live(end)) {
      ((get_pos_t)RVA(R_GET_POS_INJ))(end, &ep, 0);
      if (nav_d2(&ep, oldp) < 0.1225f)
        ((set_pos_t)RVA(R_SET_POS))(end, *newp, 0);
    }
  }
  for (i = 0; i < g_nlVisN; i++) {
    if (nav_d2(&g_nlVisA[i], oldp) < 0.1225f) g_nlVisA[i] = *newp;
    if (nav_d2(&g_nlVisB[i], oldp) < 0.1225f) g_nlVisB[i] = *newp;
  }
  /* 删除入口按 g_nlGo 的起点 / 目标找场景对象；点挪了这里也要跟着挪，
   * 否则挪完再删接面网就找不到那个 UCF_NodeLink。 */
  for (i = 0; i < g_nlGoN; i++) {
    if (nav_d2(&g_nlGo[i].p, oldp) < 0.1225f) g_nlGo[i].p = *newp;
    if (nav_d2(&g_nlGo[i].q, oldp) < 0.1225f) g_nlGo[i].q = *newp;
  }
}

/* 选点：准星对着点图节点按 5。同一位置 0.35 m 内的节点一起收进来。 */
int nav_move_pick(void) {
  P g = navfix_point_graph(), nd;
  V3 p;
  int ia, i, n;
  if (!g) { toast_bad("这里没有点图"); return 0; }
  ia = nav_pick_menu("move", "准星没压住路点");
  if (ia < 0) return 0;
  nd = nav_node(g, ia);
  if (!nd) return 0;
  nav_pos(nd, &p);
  g_moveNodeN = 0;
  n = nav_count(g);
  for (i = 0; i < n && g_moveNodeN < MOVE_MAXN; i++) {
    P c = nav_node(g, i);
    V3 q;
    if (!c) continue;
    nav_pos(c, &q);
    if (nav_d2(&q, &p) < 0.1225f) g_moveNodes[g_moveNodeN++] = c;
  }
  if (!g_moveNodeN) return 0;
  g_moveP = p;
  g_moveOrig = p;
  g_movePushed = 0;
  g_moveEntry = -1;
  g_moveOwn = 0;
  for (i = 0; i < g_nedN; i++)
    if (g_ned[i].kind == NADD && nav_d2(&g_ned[i].a, &p) < 0.1225f) { g_moveOwn = 1; break; }
  g_moveOn = 1;
  toast_ok("已选中 %d 个点 (%.1f %.1f %.1f)：8/2/4/6 平移，7/9 升降，5 结束",
           g_moveNodeN, p.x, p.y, p.z);
  elog("move: picked %d node(s) at (%.2f %.2f %.2f)", g_moveNodeN, p.x, p.y, p.z);
  return 1;
}

static void nav_move_apply(const V3* delta) {
  V3 np;
  int i;
  if (!g_moveOn) return;
  np.x = g_moveP.x + delta->x;
  np.y = g_moveP.y + delta->y;
  np.z = g_moveP.z + delta->z;
  for (i = 0; i < g_moveNodeN; i++)
    if (g_moveNodes[i] && mem_ok(g_moveNodes[i], 0x28))
      nav_put_pos(g_moveNodes[i], &np);
  nav_move_edits(&g_moveP, &np);
  nav_move_jump_gos(&g_moveP, &np);
  nav_move_nodelink_gos(&g_moveP, &np);
  g_moveP = np;
  /* 原生点没有 node add 可改，单独记一行 node move；自己加的点由 nav_move_edits
   * 改写那条 node add，不再多写。第一次动才 push，之后只更新落点（一次移动一步撤销）。 */
  if (!g_moveOwn) {
    if (!g_movePushed) {
      ed_step();
      nav_push(NMOVEP, &g_moveOrig, &np);
      g_movePushed = 1;
      g_moveEntry = g_nedN - 1;
    } else if (g_moveEntry >= 0 && g_moveEntry < g_nedN) {
      g_ned[g_moveEntry].b = np;
    }
  }
  editor_dirty_nav();
  g_visDirty = 1;
  elog("move: now (%.2f %.2f %.2f)", np.x, np.y, np.z);
}

/* 返回 1 = 这个键被移动模式吃掉了（不再走菜单导航）。 */
int nav_move_key(unsigned vk) {
  V3 f, r, d;
  float step = 0.1f;
  if (!g_moveOn) return 0;
  if (vk == VK_NUMPAD5 || vk == VK_CLEAR || vk == VK_RETURN || vk == VK_ESCAPE) {
    /* 挪出去又挪回原位：这行 move 不写盘（否则草稿里多一条 a==b 的空记录）。 */
    if (g_movePushed && g_moveEntry == g_nedN - 1 &&
        nav_d2(&g_moveOrig, &g_moveP) < 1e-4f) {
      g_nedN--;
      g_moveEntry = -1;
      g_movePushed = 0;
      editor_dirty_nav();
      elog("move: back to the original place, node move line dropped");
    }
    g_moveOn = 0;
    elog("move: done at (%.2f %.2f %.2f)", g_moveP.x, g_moveP.y, g_moveP.z);
    toast_ok("结束移动：(%.1f %.1f %.1f)；Ctrl+S 保存", g_moveP.x, g_moveP.y, g_moveP.z);
    return 1;
  }
  d.x = d.y = d.z = 0.0f;
  dir_of_yaw(cam_dir_yaw(), &f);
  r.x = -f.z; r.y = 0.0f; r.z = f.x;
  if (vk == VK_NUMPAD8) { d.x += f.x; d.z += f.z; }
  else if (vk == VK_NUMPAD2) { d.x -= f.x; d.z -= f.z; }
  else if (vk == VK_NUMPAD4) { d.x -= r.x; d.z -= r.z; }
  else if (vk == VK_NUMPAD6) { d.x += r.x; d.z += r.z; }
  else if (vk == VK_NUMPAD7) { d.y += 1.0f; }
  else if (vk == VK_NUMPAD9) { d.y -= 1.0f; }
  else return 0;
  d.x *= step; d.y *= step; d.z *= step;
  nav_move_apply(&d);
  return 1;
}

/* 把 from 位置上的点（0.35 m 内的全部）挪到 to，连带改清单里的坐标和跳链 /
 * 接面网场景物体。撤销 / 重做 node move 用；不再压新的修改条目。 */
int nav_move_point(const V3* from, const V3* to) {
  P g = navfix_point_graph();
  int i, n, hit = 0;
  if (!g || !from || !to) return 0;
  n = nav_count(g);
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    V3 q;
    if (!nd) continue;
    nav_pos(nd, &q);
    if (nav_d2(&q, from) < 0.1225f) { nav_put_pos(nd, to); hit++; }
  }
  if (!hit) return 0;
  nav_move_edits(from, to);
  nav_move_jump_gos(from, to);
  nav_move_nodelink_gos(from, to);
  editor_dirty_nav();
  g_visDirty = 1;
  return 1;
}

/* ---- 挖面：直接从面里删三角形（2026-12-14）----------------------------
 * 以前是「删除区」记录 + 运行时禁节点，两套说法打架：文件里有洞、面网里没洞、
 * 补块还补不进去。现在只有一种：按 5 就把这个半径内的底座三角形删掉，
 * 立刻写回 navmesh.bin（写前备份），navedit.txt 不再记 cut。
 * 只删底座；补块三角形不动，要删补块走「删除补块」。
 * A* 里还是旧面，要重进图才认。 */
static int g_cutThrough;
void nav_cut_set_through(int on) { g_cutThrough = on ? 1 : 0; }
int  nav_cut_through(void) { return g_cutThrough; }

void nav_cut_here(float r) {
  V3 t;
  float dy = g_cutThrough ? NAVCUT_DY_ANY : NAVCUT_DY_DEF;
  int nb = 0, nk = 0;
  if (g_navSearch) { toast_bad("成品档只读：要挖面，用控制台「编辑中」档启动"); return; }
  if (!g_nmVerts || !g_nmTris || g_nmTN <= 0) { toast_bad("面网还没就绪"); return; }
  if (!cam_point(&t)) { toast_bad("准星没打到面"); return; }
  nmrect_cut_probe(&t, r, dy, &nb, &nk);
  if (!nb) {
    V3 a;
    if (nmrect_cut_anchor(&t, &a)) {
      int nb2 = 0, nk2 = 0;
      nmrect_cut_probe(&a, r, dy, &nb2, &nk2);
      if (nb2 > 0) {
        elog("navcut: 准星 (%.2f %.2f %.2f) 附近没有面，锚到最近三角形 (%.2f %.2f %.2f)",
             t.x, t.y, t.z, a.x, a.y, a.z);
        t = a;
        nb = nb2;
        nk = nk2;
      }
    }
  }
  if (nb <= 0) {
    if (nk > 0)
      toast_bad("这块是补块，不是 bin 里的可走面；要删走「删除补块」");
    else
      toast_bad("这里没有可走的面。地底 / 夹层的面，先开「挖穿」再按 5");
    elog("navcut: miss (%.2f %.2f %.2f) r=%.2f dy=%.1f base=%d block=%d",
         t.x, t.y, t.z, r, dy, nb, nk);
    return;
  }
  ed_step();
  nmrect_cut_push_undo(&t, r, dy);
  if (!nmrect_cut_mesh(&t, r, dy, &nb, &nk)) {
    toast_bad("这块没删掉（面网没变）");
    return;
  }
  if (!nmrect_write_base_bin())
    toast_bad("已挖掉 %d 个三角形，但写 navmesh.bin 失败，看日志", nb);
  else
    toast_ok("已挖掉 %d 个可走面三角形%s，已写回 navmesh.bin；重进图生效", nb,
             g_cutThrough ? "（挖穿）" : "");
  g_nmDirty = 1;
  g_visDirty = 1;
  elog("navcut: cut (%.2f %.2f %.2f) r=%.2f dy=%.1f -> 删 %d 三角（补块跳过 %d）",
       t.x, t.y, t.z, r, dy, nb, nk);
}

static P nodelink_type(void) {
  P cls;
  if (g_nlType) return g_nlType;
  cls = find_cls("Pathfinding", "NodeLink");
  if (!cls || !x_class_get_type || !x_type_get_object) return 0;
  g_nlType = x_type_get_object(x_class_get_type(cls));
  return g_nlType;
}
static int make_nodelink(V3 a, V3 b) {
  P goA, goB, ta, tb, nl, t = nodelink_type();
  if (!t) return 0;
  goA = new_go("UCF_NodeLink");
  goB = new_go("UCF_NodeLinkEnd");
  if (!goA || !goB) return 0;
  UCF_SET_ACTIVE(goA, 0, 0);
  UCF_SET_ACTIVE(goB, 0, 0);
  ta = get_tr(goA);
  tb = get_tr(goB);
  if (!ta || !tb) return 0;
  ((set_pos_t)RVA(R_SET_POS))(ta, a, 0);
  ((set_pos_t)RVA(R_SET_POS))(tb, b, 0);
  nl = ((addcomp_t)RVA(R_ADDCOMP))(goA, t, 0);
  if (!nl) return 0;
  *(P*)((char*)nl + 0x20) = tb;              /* end */
  *(float*)((char*)nl + 0x24) = 1.0f;        /* costFactor */
  *(unsigned char*)((char*)nl + 0x28) = 0;   /* oneWay */
  *(unsigned char*)((char*)nl + 0x29) = 0;   /* deleteConnection */
  ((void (*)(P, void*))RVA(R_NL_APPLY))(nl, 0);
  UCF_SET_ACTIVE(goA, 1, 0);
  UCF_SET_ACTIVE(goB, 1, 0);
  nav_nl_vis_add(a, b);
  if (g_nlGoN < NLSEEN_MAX) {
    g_nlGo[g_nlGoN].p = a;
    g_nlGo[g_nlGoN].q = b;
    g_nlGo[g_nlGoN].go = goA;
    g_nlGo[g_nlGoN].end = goB;
    g_nlGo[g_nlGoN].nl = nl;
    g_nlGoN++;
  }
  return 1;
}
/* 场景里所有 NodeLink（原生 + 插件补的）都扫一遍，填可视化端点表。
 * 原生节点是场景组件，不会经过 make_nodelink，只能这样找。 */
int nav_nodelink_vis_refresh(void) {
  P t = nodelink_type(), arr;
  int n, i, made = 0;
  g_nlVisN = 0;
  if (!t) return 0;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(t, 1, 0);
  if (!arr) return 0;
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0 || n > 4096) return 0;
  for (i = 0; i < n && g_nlVisN < NL_VIS_MAX; i++) {
    P c = *(P*)((char*)arr + 0x10 + i * 4), end;
    V3 a, b;
    if (!c || !mem_ok(c, 0x28) || !uobj_live(c)) continue;
    if (*(unsigned char*)((char*)c + 0x29)) continue;   /* deleteConnection：已标记删除（原生，本次会话） */
    end = *(P*)((char*)c + 0x20);          /* NodeLink.end (Transform) */
    if (!end || !mem_ok(end, 0x10) || !uobj_live(end)) continue;
    if (!comp_pos(c, &a)) continue;
    ((get_pos_t)RVA(R_GET_POS_INJ))(end, &b, 0);
    nav_nl_vis_add(a, b);
    made++;
  }
  return made;
}
static P hg_obj(void) {
  P a = navfix_astar(), hg;
  if (!a || !pr_readable((char*)a + ASTAR_HG_OFF, 4)) return 0;
  hg = *(P*)((char*)a + ASTAR_HG_OFF);
  return pr_readable(hg, 0x20) ? hg : 0;
}
static int node_area(P node) {
  P hg = hg_obj(), arr;
  unsigned idx;
  if (!hg || !node || !pr_readable((char*)node + 0x10, 4)) return -1;
  arr = *(P*)((char*)hg + 0x10);         /* HierarchicalGraph.areas */
  if (!arr || !pr_readable(arr, 0x20)) return -1;
  idx = (*(unsigned*)((char*)node + 0xC) >> 1) & 0x1FFFF;
  if ((int)idx >= *(int*)((char*)arr + 0xC)) return -2;
  return *(int*)((char*)arr + 0x10 + (int)idx * 4);
}
/* 对外只读版：给诊断日志判断「起点和终点是不是同一块」。
 * A* 的路径终点必须和起点同块（PathNNConstraint.constrainArea），
 * 不同块时它会把终点静默换成同块里离目标最近的点（也就是正下方那一层）。 */
int nav_node_area(P node) { return node_area(node); }
/* 一次进图只打两行：补边前、补边后。看 pg 和 nm 的编号是不是同一组 */
static void area_report(const char* tag) {
  P hg = hg_obj(), pg = navfix_point_graph(), nm;
  V3 p;
  float d = 0.0f;
  int n, k, idxs[4], len;
  char line[260];
  if (!hg) { elog("area: %s (no hierarchicalGraph)", tag); return; }
  n = pg ? nav_count(pg) : 0;
  if (n <= 0) { elog("area: %s comps=%d (no point nodes)", tag, *(int*)((char*)hg + 0x48)); return; }
  idxs[0] = 0; idxs[1] = n / 3; idxs[2] = (2 * n) / 3; idxs[3] = n - 1;
  len = snprintf(line, sizeof line, "area: %s comps=%d pgN=%d", tag,
                 *(int*)((char*)hg + 0x48), n);
  for (k = 0; k < 4; k++) {
    P node = nav_node(pg, idxs[k]);
    int a, an = -9;
    if (!node) continue;
    a = node_area(node);
    nav_pos(node, &p);
    nm = navfix_nearest_navmesh_node(&p, 6.0f, &d);
    if (nm) an = node_area(nm);
    len += snprintf(line + len, sizeof line - len, " #%d=%d/nm%d", idxs[k], a, an);
    if (len > (int)sizeof line - 40) break;
  }
  elog("%s", line);
}
static int nav_floodfill(const char* tag) {
  static int off = -1;
  P hg, cls, m;
  void* exc = 0;
  if (off < 0) off = cfg_bool("nm_floodfill", 1) ? 0 : 1;
  if (off) { elog("floodfill: %s skipped (nm_floodfill=0)", tag); return 0; }
  hg = hg_obj();
  if (!hg) { elog("floodfill: %s no hierarchicalGraph", tag); return 0; }
  cls = *(P*)hg;
  m = (x_class_get_method_from_name && cls)
        ? x_class_get_method_from_name(cls, "RecalculateAll", 0) : 0;
  if (!m || !x_runtime_invoke) { elog("floodfill: RecalculateAll() 没找到"); return 0; }
  /* 分量表寻路线程也在读（GraphNode.Area），改之前先把队列停住 */
  {
    P pp = nav_pp();
    int lockId = 0;
    if (pp) lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
    x_runtime_invoke(m, hg, 0, &exc);
    if (pp) ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
  }
  if (exc) { elog("floodfill: %s RecalculateAll 抛异常", tag); return 0; }
  elog("floodfill: %s ok (comps=%d)", tag, *(int*)((char*)hg + 0x48));
  return 1;
}

/* 手动接面网：这条线对应的点是不是已经建过（按坐标 0.35 m 认）。 */
static int nav_manual_seen(const V3* p) {
  int i;
  for (i = 0; i < g_nlSeenN; i++)
    if (nav_d2(&g_nlSeenP[i], p) < 0.1225f) return 1;
  return 0;
}
static void nav_manual_seen_add(const V3* p) {
  if (g_nlSeenN < NLSEEN_MAX) g_nlSeenP[g_nlSeenN++] = *p;
}
/* 删掉接面网后把「这条已经建过」的标记一起摘掉：否则图重扫时
 * nav_apply_nodelinks 会以为还建着，不再补这条线。 */
static void nav_manual_seen_drop(const V3* p) {
  int i, j = 0;
  for (i = 0; i < g_nlSeenN; i++) {
    if (nav_d2(&g_nlSeenP[i], p) < 0.1225f) continue;
    if (j != i) g_nlSeenP[j] = g_nlSeenP[i];
    j++;
  }
  g_nlSeenN = j;
}
/* 清单里有没有这个点的 nodelink 行（防重复加）。 */
static int nav_manual_line_has(const V3* p) {
  int i;
  for (i = 0; i < g_manualN; i++)
    if (nav_d2(&g_manual[i], p) < 0.1225f) return 1;
  return 0;
}
/* 删掉这个点的 nodelink 行（就地压实 g_manual / g_manualT / g_manualTOn）。
 * 2026-12-06：旧行没连上时「重接」要替掉它；只在成功接上之后才调用，
 * 用户取消（Esc）时内存里的旧行保持不动。 */
static int nav_manual_line_drop(const V3* p) {
  int i, j = 0, n = 0;
  for (i = 0; i < g_manualN; i++) {
    if (nav_d2(&g_manual[i], p) < 0.1225f) { n++; continue; }
    if (j != i) {
      g_manual[j] = g_manual[i];
      g_manualT[j] = g_manualT[i];
      g_manualTOn[j] = g_manualTOn[i];
    }
    j++;
  }
  g_manualN = j;
  return n;
}
/* 按「起点 + 目标」删草稿行：一个点可能有多条接面网（连到不同楼层 / 面片），
 * 删除入口对准哪条就只删哪条。没有目标列的老行按起点删。 */
static int nav_manual_line_drop_target(const V3* p, const V3* q) {
  int i, j = 0, n = 0, match = 0;
  if (!p) return 0;
  if (q) {
    for (i = 0; i < g_manualN; i++) {
      if (nav_d2(&g_manual[i], p) > 0.1225f) continue;
      if (g_manualTOn[i] && nav_d2(&g_manualT[i], q) <= 2.25f) { match = 1; break; }
    }
  }
  for (i = 0; i < g_manualN; i++) {
    int drop = 0;
    if (nav_d2(&g_manual[i], p) <= 0.1225f) {
      if (match) drop = g_manualTOn[i] && nav_d2(&g_manualT[i], q) <= 2.25f;
      else drop = !g_manualTOn[i];
    }
    if (drop) { n++; continue; }
    if (j != i) {
      g_manual[j] = g_manual[i];
      g_manualT[j] = g_manualT[i];
      g_manualTOn[j] = g_manualTOn[i];
    }
    j++;
  }
  g_manualN = j;
  return n;
}
/* 这个点当前有没有连到别的图（面网）：连接表里出现「类不同」的节点。
 * 可视化（ed_vis.c read_nav）判「紫线」用的是「目标不在点图里 + 读得到」，
 * 这里按类指针判断，不依赖可视化重建过没有，菜单里能立刻用。 */
static int nav_point_has_foreign_link(P pn) {
  P cons = 0, pc;
  int n, i;
  if (!pn || !mem_ok(pn, 0x10)) return 0;
  pc = *(P*)pn;
  n = nav_conn_get(pn, &cons);
  if (n <= 0 || !cons) return 0;
  for (i = 0; i < n; i++) {
    P o = *(P*)((char*)cons + 0x10 + i * 12);
    if (!o || !mem_ok(o, 0x10)) continue;
    if (*(P*)o != pc) return 1;
  }
  return 0;
}

/* 2026-12-04：把「贴在矮沿上的录制点」抬到人机真正站立的那层面。
 * 现象：玩家录跳链时站在矮沿上（脚底 8.27），人机从上面那层走过来（9.65），
 * 两者水平位置几乎重合、差 1.2~1.4 m，于是人机永远「最近节点不是跳链起点」，站着不跳。
 * 做法：对每个点图节点，在它上方 1.0 m 处找面网节点（半径 1.2 m）；
 * 找到且高差在 0.30~1.60 m 之间，就把点抬到那个高度。只抬不降。 */
static int nav_lift_points_to_surface(P g) {
  int i, n = nav_count(g), lifted = 0;
  if (!g || n <= 0 || !navfix_our_navmesh_ready()) return 0;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i), nm;
    V3 p, probe;
    float d = 0.0f;
    if (!nd) continue;
    nav_pos(nd, &p);
    probe.x = p.x;
    probe.y = p.y + 1.0f;
    probe.z = p.z;
    nm = navfix_nearest_navmesh_node(&probe, 1.2f, &d);
    if (!nm) continue;
    {
      V3 q;
      nav_pos(nm, &q);
      if (q.y - p.y < 0.30f || q.y - p.y > 1.60f) continue;
      p.y = q.y;
      nav_put_pos(nd, &p);
      lifted++;
      if (lifted <= 12)
        elog("naved: 点 #%d 抬到脚下那层面 %.2f -> %.2f（原来是矮沿）", i, q.y - p.y, q.y);
    }
  }
  if (lifted) elog("naved: %d 个点抬到了人机站立面（差 0.3~1.6 m 的那批）", lifted);
  return lifted;
}

/* keep 包里的 node del / node move：原生点不新建，只把图上的点标死或换位置。
 * 2026-12-05：以前 keep 整段跳过删除，删掉的原生点重进图就复活；移点也没有落盘格式。
 * 要在加点之后、套边之前做：移点得能匹配到同一份文件里新增的点，边按坐标找节点。
 * 重复调用要安全（图被重扫后重套、同图再套一次）：删过的点不可走、移过的点源位置
 * 已经空了，都会跳过。 */
static int nav_apply_keep_point_edits(P g, int n) {
  int i, kill = 0, moved = 0;
  if (!g || n <= 0 || n > NAV_MAXN) return 0;
  memset(g_navDead, 0, (size_t)n);
  g_navDeadN = n;
  /* 1) 按文件顺序回放 node del / node move。坐标是当时的，顺序有意义：
   *    「先移点 A->B、再删 B」必须按这个顺序做，反过来删 B 时点上还什么都没有。 */
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int k;
    if (e->kind == NMOVEP) {
      k = nav_find(g, &e->a, NAV_MOVE_EPS);
      if (k < 0 || k >= n) continue;                        /* 已经移过 / 源位置没有点 */
      if (nav_find(g, &e->b, NAV_MOVE_EPS) >= 0) continue;  /* 目标位置已经有点 */
      nav_put_pos(nav_node(g, k), &e->b);
      nav_move_jump_gos(&e->a, &e->b);
      nav_move_nodelink_gos(&e->a, &e->b);
      moved++;
    } else if (e->kind == NDEL) {
      k = nav_find_any(g, &e->a, 0.35f);
      if (k < 0 || k >= n) continue;
      if (!nav_walk(nav_node(g, k))) continue;              /* 已经删过 */
      if (g_navDead[k]) continue;
      g_navDead[k] = 1;
      nav_set_walk(nav_node(g, k), 0);   /* 后面的 del / move 立刻看到它已死 */
      kill++;
    }
  }
  /* 2) 切完：活点摘掉指向死点的边，死点统一挪到地下（和 nav_apply_core 同一套）。 */
  if (kill) {
    for (i = 0; i < n; i++) {
      if (g_navDead[i]) continue;
      nav_conn_filter_dead(nav_node(g, i));
    }
    for (i = 0; i < n; i++) {
      P nd;
      V3 p;
      if (!g_navDead[i]) continue;
      nd = nav_node(g, i);
      if (!nd) continue;
      nav_pos(nd, &p);
      p.y -= NAV_DEAD_DY;
      nav_put_pos(nd, &p);
    }
  }
  if (kill || moved)
    elog("naved: keep: %d native node(s) deleted, %d moved", kill, moved);
  return kill + moved;
}

static int nav_apply_grow(P g) {
  P pp, nd;
  int i, n, killed = 0, made = 0, skipped = 0, ops = 0, lockId, already;
  unsigned long long gt0 = ucf_perf_us(), ga = 0, gb = 0;
  int keep = g_nedKeep;           /* keep：原生点原样保留，只新增节点 */
  if (!g) return 0;
  /* 2026-11-27 纯面图：点图是插件现场补的、这份草稿又是空白/grow —— 把这张图的可走面摘掉。
   * 不摘的话人机「脚下最近节点」永远落在三角网上（A* 多图不跨图连边），画的点等于没画。 */
  if (!keep && g_pgSynthetic && !g_pgNmDropped) {
    if (navfix_drop_navmesh()) g_pgNmDropped = 1;
  }
  n = nav_count(g);
  /* n == 0 也允许：0 点图（飓风危城）正是 grow 唯一能用的场景 */
  if (n < 0 || n > NAV_MAXN) { elog("naved: grow skipped: bad node count %d", n); return 0; }
  /* 图被游戏就地重扫（对象没换、节点数回到原生）：旧的交换作废，按新图重新换。 */
  if (!keep && g_growSwapped && n != g_growMade) nav_grow_swap_free();
  /* 同一张图只新建一次：重套 / 重新应用只补点、边和新建的跳链，不再加点 */
  already = (g == g_growGraph && nav_count(g) == g_growBase + g_growMade);
  if (ucf_perf_enabled())
    ucf_perf_log("grow.begin native_n=%d edits=%d keep=%d already=%d swapped=%d", n, g_nedN, keep, already, g_growSwapped);
  if (!already) {
    pp = nav_pp();
    if (!pp) {                      /* AstarPath.Awake 还没跑完：下一个 tick 再来 */
      elog("naved: grow waiting: pathProcessor not ready yet");
      return -1;
    }
    ga = ucf_perf_us();
    lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.lock ms=%.3f", (double)(gb - ga) / 1000.0);
    /* 1) grow：把 nodes 数组整个换成空数组（O(1)），原数组用 GC 句柄存住。
     *    不再逐个禁用 786 个原生点 + 清连接，进图不会卡一下；原生连接表也没动过。
     *    换不了（没有 array_new / gchandle）才退回老的逐点禁用。
     *    keep 整段跳过：原生点一个都不碰。 */
    ga = ucf_perf_us();
    if (!keep) killed = nav_grow_swap(g);
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.swap ms=%.3f native_disabled=%d", (double)(gb - ga) / 1000.0, killed);
    if (!keep && !g_growSwapped) {
      ga = ucf_perf_us();
      for (i = 0; i < n; i++) {
        V3 p;
        nd = nav_node(g, i);
        if (!nd) continue;
        if (nav_walk(nd)) killed++;
        nav_set_walk(nd, 0);
        nav_conn_clear(nd);
        /* 关键：游戏取「脚下最近的节点」当寻路起点用的是
         *     AstarPath.GetNearest(Vector3)   == NNConstraint.None（不看可走性）
         * （Bot.UpdateNearestGraphNode 0xB33260 的单参重载，2026-11-20 IDA 核对）
         * 死点留在原地会一直赢过新点：实测 seed 图里 b0 near=43/0 next=43/0，
         * 人机认了个不可走的原生点，于是再也不动。这里把死点挪到地下 5000 m，
         * 索引和连接表都不动，只是不再参与就近查询（边早就清空了）。 */
        nav_pos(nd, &p);
        p.y -= NAV_DEAD_DY;
        nav_put_pos(nd, &p);
      }
      gb = ucf_perf_us();
      if (ucf_perf_enabled()) ucf_perf_log("grow.disable_loop ms=%.3f n=%d", (double)(gb - ga) / 1000.0, n);
    }
    /* 2) 新建点：AddNode 自己扩 nodes 数组、分配 nodeIndex、注册到每条 PathHandler */
    ga = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.addnodes.begin edits=%d", g_nedN);
    for (i = 0; i < g_nedN; i++) {
      NAVED* e = &g_ned[i];
      if (e->kind != NADD) continue;
      if (!nav_grow_node(g, &e->a)) { skipped++; continue; }
      made++;
      if (ucf_perf_enabled() && (made % 256) == 0) {
        gb = ucf_perf_us();
        ucf_perf_log("grow.addnodes.progress made=%d skipped=%d at_edit=%d ms=%.3f", made, skipped, i, (double)(gb - ga) / 1000.0);
      }
    }
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.addnodes.done made=%d skipped=%d ms=%.3f", made, skipped, (double)(gb - ga) / 1000.0);
    if (!made && !keep) {
      elog("naved: grow WARNING: no 'node add' lines - this map now has 0 walkable nodes; "
           "bots will stand until the file has points");
    }
  }
  /* 2.5) keep：删点 / 移点（2026-12-05）。放在加点之后、套边之前：
   *      同文件新增的点也能被 node move 匹配到，边仍然按最终坐标连。 */
  if (keep) {
    ga = ucf_perf_us();
    nav_apply_keep_point_edits(g, nav_count(g));
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.keep_edits ms=%.3f", (double)(gb - ga) / 1000.0);
  }
  if (already) {
    /* 同一张图重套：只补新加/改过的录制边；不重连，也不动 NodeLink。 */
    ga = ucf_perf_us();
    ops = nav_apply_edges_ex(g, 0);
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.reapply_edges ms=%.3f changed=%d", (double)(gb - ga) / 1000.0, ops);
    ga = ucf_perf_us();
    ops += nav_apply_jumps(g);   /* 后加的跳链也要补建，不能只补边 */
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.reapply_jumps ms=%.3f total_ops=%d", (double)(gb - ga) / 1000.0, ops);
    elog("naved: %s already applied on this graph (%d base + %d new); edges+jumps (%d)",
         keep ? "keep" : "grow", g_growBase, g_growMade, ops);
    return ops;
  }
  /* 3) 查表树 + 边（边按坐标匹配，必须在点建完之后）。
   * nav_refresh 会按 maxDistance 自动连一圈；grow 只认录制边，
   * 所以先让它把查找树建好，再把自动边全部清掉，最后只套文件里的 edge add。 */
  ga = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("grow.refresh.begin nodes=%d", nav_count(g));
  nav_refresh(g);
  gb = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("grow.refresh ms=%.3f nodes=%d", (double)(gb - ga) / 1000.0, nav_count(g));
  if (!keep)
  {
    ga = ucf_perf_us();
    for (i = 0; i < nav_count(g); i++) nav_conn_clear(nav_node(g, i));
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.clear_auto_edges ms=%.3f nodes=%d", (double)(gb - ga) / 1000.0, nav_count(g));
  }
  ga = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("grow.edges.begin edits=%d nodes=%d", g_nedN, nav_count(g));
  if (!keep && g_growSwapped && made > 0 && nav_count(g) == made) {
    int bops = nav_apply_edges_grow_batch(g, made);
    if (bops >= 0) ops = bops;
    else {
      if (ucf_perf_enabled()) ucf_perf_log("edges.batch.unavailable fallback=linear");
      ops = nav_apply_edges_ex(g, 0);
    }
  } else {
    if (ucf_perf_enabled()) ucf_perf_log("edges.batch.unavailable fallback=linear reason=not_pure_grow");
    ops = nav_apply_edges_ex(g, 0);
  }
  gb = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("grow.edges.done ms=%.3f changed=%d", (double)(gb - ga) / 1000.0, ops);
  ga = ucf_perf_us();
  ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
  gb = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("grow.unlock ms=%.3f", (double)(gb - ga) / 1000.0);
  g_growGraph = g;
  g_growBase = (g_growSwapped && !keep) ? 0 : n;   /* grow 换数组后底图就是 0 点 */
  g_growMade = made;
  /* 跳链放在解锁之后：建 GameObject / AddComponent 会触发 Unity 的 Awake，
   * 在 Lock 窗口里做等于把寻路线程和主线程对锁。 */
  ga = ucf_perf_us();
  { int jops = nav_apply_jumps(g); ops += jops;
    gb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("grow.jumps ms=%.3f changed=%d", (double)(gb - ga) / 1000.0, jops);
  }
  if (ucf_perf_enabled())
    ucf_perf_log("grow.done total_ms=%.3f made=%d edges_ops=%d nodes=%d", (double)(gb - gt0) / 1000.0, made, ops, nav_count(g));
  elog("naved: %s: %d native %s, %d new nodes, %d adds skipped, %d edges "
       "(graph %d -> %d nodes)", keep ? "keep" : "grow",
       keep ? n : killed, keep ? "kept" : "disabled", made, skipped, ops,
       (g_growSwapped && !keep) ? 0 : n, nav_count(g));
  return made + ops;
}

/* 运行中加一个点：grow / keep 包里原生槽位全占着，借不到空槽，必须真·新建；
 * 其它情况（正式版 / 增量测试包）仍然借空槽位。返回 nodeIndex，失败 -1。
 * 2026-11-26：借不到就明确拒绝（不偷偷切 keep、不越权新建）——
 * 但**必须在屏幕上说清楚为什么**（以前只有控制台日志，菜单里按 5 看着像没反应）。 */
int nav_add_live(P g, const V3* p) {
  P pp, nd;
  int lockId, idx;
  if (g_nedGrow && g_packName[0] && nav_grow_enabled()) {
    pp = nav_pp();
    if (!pp) { toast_bad("加点失败：寻路还没就绪，等一秒再试"); return -1; }
    lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
    nd = nav_grow_node(g, p);
    ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
    if (!nd) { toast_bad("加点失败：AddNode 没成功（看游戏日志）"); return -1; }
    if (g == g_growGraph) g_growMade++;   /* 让「同一张图只新建一次」的判据继续成立 */
    /* 2026-12-11：AddNode 追加在 nodes 数组末尾，真实下标就是 nodeCount-1。
     * 不能返回 PointNode.nodeIndex（节点 +0x8）：这一版 A* 给它的是全图计数器，
     * 实测 blank 图第 204 个点 AddNode 之后读回来是 1497（日志「node added idx=1497」）。
     * 拿它当数组下标会越界取到空，连边全落到 0 号点上 —— 梯子的竖直链和上下接地点
     * 就是这么一条都没建成的（日志「climb: #1 nodes=4 anchors=187/190」，两个 anchor
     * 都是它自己的节点）。这里改成从数组末尾取，再按指针核对一次。 */
    idx = nav_count(g) - 1;
    if (idx < 0 || nav_node(g, idx) != nd) {
      int k, nn = nav_count(g);
      idx = -1;
      for (k = 0; k < nn; k++) {
        if (nav_node(g, k) == nd) { idx = k; break; }
      }
      if (idx < 0) {
        elog("naved: AddNode 之后在 nodes 里找不到这个点（count=%d）：后面的连边会失败", nn);
        return -1;
      }
    }
    return idx;
  }
  idx = nav_add_node(g, p);
  if (idx >= 0) return idx;
  /* 借不到空槽位：屏幕中央说明原因 + 怎么办 */
  if (!g_nedPath[0] || !g_packName[0])
    toast_bad("加不了点：本图没有空槽位，也没有可写的点图草稿（测试包是别的图的）");
  else
    toast_bad("本图 %d 个点全都可走、没有空槽位：先删一个点，或用 keep 测试包",
               nav_count(g));
  return -1;
}
/* ---- 梯子节点链 ---------------------------------------------------------
 * 生成 N 个竖直节点，相邻双向连；底/顶各接最近可走节点。
 * 生成节点不写 node add / edge add，删除也不写 node del；climb 行是唯一记录。 */
static int climb_is_our_node(const CLIMB* c, int idx) {
  int i;
  for (i = 0; i < c->nodeN; i++) if (c->nodeIdx[i] == idx) return 1;
  return 0;
}

static int climb_find_anchor(P g, CLIMB* c, const V3* pos, int* out, V3* outp) {
  int i, best = -1, any = -1;
  V3 anyP;
  float bd = 2.5f * 2.5f, bdAny = 1.5f * 1.5f;
  for (i = 0; i < nav_count(g); i++) {
    P nd = nav_node(g, i);
    V3 q;
    float d2;
    if (!nd || !nav_walk(nd)) continue;
    if (climb_is_our_node(c, i)) continue;
    nav_pos(nd, &q);
    d2 = nav_d2(pos, &q);
    if (d2 < bdAny) { bdAny = d2; any = i; anyP = q; }
    if (d2 >= bd) continue;
    if (edge_blocked(*pos, q)) continue;
    bd = d2;
    best = i;
    if (outp) *outp = q;
  }
  if (best < 0 && any >= 0) {
    best = any;
    if (outp) *outp = anyP;
    elog("climb: anchor fallback to nearest node within 1.5 m (wall ray blocked)");
  }
  if (out) *out = best;
  return best >= 0;
}

void climb_drop_nodes(CLIMB* c) {
  P g;
  int i;
  if (!c) return;
  g = navfix_point_graph();
  if (g && c->nodeN > 0) elog("climb: #%d drop %d node(s)", c->id, c->nodeN);
  if (g) {
    for (i = 0; i < c->nodeN; i++) {
      P nd = nav_node(g, c->nodeIdx[i]);
      if (!nd) {
        int j = nav_find_any(g, &c->nodePos[i], 0.5f);
        if (j >= 0) nd = nav_node(g, j);
      }
      if (nd) nav_kill_node(g, nd);
    }
    nav_refresh(g);
  }
  c->nodeN = 0;
  c->live = 0;
  c->anchorBot = c->anchorTop = -1;
}

int climb_build_nodes(CLIMB* c) {
  P g;
  int i, n, idx, made[CLIMB_MAX_NODE], nm = 0;
  V3 p;
  if (!c) return 0;
  g = navfix_point_graph();
  if (!g || nav_count(g) <= 0) return 0;
  climb_drop_nodes(c);
  n = (int)floorf(c->h / c->step) + 1;
  if (c->h - (float)(n - 1) * c->step > 0.25f) n++;
  if (n < 2) n = 2;
  if (n > CLIMB_MAX_NODE) n = CLIMB_MAX_NODE;
  for (i = 0; i < n; i++) {
    p = c->p;
    p.y += (float)i * c->step;
    if (p.y > c->p.y + c->h) p.y = c->p.y + c->h;
    idx = nav_add_live(g, &p);
    if (idx < 0) {
      int j;
      for (j = 0; j < nm; j++) {
        P nd = nav_node(g, made[j]);
        if (nd) nav_kill_node(g, nd);
      }
      nav_refresh(g);
      c->nodeN = 0;
      c->live = 0;
      elog("climb: #%d build failed: 空槽位用完，或 AddNode 没落进 nodes 数组", c->id);
      return 0;
    }
    made[nm++] = idx;
    c->nodeIdx[i] = idx;
    c->nodePos[i] = p;
    c->nodeN = nm;
  }
  for (i = 0; i + 1 < n; i++)
    nav_edge(g, nav_node(g, made[i]), nav_node(g, made[i + 1]), 1);
  c->anchorBot = c->anchorTop = -1;
  if (climb_find_anchor(g, c, &c->p, &c->anchorBot, &c->anchorBotP))
    nav_edge(g, nav_node(g, made[0]), nav_node(g, c->anchorBot), 1);
  if (climb_find_anchor(g, c, &c->nodePos[n - 1], &c->anchorTop, &c->anchorTopP))
    nav_edge(g, nav_node(g, made[n - 1]), nav_node(g, c->anchorTop), 1);
  nav_refresh(g);
  /* 2026-12-11：新节点和新边挂上去之后必须重算分量表（HierarchicalGraph）。
   * A* 的终点约束按 GraphNode.Area 只认起点所在的分量：分量表还是加边之前那份时，
   * 梯子顶上的点会被判成「另一个分量」，F8 直接报
   * Couldn't find a node close to the end point（就是「没连通」）。 */
  nav_floodfill("climb");
  c->live = 1;
  c->pending = 0;
  c->tried = 0;
  elog("climb: #%d nodes=%d idx=%d..%d anchors=%d/%d", c->id, n,
       made[0], made[n - 1], c->anchorBot, c->anchorTop);
  return 1;
}

static int nav_apply_core(P g) {
  int i, n, kill = 0, revived = 0, skipped = 0, moved = 0, ok = 0;
  if (!g) return 0;
  n = nav_count(g);
  if (n <= 0) { elog("naved: graph is empty (0 nodes), nothing to edit"); return 0; }
  if (n > NAV_MAXN) { elog("naved: graph too big (%d > %d), skipped", n, NAV_MAXN); return 0; }
  memset(g_navDead, 0, (size_t)n);
  g_navDeadN = n;
  /* 1) 删点：只标不可走 */
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int k;
    if (e->kind != NDEL) continue;
    k = nav_find_any(g, &e->a, 0.35f);
    if (k >= 0 && k < n && !g_navDead[k]) { g_navDead[k] = 1; kill++; ok++; }
  }
  if (kill) {
    /* 2) 活点：摘掉指向死点的边（每点最多重分配一次连接表）。 */
    for (i = 0; i < n; i++) {
      P nd;
      if (g_navDead[i]) continue;
      nd = nav_node(g, i);
      if (nd) nav_conn_filter_dead(nd);
    }
    /* 3) 死点置不可走 + 挪到地下 5000 m。
     *    连接表保留（带野指针的 bot 指过来也不会越界），但**位置必须挪走**：
     *    游戏用 AstarPath.GetNearest(pos)（NNConstraint.None，不看可走性）取脚下最近节点，
     *    死点留在原地就会一直抢走人机的起点（2026-11-20 grow 实测 near=43/0，人机全程站桩）。
     *    被 node add 借回去的槽位会重新写坐标，所以借点/撤销都不受影响。 */
    for (i = 0; i < n; i++) {
      P nd;
      V3 p;
      if (!g_navDead[i]) continue;
      nd = nav_node(g, i);
      if (!nd) continue;
      nav_set_walk(nd, 0);
      nav_pos(nd, &p);
      p.y -= NAV_DEAD_DY;
      nav_put_pos(nd, &p);
    }
  }
  /* 4) 加点：只借被删掉的槽位，绝不 append（append 出来的 nodeIndex 会越界） */
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    if (e->kind != NADD) continue;
    if (nav_find(g, &e->a, 0.35f) >= 0) continue;        /* 这里已经有可走的点 */
    if (nav_revive_slot(g, &e->a) < 0) { skipped++; continue; }
    revived++; ok++;
  }
  /* 5) 移点：NMOVE 是会话级贴地（先找新位置），NMOVEP 是落盘的 node move
   *    （先找原位置）。重套（图被游戏重扫）后位置不能丢，否则撤销栈里的记录
   *    和图上对不上。 */
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int k;
    if (e->kind != NMOVE && e->kind != NMOVEP) continue;
    if (e->kind == NMOVEP) {
      k = nav_find_any(g, &e->a, NAV_MOVE_EPS);
      if (k < 0) k = nav_find_any(g, &e->b, NAV_MOVE_EPS);
    } else {
      k = nav_find_any(g, &e->b, 0.35f);
      if (k < 0) k = nav_find_any(g, &e->a, 0.35f);
    }
    if (k < 0) continue;
    nav_put_pos(nav_node(g, k), &e->b);
    moved++;
  }
  if (!kill && !revived && !moved) return nav_apply_edges(g);   /* 只是连边/断边 */
  nav_refresh(g);
  ok += nav_apply_edges(g);
  elog("naved: applied in place: %d disabled, %d revived, %d moved, %d adds skipped (graph stays %d nodes)",
       kill, revived, moved, skipped, n);
  return ok;
}
/* ---- 蹲走表：录制里蹲着走的路点（node add 第 5 列）-------------------------
 * 进图套完点后按坐标把节点指针记下来；crouch_walk_tick（ed_sample.c）每 ~100 ms
 * 拿人机的 gNode_Nearset / gNode_Next 来查。重套 / 换图整表重建 ——
 * 节点指针作废也只会查不中，不解引用，不会崩。 */
static P g_cwP[CW_MAX];
static V3 g_cwPos[CW_MAX];   /* 坐标：节点指针对不上时按位置兜底（实测有用，见 crouch_walk_tick） */
static int g_cwN;

int cw_has(P nd) {
  int i;
  if (!nd) return 0;
  for (i = 0; i < g_cwN; i++) if (g_cwP[i] == nd) return 1;
  return 0;
}

/* 位置兜底：离最近一个蹲点水平 rxz、竖直 ry 以内。
 * 节点指针命中是首选（和游戏自己的判据一致），但人机走的图 / 指针变化时
 * 指针会对不上，按位置再兜一层，免得整个功能静默失效。 */
int cw_count(void) { return g_cwN; }
int cw_near(const V3* p, float rxz, float ry) {
  int i;
  if (!p) return 0;
  for (i = 0; i < g_cwN; i++) {
    float dx = p->x - g_cwPos[i].x, dy = p->y - g_cwPos[i].y, dz = p->z - g_cwPos[i].z;
    if (dx * dx + dz * dz <= rxz * rxz && dy <= ry && dy >= -ry) return 1;
  }
  return 0;
}

static int nav_apply_crouch(P g) {
  int i, made = 0, bad = 0;
  g_cwN = 0;
  if (!g) return 0;
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int ia;
    if (e->kind != NADD || !e->crouch) continue;
    ia = nav_find(g, &e->a, 0.35f);
    if (ia < 0) { bad++; continue; }
    if (g_cwN < CW_MAX) {
      g_cwP[g_cwN] = nav_node(g, ia);
      g_cwPos[g_cwN] = e->a;
      g_cwN++;
    }
    made++;
  }
  if (made || bad)
    elog("naved: crouch walk: %d waypoint(s) armed, %d not on graph", made, bad);
  return made;
}

/* 把清单套到活图上；返回实际生效条数 */
static int nav_apply_all(P g) {
  int ok, i;
  unsigned long long at0 = ucf_perf_us(), aa, ab;
  if (g_nedGrow && g_packName[0]) {
    /* 空白地图 / 原版+新增都走 AddNode。借槽位那套已经删掉，所以 UCF_NAVGROW=0
     * 只剩「整包先不套用」这一种含义（按增量套会把原生点当成活的，结果更怪）。 */
    if (!nav_grow_enabled()) {
      elog("naved: grow/keep disabled by UCF_NAVGROW=0; pack not applied");
      g_nedExpect = nav_count(g);
      return 0;
    }
    aa = ucf_perf_us();
    ok = nav_apply_grow(g);
    ab = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("apply.grow total_ms=%.3f ret=%d edits=%d", (double)(ab - aa) / 1000.0, ok, g_nedN);
    if (ok < 0) return ok;            /* grow 还没就绪：本帧不标记已套用 */
  } else {
    aa = ucf_perf_us();
    ok = nav_apply_core(g);
    ab = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("apply.core total_ms=%.3f ret=%d edits=%d native=%d grow=%d", (double)(ab - aa) / 1000.0, ok, g_nedN, nav_count(g), g_nedGrow);
    /* 正式版 / 增量包也要建 jump add：以前只有 grow 包走 nav_apply_jumps，
     * 在 ③ 正式图里加好的跳点重进图就不见了。内部按坐标去重，重套只补新建的。 */
    aa = ucf_perf_us();
    ok += nav_apply_jumps(g);
    ab = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("apply.core_jumps total_ms=%.3f", (double)(ab - aa) / 1000.0);
  }
  aa = ucf_perf_us();
  ok += nav_apply_nodelinks(g);   /* 手动接面网：放在点/边/跳链之后 */
  ab = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("apply.nodelinks total_ms=%.3f manual=%d", (double)(ab - aa) / 1000.0, g_manualN);
  /* node move 的目标也包含跳链 / 接面网的场景物体：它们可能比点图晚就绪，
   * 建完再补挪一次。已经挪到新位置的按旧坐标找不到，不会二次移动。 */
  for (i = 0; i < g_nedN; i++)
    if (g_ned[i].kind == NMOVEP) {
      nav_move_jump_gos(&g_ned[i].a, &g_ned[i].b);
      nav_move_nodelink_gos(&g_ned[i].a, &g_ned[i].b);
    }
  aa = ucf_perf_us();
  nav_apply_crouch(g);            /* 蹲走：点都建好了再按坐标记节点指针（2026-12-03） */
  ab = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("apply.crouch total_ms=%.3f", (double)(ab - aa) / 1000.0);
  g_nedExpect = nav_count(g);
  if (ucf_perf_enabled()) ucf_perf_log("apply.all total_ms=%.3f ret=%d nodes=%d", (double)(ab - at0) / 1000.0, ok, g_nedExpect);
  return ok;
}
/* ---- 交互：加点 / 删点 / 连断边 / 选 A ---- */
/* 准星选点：按「路点到准星射线的垂直距离」挑，不再用「落点 3 m 内最近」。
 *
 * 旧做法先 cam_point() 拿到准星射线打中的那层表面，再找落点 3 m 内的路点。
 * 路点只要不在那一层表面上（台阶边缘、半空、跳点、隔一层楼、方块半嵌在墙里），
 * 落点就和方块差好几米 —— 表现出来就是「准星明明压在方块上却选不中，得把准星
 * 偏到旁边才对得上」。2026-11-26 的日志里连着 6 行 no node near crosshair
 * 就是这个：用户对着方块按了 6 次，第 7 次偏开才删掉。
 *
 * 容差 = 0.45 m + 2% 距离，上限 3 m。方块半边长 0.14 m：近处（3~10 m）大约是
 * 「方块周围 3~4 个方块半径」，远处再按 2% 放宽（60 m 时屏幕上还有 ~26 px 的可瞄
 * 范围，不会因为方块变小就选不中）。既跟手，也不会一按就抓到旁边的点。
 * nearIdx/nearPerp 即使没选中也带回最近的那颗，方便日志写清差多少。 */
int nav_pick_ray(P g, const V3* o, const V3* d, int* nearIdx, float* nearPerp) {
  int i, best = -1, nbest = -1;
  float bestPerp = 1e9f, bestT = 1e9f;
  float nPerp = 1e9f;
  if (!g) return -1;
  for (i = 0; i < nav_count(g); i++) {
    P nd = nav_node(g, i);
    V3 q, v;
    float t, perp, tol;
    if (!nd || !nav_walk(nd)) continue;
    nav_pos(nd, &q);
    v.x = q.x - o->x; v.y = q.y - o->y; v.z = q.z - o->z;
    t = v.x * d->x + v.y * d->y + v.z * d->z;
    if (t < 0.25f) continue;                     /* 相机背后 / 贴脸：屏幕中心没意义 */
    perp = v.x * v.x + v.y * v.y + v.z * v.z - t * t;
    if (perp < 0.0f) perp = 0.0f;
    perp = sqrtf(perp);
    if (perp < nPerp) { nPerp = perp; nbest = i; }
    tol = 0.45f + 0.02f * t;
    if (tol > 3.0f) tol = 3.0f;
    if (perp > tol) continue;
    /* 同样贴住准星时取近的：一前一后两颗点叠在一起，选你看得见的那颗 */
    if (perp < bestPerp - 1e-4f || (perp <= bestPerp + 1e-4f && t < bestT)) {
      bestPerp = perp; bestT = t; best = i;
    }
  }
  if (nearIdx) *nearIdx = best >= 0 ? best : nbest;
  if (nearPerp) *nearPerp = best >= 0 ? bestPerp : nPerp;
  return best;
}

/* 按键选点（A / B / 删点 / 断边 / 贴地 / 跳点两端）：自己算一次准星射线，成功后
 * 顺手把「偏了多少」写进日志 —— 下次再有人反馈选不中，日志能直接看出差几米。 */
static int nav_pick_menu(const char* who, const char* failMsg) {
  V3 o, d;
  int i, nr = -1;               /* 别把变量叫 near：windef.h 里 near/far 是宏 */
  float perp = 0.0f;
  P g = navfix_point_graph();
  if (!g) { elog("%s: no point graph", who); toast_bad("这里没有点图（不在房间里？）"); return -1; }
  if (!cam_xray(&o, &d)) {
    elog("%s: no camera / no crosshair ray", who);
    toast_bad("取不到准星射线（相机没就绪）");
    return -1;
  }
  i = nav_pick_ray(g, &o, &d, &nr, &perp);
  if (i < 0) {
    elog("%s: 准星没压住路点（最近 #%d 偏 %.2f m；屏幕中心射线和 forward 差 %.2f°）",
         who, nr, perp, g_xrAng);
    toast_bad("%s", failMsg ? failMsg : "准星没压住路点");
  } else {
    elog("%s: 准星选中 #%d（偏 %.2f m；屏幕中心射线和 forward 差 %.2f°）", who, i, perp, g_xrAng);
  }
  return i;
}

static void nav_sel_a(void) {
  P g = navfix_point_graph();
  int i;
  if (!g) { elog("naved: no point graph"); return; }
  i = nav_pick_menu("naved: A", "没选到 A：准星对准起点的方块再按 5");
  if (i < 0) return;
  nav_pos(nav_node(g, i), &g_nedA);
  g_nedHasA = 1;
  elog("naved: A selected idx=%d at %.2f %.2f %.2f", i, g_nedA.x, g_nedA.y, g_nedA.z);
}
void nav_add_here(void) {
  P g = navfix_point_graph();
  V3 p;
  int idx, ia = -1;
  if (!g) return;
  if (!cam_point(&p)) {
    elog("naved: no ground under crosshair");
    toast_bad("准星下面没有地面，换个位置再放");
    return;
  }
  ed_step();                  /* 加点 + 自动连边算同一个动作，撤销一次全撤 */
  p.y += 0.05f;
  if (nav_find(g, &p, 0.4f) >= 0) {
    elog("naved: node already exists here");
    toast_bad("这里已经有一个路点了");
    return;
  }
  idx = nav_add_live(g, &p);
  if (idx < 0) { elog("naved: add node failed"); return; }   /* 原因已在屏幕上说明（nav_add_live） */
  nav_push(NADD, &p, 0);
  if (g_nedHasA) {
    ia = nav_find(g, &g_nedA, 1.5f);
    if (ia >= 0) {
      nav_edge(g, nav_node(g, ia), nav_node(g, idx), 1);
      nav_push(EADD, &g_nedA, &p);
      elog("naved: also linked A -> new node");
    }
  }
  nav_refresh(g);
  nav_floodfill("node add");   /* 分量表跟上：新点是单独一块，不重算 A* 会把它当成别的块 */
  elog("naved: node added idx=%d at %.2f %.2f %.2f", idx, p.x, p.y, p.z);
  if (g_nedHasA && ia >= 0) toast_ok("已放路点 #%d (%.1f %.1f %.1f)，并连到 A", idx, p.x, p.y, p.z);
  else toast_ok("已放路点 #%d (%.1f %.1f %.1f)", idx, p.x, p.y, p.z);
}
void nav_del_here(void) {
  P g = navfix_point_graph();
  V3 q;
  int i;
  if (!g) { toast_bad("这里没有点图（不在房间里？）"); return; }
  i = nav_pick_menu("naved: 删点", "没删到：准星对准要删的路点方块再按 5");
  if (i < 0) return;
  ed_step();
  nav_pos(nav_node(g, i), &q);
  nav_kill_node(g, nav_node(g, i));
  if (!nav_drop_add(&q)) {
    nav_push(NDEL, &q, 0);
  } else {
    /* 删的是「本次会话里加的点」：清单里那条 node add（和相关边）已经摘掉。
     * 再压一条 NPOPADD（dir = 摘掉的条目在 g_drop 里的槽位），撤销时把点放回来、
     * 把条目补回清单 —— 以前这里什么都不压，用户按撤销只会弹到更早的一步。 */
    int d = g_dropNext;
    g_dropNext = (g_dropNext + 1) % NAVDROP_MAX;
    g_drop[d] = g_lastDrop;
    g_drop[d].step = g_edStep;
    nav_push(NPOPADD, &q, 0);
    if (g_nedN > 0) g_ned[g_nedN - 1].dir = d;
    elog("naved: 删掉的是自己加的点：%d 条记录已从清单摘掉（撤销可原样放回）", g_lastDrop.n);
  }
  nav_refresh(g);
  nav_floodfill("node del");   /* 删点会断掉一整块，分量表不重算 F8 还是按旧连通块判 */
  wp_hint("删点 (%.1f %.1f %.1f)：可撤销", q.x, q.y, q.z);
  toast_ok("已删路点 (%.1f %.1f %.1f)：可撤销", q.x, q.y, q.z);
  elog("naved: node disabled idx=%d at %.2f %.2f %.2f 未保存（Ctrl+S）", i, q.x, q.y, q.z);
}
void nav_unlink_here(void) {
  P g = navfix_point_graph();
  V3 p, nb[64];
  int i, n, cnt = 0;
  P c = 0;
  if (!g) { elog("wpmenu: no point graph"); toast_bad("这里没有点图（不在房间里？）"); return; }
  i = nav_pick_menu("wpmenu: 断边", "没断到：准星对准要断连线的路点方块");
  if (i < 0) return;
  ed_step();                  /* 一次「断边」= 一组撤销（一个点可能同时断好几条） */
  nav_pos(nav_node(g, i), &p);
  n = nav_conn_get(nav_node(g, i), &c);
  for (int j = 0; j < n && j < 64; j++) {
    P o = *(P*)((char*)c + 0x10 + j * 12);
    if (o) nav_pos(o, &nb[cnt++]);
  }
  for (int j = 0; j < cnt; j++) {
    int k = nav_find(g, &nb[j], 0.35f);
    if (k < 0) continue;
    nav_conn_set(nav_node(g, i), nav_node(g, k), 0);
    nav_conn_set(nav_node(g, k), nav_node(g, i), 0);
    nav_push(EDEL, &p, &nb[j]);
  }
  nav_refresh(g);
  elog("wpmenu: unlinked %d edges", cnt);
  if (cnt <= 0) toast_bad("这个点本来就没有连线，没断到东西");
  else toast_ok("已断开 %d 条连线（可撤销）", cnt);
}

/* 只把点贴到地面（Y 对齐）；水平移动/写盘格式本轮不做。 */
void nav_ground_here(void) {
  P g = navfix_point_graph();
  V3 p, q, ro, rd;
  int i, nr = -1;
  float perp = 0.0f;
  if (!g) { toast_bad("这里没有点图（不在房间里？）"); return; }
  if (!cam_point_ray(&q, &ro, &rd)) {
    elog("wpmenu: 贴地: 准星下没有地面");
    toast_bad("贴地失败：准星下面没有地面");
    return;
  }
  i = nav_pick_ray(g, &ro, &rd, &nr, &perp);
  if (i < 0) {
    elog("wpmenu: 贴地: 准星没压住路点（最近 #%d 偏 %.2f m）", nr, perp);
    toast_bad("贴地失败：准星对准要贴地的路点方块再按 5");
    return;
  }
  ed_step();                  /* 一次贴地 = 一步撤销（别和上一条编辑并成一组） */
  nav_pos(nav_node(g, i), &p);
  {
    /* 贴地以前完全不进撤销栈：按「撤销一步」会去撤上一条别的编辑，贴过的点不动。
     * 记成 NMOVE（a = 原坐标 / b = 新坐标，只在会话里，不落盘）。 */
    V3 oldp = p;
    p.y = q.y + 0.05f;
    if (fabsf(oldp.y - p.y) < 0.01f) {
      elog("wpmenu: node already at ground y=%.2f (no change)", p.y);
      toast_bad("这个点已经在地面高度了（y=%.1f），没有变化", p.y);
      return;
    }
    nav_put_pos(nav_node(g, i), &p);
    nav_push(NMOVE, &oldp, &p);
    wp_hint("贴地 y %.1f -> %.1f（会话级，不落盘）", oldp.y, p.y);
    nav_refresh(g);
    toast_ok("已贴地：y %.1f -> %.1f（会话级，Ctrl+S 不落盘）", oldp.y, p.y);
    elog("wpmenu: node grounded to y=%.2f (session only; 撤销可还原)", p.y);
  }
}

/* A 已选时，把 A 和准星点按 g_wpPath 连一条边。 */
void nav_link_one(void) {
  P g = navfix_point_graph();
  V3 q;
  int i, ia;
  if (!g) { elog("wpmenu: no point graph"); toast_bad("这里没有点图（不在房间里？）"); return; }
  if (g_wpLinkStep == 1) {
    nav_sel_a();                       /* 成败都在里面弹字 */
    if (g_nedHasA) g_wpLinkStep = 2;
    elog("wpmenu: link step=%d A=%d", g_wpLinkStep, g_nedHasA);
    return;
  }
  if (!g_nedHasA) {
    elog("wpmenu: select A first");
    g_wpLinkStep = 1;
    toast_bad("先选 A：准星对准起点方块按 5");
    return;
  }
  i = nav_pick_menu("wpmenu: 连边 B", "没连上：准星对准 B 点的方块再按 5");
  if (i < 0) return;
  ia = nav_find(g, &g_nedA, 1.5f);
  if (ia < 0) {
    elog("wpmenu: A disappeared, select again");
    g_nedHasA = 0;
    g_wpLinkStep = 1;
    toast_bad("A 已经不在图上了，重新选一次 A");
    return;
  }
  if (ia == i) {
    elog("wpmenu: A 和准星是同一个点（自环跳过）；换个点继续，Esc 结束连线");
    toast_bad("A 和准星是同一个点：换个点再连");
    return;                         /* 保持连续连线，不要退回主菜单 */
  }
  nav_pos(nav_node(g, i), &q);
  ed_step();                  /* 一次「连一条边」= 一步撤销 */
  /* 注意：一次连边只压一条 EADD，和加点时自动连的边不同（那条在 nav_add_here 里同组）。 */
  if (g_wpPath == 1) {
    nav_conn_set(nav_node(g, ia), nav_node(g, i), 1);
    nav_conn_set(nav_node(g, i), nav_node(g, ia), 0);
    nav_push_dir(EADD, &g_nedA, &q, 1);
    elog("wpmenu: edge A->B");
  } else {
    nav_conn_set(nav_node(g, ia), nav_node(g, i), 1);
    nav_conn_set(nav_node(g, i), nav_node(g, ia), 1);
    nav_push(EADD, &g_nedA, &q);
    elog("wpmenu: edge A<->B");
  }
  nav_refresh(g);
  /* 2026-12-11：手动加的边也要重算分量表，否则紧接着按 F8 还是按旧分量判，
   * 终点会被当成「另一个连通块」（Couldn't find a node close to the end point）。 */
  nav_floodfill("link");
  {
    float d = sqrtf(nav_d2(&g_nedA, &q));
    const char* w = (g_wpPath == 1) ? "A→B 单向" : "双向";
    toast_ok("已连边 %s：%.1f m（A 已前进到终点）", w, d);
  }
  /* 2026-11-20 连续编辑：连完一条不退出连线模式，A 自动前进到刚落下的 B，
   * 接着点下一个就连 B->下一个（画折线不用重复选 A）；Esc 才结束，1-2 换方向，3 接面网。 */
  g_nedA = q;
  g_nedHasA = 1;
  g_wpLinkStep = 2;
  elog("wpmenu: A 前进到 (%.2f %.2f %.2f)；继续点下一个连边，Esc 结束", q.x, q.y, q.z);
}

/* 手动给范围内的点打 tag（不改扫描，仅当前会话；markers 里存一条 tag 记录）。 */
void nav_set_tag(P nd, int tag) {
  unsigned fl;
  if (!nd) return;
  fl = *(unsigned*)((char*)nd + 0x0C);
  fl = (fl & ~0x1F00000u) | (((unsigned)tag & 0x1Fu) << 19);
  *(unsigned*)((char*)nd + 0x0C) = fl;
}

void bot_rebind_after_apply(void) {
  P arr, bt;
  int i, n, cleared = 0, gmFixed = 0, gmOld = -1;
  bt = bot_type_get();
  if (!bt) { elog("rebind: Bot 类型没准备好"); return; }
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr) { elog("rebind: bots 数组为空"); return; }
  n = *(int*)((char*)arr + 0xC);
  if (n < 0 || n > 256) { elog("rebind: 数量异常 %d", n); return; }
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4);
    if (!b) continue;
    *(P*)((char*)b + 0x80) = 0;          /* path */
    *(P*)((char*)b + 0x88) = 0;          /* gNode_Nearset */
    *(P*)((char*)b + 0x8C) = 0;          /* gNode_Next */
    *(P*)((char*)b + 0xC8) = 0;          /* nextJumpStartNode */
    *(P*)((char*)b + 0xCC) = 0;          /* nextJumpLink */
    *(float*)((char*)b + 0xB8) = 0.0f;   /* nextFindPathTime */
    {
      /* 2026-12-02 19:40：Seeker.graphMask 决定哪些图参与寻路。游戏场景里的
       * Seeker 序列化值只含图 0（点图），运行时新挂的面网是图 1，被它挡在外面。
       * 人机站在面网上，起点被硬塞到 1.8 m 外的点图孤立块，A* 直接 Error。
       * 全部改成 -1（不限制），面网和点图都能用。 */
      P sk = *(P*)((char*)b + 0x78);
      if (sk && *(int*)((char*)sk + 0x20) != -1) {
        if (gmOld < 0) gmOld = *(int*)((char*)sk + 0x20);
        *(int*)((char*)sk + 0x20) = -1;
        gmFixed++;
      }
    }
    cleared++;
  }
  elog("rebind: 清空 %d 只人机的节点引用（下一帧重新找路），graphMask 修正 %d 只（原值 %d）",
       cleared, gmFixed, gmOld);
}

/* 2026-12-26：路线因面网等待超时先装了点图时，点面连接和抬点当时都做不了。
 * 保留一次性补做机会：面网节点扫描出来后重跑同一套 nav_apply_nodelinks /
 * nav_lift_points_to_surface，再重算连通分量并让 Bot 重找路。正常等到面网就绪
 * 才安装的路线不置位，后续 tick 只做一次整数判断。 */
static void nav_surface_late_tick(P g) {
  int links, lifted;
  if (!g_nedLateSurface || !g || !g_nedApplied) return;
  if (!navfix_our_navmesh_ready()) return;
  g_nedLateSurface = 0;
  links = nav_apply_nodelinks(g);
  lifted = nav_lift_points_to_surface(g);
  if (links || lifted) {
    g_visDirty = 1;
    nav_floodfill("late-surface");
    area_report("late-surface");
    bot_rebind_after_apply();
  }
  elog("naved: late surface sync: %d nodelink(s) built, %d point(s) lifted", links, lifted);
}

void nav_edit_tick(void) {
  P g;
  int n, ops, made = 0;
  unsigned long long na, nb, ni0 = 0;
  if (!ed_init()) return;
  g = navfix_point_graph();
  nav_cmd_tick(g);            /* 控制台命令：运行中切包 / 重读 / 保存 */
  if (!g && (g_packName[0] || g_navSearch || nav_pg_test())) {
    /* 2026-11-27 纯面图（胜利广场 / 死亡擂台）：场景 A* 里连 PointGraph 都没有，
     * 插件没有 AddNode 的地方。选着测试包（或 UCF_PG_TEST=1 试验）时现场补一张，
     * 补上之后就和飓风危城一样是「0 点图 + grow」。 */
    g = navfix_add_point_graph();
    if (g) {
      made = 1;                 /* 下面「图变了」那段会清标记，补完再置位 */
      elog("naved: 本图没有 PointGraph，已现场补一张（0 节点，走 grow）");
    }
  }
  if (!g) { g_nedGraph = 0; g_nedApplied = 0; g_nedWaitN = -1; g_nedLateSurface = 0; g_baseSig = 0; g_baseSigN = 0; nav_grow_swap_free(); return; }
  if (g != g_nedGraph) {
    /* 换图 / 图被重建：内存里的点图改动不再对得上，直接作废（和退房间同一原则） */
    if (g_dirtyNav && g_nedN)
      elog("naved: 点图对象换了，丢弃未保存的 %d 项编辑 -- 只有 Ctrl+S 才会落盘", g_nedN);
    g_dirtyNav = 0;
    g_nedGraph = g;
    g_nedApplied = 0;
    g_nedWaitN = -1;
    g_nedHasA = 0;
    g_nedN = 0;
    ed_history_reset();
    g_nedBlank = 0;
    g_nedGrow = 0;
    g_nedKeep = 0;
    g_nedPath[0] = 0;
    g_growGraph = 0;     /* 换图：grow 记录只对旧图有效 */
    g_growBase = 0;
    g_growMade = 0;
    g_nlVisN = 0;        /* 换图：可视化端点表也清空 */
    g_nlSeenN = 0;       /* 换图：手动接面网随旧场景销毁，重新建 */
    g_nlGoN = 0;         /* 换图：插件建的 NodeLink 场景对象跟着旧场景销毁 */
    g_manualN = 0;       /* 换图：手动行从新图文件重新读 */
    g_jumpSeenN = 0;     /* 换图：跳链只对旧图建过一次，新图要重来 */
  g_nativeJumpLogged = 0;
    g_packSkip = 0;      /* 换图：让下一张图重新判断一次，并在日志里各记一行 */
    nav_base_free();     /* 旧图的快照只对旧图有效 */
    nav_grow_swap_free();/* grow 换出去的原数组句柄也只对旧图有效 */
    navfix_pg_reset();   /* 换图：纯面图补 PointGraph 的「试过一次」也清掉 */
    g_pgSynthetic = 0;   /* 换图：补图 / 摘可走面只对旧图有效（补完当场会再置 1） */
    g_pgNmDropped = 0;
    g_fpGraph = 0;       /* 指纹的原生点数只对这张图有效 */
    g_fpBaseN = -1;
    g_nedZeroTicks = 0;
    g_nedLateSurface = 0;
    g_baseSig = 0;
    g_baseSigN = 0;
  }
  if (made) g_pgSynthetic = 1;   /* 这一 tick 刚补的图：标记要盖过上面的清零 */
  n = nav_count(g);
  if (!g_nedApplied) {
    /* 控制台「生成并安装」发来的 apply：包名、指纹、文件都在命令里点名了，
     * 不用再等零点图 / 节点数稳定（grow 图以前要多等 5+1 拍 ≈ 1.5 s 才动，
     * 点完按钮游戏里要过两秒才变，看着像没生效）。 */
    int forced = g_nedForceApply;
    g_nedForceApply = 0;
    g_nedLateSurface = 0;      /* 本次安装重新决定要不要补面网；上一轮待补标记作废 */
    if (!forced) {
      /* 0 节点图只能靠 grow：它不需要原生槽位。图可能还没扫出来，所以要求
       * 「文件里有 grow + 连续 5 帧都是 0」才放行，避免空图瞬间误建点。 */
      if (n <= 0) {
        int has_mesh, fast_ready = 0;
        if (!nav_zero_grow_ready()) { g_nedZeroTicks = 0; return; }
        has_mesh = nav_final_has_navmesh();
        /* 2026-12-26 修正：可走面是否等待，与 PointGraph 是不是插件补的无关。
         * 飓风危城的 PointGraph 是场景原生0节点图，g_pgSynthetic=0；它的
         * final\navmesh.bin 由 nm_load_tick 稍后在主线程读盘、扫描、注册节点。
         * 只要最终路线目录附带面网，就必须等面网节点就绪，否则 nav_apply_nodelinks
         * 整段跳过（实测39条全没建，人机不去守卫点），nav_lift_points_to_surface也失效。
         * nm_path 被用户关闭或面网失败时最多等40拍（约10秒），超时后先装点图，
         * 由 g_nedLateSurface 记下，面网真正就绪时再补接面网和抬点。 */
        if (has_mesh && cfg_bool("nm_path", 1) && !navfix_our_navmesh_ready()) {
          if (g_nedZeroTicks < 40) {
            g_nedZeroTicks++;
            if (ucf_perf_enabled()) ucf_perf_log("nav.wait_navmesh ticks=%d ready=0", g_nedZeroTicks);
            return;
          }
          if (g_nedZeroTicks == 40) {
            g_nedZeroTicks = 41;
            elog("naved: navmesh not ready after 40 ticks; install point route now, surface links will retry when ready");
          }
        }
        /* 面网已就绪，或本图没有可走面：g_pgSynthetic=1 的纯面图/空图成品路线
         * 由用户身份直接放行。已有面网的图在就绪这一拍同时放行，不再多等五拍。 */
        if (ucf_user_mode() && g_pgSynthetic) {
          fast_ready = 1;
        } else if (has_mesh && navfix_our_navmesh_ready()) {
          fast_ready = 1;
        }
        if (fast_ready) {
          g_nedZeroTicks = 5;
          g_nedWaitN = n;
          if (ucf_perf_enabled()) ucf_perf_log("nav.fast_ready synthetic=%d nodes=0 wait_ticks=0 navmesh_ready=%d", g_pgSynthetic, has_mesh ? 1 : 0);
        } else if (++g_nedZeroTicks < 5) return;
      } else {
        g_nedZeroTicks = 0;
      }
      if (n != g_nedWaitN) { g_nedWaitN = n; return; }  /* 等两跳稳定 */
    } else {
      g_nedZeroTicks = 0;
      g_nedWaitN = n;
    }
    if (g != g_fpGraph || g_fpBaseN < 0) {                 /* 图稳定了：记下原生点数 */
      g_fpGraph = g;
      g_fpBaseN = n;
    }
    nav_fp(g_nedFp, sizeof(g_nedFp));
    ni0 = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("nav.plan n=%d fp=%s skippack=%d forced=%d search=%d growflag=%d packdir=%s",
                   n, g_nedFp, g_packFp[0] ? 1 : 0, forced, g_navSearch, g_nedGrow, g_packName);
    /* 测试包只对一张图生效：指纹不符就整包跳过（宁可不动，也别改错图） */
    if (g_packFp[0] && strcmp(g_packFp, g_nedFp) != 0) {
      if (!g_packSkip) {
        g_packSkip = 1;
        elog("pack: skip %s (want fp %s, current %s)", g_packName, g_packFp, g_nedFp);
        pack_stat();
      }
      g_nedPath[0] = 0;
      g_nedBlank = 0;
      /* 跳过也拍一张：之后运行中切到匹配的包还能还原。用户身份没有切包入口，
       * 不为永远不会改的原生图做快照。 */
      if (!ucf_user_mode()) nav_base_take(g);
      g_nedApplied = 1;      /* 本次进图不再重试；换图时 g_nedGraph 变了会重来 */
      return;
    }
    if (g_packSkip) { g_packSkip = 0; pack_stat(); }
    CreateDirectoryA(g_dir, 0);
    CreateDirectoryA(g_navDir, 0);
    if (g_navSearch) {
      /* 成品档：按这张图的指纹去 <packRoot>\<图>\<sub>\ 里找 */
      char folder[160] = {0};
      int found;
      na = ucf_perf_us();
      found = nav_find_fp_file(g_packRoot, g_navSub, g_nedFp,
                               g_nedPath, sizeof g_nedPath, folder, sizeof folder);
      nb = ucf_perf_us();
      if (ucf_perf_enabled())
        ucf_perf_log("nav.lookup ms=%.3f found=%d folder=%s", (double)(nb - na) / 1000.0, found, found ? folder : "");
      if (found) {
        if (strcmp(folder, g_mapDirName) != 0) {
          /* 换图：markers.txt 也跟着这张图走，重读一次（先 reset 掉上一张图的标记） */
          na = ucf_perf_us();
          snprintf(g_mapDirName, sizeof g_mapDirName, "%s", folder);
          reset_markers();
          mk_set_path();
          snprintf(g_mkFp, sizeof g_mkFp, "%s", g_nedFp);
          load_file();
          nb = ucf_perf_us();
          if (ucf_perf_enabled())
            ucf_perf_log("nav.markers_load ms=%.3f n=%d file=%s", (double)(nb - na) / 1000.0, g_n, g_file);
          elog("markers: 成品档 -> %s", g_file);
        }
      } else {
        g_nedPath[0] = 0;      /* 这张图没有成品：什么都不套（= 原版） */
        if (g_mapDirName[0]) {
          na = ucf_perf_us();
          g_mapDirName[0] = 0;
          reset_markers();
          mk_set_path();
          g_mkFp[0] = 0;
          load_file();
          nb = ucf_perf_us();
          if (ucf_perf_enabled())
            ucf_perf_log("nav.markers_clear ms=%.3f n=%d", (double)(nb - na) / 1000.0, g_n);
        }
      }
    } else {
      sprintf(g_nedPath, "%s\\%s.txt", g_navDir, g_nedFp);
    }
    /* 2026-12-26：没找到本图路线，且用户身份没有测试包/编辑可套时，
     * 这张图从头到尾都不会被插件改动。直接标记完成并返回，保留 100% 原生路网：
     * 不拍快照、不反复算连接签名（运输船实测每跳 76~83 ms，共四跳）、不做射线过滤。
     * 判据只看当前图有没有路线 g_nedPath；g_packName 可能还是上一张成品的名字，
     * 不能再拿它判断（实测从死亡隧道回到运输船时，旧条件让原生图又白拍了快照）。 */
    if (ucf_user_mode() && !g_nedPath[0]) {
      g_nedApplied = 1;
      if (ucf_perf_enabled()) {
        nb = ucf_perf_us();
        ucf_perf_log("nav.bypass reason=no_final_for_user fp=%s nodes=%d plan_ms=%.3f", g_nedFp, n, (double)(nb - ni0) / 1000.0);
      }
      return;
    }
    /* grow 用数组交换套底图，不需要连接快照，也不用等连接铺完：文件头是 grow/blank
     * 就直接往下走，进图后原版路网只闪最多两跳（4 Hz 约 0.5 s）。
     * keep / 增量才要等连接表稳定并拍快照（运行中还原靠它）。 */
    if (!nav_file_is_grow(g_nedPath)) {
      {
        unsigned sig;
        na = ucf_perf_us();
        sig = nav_conn_sig(g);
        nb = ucf_perf_us();
        if (ucf_perf_enabled())
          ucf_perf_log("nav.snapshot_check sig_ms=%.3f nodes=%d same=%d stable=%d scanning=%d", (double)(nb - na) / 1000.0, n, sig == g_baseSig, g_baseSigN, astar_scanning());
        if (astar_scanning() || sig != g_baseSig) {
          g_baseSig = sig;
          g_baseSigN = 0;
          return;
        }
        if (++g_baseSigN < 3) return;
      }
      na = ucf_perf_us();
      nav_base_take(g);   /* 先拍原生底图，再套文件；切包时才能还原 */
      nb = ucf_perf_us();
      if (ucf_perf_enabled())
        ucf_perf_log("nav.base_snapshot ms=%.3f nodes=%d", (double)(nb - na) / 1000.0, n);
    }
    na = ucf_perf_us();
    if (g_nedPath[0]) nav_edit_load(g_nedPath);
    nb = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("nav.edit_load ms=%.3f edits=%d path=%s", (double)(nb - na) / 1000.0, g_nedN, g_nedPath[0] ? g_nedPath : "(none)");
    /* 防御：套文件前如果内存里已经有未保存的点图编辑（进图第一秒就加点的极端情况），
     * 它们会被文件内容覆盖；清掉脏标记，别让后面 Ctrl+S 拿空清单去删文件。 */
    if (g_dirtyNav) {
      elog("naved: 套用磁盘内容前有未保存的点图编辑，已被覆盖（Ctrl+S 才能保留）");
      g_dirtyNav = 0;
    }
    if ((g_nedBlank || g_nedGrow) && !g_packName[0]) {
      g_nedBlank = 0;
      g_nedGrow = 0;
      g_nedKeep = 0;
      elog("naved: ignore blank/grow/keep (only a test pack may replace the base)");
    }
    g_nedBaseN = n;
    na = ucf_perf_us();
    ops = nav_apply_all(g);
    nb = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("nav.apply_all ms=%.3f ops=%d nodes=%d", (double)(nb - na) / 1000.0, ops, nav_count(g));
    if (ops < 0) { g_nedWaitN = -1; return; }   /* grow 要等 A* 就绪：下一帧重来 */
    g_nedApplied = 1;
    g_nedLateSurface = nav_final_has_navmesh() && cfg_bool("nm_path", 1) && !navfix_our_navmesh_ready();
    if (g_nedLateSurface) elog("naved: route installed before navmesh ready; surface links queued for late sync");
    g_visDirty = 1;                /* 新点立刻重画，别等下一次别的事件把可视化标脏 */
    pack_stat();
    na = ucf_perf_us();
    bot_rebind_after_apply();
    nb = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("nav.bot_rebind ms=%.3f", (double)(nb - na) / 1000.0);
    /* grow 只认录制边：xray 会按视线删掉录制边并改清单，别自动动它。
     * 原生图 / 增量包仍保留这道过滤。 */
    if (!g_nedGrow) {
      na = ucf_perf_us();
      int rm = nav_ray_filter(g);
      nb = ucf_perf_us();
      if (ucf_perf_enabled())
        ucf_perf_log("nav.ray_filter ms=%.3f removed=%d", (double)(nb - na) / 1000.0, rm);
      elog("xray: 直线被挡的边删掉 %d 条", rm);
    }
    /* 2026-12-02 21:10：图建完了，但 A* 的连通分量表还是 Scan 那一刻的旧数据。
     * 终点节点必须和起点同分量（PathNNConstraint.constrainArea），不重算的话
     * 二楼的守卫点永远查不到 -> Couldn't find a node close to the end point。 */
    /* 2026-12-04：所有按坐标匹配的东西（边 / 跳链 / 接面网）都建完了，最后再把
     * 「贴在矮沿上的点」抬到人机站立面。放早了会把坐标匹配置乱。 */
    na = ucf_perf_us();
    { int lifted = nav_lift_points_to_surface(g);
      nb = ucf_perf_us();
      if (ucf_perf_enabled())
        ucf_perf_log("nav.lift_surface ms=%.3f lifted=%d nodes=%d", (double)(nb - na) / 1000.0, lifted, nav_count(g));
    }
    na = ucf_perf_us();
    { int ff = nav_floodfill("cross-graph");
      nb = ucf_perf_us();
      if (ucf_perf_enabled())
        ucf_perf_log("nav.floodfill ms=%.3f ret=%d", (double)(nb - na) / 1000.0, ff);
    }
    na = ucf_perf_us();
    area_report("after-links");
    nb = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("nav.area_report ms=%.3f", (double)(nb - na) / 1000.0);
    /* 2026-11-28：A* 的 PointGraph.Scan() 会把节点当"子对象"重建 —— 我们的点不是，
     * 一调就把图清成 0 节点（实测 NRE 6104）。射线过滤改为自己做（按边打），不调 Scan。 */
    if (ops) elog("naved: applied %d/%d edits on %s (nodes %d -> %d)%s%s",
                  ops, g_nedN, g_nedFp, g_nedBaseN, nav_count(g),
                  g_nedBlank ? " [blank base]" : "", g_nedKeep ? " [keep native]" : "");
    else if (g_nedN || g_nedKeep)
      elog("naved: %d edits loaded, 0 effective on %s (nodes %d)%s",
           g_nedN, g_nedFp, nav_count(g), g_nedKeep ? " [keep native]" : "");
    else elog("naved: no edit file for %s (dir %s)", g_nedFp, g_navDir);
    if (ucf_perf_enabled()) {
      nb = ucf_perf_us();
      ucf_perf_log("nav.install.done total_ms=%.3f nodes=%d", (double)(nb - ni0) / 1000.0, nav_count(g));
    }
    return;
  }
  /* 每条图对象只在上面 !g_nedApplied 分支安装一次；运行期不再轮询核对整图，
   * 也不自动重套。换图由 g != g_nedGraph 重置，编辑操作直接改图。
   * 不要恢复定时全量核对：沙漠灰205 的 3216 点 × 6172 边在用户模式下
   * 单次就要约 120 ms 主线程时间，会造成每约 4 秒一次的可感知卡顿。 */
  nav_surface_late_tick(g);
}
