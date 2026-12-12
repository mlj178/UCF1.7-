/* ed_pathtest.c - 现场寻路测试：准星点 A/B，用游戏自己的 A* 算真实路径
 *
 * 关键边界（2026-12-04 真机验证）：
 *   - 只调 AstarPath 的路径队列，不碰 Bot / Seeker 的字段，不让人机改道。
 *   - StartPath 内部会 Claim(AstarPath.active) 再入队；调用前不能再 Claim，
 *     同一个 owner 重复 Claim 会抛 ArgumentException，进程直接退出。
 *   - StartPath 返回后用自己的 owner（AstarData）再占一个 claim，
 *     这样 ReturnQueue 释放它那份之后，vectorPath 还能安全读。
 *   - Path 是托管对象：光有 claim 不够，C 里的指针不是 GC 根。Path 算完后
 *     A* 的 ReturnQueue 把队列里那份引用丢掉了，只剩我们这个 claim，托管侧
 *     没有任何引用，GC 随时可以回收它 —— 之后再读字段 / 调 Release 就是
 *     use-after-free（2026-12-12 10:03 闪退：Release 扫 claimed 列表读到
 *     0x4af2a000，日志里 crash 紧跟在 pathtest: result 后面）。
 *     所以 Construct 之后立刻 il2cpp_gchandle_new 钉住，Release / 丢弃 / 换图
 *     三条出口都必须 gchandle_free。人机的 path 没有这个问题：Seeker 自己
 *     持有 currentPath，托管侧一直有引用。
 *   - 读到的 vectorPath 是 ABPath 的原样折线：起点/终点停在最近图节点，
 *     不跑 Seeker 的平滑。用户看到的“吸附距离”就是人机实际会走的落点偏差。
 */
#include "ucf.h"

#define PT_MAX 1024
#define PT_TIMEOUT_MS 4000
#define PT_OBJ_MAX 8

typedef P    (__cdecl *abpath_construct_t)(V3, V3, P, void*);
typedef void (__cdecl *path_claim_t)(P, P, void*);
typedef void (__cdecl *astar_start_t)(P, int, void*);
typedef void (__cdecl *path_release_t)(P, P, int, void*);

#define R_ABPATH_CONSTRUCT 0x432950
#define R_ASTAR_STARTPATH  0x448EC0
#define R_PATH_CLAIM       0x5EC790
#define R_PATH_RELEASE     0x5ED710

typedef struct {
  int enabled;          /* 控制台「可视化 → 寻路测试」*/
  int armed;            /* F8 点选模式 */
  int hasA, hasB;
  V3 A, B;
  int pending, requeue, cancel;
  P path, owner;
  unsigned rootH;       /* gchandle：Path 的 GC 根，跨帧持有期间不能没有它 */
  int gcCfg;            /* 自检开关 vis_pathtest_gc：每次都强拉 GC */
  int gcOnce;           /* Shift+R 的一次性自检：这一次算完先 GC 再 Release */
  DWORD startMs;
  int state;            /* 0 无 / 1 计算中 / 2 通 / 3 不通 / 4 部分 / 5 超时 */
  V3 pts[PT_MAX];
  int npts;
  float len, snapA, snapB;
  int nodes, cross;
  char err[192];
  int dirty;
  P objs[PT_OBJ_MAX];
  int nobjs;
} PT;

static PT g_pt;

char g_pathLine[320];

static void pt_request(void);

static int pt_reading(P p, size_t n) { return pr_readable(p, n); }

static void pt_u16(char* out, int cap, P s) {
  int n;
  if (!out || cap <= 1) return;
  out[0] = 0;
  if (!s || !pt_reading(s, 0x10)) return;
  n = *(int*)((char*)s + 0x8);
  if (n < 0) n = 0;
  if (n > 512) n = 512;
  if (n <= 0) return;
  if (WideCharToMultiByte(CP_UTF8, 0, (const WCHAR*)((char*)s + 0x10), n,
                          out, cap - 1, 0, 0) <= 0)
    out[0] = 0;
  out[cap - 1] = 0;
}

/* 找一只活人机的 Seeker：只读 graphMask / traversableTags，保证和游戏里的
 * 人机用同一组图。找不到就返回 0（路径按默认全图）。 */
static P pt_bot_seeker(void) {
  P bt = bot_type_get(), arr, found = 0;
  unsigned h;
  int n, i;
  if (!bt) return 0;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr || !pt_reading(arr, 0x10)) return 0;
  /* FindObjectsOfType 每次都是新数组，托管侧除了这个局部指针没人引用；
   * 别的线程随时可能触发 GC，扫的时候先钉住（和 ed_markers.c 一样）。 */
  h = x_gchandle_new ? (unsigned)x_gchandle_new(arr, 0) : 0;
  n = *(int*)((char*)arr + 0xC);
  if (n < 0) n = 0;
  if (n > 64) n = 64;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4);
    P sk;
    if (!b || !uobj_live(b) || !pt_reading(b, 0xC8)) continue;
    sk = *(P*)((char*)b + 0x78);
    if (sk && pt_reading(sk, 0x30)) { found = sk; break; }
  }
  if (h && x_gchandle_free) x_gchandle_free((P)h);
  return found;
}

/* 正常收尾：先还 claim（这一步同时把 Path 送回池），再松 GC 根。
 * 顺序不能反：Release 还要读 Path 的字段。 */
static void pt_release(void) {
  if (g_pt.path && g_pt.owner) {
    elog("pathtest: release path=%p rootH=%u", g_pt.path, g_pt.rootH);
    ((path_release_t)RVA(R_PATH_RELEASE))(g_pt.path, g_pt.owner, 0, 0);
  } else if (g_pt.path) {
    elog("pathtest: no owner claim - drop path without release");
  }
  g_pt.path = 0;
  g_pt.owner = 0;
  if (g_pt.rootH) {
    if (x_gchandle_free) x_gchandle_free((P)g_pt.rootH);
    g_pt.rootH = 0;
  }
}

static void pt_clear_objs(void) {
  int i;
  for (i = 0; i < g_pt.nobjs; i++) {
    P o = g_pt.objs[i];
    if (o && uobj_live(o)) ((destroy_t)RVA(R_DESTROY))(o, 0);
  }
  g_pt.nobjs = 0;
}

/* 把当前批（bs_* 已经填好）做成一个自己的 Mesh 对象。不汇入 g_visObj：
 * 寻路测试跟 Ctrl+V 总开关无关，换可视化图层时不能被 vis_clear 连带销毁。 */
static void pt_flush(const char* name, int slot, int items) {
  P go, mf, mr, mesh, mat;
  (void)items;
  if (g_bNI == 0 || g_bNV == 0) return;
  if (!g_meshCls || !g_mfType || !g_mrType || !g_vec3Cls || !g_i32Cls || !x_array_new) return;
  if (g_pt.nobjs >= PT_OBJ_MAX) return;
  mat = mat_for(slot);
  if (!mat_alive(mat)) return;
  mesh = build_mesh();
  if (!mesh) return;
  go = new_go(name);
  if (!go) return;
  ((set_layer_t)RVA(R_SETLAYER))(go, 0, 0);
  mf = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mfType, 0);
  mr = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mrType, 0);
  if (!mf || !mr) { ((destroy_t)RVA(R_DESTROY))(go, 0); return; }
  ((mf_setmesh_t)RVA(R_MF_SETMESH))(mf, mesh, 0);
  ((set_shmat_t)RVA(R_REND_SETSM))(mr, mat, 0);
  ((set_int1_t)RVA(R_REND_SHADOW))(mr, 0, 0);
  g_pt.objs[g_pt.nobjs++] = go;
  root_put(go);
}

static void pt_clear_result(void) {
  g_pt.state = 0;
  g_pt.npts = 0;
  g_pt.len = 0.0f;
  g_pt.snapA = g_pt.snapB = -1.0f;
  g_pt.nodes = 0;
  g_pt.cross = 0;
  g_pt.err[0] = 0;
}

static void pt_clear_points(void) {
  if (g_pt.pending) g_pt.cancel = 1;
  g_pt.hasA = g_pt.hasB = 0;
  g_pt.requeue = 0;
  pt_clear_result();
  g_pt.dirty = 1;
}

static void pt_status_line(void) {
  char s[320];
  const char* tail = g_pt.armed ? "  |  左键重放 A · R 重算 · 右键清除 · F8 退出"
                                : "  |  F8 继续";
  if (!g_pt.enabled) { g_pathLine[0] = 0; return; }
  if (!g_pt.armed && g_pt.state == 0) { g_pathLine[0] = 0; return; }

  if (!g_pt.hasA) {
    if (g_pt.armed) snprintf(s, sizeof s, "寻路测试：准星对准地面，左键放 A");
    else s[0] = 0;
  } else if (!g_pt.hasB) {
    snprintf(s, sizeof s, "寻路测试：A (%.0f, %.0f) 已放，左键放 B%s",
             g_pt.A.x, g_pt.A.z, tail);
  } else if (g_pt.pending && g_pt.state == 1) {
    snprintf(s, sizeof s, "寻路测试：A -> B 计算中…%s", tail);
  } else if (g_pt.state == 5) {
    snprintf(s, sizeof s, "寻路测试：超时（A* 没在 4 秒内返回）%s", tail);
  } else if (g_pt.state == 2) {
    snprintf(s, sizeof s,
             "寻路测试：通  %.1f m / %d 段 / 跨图 %d 次 / A 吸附 %.1f m / B 吸附 %.1f m%s",
             g_pt.len, g_pt.npts > 0 ? g_pt.npts - 1 : 0, g_pt.cross,
             g_pt.snapA, g_pt.snapB, tail);
  } else if (g_pt.state == 4) {
    snprintf(s, sizeof s, "寻路测试：只到中途 %.1f m（终点没到）%s", g_pt.len, tail);
  } else if (g_pt.state == 3) {
    if (g_pt.err[0])
      snprintf(s, sizeof s, "寻路测试：不通  %s%s", g_pt.err, tail);
    else
      snprintf(s, sizeof s, "寻路测试：不通（A* 没给原因）%s", tail);
  } else {
    snprintf(s, sizeof s, "寻路测试：左键放 A，再左键放 B%s", tail);
  }
  snprintf(g_pathLine, sizeof g_pathLine, "%s", s);
}

static void pt_draw(void) {
  V3 h;
  int i;
  pt_clear_objs();
  if (!g_pt.enabled) return;
  if (!g_pt.hasA && !g_pt.hasB) return;

  if (g_pt.hasA) {
    h.x = 0.20f; h.y = 0.20f; h.z = 0.20f;
    bs_reset();
    bs_solid(g_pt.A, h);
    {
      V3 top = g_pt.A;
      top.y += 1.4f;
      bs_line(g_pt.A, top, 0.06f);
    }
    pt_flush("UCF_PathTest_A", 2, 1);
  }
  if (g_pt.hasB) {
    h.x = 0.20f; h.y = 0.20f; h.z = 0.20f;
    bs_reset();
    bs_solid(g_pt.B, h);
    {
      V3 top = g_pt.B;
      top.y += 1.4f;
      bs_line(g_pt.B, top, 0.06f);
    }
    pt_flush("UCF_PathTest_B", 1, 1);
  }
  if (g_pt.npts >= 2 && (g_pt.state == 2 || g_pt.state == 4)) {
    bs_reset();
    for (i = 0; i + 1 < g_pt.npts; i++) bs_line(g_pt.pts[i], g_pt.pts[i + 1], 0.09f);
    pt_flush("UCF_PathTest_Path", g_pt.state == 2 ? 6 : 7, g_pt.npts - 1);
  }
}

static void pt_update_hud(void) {
  pt_status_line();
  overlay_refresh();
}

static void pt_read_result(void) {
  P path = g_pt.path;
  int cs, i, n;
  P lst;
  int was_cancel = g_pt.cancel;
  pt_clear_result();
  cs = *(int*)((char*)path + 0x20);
  g_pt.state = (cs == 2) ? 2 : (cs == 3) ? 4 : 3;
  if (cs == 1) pt_u16(g_pt.err, sizeof g_pt.err, *(P*)((char*)path + 0x24));

  {
    P sn = pt_reading((char*)path + 0x78, 4) ? *(P*)((char*)path + 0x78) : 0;
    P en = pt_reading((char*)path + 0x7C, 4) ? *(P*)((char*)path + 0x7C) : 0;
    V3 p;
    if (sn && pt_reading(sn, 0x24)) {
      nav_pos(sn, &p);
      g_pt.snapA = sqrtf((p.x-g_pt.A.x)*(p.x-g_pt.A.x) + (p.y-g_pt.A.y)*(p.y-g_pt.A.y) + (p.z-g_pt.A.z)*(p.z-g_pt.A.z));
    }
    if (en && pt_reading(en, 0x24)) {
      nav_pos(en, &p);
      g_pt.snapB = sqrtf((p.x-g_pt.B.x)*(p.x-g_pt.B.x) + (p.y-g_pt.B.y)*(p.y-g_pt.B.y) + (p.z-g_pt.B.z)*(p.z-g_pt.B.z));
    }
  }

  lst = pt_reading((char*)path + 0x2C, 4) ? *(P*)((char*)path + 0x2C) : 0;
  if (lst && pt_reading(lst, 0x10)) {
    int cap = *(int*)((char*)lst + 0xC);
    P items = *(P*)((char*)lst + 0x8);
    n = cap;
    if (n > PT_MAX) n = PT_MAX;
    for (i = 0; i < n; i++) {
      V3 q;
      if (arr_v3(items, i, &q) != 1) break;
      g_pt.pts[g_pt.npts++] = q;
      if (i) {
        float dx = q.x-g_pt.pts[i-1].x, dy = q.y-g_pt.pts[i-1].y, dz = q.z-g_pt.pts[i-1].z;
        g_pt.len += sqrtf(dx*dx + dy*dy + dz*dz);
      }
    }
  }

  lst = pt_reading((char*)path + 0x28, 4) ? *(P*)((char*)path + 0x28) : 0;
  if (lst && pt_reading(lst, 0x10)) {
    int cap = *(int*)((char*)lst + 0xC);
    int last = -1;
    P items = *(P*)((char*)lst + 0x8);
    g_pt.nodes = cap;
    if (items && pt_reading(items, 0x10)) {
      for (i = 0; i < cap && i < 4096; i++) {
        P nd = *(P*)((char*)items + 0x10 + i * 4);
        unsigned fl;
        int gi;
        if (!nd || !pt_reading(nd, 0x18)) continue;
        fl = *(unsigned*)((char*)nd + 0xC);
        gi = (int)((fl >> 24) & 0xFFu);
        if (last >= 0 && gi != last) g_pt.cross++;
        last = gi;
      }
    }
  }

  elog("pathtest: result state=%d err='%s' pts=%d nodes=%d cross=%d len=%.2f snapA=%.2f snapB=%.2f cancel=%d",
       g_pt.state, g_pt.err, g_pt.npts, g_pt.nodes, g_pt.cross, g_pt.len, g_pt.snapA, g_pt.snapB, was_cancel);
  if (g_pt.npts > 0)
    elog("pathtest: first=(%.2f,%.2f,%.2f) last=(%.2f,%.2f,%.2f)",
         g_pt.pts[0].x, g_pt.pts[0].y, g_pt.pts[0].z,
         g_pt.pts[g_pt.npts-1].x, g_pt.pts[g_pt.npts-1].y, g_pt.pts[g_pt.npts-1].z);

  if (was_cancel) {
    pt_clear_result();
  } else {
    if (g_pt.state == 2)
      toast_ok("寻路测试：通  %.1f m / %d 段", g_pt.len, g_pt.npts > 0 ? g_pt.npts - 1 : 0);
    else if (g_pt.state == 3)
      toast_bad("寻路测试：不通  %s", g_pt.err[0] ? g_pt.err : "A* 没给原因");
    else if (g_pt.state == 4)
      toast_bad("寻路测试：只到中途  %.1f m", g_pt.len);
  }
  g_pt.dirty = 1;
  pt_update_hud();

  g_pt.cancel = 0;
}

static void pt_request(void) {
  P a = navfix_astar(), path, sk, data;
  int mask = -1, tags = -1, nn;
  if (!g_pt.enabled || !g_pt.hasA || !g_pt.hasB) return;
  if (!a || !pt_reading(a, 0x20)) { elog("pathtest: no AstarPath"); return; }
  if (g_pt.pending) { g_pt.requeue = 1; return; }
  if (!x_gchandle_new) {
    elog("pathtest: no il2cpp_gchandle_new - refuse (path would be GC'd mid-flight)");
    g_pt.state = 3;
    g_pt.dirty = 1;
    pt_update_hud();
    return;
  }
  g_pt.cancel = 0;
  path = ((abpath_construct_t)RVA(R_ABPATH_CONSTRUCT))(g_pt.A, g_pt.B, 0, 0);
  if (!path) { elog("pathtest: ABPath.Construct returned null"); g_pt.state = 3; g_pt.dirty = 1; return; }
  /* 立刻钉住。后面 pt_bot_seeker() 会调 FindObjectsOfType 分配一个数组，
   * 这期间一次 GC 就能把这个还没入队、托管侧没人引用的 Path 收走。 */
  g_pt.rootH = (unsigned)x_gchandle_new(path, 0);
  if (!g_pt.rootH) {
    elog("pathtest: gchandle_new failed - abort request");
    g_pt.state = 3;
    g_pt.dirty = 1;
    pt_update_hud();
    return;
  }
  sk = pt_bot_seeker();
  if (sk) {
    mask = *(int*)((char*)sk + 0x20);
    tags = *(int*)((char*)sk + 0x18);
  }
  nn = pt_reading((char*)path + 0x40, 4) ? *(int*)((char*)path + 0x40) : 0;
  if (nn && pt_reading((char*)nn + 0x8, 4)) *(int*)((char*)nn + 0x8) = mask;
  if (tags >= 0 && pt_reading((char*)path + 0x64, 4)) *(int*)((char*)path + 0x64) = tags;

  elog("pathtest: request A=(%.2f,%.2f,%.2f) B=(%.2f,%.2f,%.2f) path=%p seeker=%p mask=%d tags=%d nn=%p rootH=%u",
       g_pt.A.x,g_pt.A.y,g_pt.A.z, g_pt.B.x,g_pt.B.y,g_pt.B.z, path, sk, mask, tags, (void*)nn, g_pt.rootH);
  data = pt_reading((char*)a + 0x10, 4) ? *(P*)((char*)a + 0x10) : 0;
  if (!data) {
    /* 没有 owner 就没法在算完后占住它，读的会是已经被别人拿走的对象 */
    elog("pathtest: AstarData missing - abort request");
    if (x_gchandle_free) x_gchandle_free((P)g_pt.rootH);
    g_pt.rootH = 0;
    g_pt.state = 3;
    g_pt.dirty = 1;
    pt_update_hud();
    return;
  }
  /* 先占自己那份 claim 再入队。StartPath 内部那份 owner 是 A* 自己的对象，
   * 两个 claim 互不冲突；这样 ReturnQueue 释放它那份之后 claimed 不会归零，
   * Path 不会在我们读之前被别人拿走。 */
  ((path_claim_t)RVA(R_PATH_CLAIM))(path, data, 0);
  ((astar_start_t)RVA(R_ASTAR_STARTPATH))(path, 0, 0);
  g_pt.path = path;
  g_pt.owner = data;
  g_pt.pending = 1;
  g_pt.startMs = GetTickCount();
  g_pt.state = 1;
  g_pt.npts = 0;
  g_pt.err[0] = 0;
  g_pt.dirty = 1;
  pt_update_hud();
}

void pathtest_cancel(void) {
  if (!g_pt.armed) return;
  g_pt.armed = 0;
  g_pt.dirty = 1;
  pt_update_hud();
  elog("pathtest: disarmed (switch to bot route)");
}

int pathtest_key(void) {
  if (ucf_user_mode()) return 0;
  if (!g_pt.enabled) {
    toast_bad("寻路测试已在控制台关闭：插件开关 → 可视化 → 寻路测试");
    return 1;
  }
  if (!navfix_astar()) { toast_bad("不在房间里：没有 A*"); return 1; }
  g_pt.armed = !g_pt.armed;
  if (g_pt.armed) {
    botroute_cancel();
    toast_ok("寻路测试：左键放 A，再左键放 B；右键清除；F8 退出");
    elog("pathtest: armed");
  } else {
    elog("pathtest: disarmed (result kept=%d)", g_pt.state == 2 || g_pt.state == 4);
  }
  g_pt.dirty = 1;
  pt_update_hud();
  return 1;
}

/* Shift+R 自检：同一条 A→B，但算完先强拉一次 GC 再 Release。
 * 2026-12-12 的闪退就是 Path 缺 GC 根（use-after-free）：旧代码走到这里必崩，
 * 有根就该一路通过，日志里能看到 "gc stress - forced collect" 后面紧跟 release。 */
int pathtest_gcstress_key(void) {
  if (ucf_user_mode()) return 0;
  if (!g_pt.enabled || !g_pt.armed || !g_pt.hasA || !g_pt.hasB) return 0;
  g_pt.gcOnce = 1;
  if (g_pt.pending) {
    g_pt.cancel = 1;
    g_pt.requeue = 1;
  } else {
    pt_request();
  }
  elog("pathtest: gc stress request (Shift+R)");
  toast_ok("自检：重算 A -> B，Release 前强制 GC");
  return 1;
}

int pathtest_recheck_key(void) {
  if (ucf_user_mode()) return 0;
  if (!g_pt.enabled || !g_pt.armed || !g_pt.hasA || !g_pt.hasB) return 0;
  if (g_pt.pending) {
    g_pt.cancel = 1;
    g_pt.requeue = 1;
  } else {
    pt_request();
  }
  elog("pathtest: recheck A -> B");
  toast_ok("重算 A -> B");
  return 1;
}

int pathtest_click(int btn) {
  V3 p;
  if (!g_pt.enabled || !g_pt.armed) return 0;
  if (btn == 2) {
    pt_clear_points();
    pt_update_hud();
    return 1;
  }
  if (btn != 1) return 0;
  if (!cam_point(&p)) {
    toast_bad("准星没落到地面 / 墙面：把准星放到地上再点");
    return 1;
  }
  if (!g_pt.hasA || (g_pt.hasA && g_pt.hasB)) {
    if (g_pt.pending) g_pt.cancel = 1;
    g_pt.A = p;
    g_pt.hasA = 1;
    g_pt.hasB = 0;
    g_pt.requeue = 0;
    pt_clear_result();
    elog("pathtest: A=(%.2f,%.2f,%.2f)", p.x, p.y, p.z);
    toast_ok("A 已放：再点一下放 B");
  } else {
    g_pt.B = p;
    g_pt.hasB = 1;
    elog("pathtest: B=(%.2f,%.2f,%.2f)", p.x, p.y, p.z);
    pt_request();
  }
  g_pt.dirty = 1;
  pt_update_hud();
  return 1;
}

void pathtest_set_enabled(int on) {
  g_pt.enabled = on ? 1 : 0;
  if (!on) {
    g_pt.armed = 0;
    pt_clear_points();
  }
  elog("pathtest: enabled=%d (F8 in game)", g_pt.enabled);
  g_pt.dirty = 1;
  pt_update_hud();
}

void pathtest_init(void) {
  g_pt.enabled = cfg_bool("vis_pathtest", 1) ? 1 : 0;
  g_pt.gcCfg = cfg_bool("vis_pathtest_gc", 0) ? 1 : 0;
  if (g_pt.gcCfg) elog("pathtest: gc stress ON (vis_pathtest_gc) - forced GC before release");
  g_pt.armed = 0;
  g_pathLine[0] = 0;
  elog("pathtest: enabled=%d (F8: A/B real A* path; console 插件开关 → 可视化)", g_pt.enabled);
}

static void pt_poll(void) {
  if (!g_pt.pending) return;
  if (!g_pt.path || !pt_reading(g_pt.path, 0x30)) {
    elog("pathtest: path pointer unreadable - drop");
    g_pt.pending = 0;
    g_pt.path = 0;
    g_pt.owner = 0;
    if (g_pt.rootH && x_gchandle_free) x_gchandle_free((P)g_pt.rootH);
    g_pt.rootH = 0;
    g_pt.state = 3;
    g_pt.dirty = 1;
    pt_update_hud();
    return;
  }
  {
    int cs = *(int*)((char*)g_pt.path + 0x20);
    DWORD now = GetTickCount();
    if (cs != 0) {
      pt_read_result();
      /* 自检：把 GC 拉到最难看的那一刻（Path 已算完、我们还没 Release）。
       * 没有 gchandle 根时这里必崩；有根就该毫发无伤。 */
      if (g_pt.gcCfg || g_pt.gcOnce) {
        g_pt.gcOnce = 0;
        if (!x_gc_collect && g_ga) *(void**)&x_gc_collect = GetProcAddress(g_ga, "il2cpp_gc_collect");
        if (x_gc_collect) {
          x_gc_collect();
          elog("pathtest: gc stress - forced collect before release");
        }
      }
      g_pt.pending = 0;
      pt_release();
      if (g_pt.requeue && g_pt.hasA && g_pt.hasB) {
        g_pt.requeue = 0;
        pt_request();
      }
    } else if (g_pt.state != 5 && now - g_pt.startMs > PT_TIMEOUT_MS) {
      g_pt.state = 5;
      elog("pathtest: timeout after %lu ms - path still claimed, release when done",
           (unsigned long)(now - g_pt.startMs));
      g_pt.dirty = 1;
      pt_update_hud();
    }
  }
}

void pathtest_tick(void) {
  pt_poll();
  if (g_pt.dirty) {
    g_pt.dirty = 0;
    pt_draw();
  }
}

void pathtest_scene_reset(void) {
  /* 换图时旧对象已随场景销毁；路径属于旧图，可能还在算，先丢指针不 Release。 */
  g_pt.pending = 0;
  g_pt.requeue = 0;
  g_pt.cancel = 0;
  g_pt.path = 0;
  g_pt.owner = 0;
  if (g_pt.rootH && x_gchandle_free) x_gchandle_free((P)g_pt.rootH);
  g_pt.rootH = 0;
  g_pt.hasA = g_pt.hasB = 0;
  g_pt.npts = 0;
  g_pt.state = 0;
  g_pt.err[0] = 0;
  g_pt.nobjs = 0;
  g_pt.dirty = 1;
  g_pathLine[0] = 0;
  if (g_pt.armed) elog("pathtest: scene change - disarmed");
  g_pt.armed = 0;
}
