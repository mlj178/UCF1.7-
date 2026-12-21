/* ed_ghost.c - 预置预览虚影（准星处的虚线框、A-准星连线、方向箭头）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_ghost.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static P g_ghostMesh[6];              /* 虚线框网格：按尺寸缓存，area/tag 共用 3 m */

static P g_ghostMeshDot;              /* 虚线点：小实心方块 */

static P g_ghostDots[GHOST_MAXDOT];   /* A→准星 的虚线点 */

static P g_ghostDotMr[GHOST_MAXDOT];

static int g_ghostShown;


/* 放置预览的方向箭头（2026-11-27）：蹲守点 / 守卫点按 5 之前，先把
 * 「放下后人机朝哪看」画出来（朝向 = 当前相机朝向，和真正写进 zoomPos 的一致）。
 * 复用 A->B 那个橙色箭头网格（本地 +Z 指向前方），另开一个对象免得互相抢显隐。 */
static P g_dirGhostGo = 0;

/* 梯子预置框（2026-12-11）：1.5 × 6.0 × 0.6 的虚线体积，底面在本地 y = 0。
 * 梯子有朝向和长宽高，不是正方体，所以不复用 g_ghostMesh 那套按笔刷缓存的框。 */
static P g_climbGhostMesh = 0;

/* 虚线框上一次设过的姿态：位置每帧都写，旋转 / 缩放只在变化时写。 */
static P g_ghostPoseGo = 0;
static float g_ghostYaw = 0.0f;
static V3 g_ghostScl = { 1.0f, 1.0f, 1.0f };

/* 可走面补块预览（2026-12-13）：状态和网格缓存要在 ghost_reset 里清，先在这里声明。 */
static P g_nrGo, g_nrMf, g_nrMr, g_nrMesh;
static unsigned g_nrSig;
static int g_nrRingN;
void nmrect_ghost_tick(void);

/* 待生效补块层（2026-12-13）：落块后、重进图前，按补块自己的高度表画一层实线网格。
 * 虚线 = 还没落（预览）；实线 = 已经落盘、面网里还没有，要重进图才生效。 */
static P g_nrPendGo, g_nrPendMf, g_nrPendMr, g_nrPendMesh;
static int g_nrPendVer = -1;

/* ---- 本文件内部用的前置声明 ---- */
static void bs_dash_line(V3 a, V3 b, float dash, float gap, float w);
static void bs_dash_box(V3 c, V3 h, float dash, float gap, float w);
static float ghost_size(int brush);
static int ghost_slot(int brush);
static int ghost_mesh_key(int brush);
static P ghost_box_mesh(int brush);
static P ghost_dot_mesh(void);
static P ghost_go_new(const char* name, P mesh, int slot, P* mrOut);
static void ghost_pose(P go, V3 pos, float yaw, const V3* scl);
static P climb_ghost_mesh(void);
static P a_mark_mesh(void);
static void a_mark_hide(void);
static void a_mark_tick(void);
static P ghost_arrow_mesh(void);
static void ghost_arrow_hide(void);
static void ghost_arrow_tick(int dirMode, V3 from, V3 to);
static void ghost_dir_arrow_hide(void);
static void ghost_dir_arrow_tick(V3 p, float yaw);
static void ghost_hide(void);


/* 2026-11-26 用户要求：「守卫区工具」里的「新建守卫区 / 加守卫点」以前点下去才知道
 * 落在哪（准星处直接创建，没有任何预览）。现在没按 5 之前先画同一个虚线框 ——
 * 只看位置，不创建、不进撤销栈、不动任何状态；按 5 才实体化。
 * 只在这两项的**选中行**上预览：挪到「入口 / 逃跑点」（还没接）就收起来，
 * 免得让人以为那一项也会建东西。 */
int wp_guard_preview(void) {
  /* A 方案：守卫区页是 PG_GUARD；0 新建区、1 加守卫点、7 整体移动。
   * 加守卫点的安全等级在 1 上按 ←/→ 调，不再有 sub 10 子页。 */
  if (g_wpMenuSub == PG_GUARD && g_wpMenuSubSel == 7) return 1;
  return g_wpMenuSub == PG_GUARD && (g_wpMenuSubSel == 0 || g_wpMenuSubSel == 1);
}

/* 2026-12-11 用户要求：梯子页的「新建梯子」也要先给虚线预置，不能一按 5 就冒出来。
 * 和守卫区工具同一个思路：菜单停在那一项就画框，只画不建，按 5 才实体化。
 *   1 = 新建梯子：框 = 1.5 × 6.0 × 0.6，朝向 = 相机 + 180°（和按 5 建出来的一致）
 *   2 = 移动梯子已选中：框 = 那个梯子自己的长宽高和朝向，挪过去就是它 */
int wp_climb_preview(void) {
  if (g_wpMenuSub != PG_CLIMB) return 0;
  if (g_wpMenuSubSel == 0) return 1;
  if (g_wpMenuSubSel == 5 && climb_move_armed()) return 2;
  return 0;
}

/* 一段虚线：从 a 到 b，按 dash/gap 切开，每小段一个薄方块 */
static void bs_dash_line(V3 a, V3 b, float dash, float gap, float w) {
  V3 d;
  float len, step, t;
  d.x = b.x - a.x; d.y = b.y - a.y; d.z = b.z - a.z;
  len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
  if (len < 0.05f) { bs_line(a, b, w); return; }
  if (dash < 0.01f) dash = 0.01f;
  if (gap < 0.0f) gap = 0.0f;
  step = dash + gap;
  for (t = 0.0f; t < len - 0.001f; t += step) {
    float t0 = t, t1 = t + dash;
    V3 p0, p1;
    if (t1 > len) t1 = len;
    p0.x = a.x + d.x * (t0 / len); p0.y = a.y + d.y * (t0 / len); p0.z = a.z + d.z * (t0 / len);
    p1.x = a.x + d.x * (t1 / len); p1.y = a.y + d.y * (t1 / len); p1.z = a.z + d.z * (t1 / len);
    bs_line(p0, p1, w);
  }
}
/* 虚线长方体框（12 条边全虚线）：c = 中心，h = 半尺寸 */
static void bs_dash_box(V3 c, V3 h, float dash, float gap, float w) {
  int i;
  V3 p[8];
  static const int eg[12][2] = {
    {0,1},{1,2},{2,3},{3,0},{4,5},{5,6},{6,7},{7,4},{0,4},{1,5},{2,6},{3,7}
  };
  p[0].x = c.x - h.x; p[0].y = c.y - h.y; p[0].z = c.z - h.z;
  p[1].x = c.x + h.x; p[1].y = c.y - h.y; p[1].z = c.z - h.z;
  p[2].x = c.x + h.x; p[2].y = c.y + h.y; p[2].z = c.z - h.z;
  p[3].x = c.x - h.x; p[3].y = c.y + h.y; p[3].z = c.z - h.z;
  p[4].x = c.x - h.x; p[4].y = c.y - h.y; p[4].z = c.z + h.z;
  p[5].x = c.x + h.x; p[5].y = c.y - h.y; p[5].z = c.z + h.z;
  p[6].x = c.x + h.x; p[6].y = c.y + h.y; p[6].z = c.z + h.z;
  p[7].x = c.x - h.x; p[7].y = c.y + h.y; p[7].z = c.z + h.z;
  for (i = 0; i < 12; i++) bs_dash_line(p[eg[i][0]], p[eg[i][1]], dash, gap, w);
}

/* 预置框多大：跟着「真正会被创建的东西」走，别凭感觉 */
static float ghost_size(int brush) {
  switch (brush) {
    case 1: return 0.60f;   /* 跳跃点：起点/落点框，比 0.28 的标记框大一圈才看得见 */
    case WP_BRUSH_CROUCH_RED:
    case WP_BRUSH_CROUCH_BLUE:
    case WP_BRUSH_CROUCH_NEUTRAL: return 0.50f;   /* 蹲守点红球 / 蓝球 / 黄球（标记 0.24） */
    case 3: return 0.66f;   /* 守卫点（标记 0.32） */
    case 4: return 3.00f;   /* 守卫区：游戏里就是 3 m 的 BoxCollider */
    case 5: return 3.00f;   /* 标签区：make_tag 半径 3.0 m */
    default: return 0.30f;  /* 普通路点（标记 0.14） */
  }
}
/* 预置框用什么颜色槽：和实体标记/图层同一套调色板，看到什么颜色就是什么类型 */
static int ghost_slot(int brush) {
  switch (brush) {
    case 1: return 4;       /* 跳跃 = 青 */
    case WP_BRUSH_CROUCH_RED: return CROUCH_BALL_RED;     /* 菜单选红球项 → 预览框红 */
    case WP_BRUSH_CROUCH_BLUE: return CROUCH_BALL_BLUE;   /* 菜单选蓝球项 → 预览框蓝 */
    case WP_BRUSH_CROUCH_NEUTRAL: return CROUCH_BALL_NEUTRAL;   /* 菜单选黄球项 → 预览框黄 */
    case 3: return 2;       /* 守卫点 */
    case 4: return 3;       /* 守卫区 */
    case 5: return 6;       /* 标签区 */
    case 6: return 11;      /* 出生点 BL：和 read_spawns 的幽灵出生同色（蓝） */
    case 7: return 12;      /* 出生点 GR：和保卫者出生同色（红） */
    case 8: return 13;      /* 出生点 中立：和中立点同色（灰） */
    default: return 5;      /* 普通路点 */
  }
}
static int ghost_mesh_key(int brush) {
  if (brush == WP_BRUSH_CROUCH_BLUE || brush == WP_BRUSH_CROUCH_NEUTRAL)
    return WP_BRUSH_CROUCH_RED;   /* 红 / 蓝 / 黄蹲守点共用同一个虚线框网格 */
  if (brush < 0 || brush > 5) return 0;
  return brush == 5 ? 4 : brush;   /* 标签区复用守卫区那个 3 m 框 */
}
static P ghost_box_mesh(int brush) {
  int key = ghost_mesh_key(brush);
  float s = ghost_size(brush), dash, gap;
  V3 c, h;
  if (g_ghostMesh[key] && uobj_live(g_ghostMesh[key])) return g_ghostMesh[key];
  g_ghostMesh[key] = 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  dash = s / 6.0f;
  if (dash < 0.06f) dash = 0.06f;   /* 小框的虚线也得看得见 */
  gap = dash * 0.7f;
  bs_reset();
  h.x = s * 0.5f; h.y = h.x; h.z = h.x;
  c.x = 0.0f; c.y = h.y; c.z = 0.0f;   /* 贴地：框底正好落在准星落点上 */
  bs_dash_box(c, h, dash, gap, 0.012f + s * 0.008f);
  g_ghostMesh[key] = build_mesh();
  if (g_ghostMesh[key]) {
    root_put(g_ghostMesh[key]);     /* 网格只建一次：钉住，别让 GC 回收 */
    elog("ghost: mesh brush=%d size=%.2f verts=%d tris=%d", key, s, g_bNV, g_bNI / 3);
  }
  return g_ghostMesh[key];
}
static P ghost_dot_mesh(void) {
  V3 c = { 0.0f, 0.0f, 0.0f }, h = { 0.045f, 0.045f, 0.045f };
  if (g_ghostMeshDot && uobj_live(g_ghostMeshDot)) return g_ghostMeshDot;
  g_ghostMeshDot = 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  bs_reset();
  bs_solid(c, h);
  g_ghostMeshDot = build_mesh();
  if (g_ghostMeshDot) root_put(g_ghostMeshDot);
  return g_ghostMeshDot;
}
/* 建一个只挂网格的 GameObject（MeshFilter + MeshRenderer，关阴影，不参与碰撞：
 * new_go 出来的对象本来就没有 Collider）。mrOut 拿回渲染器，后面要换材质。 */
static P ghost_go_new(const char* name, P mesh, int slot, P* mrOut) {
  P go, mf, mr, mat;
  if (mrOut) *mrOut = 0;
  if (!mesh || !g_mfType || !g_mrType) return 0;
  mat = mat_for(slot);
  if (!mat_alive(mat)) return 0;
  go = new_go(name);
  if (!go) return 0;
  ((set_layer_t)RVA(R_SETLAYER))(go, 0, 0);
  mf = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mfType, 0);
  mr = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mrType, 0);
  if (!mf || !mr) { ((destroy_t)RVA(R_DESTROY))(go, 0); return 0; }
  ((mf_setmesh_t)RVA(R_MF_SETMESH))(mf, mesh, 0);
  ((set_shmat_t)RVA(R_REND_SETSM))(mr, mat, 0);
  ((set_int1_t)RVA(R_REND_SHADOW))(mr, 0, 0);
  root_put(go);
  if (mrOut) *mrOut = mr;
  return go;
}

/* 梯子预置框：尺寸就是 make_climb 的默认 1.5 × 6.0 × 0.6，底面在本地 y = 0，
 * 本地 X = 宽、Z = 厚。摆放时放到底部中心再按 yaw 转，转出来的体积和
 * draw_climb_vis 画的线框是同一个（euler Y = 180 - yaw）。
 * 网格只建一次；移动梯子时用 transform 的 scale 拉到实际长宽高，不重建网格。 */
static P climb_ghost_mesh(void) {
  V3 c, h;
  if (g_climbGhostMesh && uobj_live(g_climbGhostMesh)) return g_climbGhostMesh;
  g_climbGhostMesh = 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  bs_reset();
  h.x = 1.5f * 0.5f;
  h.y = 6.0f * 0.5f;
  h.z = 0.6f * 0.5f;
  c.x = 0.0f; c.y = h.y; c.z = 0.0f;   /* 底面贴地：框底正好落在梯子底部 */
  bs_dash_box(c, h, 0.30f, 0.20f, 0.030f);
  g_climbGhostMesh = build_mesh();
  if (g_climbGhostMesh) {
    root_put(g_climbGhostMesh);
    elog("ghost: climb mesh 1.5x6.0x0.6 verts=%d tris=%d", g_bNV, g_bNI / 3);
  }
  return g_climbGhostMesh;
}

/* 摆虚线框：位置每帧写；旋转 / 缩放只在真的变了才调，省掉每帧两次跨语言调用。
 * 梯子预览会转、会缩放，切回点位预览时必须复位成 0 和 1，否则框会带着
 * 上一手的角度和拉伸，看起来像"框歪了"。 */
static void ghost_pose(P go, V3 pos, float yaw, const V3* scl) {
  P tr;
  V3 e;
  if (!go) return;
  tr = get_tr(go);
  if (!tr) return;
  ((set_pos_t)RVA(R_SET_POS))(tr, pos, 0);
  if (g_ghostPoseGo != go) {   /* 新对象本来就是单位姿态，只把缓存对齐 */
    g_ghostPoseGo = go;
    g_ghostYaw = 0.0f;
    g_ghostScl.x = g_ghostScl.y = g_ghostScl.z = 1.0f;
  }
  if (g_ghostYaw != yaw) {
    g_ghostYaw = yaw;
    e.x = 0.0f; e.y = yaw; e.z = 0.0f;
    ((set_pos_t)RVA(R_SET_EULER))(tr, e, 0);
  }
  if (scl && (g_ghostScl.x != scl->x || g_ghostScl.y != scl->y || g_ghostScl.z != scl->z)) {
    g_ghostScl = *scl;
    ((set_scale_t)RVA(R_SET_SCALE))(tr, *scl, 0);
  }
}

/* 起点 A 的立体标记：绿色方块 + 一根细竖条（远处也看得见）。
 * 网格只建一次，之后每帧只改坐标/显隐。 */
static P a_mark_mesh(void) {
  V3 c, h;
  if (g_aMarkMesh && uobj_live(g_aMarkMesh)) return g_aMarkMesh;
  g_aMarkMesh = 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  bs_reset();
  c.x = 0.0f; c.y = 0.18f; c.z = 0.0f; h.x = 0.17f; h.y = 0.17f; h.z = 0.17f;
  bs_solid(c, h);
  c.x = 0.0f; c.y = 0.95f; c.z = 0.0f; h.x = 0.035f; h.y = 0.85f; h.z = 0.035f;
  bs_solid(c, h);
  g_aMarkMesh = build_mesh();
  if (g_aMarkMesh) root_put(g_aMarkMesh);
  return g_aMarkMesh;
}
static void a_mark_hide(void) {
  if (g_aMarkGo && uobj_live(g_aMarkGo))
    UCF_SET_ACTIVE(g_aMarkGo, 0, 0);
}
static void a_mark_tick(void) {
  P mesh;
  V3 q;
  if (!g_nedHasA) { a_mark_hide(); return; }
  mesh = a_mark_mesh();
  if (!mesh) return;
  if (!g_aMarkGo || !uobj_live(g_aMarkGo)) {
    g_aMarkGo = ghost_go_new("UCF_AMark", mesh, 2, 0);   /* slot 2 = 绿 */
    if (!g_aMarkGo) return;
    elog("ghost: A 起点标记已创建（绿色方块 + 竖条）");
  }
  q = g_nedA;
  q.y += 0.02f;
  ((set_pos_t)RVA(R_SET_POS))(get_tr(g_aMarkGo), q, 0);
  UCF_SET_ACTIVE(g_aMarkGo, 1, 0);
}

/* 方向箭头网格：本地 +Z 指向箭头前方（用 euler Y 转到实际方向，不用四元数） */
static P ghost_arrow_mesh(void) {
  V3 tip, l, r;
  if (g_ghostArrowMesh && uobj_live(g_ghostArrowMesh)) return g_ghostArrowMesh;
  g_ghostArrowMesh = 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  bs_reset();
  tip.x = 0.0f; tip.y = 0.0f; tip.z = 0.42f;
  l.x = -0.19f; l.y = 0.0f; l.z = 0.0f;
  r.x = 0.19f; r.y = 0.0f; r.z = 0.0f;
  bs_line(tip, l, 0.075f);
  bs_line(tip, r, 0.075f);
  g_ghostArrowMesh = build_mesh();
  if (g_ghostArrowMesh) root_put(g_ghostArrowMesh);
  return g_ghostArrowMesh;
}
static void ghost_arrow_hide(void) {
  if (g_ghostArrowGo && uobj_live(g_ghostArrowGo))
    UCF_SET_ACTIVE(g_ghostArrowGo, 0, 0);
}
/* dirMode: 1 = A->B，2 = B->A（单向才有）。pos/hint 都按「箭头指向哪边」来摆。 */
static void ghost_arrow_tick(int dirMode, V3 from, V3 to) {
  P mesh;
  V3 d, q, e;
  float len;
  if (dirMode != 1 && dirMode != 2) { ghost_arrow_hide(); return; }
  d.x = to.x - from.x; d.y = to.y - from.y; d.z = to.z - from.z;
  len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
  if (len < 0.9f) { ghost_arrow_hide(); return; }   /* 太近：跳点和边都不允许 */
  d.x /= len; d.y /= len; d.z /= len;
  mesh = ghost_arrow_mesh();
  if (!mesh) { ghost_arrow_hide(); return; }
  if (!g_ghostArrowGo || !uobj_live(g_ghostArrowGo)) {
    g_ghostArrowGo = ghost_go_new("UCF_GhostArrow", mesh, 7, 0);   /* slot 7 = 橙 */
    if (!g_ghostArrowGo) return;
    elog("ghost: 方向箭头已创建（橙色，dirMode=%d）", dirMode);
  }
  if (dirMode == 1) {   /* A->B：箭头摆在落点前，指向落点 */
    q.x = to.x - d.x * 0.55f; q.y = to.y - d.y * 0.55f; q.z = to.z - d.z * 0.55f;
    e.x = 0.0f; e.y = atan2f(d.x, d.z) * 57.29578f; e.z = 0.0f;
  } else {              /* B->A：箭头摆在起点前，指回起点 */
    q.x = from.x + d.x * 0.55f; q.y = from.y + d.y * 0.55f; q.z = from.z + d.z * 0.55f;
    e.x = 0.0f; e.y = atan2f(-d.x, -d.z) * 57.29578f; e.z = 0.0f;
  }
  q.y += 0.12f;
  ((set_pos_t)RVA(R_SET_POS))(get_tr(g_ghostArrowGo), q, 0);
  ((set_pos_t)RVA(R_SET_EULER))(get_tr(g_ghostArrowGo), e, 0);
  UCF_SET_ACTIVE(g_ghostArrowGo, 1, 0);
}
static void ghost_dir_arrow_hide(void) {
  if (g_dirGhostGo && uobj_live(g_dirGhostGo)) UCF_SET_ACTIVE(g_dirGhostGo, 0, 0);
}
static void ghost_dir_arrow_tick(V3 p, float yaw) {
  P mesh;
  V3 d, q, e;
  if (yaw <= YAW_NONE + 1.0f) { ghost_dir_arrow_hide(); return; }
  mesh = ghost_arrow_mesh();
  if (!mesh) { ghost_dir_arrow_hide(); return; }
  if (!g_dirGhostGo || !uobj_live(g_dirGhostGo)) {
    g_dirGhostGo = ghost_go_new("UCF_GhostDir", mesh, 7, 0);   /* slot 7 = 橙 */
    if (!g_dirGhostGo) return;
    elog("ghost: 朝向预览箭头已创建（橙色）");
  }
  dir_of_yaw(yaw, &d);
  q.x = p.x + d.x * 0.55f;
  q.y = p.y + 0.10f;
  q.z = p.z + d.z * 0.55f;
  e.x = 0.0f;
  e.y = atan2f(d.x, d.z) * 57.29578f;
  e.z = 0.0f;
  ((set_pos_t)RVA(R_SET_POS))(get_tr(g_dirGhostGo), q, 0);
  ((set_pos_t)RVA(R_SET_EULER))(get_tr(g_dirGhostGo), e, 0);
  UCF_SET_ACTIVE(g_dirGhostGo, 1, 0);
}
/* 换图 / 退出时把预览全部丢掉（对象已经随场景销毁，网格缓存也要重来） */
void ghost_reset(void) {
  int i;
  g_ghostGo = g_ghostMf = g_ghostMr = 0;
  g_nrGo = g_nrMf = g_nrMr = 0;
  g_nrMesh = 0;
  g_nrSig = 0;
  g_nrRingN = 0;
  g_nrPendGo = g_nrPendMf = g_nrPendMr = 0;
  g_nrPendMesh = 0;
  g_nrPendVer = -1;
  for (i = 0; i < GHOST_MAXDOT; i++) { g_ghostDots[i] = 0; g_ghostDotMr[i] = 0; }
  for (i = 0; i < 6; i++) g_ghostMesh[i] = 0;
  g_ghostMeshDot = 0;
  g_ghostShown = 0;
  g_ghostPvOk = 0;
  g_ghostValid = 0;
  g_ghostPrev = 0;
  g_ghostPvIdx = -1;
  g_aMarkGo = g_aMarkMesh = 0;
  g_ghostArrowGo = g_ghostArrowMesh = 0;
  g_dirGhostGo = 0;
  g_climbGhostMesh = 0;
  g_ghostPoseGo = 0;
  g_ghostYaw = 0.0f;
  g_ghostScl.x = g_ghostScl.y = g_ghostScl.z = 1.0f;
}
static void ghost_hide(void) {
  int i;
  if (g_ghostShown) {
    if (g_ghostGo && uobj_live(g_ghostGo))
      UCF_SET_ACTIVE(g_ghostGo, 0, 0);
    for (i = 0; i < GHOST_MAXDOT; i++)
      if (g_ghostDots[i] && uobj_live(g_ghostDots[i]))
        UCF_SET_ACTIVE(g_ghostDots[i], 0, 0);
  }
  g_ghostShown = 0;
  g_ghostPvOk = 0;
  g_ghostValid = 0;
  g_ghostPrev = 0;
  ghost_arrow_hide();
  ghost_dir_arrow_hide();
}

/* ---- 可走面补块预览（2026-12-13）------------------------------------
 * 画框 / 移动时：外框是一圈贴着地形的虚线（逐点打射线，斜面就是斜的），
 * 里面按格点连细线。和梯子框一样只画不建，按 5 / 松左键才落地。 */
#define NR_RING_MAX 1024
static V3 g_nrRing[NR_RING_MAX];

static unsigned nr_sig_add(unsigned h, float v) {
  int i = (int)(v * 64.0f + (v < 0 ? -0.5f : 0.5f));
  return (h ^ (unsigned)i) * 16777619u;
}

static V3 nr_on_ground(V3 p) {
  V3 g;
  if (ground_below(p, 2.5f, 9.0f, &g)) return g;
  return p;
}

static void nr_ring_push(V3 p) {
  if (g_nrRingN < NR_RING_MAX) g_nrRing[g_nrRingN++] = p;
}

static void nr_edge_sample(V3 a, V3 b, float step) {
  float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
  float len = sqrtf(dx * dx + dy * dy + dz * dz);
  int n = (int)(len / step), i;
  if (n < 1) n = 1;
  for (i = 0; i < n; i++) {
    float t = (float)i / (float)n;
    V3 p;
    p.x = a.x + dx * t; p.y = a.y + dy * t; p.z = a.z + dz * t;
    nr_ring_push(nr_on_ground(p));
  }
}

static void nr_dash_ring(void) {
  const float dash = 0.30f, gap = 0.18f, w = 0.030f, step = 0.08f;
  float phase = 0.0f;
  int i;
  for (i = 0; i + 1 < g_nrRingN; i++) {
    V3 a = g_nrRing[i], b = g_nrRing[i + 1];
    float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
    float len = sqrtf(dx * dx + dy * dy + dz * dz);
    float t = 0.0f;
    if (len < 0.001f) continue;
    while (t < len) {
      float t1 = t + step;
      V3 p0, p1;
      if (t1 > len) t1 = len;
      if (phase < dash) {
        p0.x = a.x + dx * (t / len); p0.y = a.y + dy * (t / len); p0.z = a.z + dz * (t / len);
        p1.x = a.x + dx * (t1 / len); p1.y = a.y + dy * (t1 / len); p1.z = a.z + dz * (t1 / len);
        bs_line(p0, p1, w);
      }
      phase += (t1 - t);
      if (phase >= dash + gap) phase -= (dash + gap);
      t = t1;
    }
  }
}

static void nr_hide(void) {
  if (g_nrGo && uobj_live(g_nrGo)) UCF_SET_ACTIVE(g_nrGo, 0, 0);
}

static int nr_apply_mesh(int slot) {
  P m = build_mesh();
  if (!m) return 0;
  if (g_nrMesh && uobj_live(g_nrMesh)) ((destroy_t)RVA(R_DESTROY))(g_nrMesh, 0);
  g_nrMesh = m;
  root_put(g_nrMesh);
  if (!g_nrGo || !uobj_live(g_nrGo)) {
    g_nrGo = ghost_go_new("UCF_NmRect", g_nrMesh, slot, &g_nrMr);
    if (!g_nrGo) return 0;
    g_nrMf = ((getcomp_t)RVA(R_GETCOMP))(g_nrGo, g_mfType, 0);
  }
  if (g_nrMf) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_nrMf, g_nrMesh, 0);
  if (g_nrMr) {
    P mat = mat_for(slot);
    if (mat_alive(mat)) ((set_shmat_t)RVA(R_REND_SETSM))(g_nrMr, mat, 0);
  }
  {
    V3 zero = { 0, 0, 0 }, one = { 1, 1, 1 };
    ghost_pose(g_nrGo, zero, 0.0f, &one);
  }
  UCF_SET_ACTIVE(g_nrGo, 1, 0);
  return 1;
}

/* a = 起点角，yaw/w/d = 和落盘一致的那套；格点按 u/v 摆，每个点单独贴地 */
static void nr_draw_rect(V3 a, float yaw, float w, float d, int nx, int nz) {
  V3 gr[NMR_NMAX][NMR_NMAX];
  V3 u, v;
  int i, j;
  float cw, cd;
  nmrect_basis(yaw, &u, &v);
  cw = w / (float)nx;
  cd = d / (float)nz;
  for (j = 0; j <= nz; j++) {
    for (i = 0; i <= nx; i++) {
      V3 p;
      p.x = a.x + u.x * cw * (float)i + v.x * cd * (float)j;
      p.z = a.z + u.z * cw * (float)i + v.z * cd * (float)j;
      p.y = a.y;
      gr[j][i] = nr_on_ground(p);
    }
  }
  /* 外框：四条边逐点贴地（步长 0.30 m，斜面才看得出折） */
  g_nrRingN = 0;
  nr_edge_sample(gr[0][0], gr[0][nx], 0.30f);
  nr_edge_sample(gr[0][nx], gr[nz][nx], 0.30f);
  nr_edge_sample(gr[nz][nx], gr[nz][0], 0.30f);
  nr_edge_sample(gr[nz][0], gr[0][0], 0.30f);
  nr_ring_push(gr[0][0]);
  bs_reset();
  nr_dash_ring();
  /* 内部格线：细线，按格点高度连 */
  for (i = 1; i < nx; i++)
    for (j = 0; j < nz; j++) bs_line(gr[j][i], gr[j + 1][i], 0.012f);
  for (j = 1; j < nz; j++)
    for (i = 0; i < nx; i++) bs_line(gr[j][i], gr[j][i + 1], 0.012f);
  /* 四个角点 */
  {
    V3 h = { 0.05f, 0.05f, 0.05f };
    bs_solid(gr[0][0], h);
    bs_solid(gr[0][nx], h);
    bs_solid(gr[nz][nx], h);
    bs_solid(gr[nz][0], h);
  }
}

void nmrect_ghost_tick(void) {
  static DWORD lastMs;
  int st = nmrect_state();
  unsigned sig = 2166136261u;
  V3 a, b;
  float yaw = 0, w = 0, d = 0;
  int nx = 1, nz = 1;
  DWORD now = GetTickCount();
  ghost_hide();
  if (st == 1) {
    V3 p;
    if (!nmrect_aim(&p)) { nr_hide(); return; }
    sig = nr_sig_add(sig, p.x); sig = nr_sig_add(sig, p.y); sig = nr_sig_add(sig, p.z);
    sig = nr_sig_add(sig, 1.0f);
    if (sig != g_nrSig && (now - lastMs) >= 90) {
      V3 q = p;
      g_nrRingN = 0;
      bs_reset();
      {
        V3 h = { 0.16f, 0.02f, 0.16f };
        bs_solid(q, h);
      }
      if (!nr_apply_mesh(4)) { g_nrSig = sig; return; }
      lastMs = now;
      g_nrSig = sig;
    } else {
      nr_hide();
      if (!g_nrGo || !uobj_live(g_nrGo)) return;
      UCF_SET_ACTIVE(g_nrGo, 1, 0);
    }
    return;
  }
  if (st != 2 && st != 3) { nr_hide(); return; }
  if (!nmrect_preview_rect(&a, &b, &yaw, &w, &d, &nx, &nz)) { nr_hide(); return; }
  sig = nr_sig_add(sig, a.x); sig = nr_sig_add(sig, a.y); sig = nr_sig_add(sig, a.z);
  sig = nr_sig_add(sig, b.x); sig = nr_sig_add(sig, b.y); sig = nr_sig_add(sig, b.z);
  sig = nr_sig_add(sig, (float)nx); sig = nr_sig_add(sig, (float)nz);
  sig = nr_sig_add(sig, (float)st);
  {
    int bad = nmrect_preview_bad(0, 0);
    sig = nr_sig_add(sig, (float)bad);
  }
  if (sig != g_nrSig && (now - lastMs) >= 90) {
    V3 badPts[32];
    int nb, bi;
    nr_draw_rect(a, yaw, w, d, nx, nz);
    nb = nmrect_preview_bad(badPts, 32);
    for (bi = 0; bi < nb; bi++) {
      V3 h = { 0.09f, 0.09f, 0.09f };
      bs_solid(badPts[bi], h);      /* 打不到地面的点画成小方块，整框同时变红 */
    }
    if (!nr_apply_mesh(nb ? 12 : 4)) { g_nrSig = sig; return; }
    lastMs = now;
    g_nrSig = sig;
  } else {
    if (!g_nrGo || !uobj_live(g_nrGo)) return;
    UCF_SET_ACTIVE(g_nrGo, 1, 0);
  }
}

/* ---- 待生效补块层（2026-12-13）----------------------------------------
 * 当场生效默认关着：补块按 Ctrl+S 写进 navedit.txt，要重进图才合进面网。这段时间
 * 屏幕上原来什么都不显示，画到哪、贴没贴上全靠猜。这里按补块自己的高度表画一层
 * 实线网格（青色 slot 6），只表示位置和形状：线是实的，但面网里还没有这块，
 * 走不过去；重进图之后它会变成绿色的可走面线框。
 * 和预览分开：虚线 = 还没落，实线 = 已经落盘、等生效。 */
static void nr_pend_hide(void) {
  if (g_nrPendGo && uobj_live(g_nrPendGo)) UCF_SET_ACTIVE(g_nrPendGo, 0, 0);
}

static int nr_pend_apply_mesh(int slot) {
  P m = build_mesh();
  if (!m) return 0;
  if (g_nrPendMesh && uobj_live(g_nrPendMesh)) ((destroy_t)RVA(R_DESTROY))(g_nrPendMesh, 0);
  g_nrPendMesh = m;
  root_put(g_nrPendMesh);
  if (!g_nrPendGo || !uobj_live(g_nrPendGo)) {
    g_nrPendGo = ghost_go_new("UCF_NmPend", g_nrPendMesh, slot, &g_nrPendMr);
    if (!g_nrPendGo) return 0;
    g_nrPendMf = ((getcomp_t)RVA(R_GETCOMP))(g_nrPendGo, g_mfType, 0);
  }
  if (g_nrPendMf) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_nrPendMf, g_nrPendMesh, 0);
  if (g_nrPendMr) {
    P mat = mat_for(slot);
    if (mat_alive(mat)) ((set_shmat_t)RVA(R_REND_SETSM))(g_nrPendMr, mat, 0);
  }
  {
    V3 zero = { 0, 0, 0 }, one = { 1, 1, 1 };
    ghost_pose(g_nrPendGo, zero, 0.0f, &one);
  }
  UCF_SET_ACTIVE(g_nrPendGo, 1, 0);
  return 1;
}

static V3 nr_pend_p(const V3* a, const V3* u, const V3* v,
                    float cw, float cd, int nx, int i, int j, const float* h) {
  V3 p;
  p.x = a->x + u->x * cw * (float)i + v->x * cd * (float)j;
  p.z = a->z + u->z * cw * (float)i + v->z * cd * (float)j;
  p.y = h[j * (nx + 1) + i];
  return p;
}

/* 每帧：块集合没变就只保活，变了就重画一次 */
void nmrect_pending_tick(void) {
  int n, k, ver, lines = 0, drawn = 0;
  if (!g_nmShow) { nr_pend_hide(); return; }
  n = nmrect_pending_count();
  if (n <= 0) { nr_pend_hide(); g_nrPendVer = -1; return; }
  ver = nmrect_version();
  if (ver == g_nrPendVer && g_nrPendGo && uobj_live(g_nrPendGo)) {
    UCF_SET_ACTIVE(g_nrPendGo, 1, 0);
    return;
  }
  bs_reset();
  for (k = 0; k < n && drawn < 200 && lines < 2400; k++) {
    V3 a, u, v;
    float yaw, w, d, cw, cd;
    int nx, nz, i, j;
    const float* h = 0;
    if (!nmrect_pending_get(k, &a, &yaw, &w, &d, &nx, &nz, &h) || !h) continue;
    if (nx < 1 || nz < 1) continue;
    nmrect_basis(yaw, &u, &v);
    cw = w / (float)nx;
    cd = d / (float)nz;
    /* 外框：按格段连，起伏跟着高度表走 */
    for (i = 0; i < nx; i++) {
      bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, i, 0, h),
              nr_pend_p(&a, &u, &v, cw, cd, nx, i + 1, 0, h), 0.030f);
      bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, i, nz, h),
              nr_pend_p(&a, &u, &v, cw, cd, nx, i + 1, nz, h), 0.030f);
      lines += 2;
    }
    for (j = 0; j < nz; j++) {
      bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, 0, j, h),
              nr_pend_p(&a, &u, &v, cw, cd, nx, 0, j + 1, h), 0.030f);
      bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, nx, j, h),
              nr_pend_p(&a, &u, &v, cw, cd, nx, nx, j + 1, h), 0.030f);
      lines += 2;
    }
    /* 两条对角线：块再小也一眼看出是「补的一块」，不是面网原有的边 */
    bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, 0, 0, h),
            nr_pend_p(&a, &u, &v, cw, cd, nx, nx, nz, h), 0.012f);
    bs_line(nr_pend_p(&a, &u, &v, cw, cd, nx, nx, 0, h),
            nr_pend_p(&a, &u, &v, cw, cd, nx, 0, nz, h), 0.012f);
    lines += 2;
    drawn++;
  }
  if (drawn > 0 && nr_pend_apply_mesh(6)) g_nrPendVer = ver;
  else { nr_pend_hide(); g_nrPendVer = -1; }
}

/* 每帧（主线程）：摆好虚线框 + A→准星 的虚线点 */
void ghost_tick(void) {
  V3 p, from, ro, rd;
  P mesh, dot;
  int brush, line, i, ok = 1, needNode = 0, slot = 5, arrowMode = 0;
  int used = 0, preview = 0;
  static int uiTick;

  /* 除了「已开笔刷 / 正在连线」，菜单停在「守卫区工具」的选中行时也要画框（只预览）；
   * 梯子页选中「新建梯子」（或移动已选中）时同理，画的是梯子体积。 */
  if (!g_wpMenuOpen || (!g_wpArm && !g_wpLinkStep &&
                        !wp_guard_preview() && !wp_climb_preview() &&
                        !nmrect_state())) {
    ghost_hide();
    nr_hide();
    a_mark_hide();          /* A 标记只在编菜单里出现，关掉菜单就收起来 */
    return;
  }
  /* 可走面补块：自己一套虚线网格，不走下面的笔刷 / 守卫区分支 */
  if (nmrect_state()) {
    nmrect_ghost_tick();
    return;
  }
  /* A 起点的绿标记先摆好：后面就算准星没打到地面（抬头看天）也留着 */
  a_mark_tick();
  if (!g_ghostGo || !uobj_live(g_ghostGo)) {
    /* 对象没了：姿态缓存一起作废，下一手重建时从单位姿态重新写 */
    g_ghostGo = g_ghostMf = g_ghostMr = 0;
    g_ghostPoseGo = 0;
    g_ghostYaw = 0.0f;
    g_ghostScl.x = g_ghostScl.y = g_ghostScl.z = 1.0f;
  }
  if (!cam_point_ray(&p, &ro, &rd)) { ghost_hide(); return; }

  /* 2026-12-11 用户要求：梯子页选中「新建梯子」时先给虚线预置，说明按 5 会放到哪，
   * 不要一按 5 就冒出来。梯子有 yaw 和长宽高，框要转、要能拉伸，和下面按笔刷
   * 缓存正方体那一套不同，所以单独一条分支，画完就结束。 */
  {
    int cmode = wp_climb_preview();
    if (cmode) {
      P cm = climb_ghost_mesh();
      CLIMB* c = (cmode == 2) ? climb_sel_get() : 0;
      float yaw = yaw_norm(cam_dir_yaw() + 180.0f);
      float w = 1.5f, h = 6.0f, d = 0.6f;
      V3 q, sc;
      if (c) { w = c->w; h = c->h; d = c->d; yaw = c->yaw; }
      /* 新建：和按 5 建梯子同一套落点（近墙打点压到脚底）；准星落在某根梯子顶端时
       * 直接画成接在它上面（同一根竖线），和 C_NEW 里的 climb_stack_target 同一份规则。
       * 移动：和按 5 确认同一份磁吸（靠近别的梯子顶面就贴上去），不做脚底修正。 */
      if (cmode == 1) {
        V3 sp, nrm, p2;
        CLIMB* base;
        nrm.x = nrm.y = nrm.z = 0.0f;
        /* 同一个准星再要一次法线：贴墙要看命中的是不是竖面 */
        if (cam_point_normal(&p2, &nrm)) p = p2;
        climb_place_point(&p);
        base = climb_stack_target(&p, &sp, &yaw);
        if (base) { p = sp; w = base->w; h = base->h; d = base->d; }
        else climb_wall_fit(&nrm, &p, d, &yaw);   /* 和 C_NEW 同一份贴墙规则 */
      }
      if (cmode == 2 && c) climb_move_snap(c, &p, &yaw);
      q = p;
      q.y += 0.02f;               /* 底面离地 2 cm：贴着地面画会闪 */
      sc.x = (w > 0.01f) ? w / 1.5f : 1.0f;
      sc.y = (h > 0.01f) ? h / 6.0f : 1.0f;
      sc.z = (d > 0.01f) ? d / 0.6f : 1.0f;
      if (!cm) { ghost_hide(); return; }
      if (!g_ghostGo) {
        g_ghostGo = ghost_go_new("UCF_Ghost", cm, 6, &g_ghostMr);
        if (!g_ghostGo) { ghost_hide(); return; }
        g_ghostMf = ((getcomp_t)RVA(R_GETCOMP))(g_ghostGo, g_mfType, 0);
      }
      if (g_ghostMf) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_ghostMf, cm, 0);
      if (g_ghostMr) {
        P mat = mat_for(6);       /* 青：和真正建出来的梯子线框同色 */
        if (mat_alive(mat)) ((set_shmat_t)RVA(R_REND_SETSM))(g_ghostMr, mat, 0);
      }
      /* 本地 X 是宽、Z 是厚，euler Y = 180 - yaw 和 climb_update_ref 同一个换算 */
      ghost_pose(g_ghostGo, q, 180.0f - yaw, &sc);
      UCF_SET_ACTIVE(g_ghostGo, 1, 0);
      g_ghostShown = 1;
      /* 梯子预览不画 A→准星 的虚线点，也不画方向箭头 */
      for (i = 0; i < GHOST_MAXDOT; i++)
        if (g_ghostDots[i] && uobj_live(g_ghostDots[i]))
          UCF_SET_ACTIVE(g_ghostDots[i], 0, 0);
      ghost_arrow_hide();
      ghost_dir_arrow_hide();
      g_ghostPv = p;              /* 菜单显示的坐标 = 梯子底面的真实落点（不含 2 cm） */
      g_ghostPvOk = 1;
      g_ghostValid = 1;
      g_ghostPrev = 1;
      if ((++uiTick % 12) == 0) menu_refresh();
      return;
    }
  }
  /* 没开笔刷却走到这里 = 「守卫区工具」的落点预览：尺寸/颜色按真会建的东西取 */
  preview = (!g_wpArm && !g_wpLinkStep);
  brush = preview ? ((g_wpMenuSub == PG_GUARD && g_wpMenuSubSel == 0) ? 4 : 3)
                  : (g_wpArm ? g_wpBrush : 0);
  /* 整体移动守卫区：预览框 = 3 m 区的落点（和真会移动的区同尺寸） */
  if (preview && g_wpMenuSub == PG_GUARD && g_wpMenuSubSel == 7) brush = 4;
  if (brush < 0 || brush >= WP_BRUSH_N) brush = 0;

  /* 预置点必须和真正落点的规则一致，否则预览就是在骗人：
   *   跳跃起点 / 路径两端   必须是准星压住的路点（nav_pick_ray 和按键时同一个选点器，
   *                         wp_place / nav_link_one 也这么找）—— 2026-11-26 起不再看
   *                         「落点 3 m 内」，方块挂在哪层表面上都行；
   *   跳跃落点             准星压住的路点（不是起点）就用它，没有就按准星补一个；
   *   普通/蹲守/守卫点/守卫区/标签区  就是准星落点。
   * 准星没压住节点 / 离起点太近（<1.5 m）时画灰框（slot 13）：这一下按下去会被拒绝。 */
  ok = 1;
  needNode = 0;
  g_ghostPvIdx = -1;
  if (g_wpLinkStep == 1 || g_wpLinkStep == 2) needNode = 1;
  else if (g_wpArm && brush == 1 && !g_nedHasA) needNode = 1;
  if (needNode) {
    /* 和真正按下去用同一个选点器（准星射线）：预览绿了，按下去一定选中 */
    P g = navfix_point_graph();
    int ni = g ? nav_pick_ray(g, &ro, &rd, 0, 0) : -1;
    if (ni >= 0) { nav_pos(nav_node(g, ni), &p); g_ghostPvIdx = ni; }
    else ok = 0;
  } else if (g_wpArm && brush == 1 && g_nedHasA) {
    P g = navfix_point_graph();
    int nb = g ? nav_pick_ray(g, &ro, &rd, 0, 0) : -1;
    int na = g ? nav_find(g, &g_nedA, 0.6f) : -1;
    if (nb >= 0 && nb != na) { nav_pos(nav_node(g, nb), &p); g_ghostPvIdx = nb; }
    else if (nav_d2(&g_nedA, &p) < 2.25f) ok = 0;   /* 1.5 m：太近会「原地跳」 */
  }
  /* 2026-11-27：守卫点只挂在已有守卫区里（不再连带建区）。区外按 5 会被拒绝，
   * 预览框就照这个规则变灰（slot 13），别让虚线框看起来「按下去就能建」。 */
  if (ok && brush == 3 && area_at(&p) < 0) ok = 0;
  /* 整体移动：还没选中原区时，准星不在任何 3 m 框里 -> 灰框（按 5 会被拒绝） */
  if (ok && brush == 4 && g_wpMenuSub == PG_GUARD && g_wpMenuSubSel == 7 && g_areaMoveAid < 0
      && area_at(&p) < 0) ok = 0;
  /* 颜色语义：这一步会变成「起点」就绿，会变成「终点」就红，其余按类型色。
   * （跳跃点两次点击也是先起点后落点，规则一样） */
  {
    int isStart = (g_wpLinkStep == 1) || (g_wpArm && brush == 1 && !g_nedHasA);
    int isEnd   = (g_wpLinkStep == 2) || (g_wpArm && brush == 1 && g_nedHasA);
    if (!ok) slot = 13;            /* 灰 = 这里按下去会被拒绝 */
    else if (isStart) slot = 2;    /* 起点绿 */
    else if (isEnd) slot = 12;     /* 终点红 */
    else slot = ghost_slot(brush);
  }

  /* A -> 预置点 的虚线什么时候画：
   *   跳跃点且 A 已选；或者「建立路径」已选 A 等 B（g_wpLinkStep==2）。 */
  line = 0;
  from.x = from.y = from.z = 0.0f;
  if (g_nedHasA && ((g_wpArm && brush == 1) || g_wpLinkStep == 2)) {
    line = 1;
    from = g_nedA;
  }
  /* 方向箭头：跳跃链接固定 A->B；建立路径按 g_wpPath（0 = 双向不画） */
  if (line) {
    if (g_wpLinkStep == 2) arrowMode = (g_wpPath == 1) ? 1 : 0;
    else if (g_wpArm && brush == 1) arrowMode = 1;
  }

  /* 预览「按下去会建在哪」：menu_activate 里给守卫区/守卫点也是先 +0.05，跟着来。
   * 出生点例外：真正写进去的高度是"地面 + 原生高度"（spawn_fix_height），
   * 预览也按同一套摆，否则框在脚下、建出来却在半空。 */
  if (brush == MT_SPAWN_BL || brush == MT_SPAWN_GR || brush == MT_SPAWN_NT) {
    V3 g;
    if (ground_below(p, 1.0f, 40.0f, &g)) p.y = g.y + spawn_height_gap();
    else p.y += 0.05f;
  } else if (preview) {
    p.y += 0.05f;
  }
  p.y += 0.02f;   /* 抬高 2 cm：虚线和地面 z-fighting 会闪 */
  g_ghostPv = p;
  g_ghostPvOk = 1;
  g_ghostValid = ok;
  g_ghostPrev = preview;

  mesh = ghost_box_mesh(brush);
  if (!mesh) { ghost_hide(); return; }
  if (!g_ghostGo) {
    g_ghostGo = ghost_go_new("UCF_Ghost", mesh, slot, &g_ghostMr);
    if (!g_ghostGo) { ghost_hide(); return; }
    g_ghostMf = ((getcomp_t)RVA(R_GETCOMP))(g_ghostGo, g_mfType, 0);
  }
  if (g_ghostMf) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_ghostMf, mesh, 0);
  if (g_ghostMr) {
    P mat = mat_for(slot);
    if (mat_alive(mat)) ((set_shmat_t)RVA(R_REND_SETSM))(g_ghostMr, mat, 0);
  }
  /* 守卫区的 BoxCollider 是「以 transform 为中心」的 3 m 立方体（make_area 只改
   * scale、不改 offset）：预览框得按同样的中心摆，否则「框底贴地」看着对、建出来
   * 却是上下各伸 1.5 m，位置就骗人了。点位型（守卫点）沿用原来的「框底贴地」，
   * 和蹲守点 / 普通路点的预览一致。 */
  {
    V3 q = p;
    V3 one = { 1.0f, 1.0f, 1.0f };
    if (preview && brush == 4) q.y -= ghost_size(4) * 0.5f;
    /* 点位 / 守卫区的框永远不转不缩放；从梯子预览切回来时这里顺便把姿态复位 */
    ghost_pose(g_ghostGo, q, 0.0f, &one);
  }
  UCF_SET_ACTIVE(g_ghostGo, 1, 0);
  g_ghostShown = 1;

  /* 终点方向箭头：只有单向（A->B / B->A）才画；位置不合法时也收起来 */
  if (line && ok) ghost_arrow_tick(arrowMode, from, p);
  else ghost_arrow_hide();
  /* 蹲守点 / 守卫点的朝向预览：放之前先看见「人机会朝哪看」（= 相机朝向） */
  if ((g_wpArm || preview) && (brush == WP_BRUSH_CROUCH_RED || brush == WP_BRUSH_CROUCH_BLUE ||
                               brush == WP_BRUSH_CROUCH_NEUTRAL))
    ghost_dir_arrow_tick(p, cam_dir_yaw());
  else ghost_dir_arrow_hide();

  /* A -> 准星：等距一串小方块（不做旋转，省掉四元数那套） */
  if (line) {
    V3 d;
    float len;
    d.x = p.x - from.x; d.y = p.y - from.y; d.z = p.z - from.z;
    len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
    dot = (len > 0.4f) ? ghost_dot_mesh() : 0;
    if (dot) {
      int want = (int)(len / 0.55f) + 1;
      if (want > GHOST_MAXDOT) want = GHOST_MAXDOT;
      if (want < 2) want = 2;
      for (i = 1; i < want; i++) {
        float t = (float)i / (float)want;
        V3 q;
        q.x = from.x + d.x * t;
        q.y = from.y + d.y * t + 0.05f;
        q.z = from.z + d.z * t;
        if (!g_ghostDots[used] || !uobj_live(g_ghostDots[used])) {
          g_ghostDots[used] = ghost_go_new("UCF_GhostDot", dot, slot, &g_ghostDotMr[used]);
          if (!g_ghostDots[used]) break;
        }
        ((set_pos_t)RVA(R_SET_POS))(get_tr(g_ghostDots[used]), q, 0);
        UCF_SET_ACTIVE(g_ghostDots[used], 1, 0);
        used++;
      }
    }
  }
  /* 虚线点的颜色跟着当前笔刷走（切类型时旧点是别的颜色，看着会串味） */
  if (used) {
    P mat = mat_for(slot);
    if (mat_alive(mat))
      for (i = 0; i < used; i++)
        if (g_ghostDotMr[i] && uobj_live(g_ghostDotMr[i]))
          ((set_shmat_t)RVA(R_REND_SETSM))(g_ghostDotMr[i], mat, 0);
  }
  for (i = used; i < GHOST_MAXDOT; i++)
    if (g_ghostDots[i] && uobj_live(g_ghostDots[i]))
      UCF_SET_ACTIVE(g_ghostDots[i], 0, 0);

  /* 菜单里那行「预置点 (x y z)」要跟着准星走：文字是 UGUI，只在 ~5 Hz 刷 */
  if ((++uiTick % 12) == 0) menu_refresh();
}

/* 跳跃链接：Bot_JumpLink.Link[] 只有一个元素，endTransform 指向终点。
 * 2026-11-20 起可持久化：菜单里建一次会写 `jump add`，进图套包时 nav_apply_jumps 重建。 */
int make_jump_link_ex(V3 a, V3 b, float jspeed, float jacc, int jdir) {
  P endGo, startGo, comp, links, endTr, startTr, method;
  float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
  float len = sqrtf(dx * dx + dy * dy + dz * dz);
  int h = 0;
  if (!g_jumpType || !g_jumpLinkCls || !x_array_new) {
    elog("wpmenu: jump link class missing (type=%p link=%p)", g_jumpType, g_jumpLinkCls);
    return 0;
  }
  if (len < 0.2f) { elog("wpmenu: jump end too close"); return 0; }
  endGo = new_go("UCF_JumpEnd");
  if (!endGo) return 0;
  endTr = get_tr(endGo);
  if (endTr) ((set_pos_t)RVA(R_SET_POS))(endTr, b, 0);
  UCF_SET_ACTIVE(endGo, 1, 0);

  startGo = new_go("UCF_JumpLink");
  if (!startGo) return 0;
  startTr = get_tr(startGo);
  if (startTr) ((set_pos_t)RVA(R_SET_POS))(startTr, a, 0);
  comp = ((addcomp_t)RVA(R_ADDCOMP))(startGo, g_jumpType, 0);
  if (!comp) { elog("wpmenu: Bot_JumpLink AddComponent failed"); return 0; }

  links = x_array_new(g_jumpLinkCls, 1);
  if (!links) { elog("wpmenu: Link[] alloc failed"); return 0; }
  if (x_gchandle_new) h = (int)x_gchandle_new(links, 0);
  *(P*)((char*)links + 0x10) = endTr;              /* endTransform */
  *(P*)((char*)links + 0x14) = 0;                  /* endNode (OnLatePostScan 填) */
  /* 2026-12-04 用户要求：回到原生标准 —— 没指定参数时按原生跳链写 3.00 / 0.50。
   * needSpeed = 起跳前的助跑速度下限（3.00 = 别站着原地跳）；
   * accuracy  = 方向阈值，判据是 dot >= 2*accuracy-1（0.50 = 不能背着落点走，0 = 不限制）。
   * 2026-12-04 22:12 回退：实测 needSpeed=3.0 时人机认出了跳链（nextJumpStartNode 有值）
   * 但走不出 3 m/s 的助跑，卡在起跳点来回抖（日志 njspeed=3.0 / spd=0.4~3.2）。
   * 默认回到 needSpeed=0（不要助跑），accuracy 仍用 0.5（不能背着落点走）。 */
  *(float*)((char*)links + 0x18) = (jspeed < 0.0f) ? 0.0f : jspeed;   /* needSpeed */
  *(float*)((char*)links + 0x1C) = (jacc < 0.0f) ? 0.5f : jacc;       /* accuracy */
  /* direction：0 = 沿 A->B（原来的行为）/ 1 = 正上 / 2 = 前上（水平分量 + 抬升）
   * 2026-11-25 对照实验用：看游戏到底是拿这个方向做什么。 */
  if (jdir == 1) {
    *(float*)((char*)links + 0x20) = 0.0f;
    *(float*)((char*)links + 0x24) = 1.0f;
    *(float*)((char*)links + 0x28) = 0.0f;
  } else if (jdir == 2) {
    float hx = dx, hz = dz;
    float hl = sqrtf(hx * hx + hz * hz);
    float up = (dy > 0.0f ? dy : 1.0f) + 1.0f;
    float n2 = sqrtf(hl * hl + up * up);
    *(float*)((char*)links + 0x20) = (hl > 1e-5f) ? hx / hl * (hl / n2) : 0.0f;
    *(float*)((char*)links + 0x24) = (n2 > 1e-5f) ? up / n2 : 1.0f;
    *(float*)((char*)links + 0x28) = (hl > 1e-5f) ? hz / hl * (hl / n2) : 0.0f;
  } else {
    *(float*)((char*)links + 0x20) = dx / len;
    *(float*)((char*)links + 0x24) = dy / len;
    *(float*)((char*)links + 0x28) = dz / len;
  }
  *(P*)((char*)comp + 0x24) = links;               /* links */
  UCF_SET_ACTIVE(startGo, 1, 0);

  method = x_class_get_method_from_name ? x_class_get_method_from_name(g_jumpCls, "OnLatePostScan", 0) : 0;
  if (method && x_runtime_invoke) {
    P startNode, endNode;
    x_runtime_invoke(method, comp, 0, 0);
    /* OnLatePostScan 会按坐标把两端挂到图上：Bot_JumpLink.<startNode> @0x20，
     * Link.endNode @0x14。读到空就是「最近节点没找到」，人机不会走这条跳链。 */
    startNode = *(P*)((char*)comp + 0x20);
    endNode = *(P*)((char*)links + 0x14);
    elog("wpmenu: jump link created start=(%.2f %.2f %.2f) end=(%.2f %.2f %.2f) "
         "needSpeed=%.1f accuracy=%.2f dir=%d method=%p startNode=%p endNode=%p",
         a.x, a.y, a.z, b.x, b.y, b.z,
         *(float*)((char*)links + 0x18), *(float*)((char*)links + 0x1C), jdir,
         method, startNode, endNode);
    if (!startNode || !endNode)
      elog("wpmenu: jump link NOT hooked (startNode=%p endNode=%p); 起点要落在已有路点附近",
           startNode, endNode);
    /* ---- 注册校验 / 自愈（2026-11-24 现场：路径下一个节点确实是 endNode，人机仍不跳）----
     * 人机在 OnPathComplete 里用的是 static Bot_JumpLink.GetLink(startNode, out link)，
     * 它查的是静态字典 linkDic；OnLatePostScan 只把 startNode/endNode 填上，
     * 字典里有没有这一条是另一回事。这里直接查一次，没有就手工登记。 */
    if (startNode) {
      P gm = x_class_get_method_from_name ? x_class_get_method_from_name(g_jumpCls, "GetLink", 2) : 0;
      if (gm && x_runtime_invoke) {
        void* args[2];
        P outLink = 0;
        args[0] = startNode;
        args[1] = &outLink;
        x_runtime_invoke(gm, 0, args, 0);
        elog("wpmenu: GetLink(startNode=%p) -> %s", startNode, outLink ? "YES" : "NO");
        if (!outLink) {
          P fld = x_class_get_field_from_name ? x_class_get_field_from_name(g_jumpCls, "linkDic") : 0;
          P ftype = (fld && x_field_get_type) ? x_field_get_type(fld) : 0;
          P dcls = (ftype && x_class_from_il2cpp_type) ? x_class_from_il2cpp_type(ftype) : 0;
          P dic = 0;
          P setItem = 0;
          if (fld && x_field_static_get_value) x_field_static_get_value(fld, &dic);
          if (dcls && x_class_get_method_from_name) setItem = x_class_get_method_from_name(dcls, "set_Item", 2);
          if (dic && setItem) {
            void* a2[2];
            a2[0] = startNode;
            a2[1] = comp;
            x_runtime_invoke(setItem, dic, a2, 0);
            outLink = 0;
            a2[0] = 0;
            args[0] = startNode;
            args[1] = &outLink;
            x_runtime_invoke(gm, 0, args, 0);
            elog("wpmenu: linkDic 手工登记 -> %s (dic=%p)",
                 outLink ? "OK（跳链现在能被 GetLink 查到）" : "FAILED", (void*)dic);
          } else {
            elog("wpmenu: linkDic 登记失败 (dic=%p cls=%p set_Item=%p)",
                 (void*)dic, (void*)dcls, (void*)setItem);
          }
        }
      } else {
        elog("wpmenu: GetLink 方法没找到 (%p)，没法校验注册", (void*)gm);
      }
    }
  } else {
    elog("wpmenu: jump component created but OnLatePostScan missing; link inactive");
  }
  if (h && x_gchandle_free) x_gchandle_free((P)h);
  add_mk(4, a, -1, -1, 0, startGo, comp, spawn_vis(a, 0.28f, 4));
  g_visDirty = 1;
  return 1;
}

void wp_place(void) {
  V3 p, ro, rd;
  int n0;
  if (!cam_point_ray(&p, &ro, &rd)) {
    elog("wpmenu: no ground under crosshair");
    toast_bad("准星下面没有地面：对准地面 / 方块再按 5");
    return;
  }
  /* 2026-11-27（用户：「守卫点只是设立点」）：守卫点不再连带新建守卫区。
   * 以前落点不在任何 3 m 框里时会先 make_area 再 make_nanopos —— 一次点击在同一
   * 坐标冒出「区 + 点」两个物体，看上去就像「我加点，结果多出来一个区」。
   * 现在区外直接拒绝：不建、不进撤销栈、也不点亮 Ctrl+S 的「未保存」。 */
  if (g_wpBrush == 3 && area_at(&p) < 0) {
    elog("wpmenu: 准星不在任何守卫区里（%.2f %.2f %.2f）-> 不建守卫点；先「1 新建守卫区」",
         p.x, p.y, p.z);
    toast_bad("这里没有守卫区：先按 1 建区，再在区里加点");
    return;
  }
  ed_step();                  /* 一次放置 = 一步撤销（跳点 / 守卫区连带点位都算一组） */
  n0 = g_n;                   /* 这一手新建了哪些标记（撤销要能反做） */
  p.y += 0.05f;
  if (g_wpAutoGround) { /* cam_point already returns the ground point */ }
  switch (g_wpBrush) {
    case 0: nav_add_here(); break;
    case 1: {
      /* 跳跃点 = 两次点击，而且两端都必须是图上真实的路点。
       *
       * 游戏的判定（GameAssembly 反汇编：Bot.OnPathComplete + Bot_JumpLink.GetLink /
       * GetLinkEndByGraphNode）：遍历 A* 路径的节点序列，只有「路径里 起点节点 的下一个
       * 节点 正好就是这条跳链的 endNode」时才插跳跃段。也就是说
       *   ① 起点、落点都得分到图上的节点（linkDic 按起点节点登记，endNode 由落点最近节点解析）；
       *   ② 这两个节点之间必须有一条 A->B 的边，否则 A* 永远不会把它们连着排，跳链一次都不触发。
       * 所以这里：起点必须吸到路点；落点没有路点就顺手补一个；建完跳链再补 A->B 的单向边。 */
      P g = navfix_point_graph();
      int ia, ib;
      float len;
      V3 b;
      if (!g) { elog("wpmenu: jump: no point graph"); toast_bad("这里没有点图（不在房间里？）"); break; }
      if (!g_nedHasA) {
        ia = nav_pick_ray(g, &ro, &rd, 0, 0);
        if (ia < 0) {
          elog("wpmenu: jump start: 准星没压住路点（要压在方块上）；先在起跳处放一个普通路点再建跳链");
          toast_bad("起跳点要压在路点上：先在起跳处放一个普通路点");
          break;
        }
        nav_pos(nav_node(g, ia), &g_nedA);
        g_nedHasA = 1;
        elog("wpmenu: jump start = node idx=%d (%.2f %.2f %.2f); 对准落点再按 5",
             ia, g_nedA.x, g_nedA.y, g_nedA.z);
        {
          P c0 = 0;
          if (nav_conn_get(nav_node(g, ia), &c0) <= 0)
            elog("wpmenu: jump start node %d 一条边都没有，Bot 根本走不到它；先给它连边", ia);
        }
        break;
      }
      ia = nav_find(g, &g_nedA, 0.6f);
      if (ia < 0) {
        elog("wpmenu: jump start node lost (起点已不在图上); 重新选起点");
        g_nedHasA = 0;
        toast_bad("起点已经不在图上了，重新选起跳点");
        break;
      }
      ib = nav_pick_ray(g, &ro, &rd, 0, 0);
      if (ib >= 0 && ib != ia) {
        nav_pos(nav_node(g, ib), &b);          /* 落点已有路点：直接用它 */
      } else if (nav_d2(&g_nedA, &p) < 2.25f) {  /* 1.5^2 */
        elog("wpmenu: jump landing 离起点太近（<1.5 m）；跳链没意义，换个地方再按 5");
        toast_bad("落点离起跳点太近（<1.5 m）：换个地方再按 5");
        break;
      } else {
        /* 落点附近没有路点（或最近的点又是起点）：就地补一个落点路点。
         * 不补的话 endNode 会解析回起点，变成「原地跳」，永远不会触发。 */
        ib = nav_add_live(g, &p);
        if (ib < 0) { elog("wpmenu: jump landing: 新建落点路点失败"); break; }
        nav_push(NADD, &p, 0);
        nav_refresh(g);
        b = p;
        elog("wpmenu: jump landing: 新建路点 idx=%d (%.2f %.2f %.2f)", ib, b.x, b.y, b.z);
      }
      len = sqrtf(nav_d2(&g_nedA, &b));
      if (len < 1.5f) {
        elog("wpmenu: jump too short (%.2f m < 1.5); 换一个落点", len);
        toast_bad("跳点太短（%.2f m < 1.5 m）：换个落点", len);
        break;
      }
      if (!make_jump_link(g_nedA, b)) {
        toast_bad("跳链组件没建出来（看游戏日志）");
        break;
      }
      /* 跳链要能被用上，两点之间必须有 A->B 的边（见上面 ②） */
      ia = nav_find(g, &g_nedA, 0.6f);
      ib = nav_find(g, &b, 0.6f);
      if (ia >= 0 && ib >= 0 && ia != ib) {
        /* 2026-12-09：手动跳链默认双向 —— A->B 去程跳，B->A 回程走。
         * 边用普通 Connection（edge add 双向），不引入 NodeLink。 */
        int edge_changed = 0;
        if (!nav_conn_has(nav_node(g, ia), nav_node(g, ib))) {
          nav_conn_set(nav_node(g, ia), nav_node(g, ib), 1);
          edge_changed = 1;
        }
        if (!nav_conn_has(nav_node(g, ib), nav_node(g, ia))) {
          nav_conn_set(nav_node(g, ib), nav_node(g, ia), 1);
          edge_changed = 1;
        }
        if (edge_changed) {
          nav_push(EADD, &g_nedA, &b);   /* edge add：双向 A <-> B */
          nav_refresh(g);
          elog("wpmenu: jump edge A<->B added (idx %d <-> %d)", ia, ib);
        }
        nav_push(JADD, &g_nedA, &b);            /* 落盘成 jump add，重进图自动重建 */
        elog("wpmenu: jump saved: node %d -> node %d (%.2f m)", ia, ib, len);
        toast_ok("跳点已建：%d → %d（%.1f m）", ia, ib, len);
        {
          /* 落点只有 A->B 这一条边 = 跳过去是死胡同：只有「目标就是落点」时才有用，
           * 要接着往别处走就得先给落点连边（和放普通路点后做的事一样）。 */
          P c1 = 0;
          if (nav_conn_get(nav_node(g, ib), &c1) <= 1)
            elog("wpmenu: jump landing node %d 目前只连着起点：跳过去没法继续走"
                 "（除非落点就是目标，否则再给它连几条边）", ib);
        }
      } else {
        elog("wpmenu: jump saved but nodes not resolvable (A=%d B=%d); 跳链不会触发", ia, ib);
        toast_bad("跳点存下了，但两端节点对不上：可能不会触发（看日志）");
      }
      g_nedHasA = 0;                            /* 下一次点击重新设起点 */
      break;
    }
    case WP_BRUSH_CROUCH_RED:        /* 菜单选红球项：球红色，team=0 进 SpareList_BL */
    case WP_BRUSH_CROUCH_BLUE:       /* 菜单选蓝球项：球蓝色，team=1 进 SpareList_GR */
    case WP_BRUSH_CROUCH_NEUTRAL: {  /* 菜单选黄球项：球黄色，team=2 Neutral；原生名单收进 SpareList_BL */
      float yw = cam_dir_yaw();       /* 朝向 = 相机朝向（放之前虚线框已经画给你看） */
      int ct = crouch_team_of_brush(g_wpBrush);       /* 只决定写入原生组件的 team */
      int ball = crouch_ball_slot(ct);                /* 球色跟着当前选中的菜单笔刷走 */
      const char* label = crouch_team_label(ct);
      const char* mode = g_crouchAlways ? "常驻" : "普通";
      if (make_crouch(p, yw, ct, ball, g_crouchAlways))
        toast_ok("蹲守点 %s 已放 (%.1f %.1f %.1f) 朝向 %s · %s", label, p.x, p.y, p.z, yaw_zh(yw), mode);
      else toast_bad("蹲守点 %s 没放上（看游戏日志）", label);
      break;
    }
    case 3: {
      /* 2026-11-26：按落点归区（以前只认 g_curArea，站在别处加点会静默挂到十几米外的区上）。
       * 2026-11-27：区外不再自动建区 —— 走到这里一定在某个区的 3 m 框里（函数开头已拦掉
       * 区外的落点），这里只负责把点挂到那个区上。 */
      int ai = area_at(&p);
      if (ai >= 0) {
        if (ai != g_curArea) {
          g_curArea = ai;
          elog("wpmenu: 准星落在守卫区 #%d（aid=%d）里，改成挂这个区", ai, g_mk[ai].aid);
        }
        if (make_nanopos(g_mk[ai].aid, p, g_nanoSafety, YAW_NONE))
          toast_ok("守卫点已加到守卫区 #%d（aid=%d）；方向由入口决定", ai, g_mk[ai].aid);
        else toast_bad("守卫点没加上（区没激活？看日志）");
        elog("wpmenu: guard pos added under area #%d aid=%d", ai, g_mk[ai].aid);
      }
      break;
    }
    case 4:
      if (make_area(30, p)) toast_ok("守卫区已建 (%.1f %.1f %.1f)", p.x, p.y, p.z);
      else toast_bad("守卫区没建出来（到上限了？看日志）");
      break;
    case 5:
      make_tag(p, 7, 3.0f);
      toast_ok("标签区已建（tag=7，半径 3 m）");
      break;
    case 6:   /* 出生点 BL */
      if (spawn_add_point(0, p, cam_yaw())) toast_ok("出生点 BL 已加 (%.1f %.1f %.1f)", p.x, p.y, p.z);
      else toast_bad("出生点 BL 加不了（看游戏日志）");
      break;
    case 7:   /* 出生点 GR */
      if (spawn_add_point(1, p, cam_yaw())) toast_ok("出生点 GR 已加 (%.1f %.1f %.1f)", p.x, p.y, p.z);
      else toast_bad("出生点 GR 加不了（看游戏日志）");
      break;
    case 8:   /* 出生点 中立（个人竞技全员走这个数组） */
      if (spawn_add_point(2, p, cam_yaw())) toast_ok("出生点 中立 已加 (%.1f %.1f %.1f)", p.x, p.y, p.z);
      else toast_bad("出生点 中立 加不了（看游戏日志）");
      break;
    case 9:   /* 红箱点位（幽灵方） */
      if (make_box(0, p)) { toast_ok("红箱点位已加 (%.1f %.1f %.1f)", p.x, p.y, p.z); box_apply(); }
      else toast_bad("红箱点位加不了（看游戏日志）");
      break;
    case 10:  /* 蓝箱点位（人类方） */
      if (make_box(1, p)) { toast_ok("蓝箱点位已加 (%.1f %.1f %.1f)", p.x, p.y, p.z); box_apply(); }
      else toast_bad("蓝箱点位加不了（看游戏日志）");
      break;
    default: break;
  }
  /* 2026-11-25：蹲守 / 守卫 / 标签 / 出生点只记在内存里，Ctrl+S 才写文件。
   * 路点 / 跳链由 nav_push 自己 mark（g_dirtyNav），这里只管 marker 这边。 */
  mke_note_add(n0);           /* 标记也能撤销了（蹲守 / 守卫 / 标签 / 出生点） */
  if (g_wpBrush == WP_BRUSH_CROUCH_RED || g_wpBrush == WP_BRUSH_CROUCH_BLUE || g_wpBrush == WP_BRUSH_CROUCH_NEUTRAL ||
      g_wpBrush == 3 || g_wpBrush == 4 || g_wpBrush == 5 ||
      g_wpBrush == 9 || g_wpBrush == 10)
    editor_dirty_mk();
  overlay_refresh();
  menu_refresh();
}
