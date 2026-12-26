/* ed_probe.c - 人机探针、寻路诊断、寻路探针（只读，不改数据）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_probe.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static BPOS g_bp[32];


/* ---- 2026-11-19 人机探针：排查「路线通了人机还是不动」 -----------------
 * 每 ~5 s 打一行：AstarPath 的吸附半径、bot 数、前 3 个 bot 的位置 /
 * 最近可走节点距离 / 当前 path 点数 / 敌人 / stopAllBot。
 * ucf_mod.json 里 "bot_probe": false 可关。 */
static int g_prOn = -1;


/* ---- 2026-12-02 寻路探针：diag 只说「没路径」，这里直接问 A* 为什么 ----
 * 进图 25 秒后跑一次，三组对照：
 *   ① 点图第 0 点 -> 点图最后一点   同图，验证点图自己通不通
 *   ② 点图最后一点 -> 守卫点        同图，验证守卫点所在连通块
 *   ③ 人机脚下最近面网点 -> 守卫点  跨图，验证末端接面网补的边
 * 只走 BFS，沿 GraphNode.connections 判断「图连不连」。
 * 2026-12-02 18:44：原来还直驱 ABPath 证明「A* 给不给路」，实测必闪退
 * （ABPath 是池化对象，缺 Seeker 回调上下文，手搓 Construct/CalculateStep 会崩），已删除。 */
static unsigned char g_probeSeen[65536];

static P g_probeQ[8192];

/* 2026-12-04：人机起不起跳，只看「当前最近节点 == 跳链起点」（Bot.JumpCheck 第一道门）。
 * 人机的 transform 比脚底高 1.34 m，面网节点在脚底那一层，所以两者天然差 1.34 m；
 * 点图节点必须比面网节点更近，GetNearest 才会选中它，否则人机只会走、永远不跳。
 * 日志里 nearKind 这一列就是判这个：mesh + nearD 偏大 = 站在面上，跳链没戏。 */
static const char* pr_node_kind(P g, P nd) {
  int i, n = g ? nav_count(g) : 0;
  if (!nd) return "-";
  for (i = 0; i < n; i++) if (nav_node(g, i) == nd) return "point";
  return "mesh";
}

/* ---- 本文件内部用的前置声明 ---- */
static int pr_walk_count(P g);
static float pr_near_walk(P g, const V3* p, P* out);
static void diag_gn(P nd, int* idx, int* walk);
static int nav_probe_reach(P start, P target);


int pr_readable(P p, size_t n) {
  MEMORY_BASIC_INFORMATION m;
  if (!p) return 0;
  if (!VirtualQuery(p, &m, sizeof m)) return 0;
  (void)n;
  return m.State == MEM_COMMIT && !(m.Protect & (PAGE_NOACCESS | PAGE_GUARD));
}

static int pr_walk_count(P g) {
  int n = g ? nav_count(g) : 0, i, c = 0;
  for (i = 0; i < n; i++) { P nd = nav_node(g, i); if (nd && nav_walk(nd)) c++; }
  return c;
}

static float pr_near_walk(P g, const V3* p, P* out) {
  int n = g ? nav_count(g) : 0, i;
  float best = 1e9f;
  P bn = 0;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    V3 q;
    float dx, dy, dz, d;
    if (!nd || !nav_walk(nd)) continue;
    nav_pos(nd, &q);
    dx = q.x - p->x; dy = q.y - p->y; dz = q.z - p->z;
    d = dx * dx + dy * dy + dz * dz;
    if (d < best) { best = d; bn = nd; }
  }
  if (out) *out = bn;
  return bn ? sqrtf(best) : -1.0f;
}

void bot_probe(void) {
  P arr, g = navfix_point_graph();
  unsigned char st = 0;
  int n, i, cnt = 0, shown = 0;
  if (g_prOn < 0) g_prOn = cfg_bool("bot_probe", 1) ? 1 : 0;
  if (!g_prOn) return;
  /* 场景刚切完的头几帧别碰 walkable 节点数组；12 tick ≈ 3 s 后连接表已重建 */
  if (g_sceneAge < 12) return;
  if (!g_prBotType) {
    g_prBotCls = find_cls("", "Bot");
    if (!g_prBotCls || !x_class_get_type) { elog("probe: Bot class not found"); g_prOn = 0; return; }
    g_prBotType = x_type_get_object ? x_type_get_object(x_class_get_type(g_prBotCls)) : 0;
    if (x_class_get_field_from_name) g_prStopFld = x_class_get_field_from_name(g_prBotCls, "stopAllBot");
    if (!g_prBotType) { elog("probe: Bot type missing"); g_prOn = 0; return; }
  }
  if (g_prStopFld && x_field_static_get_value) x_field_static_get_value(g_prStopFld, &st);
  /* 蹲点静态表：我们建的 18 个点有没有被游戏收进 SpareList_BL/GR */
  {
    P ccls = find_cls("", "Bot_CrouchPos");
    if (ccls && x_class_get_field_from_name && x_field_static_get_value) {
      P fb = x_class_get_field_from_name(ccls, "SpareList_BL");
      P fg = x_class_get_field_from_name(ccls, "SpareList_GR");
      P lb = 0, lg = 0;
      if (fb) x_field_static_get_value(fb, &lb);
      if (fg) x_field_static_get_value(fg, &lg);
      elog("probe: crouchList BL=%d GR=%d",
           pr_readable(lb, 0x20) ? *(int*)((char*)lb + 0xC) : -1,
           pr_readable(lg, 0x20) ? *(int*)((char*)lg + 0xC) : -1);
    }
  }
  /* 回合状态：gameRoundOver 为真时游戏会停掉人机的寻路/行动 */
  {
    P gcls = find_cls("", "GameManager");
    P ff = (gcls && x_class_get_field_from_name)
             ? x_class_get_field_from_name(gcls, "<gameRoundOver>k__BackingField") : 0;
    unsigned char ro = 0;
    if (ff && x_field_static_get_value) {
      x_field_static_get_value(ff, &ro);
      elog("probe: gameRoundOver=%d", (int)ro);
    }
  }
  {
    P acls = find_cls("", "AstarPath"), af, a = 0;
    if (acls && x_class_get_field_from_name && x_field_static_get_value) {
      af = x_class_get_field_from_name(acls, "active");
      if (af) x_field_static_get_value(af, &a);
      if (a) elog("probe: astar=%p maxNearest=%.2f fullGetNearest=%d scanOnStart=%d walk=%d/%d",
                  a, *(float*)((char*)a + 0x30), *(unsigned char*)((char*)a + 0x35),
                  *(unsigned char*)((char*)a + 0x34), pr_walk_count(g), g ? nav_count(g) : -1);
    }
  }
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_prBotType, 1, 0);
  if (!arr) { elog("probe: bots array null (stop=%d)", (int)st); return; }
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0) n = 0;
  if (n > 64) n = 64;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4);
    P tr, nn = 0, path, enemy = 0, ei;
    V3 p;
    float d;
    int pts = -1;
    if (!b || !uobj_live(b)) continue;
    cnt++;
    if (shown >= 16) continue;   /* 2026-12-04：3 个不够——8 人机里第 5 个卡住就一条日志都没有 */
    tr = ((get_tr_t)RVA(R_COMP_TR))(b, 0);   /* Component.get_transform：传 GameObject 那个会崩 */
    if (!tr) continue;
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &p, 0);
    d = g ? pr_near_walk(g, &p, &nn) : -1.0f;
    path = *(P*)((char*)b + 0x80);
    if (pr_readable(path, 0x40) && pr_readable(*(P*)((char*)path + 0x2C), 0x20)) {
      P lst = *(P*)((char*)path + 0x2C);
      pts = *(int*)((char*)lst + 0xC);
    }
    ei = *(P*)((char*)b + 0x28);
    if (pr_readable(ei, 0x40)) enemy = *(P*)((char*)ei + 0x0C);
    {
      P acts = *(P*)((char*)b + 0x58);
      P sa = *(P*)((char*)b + 0x64);
      P gnear = *(P*)((char*)b + 0x88);
      P gnext = *(P*)((char*)b + 0x8C);
      int an = pr_readable(acts, 0x20) ? *(int*)((char*)acts + 0xC) : -1;
      int isS = -1, over = -1, reach = -1;
      float enemyD = -1.0f;
      float spd = -1.0f;
      char names[200];
      V3 tp;
      int k2;
      names[0] = 0;
      tp.x = tp.y = tp.z = 0.0f;
      if (pr_readable(sa, 0x30)) {
        isS = *(unsigned char*)((char*)sa + 0x10);
        tp.x = *(float*)((char*)sa + 0x14);
        tp.y = *(float*)((char*)sa + 0x18);
        tp.z = *(float*)((char*)sa + 0x1C);
        over = *(unsigned char*)((char*)sa + 0x20);
        reach = *(unsigned char*)((char*)sa + 0x21);
      }
      /* 行为名：actionList 里每个 BotActionBase 的类名（Saunter / GoCrouchPos / CrabStep ...） */
      if (pr_readable(acts, 0x20)) {
        P items = *(P*)((char*)acts + 0x8);
        int ai, cnt2 = an > 10 ? 10 : an;
        if (pr_readable(items, 0x20)) {
          for (ai = 0; ai < cnt2; ai++) {
            P o = *(P*)((char*)items + 0x10 + ai * 4);
            const char* nm = "?";
            if (pr_readable(o, 0x10)) nm = type_name(*(P*)o);
            if (ai) strncat(names, ",", sizeof names - strlen(names) - 1);
            strncat(names, nm, sizeof names - strlen(names) - 1);
          }
        }
      }
      if (enemy && pr_readable(ei, 0x40)) enemyD = *(float*)((char*)ei + 0x28);
      /* 速度：同一 bot 两次采样间的水平位移 / 时间 */
      for (k2 = 0; k2 < 32; k2++) if (g_bp[k2].bot == b) break;
      if (k2 == 32) {
        for (k2 = 0; k2 < 32; k2++) if (!g_bp[k2].bot) {
          g_bp[k2].bot = b; g_bp[k2].p = p; g_bp[k2].t = GetTickCount(); break;
        }
      }
      if (k2 < 32) {
        unsigned dt = GetTickCount() - g_bp[k2].t;
        if (dt > 200) {
          float dx = p.x - g_bp[k2].p.x, dz = p.z - g_bp[k2].p.z;
          spd = sqrtf(dx * dx + dz * dz) / ((float)dt / 1000.0f);
          g_bp[k2].p = p; g_bp[k2].t = GetTickCount();
        }
      }
      {
        /* 2026-11-24：给 beh 行补「是否在地面 / 竖直速度」——判断人机到底有没有起跳
         * 就靠这两个：起跳瞬间 vy 会到 10 左右、g 变 0；光看 5 s 一次的坐标会漏掉 0.7 s 的跳。 */
        P bpl = pr_readable((char*)b + 0x24, 0x10) ? *(P*)((char*)b + 0x24) : 0;
        int bg = -1;
        double bvy = 0.0;
        if (bpl && pr_readable(bpl, 0x100)) {
          P vel = *(P*)((char*)bpl + 0x90);
          bg = *(unsigned char*)((char*)bpl + 0x70) ? 1 : 0;
          if (vel && pr_readable(vel, 0x18)) bvy = *(float*)((char*)vel + 0x10);
        }
        /* 2026-11-24：把 Bot 的跳跃状态也打出来 —— 人机到底有没有"认出这条跳链"，
         * 就看 nextJumpStartNode(+0xC8) 是不是空：
         *   空   = OnPathComplete 里那段"路径下一个节点 == 跳链 endNode"的判定没命中
         *   非空 = 认出来了，但 canJump / isArriveJumpStartNode / needSpeed 把它挡住了 */
        {
          P njs = pr_readable((char*)b + 0xC8, 4) ? *(P*)((char*)b + 0xC8) : 0;
          P nend = pr_readable((char*)b + 0xD0, 4) ? *(P*)((char*)b + 0xD0) : 0;
          float nspd = pr_readable((char*)b + 0xD4, 4) ? *(float*)((char*)b + 0xD4) : -1.0f;
          float nacc = pr_readable((char*)b + 0xD8, 4) ? *(float*)((char*)b + 0xD8) : -1.0f;
          float ntime = pr_readable((char*)b + 0xE8, 4) ? *(float*)((char*)b + 0xE8) : -1.0f;
          /* 2026-12-02 19:30：PathSetting 里 Seeker 为 null 会直接抛 NRE（Bot+0x78）。
           * 玩家日志里 Bot.Update 每帧空引用，先确认这个字段在不在。 */
          P sk = pr_readable((char*)b + 0x78, 4) ? *(P*)((char*)b + 0x78) : 0;
          /* 2026-12-02 19:58：目标委托 Bot+0xC0（RefPosition 多播委托）。它为空或没注册，
           * 守卫区坐标就永远进不了寻路，A* 报 Couldn't find end node。 */
          P d0 = pr_readable((char*)b + 0xC0, 4) ? *(P*)((char*)b + 0xC0) : 0;
          P ng2 = pr_readable((char*)b + 0xC4, 4) ? *(P*)((char*)b + 0xC4) : 0;
          P ga2 = (ng2 && pr_readable((char*)ng2 + 0x10, 4)) ? *(P*)((char*)ng2 + 0x10) : 0;
          elog("beh: bot=%p p=(%.1f,%.1f,%.1f) spd=%.2f sk=%p d0=%p ga=%p acts=[%s] isS=%d tgt=(%.1f,%.1f,%.1f) over=%d reach=%d path=%p pts=%d enemy=%p enemyD=%.1f nearN=%p nearD=%.1f nextN=%p g=%d vy=%.1f njs=%p njend=%p njspeed=%.1f njacc=%.2f njtime=%.2f",
               b, p.x, p.y, p.z, spd, sk, d0, ga2, names, isS, tp.x, tp.y, tp.z, over, reach,
               path, pts, enemy, enemyD, gnear, d, gnext, bg, bvy,
               njs, nend, nspd, nacc, ntime);
          /* 2026-12-04：最近节点 / 下一个路径节点的坐标和连通块。
           * 判读：nextP 的 y 一路往上涨 = A* 真把人机往二楼引；
           * nextP 一直贴着脚下那一层 = 终点被换成同块里最近的点（楼下）。 */
          {
            V3 np2, nx2;
            np2.x = np2.y = np2.z = 0.0f;
            nx2 = np2;
            if (gnear && pr_readable(gnear, 0x24)) nav_pos(gnear, &np2);
            if (gnext && pr_readable(gnext, 0x24)) nav_pos(gnext, &nx2);
            elog("beh2: bot=%p nearP=(%.2f,%.2f,%.2f) nearA=%d nearD=%.2f nearKind=%s nextP=(%.2f,%.2f,%.2f) nextA=%d jump=%d",
                 b, np2.x, np2.y, np2.z, gnear ? nav_node_area(gnear) : -9,
                 d, pr_node_kind(g, gnear),
                 nx2.x, nx2.y, nx2.z, gnext ? nav_node_area(gnext) : -9,
                 (gnear && njs && gnear == njs) ? 1 : 0);
          }
        }
      }
    }
    shown++;
  }
  elog("probe: bots=%d stopAllBot=%d", cnt, (int)st);
}

/* ---- 2026-11-20 寻路诊断：grow / keep 图里人机不动时，用一行日志定位 --------
 * 字段偏移（dump.cs，x86 32-bit）：
 *   AstarPath.pathProcessor    +0x88
 *   PathProcessor: queue +0x14, pathHandlers +0x20
 *   ThreadControlQueue: head +0x8, tail +0xC, numReceivers +0x14,
 *                       blocked +0x18, blockedReceivers +0x1C
 *   PathHandler:  pathID(ushort) +0x8       每条线程算一条路就 +1
 *   GraphNode:    nodeIndex +0x8, flags +0xC（bit0 = 可走）
 *   Bot:          path +0x80, gNode_Nearset +0x88, gNode_Next +0x8C,
 *                 nextFindPathTime +0xB8（只有 Bot.PathSetting 会写它）, blockedTime +0xEC
 * 判读（ask = 1 s 内 nextFindPathTime 变了几次）：
 *   ask 涨、phSum 不动        → 人机请求了，但 path 没开始算（StartPath 被拒 / 队列卡住）
 *   ask 涨、phSum 涨、path=0  → 算完了没装车（回调没触发 / OnPathComplete 丢弃）
 *   ask 恒 0                  → 上层 AI 根本没请求移动，和寻路无关
 * qBlk=1 = 队列还停在 blocked（我们的 Lock 没解开）；qRcv = 寻路线程数。
 * b0 near/next 的 /1 = 该节点可走，/0 = 不可走（指向被标死的原生点就会是 0）；
 * near 下标 < walk 基线时是原生点，>= 基线就是新建点。 */
P bot_type_get(void) {
  if (g_prBotType) return g_prBotType;
  g_prBotCls = find_cls("", "Bot");
  if (!g_prBotCls || !x_class_get_type) return 0;
  g_prBotType = x_type_get_object ? x_type_get_object(x_class_get_type(g_prBotCls)) : 0;
  if (x_class_get_field_from_name) g_prStopFld = x_class_get_field_from_name(g_prBotCls, "stopAllBot");
  return g_prBotType;
}

/* 2026-12-26：蹲跳、蹲走、爬梯原来各自调 FindObjectsOfType<Bot>。
 * 主线程每拍把这一份名单重建一次，三个功能在当拍共用；每只 Bot 的对象指针
 * 缓存在原生静态数组（不自己持有托管数组，避免给 GC 制造垃圾）。
 * 名字带 shared 的入口只给主线程编辑器 tick 用；其他独立采样仍走自己的查询。 */
#define BOT_SHARED_MAX 64
static P g_botShared[BOT_SHARED_MAX];
static int g_botSharedN;
static int g_botSharedValid;
void bots_shared_reset(void) { g_botSharedValid = 0; g_botSharedN = 0; }
P* bots_shared_bots(int* out_n) {
  P bt, arr;
  int i, n;
  if (out_n) *out_n = 0;
  if (g_botSharedValid) { if (out_n) *out_n = g_botSharedN; return g_botShared; }
  g_botSharedValid = 1;
  g_botSharedN = 0;
  bt = bot_type_get();
  if (!bt) return g_botShared;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr) return g_botShared;
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0) n = 0;
  if (n > BOT_SHARED_MAX) n = BOT_SHARED_MAX;
  for (i = 0; i < n; i++) g_botShared[i] = *(P*)((char*)arr + 0x10 + i * 4);
  g_botSharedN = n;
  if (out_n) *out_n = n;
  return g_botShared;
}

static void diag_gn(P nd, int* idx, int* walk) {
  *idx = -1; *walk = -1;
  if (!pr_readable(nd, 0x20)) return;
  *idx = *(int*)((char*)nd + 0x8);
  *walk = (int)(*(unsigned*)((char*)nd + 0xC) & 1u);
}
void nav_diag(void) {
  static int on = -1;
  static struct { P bot; float t; } dl[32];
  P g = navfix_point_graph(), a, pp, q, phs, bt, arr;
  int i, j, n, bots = 0, withPath = 0, asks = 0, phN = 0, phSum = 0, bad = 0, gmaskFixed = 0, guardFix = 0;
  int qHead = -1, qBlk = -1, qBr = -1, qRcv = -1, shown = 0;
  P seen[32]; int seenN = 0;   /* 本拍 FindObjects 返回的活对象；旧指针禁止解引用 */
  char b0[160];
  if (on < 0) on = cfg_bool("nav_diag", 1) ? 1 : 0;
  if (!on) return;
  if (!g_packName[0] || !(g_nedGrow || g_nedBlank)) return;  /* 只看测试包的空白/grow/keep 图 */
  if (g_sceneAge < 12) return;
  b0[0] = 0;
  a = navfix_astar();
  pp = a ? *(P*)((char*)a + 0x88) : 0;
  /* 2026-12-02 19:47：打开 A* 的路径日志。PathLog.Heavy = 2，失败路径会把原因
   * （找不到起点/终点、不可走、搜索失败）写进 Unity 的 Player.log，不用再往插件里
   * 加探测代码。只写一个 int，零风险。 */
  if (a && pr_readable((char*)a + 0x2C, 4) && *(int*)((char*)a + 0x2C) != 2) {
    *(int*)((char*)a + 0x2C) = 2;
    elog("diag: A* logPathResults -> 2 (Heavy)，路径失败原因将写进 Player.log");
  }
  if (pr_readable(pp, 0x40)) {
    q = *(P*)((char*)pp + 0x14);
    if (pr_readable(q, 0x28)) {
      qHead = *(P*)((char*)q + 0x8) ? 1 : 0;
      qRcv = *(int*)((char*)q + 0x14);
      qBlk = (int)*(unsigned char*)((char*)q + 0x18);
      qBr = *(int*)((char*)q + 0x1C);
    }
    phs = *(P*)((char*)pp + 0x20);           /* PathHandler[] */
    if (pr_readable(phs, 0x20)) {
      int hn = *(int*)((char*)phs + 0xC);
      for (i = 0; i < hn && i < 32; i++) {
        P ph = *(P*)((char*)phs + 0x10 + i * 4);
        if (!pr_readable(ph, 0x20)) continue;
        phSum += (int)*(unsigned short*)((char*)ph + 0x8);
        phN++;
      }
    }
  }
  bt = bot_type_get();
  arr = bt ? ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0) : 0;
  if (arr) {
    n = *(int*)((char*)arr + 0xC);
    if (n < 0) n = 0;
    if (n > 32) n = 32;
    for (i = 0; i < n; i++) {
      P b = *(P*)((char*)arr + 0x10 + i * 4);
      float t;
      if (!b || !pr_readable(b, 0x10) || !uobj_live(b) || !pr_readable(b, 0xC0)) continue;
      if (seenN < 32) seen[seenN++] = b;
      bots++;
      {
        /* 2026-12-02 19:40：rebind 之后才刷出来的人机也要修 graphMask，每秒兜一次。 */
        P sk = pr_readable((char*)b + 0x78, 4) ? *(P*)((char*)b + 0x78) : 0;
        if (sk && pr_readable((char*)sk + 0x20, 4) && *(int*)((char*)sk + 0x20) != -1) {
          *(int*)((char*)sk + 0x20) = -1;
          gmaskFixed++;
        }
      }
      {
        /* 2026-12-02 19:55：A* 报「Couldn't find a node close to the end point」，
         * 轨迹 pend=(0,0,0)，但采样能读到守卫区坐标。典型 Unity 伪 null：
         * 组件已销毁、引用还在，Bot_Destination_Listener 的 op_Implicit 判 false，
         * 坐标永远不写进寻路。这里换成活区；isArriveArea 误置 1 且没有守卫点的清回 0。 */
        P ng = pr_readable((char*)b + 0xC4, 4) ? *(P*)((char*)b + 0xC4) : 0;
        if (ng && pr_readable(ng, 0x20)) {
          int ia = (int)*(unsigned char*)((char*)ng + 0xC);
          P gp = *(P*)((char*)ng + 0x14);
          P ga = *(P*)((char*)ng + 0x10);
          if (ia && !gp) {
            *(unsigned char*)((char*)ng + 0xC) = 0;
            guardFix++;
          }
          if (ga && !uobj_live(ga)) {
            P l = static_obj(g_areaCls, "SpareAreaList");
            if (l && pr_readable(l, 0x20)) {
              int an = list_n(l);
              P items = list_items(l);
              int ai;
              if (an > 32) an = 32;
              /* 2026-12-09 删守卫区闪退（ucf_mod.dll+0x49E66，读 0x18）：
               * List<T> 的 _items 在 +0x08，+0x10 是 _version（int）。这里以前按
               * +0x10 取数组，删完守卫区 _version 正好是 8，0x10 + 8 = 0x18
               * 落在空页上，元素还没读到就 AV 了。和 read_nano 一样先验数组。 */
              if (an > 0 && items && mem_ok((char*)items + 0x10, (size_t)an * 4) &&
                  an <= *(int*)((char*)items + 0xC)) {
                for (ai = 0; ai < an; ai++) {
                  P a2 = *(P*)((char*)items + 0x10 + ai * 4);
                  if (a2 && pr_readable(a2, 0x10) && uobj_live(a2)) {
                    *(P*)((char*)ng + 0x10) = a2; guardFix++; break;
                  }
                }
              }
            }
          }
        }
      }
      if (*(P*)((char*)b + 0x80)) withPath++;
      t = *(float*)((char*)b + 0xB8);
      for (j = 0; j < 32; j++) if (dl[j].bot == b) break;
      if (j == 32)
        for (j = 0; j < 32; j++) if (!dl[j].bot) { dl[j].bot = b; dl[j].t = -1.0f; break; }
      if (j < 32) {
        if (dl[j].t >= 0.0f && dl[j].t != t) asks++;
        dl[j].t = t;
      }
      {
        int ni, nw;
        diag_gn(*(P*)((char*)b + 0x88), &ni, &nw);
        if (nw != 1) bad++;          /* 最近的节点不可走（或被死点顶掉）= 人机必站桩 */
        if (!shown) {
          int xi, xw;
          diag_gn(*(P*)((char*)b + 0x8C), &xi, &xw);
          sprintf(b0, " b0 near=%d/%d next=%d/%d p=%d blk=%.2f",
                  ni, nw, xi, xw, *(P*)((char*)b + 0x80) ? 1 : 0,
                  *(float*)((char*)b + 0xEC));
          shown = 1;
        }
      }
    }
    /* 2026-12-26 10:41:35 闪退：旧代码对 dl[] 里上一拍留下的 Bot* 调 uobj_live，
     * 对象被销毁/重生后读 *(ptr+8) 直接 AV。这里只比对本拍活对象名单，不再碰旧指针。 */
    for (j = 0; j < 32; j++) if (dl[j].bot) {
      int k, live = 0;
      for (k = 0; k < seenN; k++) if (seen[k] == dl[j].bot) { live = 1; break; }
      if (!live) { dl[j].bot = 0; dl[j].t = -1.0f; }
    }
  }
  elog("diag: bots=%d path=%d bad=%d ask=%d gm=%d gf=%d phSum=%d phN=%d qHead=%d qBlk=%d qBr=%d qRcv=%d "
       "walk=%d/%d%s", bots, withPath, bad, asks, gmaskFixed, guardFix, phSum, phN, qHead, qBlk, qBr, qRcv,
       pr_walk_count(g), g ? nav_count(g) : -1, b0);
}

static int nav_probe_reach(P start, P target) {
  int qh = 0, qt = 0;
  if (!start || !target) return -1;
  memset(g_probeSeen, 0, sizeof g_probeSeen);
  g_probeQ[qt++] = start;
  g_probeSeen[*(int*)((char*)start + 0x8) & 0xFFFF] = 1;
  while (qh < qt) {
    P nd = g_probeQ[qh++], c = 0;
    int n, i;
    if (nd == target) return 1;
    n = nav_conn_get(nd, &c);
    if (n <= 0) continue;
    for (i = 0; i < n; i++) {
      P nb = *(P*)((char*)c + 0x10 + i * 12);
      int idx;
      if (!nb || !pr_readable(nb, 0x24)) continue;
      idx = *(int*)((char*)nb + 0x8) & 0xFFFF;
      if (g_probeSeen[idx]) continue;
      g_probeSeen[idx] = 1;
      if (qt < 8192) g_probeQ[qt++] = nb;
    }
  }
  return 0;
}

void nav_path_probe(void) {
  static P lastA;
  static int done;
  P a = navfix_astar(), pg, nm, bt, arr, b0 = 0, gpos = 0, phs = 0, ph = 0;
  V3 sp, gp, p0, pn, q;
  float d = 0.0f;
  int i, n, hasg = 0, phN = -1, nmN = 0;
  if (a != lastA) { lastA = a; done = 0; }
  if (done || !a || g_sceneAge < 10) return;
  done = 1;
  pg = navfix_point_graph();
  nm = navfix_navmesh_graph();
  bt = bot_type_get();
  arr = bt ? ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0) : 0;
  n = arr ? *(int*)((char*)arr + 0xC) : 0;
  if (n < 0) n = 0;
  if (n > 32) n = 32;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4);
    if (!b || !uobj_live(b)) continue;
    b0 = b;
    break;
  }
  sp.x = sp.y = sp.z = 0.0f;
  gp = sp;
  if (b0 && pr_readable(b0, 0xC8)) {
    P tr = ((get_tr_t)RVA(R_COMP_TR))(b0, 0);
    if (tr) ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &sp, 0);
    {
      P ng = pr_readable((char*)b0 + 0xC4, 4) ? *(P*)((char*)b0 + 0xC4) : 0;
      if (ng && pr_readable(ng, 0x20)) gpos = *(P*)((char*)ng + 0x14);
      if (gpos && pr_readable(gpos, 0x20)) {
        if (arr_v3(*(P*)((char*)gpos + 0x10), *(int*)((char*)gpos + 0x18), &gp) == 1) hasg = 1;
      }
    }
  }
  /* 面网节点数 + 第一个 PathHandler 的节点数组长度：数组比节点总数短就是
   * 「节点拿到了但 PathHandler 没登记」，A* 一查就踩空。 */
  if (nm) {
    P tiles = *(P*)((char*)nm + 0xD0);
    int nt = tiles ? *(int*)((char*)tiles + 0xC) : 0;
    for (i = 0; i < nt && i < 4096; i++) {
      P t = *(P*)((char*)tiles + 0x10 + i * 4);
      P nodes = t ? *(P*)((char*)t + 0x24) : 0;
      if (nodes) nmN += *(int*)((char*)nodes + 0xC);
    }
  }
  phs = nav_pp() ? *(P*)((char*)nav_pp() + 0x20) : 0;
  if (phs && *(int*)((char*)phs + 0xC) > 0) {
    ph = *(P*)((char*)phs + 0x10);
    if (ph && pr_readable(ph, 0x20)) {
      P nodes = *(P*)((char*)ph + 0x18);
      phN = nodes ? *(int*)((char*)nodes + 0xC) : -1;
    }
  }
  p0.x = p0.y = p0.z = 0.0f;
  pn = p0;
  if (pg && nav_count(pg) > 0) {
    nav_pos(nav_node(pg, 0), &p0);
    nav_pos(nav_node(pg, nav_count(pg) - 1), &pn);
  }
  q = sp;
  {
    P nearNm = navfix_nearest_navmesh_node(&sp, 100.0f, &d);
    if (nearNm) nav_pos(nearNm, &q);
  }
  elog("pathprobe: bot=(%.1f,%.1f,%.1f) guard=(%.1f,%.1f,%.1f) hasg=%d | "
       "pg0=(%.1f,%.1f,%.1f) pgN=(%.1f,%.1f,%.1f) nmNear=(%.1f,%.1f,%.1f) d=%.2f | "
       "PHnodes=%d pointN=%d nmN=%d",
       sp.x, sp.y, sp.z, gp.x, gp.y, gp.z, hasg,
       p0.x, p0.y, p0.z, pn.x, pn.y, pn.z, q.x, q.y, q.z, d,
       phN, pg ? nav_count(pg) : -1, nmN);
  if (pg && nav_count(pg) > 0) {
    P gnode = 0, nmNear = navfix_nearest_navmesh_node(&sp, 100.0f, 0);
    int gi = hasg ? nav_find(pg, &gp, 0.0f) : -1;
    int r1, r2 = -1, r3 = -1;
    if (gi >= 0) gnode = nav_node(pg, gi);
    r1 = nav_probe_reach(nav_node(pg, 0), nav_node(pg, nav_count(pg) - 1));
    if (gnode) r2 = nav_probe_reach(nav_node(pg, nav_count(pg) - 1), gnode);
    if (nmNear && gnode) r3 = nav_probe_reach(nmNear, gnode);
    elog("pathprobe BFS: pg0->pgN=%d pgN->guard=%d nmNear->guard=%d (guardNode=%d)",
         r1, r2, r3, gi);
    {
      /* 2026-12-02 19:20：跨图边到底在不在，用「面网最近节点 -> 点图第 0 点」的 BFS 直接问。
       * 通 = 边有效；不通 = 边丢了或被 A* 的 nodeIndex 冲突挡掉。
       * 同时打出两张图的节点编号，编号重叠会导致 PathHandler 串号。 */
      int r4 = -1;
      if (nmNear && nav_count(pg) > 0) r4 = nav_probe_reach(nmNear, nav_node(pg, 0));
      elog("pathprobe BFS2: nmNear->pg0=%d | idx pg0=%d pgN=%d nmNear=%d",
           r4,
           *(int*)((char*)nav_node(pg, 0) + 0x8),
           *(int*)((char*)nav_node(pg, nav_count(pg) - 1) + 0x8),
           nmNear ? *(int*)((char*)nmNear + 0x8) : -1);
    }
    /* 2026-12-02 19:47：刚才在这里逐个读 SpareAreaList 里的守卫区，进图 10 秒必闪退
     * （崩溃偏移 ucf_mod.dll+0x38b06）。组件表里的元素不保证是活的 Component，
     * 和 2026-11-17 那次 SpareAreaList 野值同一个坑。诊断删掉，换零风险方案：
     * 打开 A* 自己的 logPathResults，让游戏把「为什么没路径」写进 Player.log。 */
    /* 2026-12-02 18:44：直驱 ABPath（Construct -> Prepare -> Initialize -> CalculateStep）
     * 会闪退，日志停在 pathprobe BFS 之后、ABPath 结果行之前。ABPath 是池化对象，
     * 缺 Seeker 的 callback / context 上下文，不能手搓。只保留 BFS，图连不连通它就能答。 */
  }
}

/* ---- 2026-12-04 route 探针：二楼守卫点到底走不走得到 -----------------------
 * 每 5 s 一行、最多 12 行，一旦判出「可达」就停，回答两件事：
 *   ① start（人机脚下最近节点，Bot.gNode_Nearset，A* 自己挑的那个）
 *      和 end（离守卫点最近的面网节点）是不是同一连通块。
 *      不同块 = A* 会把终点静默换成同块里离目标最近的点，人机就停在正下方那一层。
 *   ② 人工点链最末一个点从 start 走不走得到（走得到 = 链挂在人机那块图上）。
 * end 必须在 start 那块里，reach 才会是 1；那时的才叫「接通」。 */
void nav_route_probe(void) {
  static P lastA;
  static DWORD nextAt;
  static int n, hit;
  P a = navfix_astar(), bt, arr, rb = 0, start = 0, end = 0, chainTop = 0, pg;
  V3 rp, rg, sp, ep;
  DWORD now;
  int i, cnt, hasg = 0, aS, aE, reach, chainR;
  if (a != lastA) { lastA = a; nextAt = 0; n = 0; hit = 0; }
  if (!a || hit || n >= 12) return;
  now = GetTickCount();
  if (nextAt && (DWORD)(now - nextAt) < 5000) return;
  bt = bot_type_get();
  if (!bt) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  cnt = arr ? *(int*)((char*)arr + 0xC) : 0;
  if (cnt <= 0 || cnt > 64) return;
  rp.x = rp.y = rp.z = 0.0f;
  rg = rp;
  /* 优先挑一只有守卫目标的人机：只有这样才问得到「守卫点在不在同一块」 */
  for (i = 0; i < cnt; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4), ng, gpos, tr;
    if (!b || !uobj_live(b) || !pr_readable(b, 0xC8)) continue;
    ng = pr_readable((char*)b + 0xC4, 4) ? *(P*)((char*)b + 0xC4) : 0;
    gpos = (ng && pr_readable(ng, 0x20)) ? *(P*)((char*)ng + 0x14) : 0;
    if (!gpos || !pr_readable(gpos, 0x20)) continue;
    if (arr_v3(*(P*)((char*)gpos + 0x10), *(int*)((char*)gpos + 0x18), &rg) != 1) continue;
    tr = ((get_tr_t)RVA(R_COMP_TR))(b, 0);
    if (!tr) continue;
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &rp, 0);
    rb = b;
    hasg = 1;
    break;
  }
  nextAt = now;
  if (!hasg) return;                 /* 还没人拿到守卫目标：5 s 后再看 */
  n++;
  pg = navfix_point_graph();
  start = pr_readable((char*)rb + 0x88, 4) ? *(P*)((char*)rb + 0x88) : 0;
  end = navfix_nearest_navmesh_node(&rg, 8.0f, 0);
  if (!end) {
    int gi = pg ? nav_find(pg, &rg, 3.0f) : -1;
    if (gi >= 0) end = nav_node(pg, gi);
  }
  chainTop = (pg && nav_count(pg) > 0) ? nav_node(pg, nav_count(pg) - 1) : 0;
  aS = start ? nav_node_area(start) : -9;
  aE = end ? nav_node_area(end) : -9;
  reach = (start && end) ? nav_probe_reach(start, end) : -1;
  chainR = (start && chainTop) ? nav_probe_reach(start, chainTop) : -1;
  sp.x = sp.y = sp.z = 0.0f;
  ep = sp;
  if (start) nav_pos(start, &sp);
  if (end) nav_pos(end, &ep);
  elog("route: bot=(%.1f,%.1f,%.1f) start=(%.1f,%.1f,%.1f) area=%d | guard=(%.1f,%.1f,%.1f) "
       "end=(%.1f,%.1f,%.1f) area=%d | reach=%d sameArea=%d dy=%.1f chainReach=%d | %s",
       rp.x, rp.y, rp.z, sp.x, sp.y, sp.z, aS,
       rg.x, rg.y, rg.z, ep.x, ep.y, ep.z, aE,
       reach, (aS == aE) ? 1 : 0, ep.y - sp.y, chainR,
       (reach == 1) ? "守卫点可达：A* 会把人机往上面引"
                    : ((reach == 0) ? "守卫点不可达：A* 终点被换成同块最近点（正下方那一层）"
                                    : "起点或终点取不到节点"));
  if (reach == 1) hit = 1;
}
