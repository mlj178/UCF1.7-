/* ed_hud.c - 屏幕 HUD：toast、分类面板、朝向层（射线 / 扇形）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_hud.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */

static P g_cat;          /* UGUI Text: D-layer category list (left edge) */

static P g_catGo;

static P g_menuGo;

static unsigned g_toastUntil;

static const COL COL_TOAST    = { 1.00f, 0.23f, 0.16f, 1.00f };   /* 亮红：禁止 / 失败 */

static const COL COL_TOAST_OK  = { 0.35f, 0.95f, 0.45f, 1.00f };   /* 亮绿：成功 */

static const COL COL_TOAST_SH  = { 0.00f, 0.00f, 0.00f, 0.90f };   /* 黑影子：亮场景也看得清 */

static unsigned g_fontHandle; /* gchandle: keep the chosen font alive */

static P g_fontRooted;   /* which font g_fontHandle roots */

static const COL COL_HUD_LINE = { 0.45f, 1.00f, 0.70f, 1.0f };  /* 走图采点状态行（亮绿青） */

static int  g_dirShown;

static char g_dirText[128];

static V3   g_dirP;                /* 当前方向的点位 */

static float g_dirYawArr[DIR_MAXN];

static int  g_dirYawN;

static int  g_dirUnknown;

static const COL COL_MENU_HINT = { 0.63f, 0.71f, 0.78f, 1.0f };  /* 路点菜单右列：灰蓝 */

static int g_dbgRead;

/* ---- 本文件内部用的前置声明 ---- */
static void dir_hide(void);
static int dir_pick(int* src, int* idx, V3* p, float* yaw, int* nyaw, int* unknown);
static int guard_pick(int* src, int* idx, V3* p, int* safety);
static void dir_build_mesh(void);
static unsigned dir_sig(void);
static void dir_draw(void);
static void dir_label_set(const char* s, const COL* col);
static int dbg_env(const char* name);
static void dbg_init(void);
static int cat_count(int lo, int hi);
static void cat_refresh(void);
static void toast_build(P canvasTr);
static void dir_label_build(P canvasTr);   /* 定义在 toast_build 后面（要用 mk_text_ui） */
static void toast_v(const COL* col, unsigned ms, const char* fmt, va_list ap);


static void dir_hide(void) {
  if (g_dirShown && g_dirGo && uobj_live(g_dirGo)) UCF_SET_ACTIVE(g_dirGo, 0, 0);
  if (g_dirLabelGo && uobj_live(g_dirLabelGo)) UCF_SET_ACTIVE(g_dirLabelGo, 0, 0);
  g_dirShown = 0;
  g_dirSrc = 0; g_dirIdx = -1;
}

/* 准星正对着的有方向点位：先看我们自己建的（刚放下的点还没进游戏列表），
 * 再看游戏里的（原生点 / 已经读到的点）。判定和 delete_nearest_of 同一套：
 * 射线垂直距离 ≤ 0.9 m 且在前方 60 m 内，取最近的那个。 */
static int dir_pick(int* src, int* idx, V3* p, float* yaw, int* nyaw, int* unknown) {
  V3 cp, fw;
  float best = 1e9f;
  int i, besti = -1;
  if (src) *src = 0;
  if (idx) *idx = -1;
  if (nyaw) *nyaw = 0;
  if (unknown) *unknown = 0;
  if (!cam_ray(&cp, &fw)) return 0;
  for (i = 0; i < g_n; i++) {
    float vx, vy, vz, t, px, py, pz, perp;
    if (g_mk[i].type != MT_CROUCH) continue;   /* 2026-11-28：守卫点不再有自己方向 */
    vx = g_mk[i].p.x - cp.x; vy = g_mk[i].p.y - cp.y; vz = g_mk[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t <= 0.2f || t > 60.0f) continue;
    px = vx - fw.x * t; py = vy - fw.y * t; pz = vz - fw.z * t;
    perp = sqrtf(px * px + py * py + pz * pz);
    if (perp <= 0.9f && perp < best) { best = perp; besti = i; }
  }
  if (besti >= 0) {
    if (src) *src = 1;
    if (idx) *idx = besti;
    *p = g_mk[besti].p;
    if (nyaw) *nyaw = 1;
    yaw[0] = g_mk[besti].yaw;
    if (unknown) *unknown = (yaw[0] <= YAW_NONE + 1.0f);
    return 1;
  }
  best = 1e9f; besti = -1;
  for (i = 0; i < g_vfN; i++) {
    float vx, vy, vz, t, px, py, pz, perp;
    if (g_vf[i].kind != K_CROUCH) continue;    /* 原生守卫点也不可改方向 */
    vx = g_vf[i].p.x - cp.x; vy = g_vf[i].p.y - cp.y; vz = g_vf[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t <= 0.2f || t > 60.0f) continue;
    px = vx - fw.x * t; py = vy - fw.y * t; pz = vz - fw.z * t;
    perp = sqrtf(px * px + py * py + pz * pz);
    if (perp <= 0.9f && perp < best) { best = perp; besti = i; }
  }
  if (besti >= 0) {
    int k, nn = g_vf[besti].nyaw;
    if (nn > DIR_MAXN) nn = DIR_MAXN;
    if (src) *src = 2;
    if (idx) *idx = besti;
    *p = g_vf[besti].p;
    for (k = 0; k < nn; k++) yaw[k] = g_vf[besti].yaw[k];
    if (nyaw) *nyaw = nn;
    if (unknown) *unknown = (nn == 0);
    return 1;
  }
  return 0;
}

/* 准星对着守卫点时，只显示它的安全等级（守卫点已经没有自己的方向了）。
 * 先找我们建的（g_mk），再找游戏原生的（g_vf）；都按准星射线 0.9 m 内最近。 */
static int guard_pick(int* src, int* idx, V3* p, int* safety) {
  V3 cp, fw;
  float best = 1e9f;
  int i, besti = -1;
  if (src) *src = 0;
  if (idx) *idx = -1;
  if (safety) *safety = 0;
  if (!cam_ray(&cp, &fw)) return 0;
  for (i = 0; i < g_n; i++) {
    float vx, vy, vz, t, px, py, pz, perp;
    if (g_mk[i].type != MT_NANOPOS) continue;
    vx = g_mk[i].p.x - cp.x; vy = g_mk[i].p.y - cp.y; vz = g_mk[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t <= 0.2f || t > 60.0f) continue;
    px = vx - fw.x * t; py = vy - fw.y * t; pz = vz - fw.z * t;
    perp = sqrtf(px * px + py * py + pz * pz);
    if (perp <= 0.9f && perp < best) { best = perp; besti = i; }
  }
  if (besti >= 0) {
    if (src) *src = 1;
    if (idx) *idx = besti;
    *p = g_mk[besti].p;
    if (safety) *safety = g_mk[besti].prm;
    return 1;
  }
  best = 1e9f; besti = -1;
  for (i = 0; i < g_vfN; i++) {
    float vx, vy, vz, t, px, py, pz, perp;
    if (g_vf[i].kind != K_NPOS) continue;
    vx = g_vf[i].p.x - cp.x; vy = g_vf[i].p.y - cp.y; vz = g_vf[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t <= 0.2f || t > 60.0f) continue;
    px = vx - fw.x * t; py = vy - fw.y * t; pz = vz - fw.z * t;
    perp = sqrtf(px * px + py * py + pz * pz);
    if (perp <= 0.9f && perp < best) { best = perp; besti = i; }
  }
  if (besti >= 0) {
    if (src) *src = 2;
    if (idx) *idx = besti;
    *p = g_vf[besti].p;
    if (safety) *safety = g_vf[besti].aux;
    return 1;
  }
  return 0;
}

/* 方向层网格：世界坐标，内容变了才重建 */
static void dir_build_mesh(void) {
  int i, k;
  V3 base = g_dirP;
  base.y += 0.06f;
  bs_reset();
  if (g_dirUnknown) {
    /* 未知：半径 0.35 m 的虚线小圈（8 段），告诉用户「这里读不到朝向」 */
    for (k = 0; k < 8; k++) {
      float a0 = (float)k * 45.0f, a1 = a0 + 20.0f;
      V3 s, e;
      dir_of_yaw(a0, &s); dir_of_yaw(a1, &e);
      s.x = base.x + s.x * 0.35f; s.y = base.y; s.z = base.z + s.z * 0.35f;
      e.x = base.x + e.x * 0.35f; e.y = base.y; e.z = base.z + e.z * 0.35f;
      bs_line(s, e, 0.045f);
    }
  } else if (g_dirStyle == 2) {
    /* 扇形：半角 30°、半径 1.8 m 的弧 + 两条边 + 中心射线（线框，不做半透明：
     * 游戏材质是 Opaque，alpha 不生效，画填充反而会变成一块实心色板）。 */
    float y0 = g_dirYawArr[0];
    int seg = 6;
    V3 prev;
    dir_of_yaw(y0 - DIR_FAN_HALF, &prev);
    prev.x = base.x + prev.x * DIR_FAN_R; prev.y = base.y; prev.z = base.z + prev.z * DIR_FAN_R;
    for (k = 1; k <= seg; k++) {
      V3 cur, edge;
      float a = y0 - DIR_FAN_HALF + (2.0f * DIR_FAN_HALF) * (float)k / (float)seg;
      dir_of_yaw(a, &cur);
      cur.x = base.x + cur.x * DIR_FAN_R; cur.y = base.y; cur.z = base.z + cur.z * DIR_FAN_R;
      bs_line(prev, cur, 0.05f);
      if (k == 1) bs_line(base, prev, 0.05f);
      edge = cur;
      if (k == seg) bs_line(base, edge, 0.05f);
      prev = cur;
    }
    {
      V3 d, tip, bl, br, perp;
      dir_of_yaw(y0, &d);
      tip.x = base.x + d.x * DIR_FAN_R; tip.y = base.y; tip.z = base.z + d.z * DIR_FAN_R;
      bs_line(base, tip, 0.06f);
      perp.x = d.z; perp.y = 0.0f; perp.z = -d.x;
      bl.x = tip.x - d.x * 0.30f + perp.x * 0.17f; bl.y = tip.y; bl.z = tip.z - d.z * 0.30f + perp.z * 0.17f;
      br.x = tip.x - d.x * 0.30f - perp.x * 0.17f; br.y = tip.y; br.z = tip.z - d.z * 0.30f - perp.z * 0.17f;
      bs_line(tip, bl, 0.06f);
      bs_line(tip, br, 0.06f);
    }
  } else {
    /* 射线：主方向粗 + 箭头尖；次方向细 + 末端小方块 */
    for (i = 0; i < g_dirYawN; i++) {
      V3 d, tip, bl, br, perp;
      float len = (i == 0) ? DIR_RAY_LEN : 0.9f;
      float w = (i == 0) ? DIR_RAY_W : DIR_RAY_W2;
      dir_of_yaw(g_dirYawArr[i], &d);
      tip.x = base.x + d.x * len; tip.y = base.y; tip.z = base.z + d.z * len;
      bs_line(base, tip, w);
      perp.x = d.z; perp.y = 0.0f; perp.z = -d.x;
      if (i == 0) {
        bl.x = tip.x - d.x * 0.32f + perp.x * 0.18f; bl.y = tip.y; bl.z = tip.z - d.z * 0.32f + perp.z * 0.18f;
        br.x = tip.x - d.x * 0.32f - perp.x * 0.18f; br.y = tip.y; br.z = tip.z - d.z * 0.32f - perp.z * 0.18f;
        bs_line(tip, bl, w);
        bs_line(tip, br, w);
      } else {
        V3 hh;
        hh.x = 0.06f; hh.y = 0.06f; hh.z = 0.06f;
        bs_solid(tip, hh);
      }
    }
  }
  g_dirMesh = build_mesh();
  if (g_dirMesh) root_put(g_dirMesh);
}

static unsigned dir_sig(void) {
  unsigned h = 2166136261u;
  int i;
  h = (h ^ (unsigned)g_dirStyle) * 16777619u;
  h = (h ^ (unsigned)g_dirUnknown) * 16777619u;
  h = (h ^ (unsigned)g_dirYawN) * 16777619u;
  h = (h ^ (unsigned)(int)(g_dirP.x * 10.0f)) * 16777619u;
  h = (h ^ (unsigned)(int)(g_dirP.y * 10.0f)) * 16777619u;
  h = (h ^ (unsigned)(int)(g_dirP.z * 10.0f)) * 16777619u;
  for (i = 0; i < g_dirYawN; i++) h = (h ^ (unsigned)(int)(g_dirYawArr[i] * 2.0f)) * 16777619u;
  return h;
}

/* 建立/刷新方向层的渲染对象（每个点只有一个，不存在批量上限问题） */
static void dir_draw(void) {
  P mat;
  int slot = CROUCH_BALL_RED;      /* 方向层只剩蹲守点：红 / 蓝 / 黄三个菜单项各用自己的球色槽 */
  if (g_dirSrc == 1 && g_dirIdx >= 0 && g_dirIdx < g_n) {
    const MK* m = &g_mk[g_dirIdx];
    slot = (m->type == MT_CROUCH) ? crouch_ball_slot(m->prm) : 2;
  } else if (g_dirSrc == 2 && g_dirIdx >= 0 && g_dirIdx < g_vfN) {
    const VF* v = &g_vf[g_dirIdx];
    slot = (v->kind == K_CROUCH) ? crouch_ball_slot(v->aux) : 2;
  }
  if (g_dirGo && !uobj_live(g_dirGo)) { g_dirGo = 0; g_dirMf = g_dirMr = 0; }
  if (g_dirMesh && !uobj_live(g_dirMesh)) g_dirMesh = 0;
  {
    unsigned sig = dir_sig();
    if (!g_dirMesh || sig != g_dirSig) {
      if (g_dirMesh && uobj_live(g_dirMesh)) {
        root_drop(g_dirMesh);                       /* 句柄表只有 512 格，还回去 */
        ((destroy_t)RVA(R_DESTROY))(g_dirMesh, 0);
      }
      g_dirMesh = 0;
      dir_build_mesh();
      g_dirSig = sig;
      if (!g_dirMesh) return;
    }
  }
  if (!g_dirGo) {
    mat = mat_for(slot);
    if (!mat_alive(mat)) return;
    g_dirGo = new_go("UCF_DirMark");
    if (!g_dirGo) return;
    ((set_layer_t)RVA(R_SETLAYER))(g_dirGo, 0, 0);
    g_dirMf = ((addcomp_t)RVA(R_ADDCOMP))(g_dirGo, g_mfType, 0);
    g_dirMr = ((addcomp_t)RVA(R_ADDCOMP))(g_dirGo, g_mrType, 0);
    if (!g_dirMf || !g_dirMr) {
      ((destroy_t)RVA(R_DESTROY))(g_dirGo, 0);
      g_dirGo = g_dirMf = g_dirMr = 0;
      return;
    }
    ((set_shmat_t)RVA(R_REND_SETSM))(g_dirMr, mat, 0);
    ((set_int1_t)RVA(R_REND_SHADOW))(g_dirMr, 0, 0);
    root_put(g_dirGo);
  }
  if (g_dirMf) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_dirMf, g_dirMesh, 0);
  /* 颜色跟着类型走：同一个对象会从蹲守点（红）切到守卫点（绿），
   * 只建的时候设一次材质会让后一个点用前一个的颜色。 */
  mat = mat_for(slot);
  if (mat_alive(mat)) ((set_shmat_t)RVA(R_REND_SETSM))(g_dirMr, mat, 0);
  UCF_SET_ACTIVE(g_dirGo, 1, 0);
  g_dirShown = 1;
}

/* 准星下方那行字：只在内容变了才 SetText（每帧建字符串会喂 GC） */
static void dir_label_set(const char* s, const COL* col) {
  if (!g_dirLabel || !uobj_live(g_dirLabel)) {
    g_dirLabel = 0; root_drop(g_dirLabelGo); g_dirLabelGo = 0;
    return;
  }
  if (strcmp(g_dirText, s) != 0) {
    strncpy(g_dirText, s, sizeof(g_dirText) - 1);
    g_dirText[sizeof(g_dirText) - 1] = 0;
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_dirLabel, x_string_new(g_dirText), 0);
    elog("dir: %s", g_dirText);
  }
  ((set_col_t)RVA(R_GRAPHIC_COL))(g_dirLabel, *col, 0);
  if (g_dirLabelGo) UCF_SET_ACTIVE(g_dirLabelGo, 1, 0);
}

void dir_tick(void) {
  V3 p;
  float yaw[DIR_MAXN];
  int src = 0, idx = -1, n = 0, unknown = 0;
  int ok;
  /* 只在 F2 菜单开着时显示：和单向边箭头同一个口径（关菜单 = 正常游玩画面干净）。
   * 编辑 / 放置 / 改朝向本来就都在菜单里做，菜单关掉时不需要这层。 */
  if (!g_visOn || g_dirStyle == 0 || !g_inited || !g_wpMenuOpen) { dir_hide(); return; }
  ok = dir_pick(&src, &idx, &p, yaw, &n, &unknown);
  if (!ok) {
    /* 守卫点没有方向，但准星指着它时显示安全等级；不用画射线。 */
    int gs = 0, gi = -1, gsafety = 0;
    V3 gp;
    if (guard_pick(&gs, &gi, &gp, &gsafety)) {
      char s[128];
      if (g_dirShown && g_dirGo && uobj_live(g_dirGo))
        UCF_SET_ACTIVE(g_dirGo, 0, 0);
      g_dirSrc = 3; g_dirIdx = gi; g_dirP = gp;
      g_dirYawN = 0; g_dirUnknown = 0; g_dirShown = 1;
      snprintf(s, sizeof s, "守卫点 · 安全等级 %d", gsafety);
      dir_label_set(s, &COL_POS);
      return;
    }
    dir_hide();
    return;
  }
  g_dirSrc = src; g_dirIdx = idx; g_dirP = p;
  g_dirYawN = (n > DIR_MAXN) ? DIR_MAXN : n;
  g_dirUnknown = unknown;
  if (g_dirYawN > 0) g_dirYawArr[0] = yaw[0];
  if (g_dirYawN > 1) g_dirYawArr[1] = yaw[1];
  if (g_dirYawN > 2) g_dirYawArr[2] = yaw[2];
  dir_draw();
  {
    char s[128];
    char what[32];
    int team = CROUCH_TEAM_BL;
    const COL* lcol;
    if (g_dirSrc == 1 && g_dirIdx >= 0 && g_dirIdx < g_n) team = g_mk[g_dirIdx].prm;
    else if (g_dirSrc == 2 && g_dirIdx >= 0 && g_dirIdx < g_vfN) team = g_vf[g_dirIdx].aux;
    snprintf(what, sizeof what, "蹲守点 %s", crouch_ball_name(crouch_ball_slot(team)));
    lcol = (team == CROUCH_TEAM_GR) ? &COL_CROUCH_BLUE
         : (team == CROUCH_TEAM_NT) ? &COL_CROUCH_NEUTRAL : &COL_CROUCH;   /* 蓝项蓝字 / 红项红字 / 黄项金字 */
    if (unknown)
      snprintf(s, sizeof s, "%s · 朝向未知（读不到 zoomPos）", what);
    else if (g_dirYawN > 1)
      snprintf(s, sizeof s, "%s · 朝向 %s %.0f° · %d 个方向", what, yaw_zh(g_dirYawArr[0]), g_dirYawArr[0], g_dirYawN);
    else
      snprintf(s, sizeof s, "%s · 朝向 %s %.0f°", what, yaw_zh(g_dirYawArr[0]), g_dirYawArr[0]);
    dir_label_set(s, lcol);
  }
}

/* ---- 临时实验开关（2026-11-20 排查「进图闪退」用，定位完就删）---------- */
static int dbg_env(const char* name) {
  char v[32];
  DWORD n;
  memset(v, 0, sizeof v);
  n = GetEnvironmentVariableA(name, v, (DWORD)sizeof v);
  return (n > 0 && n < (DWORD)sizeof v && v[0] && v[0] != '0') ? 1 : 0;
}
static void dbg_init(void) {
  if (g_dbgRead) return;
  g_dbgRead = 1;
  g_dbgInactive = dbg_env("UCF_UI_INACTIVE");
  elog("ui: dbg flags inactive=%d", g_dbgInactive);
}

int overlay_init(void) {
  P canvasGo, canvasTr, comp;
  if (g_cat) return 1;
  if (!g_textType || !g_canvasType) { elog("ui: UGUI Text/Canvas class missing"); return 0; }
  if (g_guiFont && !uobj_live(g_guiFont)) { g_guiFont = 0; g_cjk = 0; }  /* 上个场景的字体被卸载 */

  /* 字体必须真的带中文字形。以前直接拿第一个 Text 的字体（常常是 FPS 数字字体），
   * 中文标签全被吞掉，屏幕上只剩 "00000000" 和 "|++|" 这种残片。 */
  if (!g_cjk) {
    P cjk = find_cjk_font();
    if (cjk) { g_guiFont = cjk; g_cjk = 1; }
  }
  if (!g_guiFont && g_textType) {
    P any = ((find_obj_t)RVA(R_FINDOBJ))(g_textType, 1, 0);
    if (any && uobj_live(any)) {
      P f = ((get_font_t)RVA(R_TEXT_GETFONT))(any, 0);
      if (f && uobj_live(f)) {
        g_guiFont = f;
        g_cjk = ((has_char_t)RVA(R_FONT_HASCHAR))(f, 0x4E2D, 0) ? 1 : 0;
      }
    }
  }
  /* 2026-11-20：删掉「退回 Resources.GetBuiltinResource(Arial.ttf)」这条兜底。
   * 场景里一个 UGUI Text 都没有时（车测 / 直进图 LoadScene 的瞬间，
   * find_cjk_font 会报 "no cjk font among 0 Text objects"），那条兜底拿到的
   * Font 去 SetFont + SetText 会让 UnityPlayer 在 +0x76019d 直接 0xC0000005
   * （读 0xfffffc4a）—— 2026-11-19 与 2026-11-20 两次车测崩的都是这条路径。
   * 现在改成：这一次不建覆盖层，等场景 UI 起来（下一个 2 s 心跳）再建。 */
  if (!g_guiFont) {
    elog("ui: no font in scene yet (0 Text objects) - overlay skipped, retry on next tick");
    return 0;
  }
  if (x_gchandle_new && g_fontRooted != g_guiFont) {
    if (g_fontHandle && x_gchandle_free) x_gchandle_free((P)g_fontHandle);
    g_fontHandle = x_gchandle_new(g_guiFont, 0);
    g_fontRooted = g_guiFont;
  }

  canvasGo = new_go("UCF_HUD");
  if (!canvasGo) { elog("ui: canvas go failed"); return 0; }
  comp = ((addcomp_t)RVA(R_ADDCOMP))(canvasGo, g_canvasType, 0);
  if (!comp) { elog("ui: Canvas AddComponent failed"); return 0; }
  ((set_int1_t)RVA(R_CANVAS_MODE))(comp, 0, 0);            /* ScreenSpaceOverlay */
  ((set_int1_t)RVA(R_CANVAS_SORT))(comp, 32000, 0);
  dbg_init();
  if (g_dbgInactive) UCF_SET_ACTIVE(canvasGo, 0, 0);
  canvasTr = get_tr(canvasGo);
  g_hudCanvasTr = canvasTr;
  /* 2026-12-10 闪退：画布自己也要钉住。以前只钉了挂在画布上的文字，
   * 画布的 Transform 只被 g_hudCanvasTr 这个普通 C 指针引用；换图时
   * GC 把它的托管对象回收后，地址会被下一批新建的 Text 复用，
   * mk_text_ui 里的 SetParent(tr, canvasTr) 就变成“自己挂自己”，
   * 崩在 UnityPlayer。root_put 只钉托管对象，不阻止场景销毁原生对象；
   * 原生画布真被销毁时 overlay_refresh 会验活重建。 */
  root_put(canvasTr);

  /* left-edge legend: three horizontal rows, stacked vertically */
  g_cat = mk_text_ui(canvasTr, "UCF_HUD_Cats", 0.0f, 0.5f, 0.0f, 0.5f, 14.0f, -140.0f, 520.0f, 132.0f, 26);
  root_put(g_cat);
  if (g_cat) {
    elog("ui: step cat-align");
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_cat, 3, 0);   /* MiddleLeft */
    elog("ui: step cat-go");
    g_catGo = ((get_go_t)RVA(R_GETGO))(g_cat, 0);
    elog("ui: step cat-done");
  }
  /* 路点菜单：左列命令 + 右列状态/后果，默认空；F2 / 长按 T 才填内容。
   * A 方案（2026-12-10）：两列都 16px、UpperLeft，行高一致才能对齐；
   * 左列宽 560 可画标题/摘要，右列从 x=314 起、宽 246。 */
  g_menu = mk_text_ui(canvasTr, "UCF_HUD_Menu", 0.0f, 0.5f, 0.0f, 0.5f, 14.0f, 30.0f, 560.0f, 400.0f, 16);
  root_put(g_menu);
  if (g_menu) {
    elog("ui: step menu-align");
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_menu, 0, 0);   /* UpperLeft */
    elog("ui: step menu-go");
    g_menuGo = ((get_go_t)RVA(R_GETGO))(g_menu, 0);
    elog("ui: step menu-done");
  }
  g_menuHint = mk_text_ui(canvasTr, "UCF_HUD_MenuHint", 0.0f, 0.5f, 0.0f, 0.5f, 314.0f, 30.0f, 246.0f, 400.0f, 16);
  root_put(g_menuHint);
  if (g_menuHint) {
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_menuHint, 0, 0);   /* UpperLeft */
    ((set_col_t)RVA(R_GRAPHIC_COL))(g_menuHint, COL_MENU_HINT, 0);
  }
  /* 屏幕中央提示（toast）：先建好、默认隐藏，toast_show 时才填字 */
  toast_build(canvasTr);
  /* 方向浮字（瞄准蹲守点 / 守卫点时显示「朝向 东北 42°」） */
  dir_label_build(canvasTr);
  /* 走图采点状态行（左上角，默认隐藏；wg_tick 里按开关显隐） */
  g_hudLine = mk_text_ui(canvasTr, "UCF_HUD_Walk", 0.0f, 1.0f, 0.0f, 1.0f,
                       14.0f, -14.0f, 640.0f, 40.0f, 22);
  root_put(g_hudLine);
  if (g_hudLine) {
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_hudLine, 3, 0);          /* MiddleLeft */
    ((set_col_t)RVA(R_GRAPHIC_COL))(g_hudLine, COL_HUD_LINE, 0);
    g_hudLineGo = ((get_go_t)RVA(R_GETGO))(g_hudLine, 0);
    if (g_hudLineGo) UCF_SET_ACTIVE(g_hudLineGo, 0, 0);
    g_hudLineText[0] = 0;
  }
  /* 记下 Transform 的类对象：comp_pos 用它区分「真 Transform」和野指针 */
  if (!g_trKlass && g_cat) {
    P t = comp_tr(g_cat);
    if (t && mem_ok(t, 0x10) && uobj_live(t)) {
      g_trKlass = *(P*)t;
      /* UI 的 transform 是 RectTransform，普通 GameObject 的是 Transform（父类）。
       * 只记 UI 那个类会让 comp_pos 把所有非 UI 组件都当成野指针：
       * 跳跃/蹲守/守卫区一个都读不出来（日志里 badtr 恰好等于跳链个数就是这么来的）。 */
      g_trBaseKlass = x_class_get_parent ? x_class_get_parent(g_trKlass) : 0;
      elog("ui: transform klass=%p base=%p", g_trKlass, g_trBaseKlass);
    }
  }
  if (g_dbgInactive) UCF_SET_ACTIVE(canvasGo, 1, 0);
  elog("ui: ready font=%p (%s) cats=%p", g_guiFont, g_cjk ? "game/CJK" : "builtin/ASCII", g_cat);
  return 1;
}

static int cat_count(int lo, int hi) {
  int i, n = 0;
  for (i = 0; i < g_vfN; i++)
    if (g_vf[i].kind == K_SPAWN && g_vf[i].aux >= lo && g_vf[i].aux <= hi) n++;
  return n;
}

static void cat_refresh(void) {
  char s[512];
  int len = 0, spawn, box, color;
  if (!g_cat) return;
  /* 寻路测试独立于 Ctrl+V：总开关关着时只显示这一行 */
  if (!g_visOn) {
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_cat,
        x_string_new(g_pathLine[0] ? g_pathLine : ""), 0);
    return;
  }
  if ((!g_visBorn && !g_visSupply && !g_visBox && !(g_visBot && g_botLine[0]) &&
       !g_botRouteLine[0] && !g_pathLine[0])) {
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_cat, x_string_new(""), 0);
    return;
  }
  s[0] = 0;
  /* 两类各自管理：只显示自己开关打开的那几行，没开的整行不出现 */
  if (g_visBorn) {
    spawn = cat_count(0, 2);   /* 幽灵出生 / 保卫者出生 / 中立点 */
    if (g_cjk) len += sprintf(s + len, "<color=#6EC6FF>出生点  %d</color>", spawn);
    else       len += sprintf(s + len, "Spawn %d", spawn);
  }
  if (g_visSupply) {
    box = cat_count(3, 3);     /* 普通补给箱 */
    if (g_cjk) {
      if (len) len += sprintf(s + len, "\n");
      len += sprintf(s + len, "<color=#FFD24A>普通补给箱  %d</color>", box);
    } else {
      if (len) len += sprintf(s + len, "\n");
      len += sprintf(s + len, "Ammo %d", box);
    }
  }
  if (g_visBox) {
    color = cat_count(4, 5);   /* 红色 / 蓝色升级箱 */
    if (g_cjk) {
      if (len) len += sprintf(s + len, "\n");
      len += sprintf(s + len,
        "<color=#FF6FB5>红色</color><color=#B9C2CE>/</color><color=#4FE3E3>蓝色</color>"
        "<color=#EDEDED>升级箱  %d</color>", color);
    } else {
      if (len) len += sprintf(s + len, "\n");
      len += sprintf(s + len, "Red/Blue %d", color);
    }
  }
  if (g_visBot && g_botLine[0]) {
    if (len) len += snprintf(s + len, sizeof(s) - (size_t)len, "\n");
    len += snprintf(s + len, sizeof(s) - (size_t)len, "%s", g_botLine);
  }
  if (g_botRouteLine[0]) {
    if (len) len += snprintf(s + len, sizeof(s) - (size_t)len, "\n");
    len += snprintf(s + len, sizeof(s) - (size_t)len, "%s", g_botRouteLine);
  }
  if (g_pathLine[0]) {
    if (len) len += snprintf(s + len, sizeof(s) - (size_t)len, "\n");
    len += snprintf(s + len, sizeof(s) - (size_t)len, "%s", g_pathLine);
  }
  ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_cat, x_string_new(s), 0);
}

/* 屏幕覆盖层：只建出生点/补给箱图例和 F2 菜单；数据面板已删除，数看 ucf_mod.log */
void overlay_refresh(void) {
  if (ucf_user_mode()) return;
  /* 大厅/房间没有 PointGraph：不建任何 UGUI 对象。 */
  if (!navfix_point_graph()) return;
  /* 换图后旧 Canvas 已被场景销毁，但 AstarPath 指针可能没变 -> editor_on_scene
   * 不会 reset。这里先验活，避免对已销毁的 UGUI Text 调 SetText 直接崩溃。
   * 2026-12-10：画布本身也要验。只验 g_cat 时，画布先死、文字后死的空档
   * 里会继续拿旧画布地址去 SetParent。 */
  if ((g_cat && !uobj_live(g_cat)) ||
      (g_hudCanvasTr && !uobj_live(g_hudCanvasTr))) {
    elog("ui: stale objects after scene change, rebuilding");
    overlay_reset();
  }
  if (!g_cat && !overlay_init()) return;
  cat_refresh();
}

void overlay_reset(void) {
  root_drop(g_hudCanvasTr);  /* 画布 Transform 钉过，重建/换图时把句柄还回去 */
  g_hudCanvasTr = 0;
  g_cat = 0; g_catGo = 0; g_menu = 0; g_menuHint = 0; g_menuGo = 0;
  g_toast = 0; g_toastGo = 0; g_toastSh = 0; g_toastShGo = 0; g_toastUntil = 0;
  g_dirLabel = 0; root_drop(g_dirLabelGo); g_dirLabelGo = 0; g_dirText[0] = 0;
  wpinfo_reset();           /* 路点悬停浮字也挂这张 Canvas，指针一起作废 */
  g_dirGo = 0; g_dirMf = 0; g_dirMr = 0; g_dirMesh = 0; g_dirSig = 0; g_dirShown = 0;
  g_hudLine = 0; g_hudLineGo = 0; g_hudLineText[0] = 0;
  area_label_reset();       /* 守卫区头顶编号也挂这张 Canvas */
}

/* ---- 屏幕中央提示（toast）------------------------------------------------
 * 2026-11-26 用户要求：不能做的操作（比如这张图没有空槽位、加不了点）必须给反馈，
 * 在屏幕中央显示文字、颜色明显，不要弹窗。
 * 实现：和 F2 菜单同一张 ScreenSpaceOverlay Canvas，两个 UGUI Text（黑影 + 亮红字），
 * 锚点/轴心都在屏幕中心、Y 上移 TOAST_Y（不压准星），TOAST_MS 后自动隐藏。
 * 换图时旧 Canvas 随场景销毁：overlay_reset 清零指针，toast_show 里验活重建。 */
static void toast_build(P canvasTr) {
  g_toastSh = mk_text_ui(canvasTr, "UCF_HUD_ToastSh", 0.5f, 0.5f, 0.5f, 0.5f,
                         2.0f, TOAST_Y - 2.0f, 1100.0f, 96.0f, 34);
  if (g_toastSh) {
    root_put(g_toastSh);
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_toastSh, 4, 0);        /* MiddleCenter */
    ((set_col_t)RVA(R_GRAPHIC_COL))(g_toastSh, COL_TOAST_SH, 0);
    g_toastShGo = ((get_go_t)RVA(R_GETGO))(g_toastSh, 0);
    if (g_toastShGo) UCF_SET_ACTIVE(g_toastShGo, 0, 0);
  }
  g_toast = mk_text_ui(canvasTr, "UCF_HUD_Toast", 0.5f, 0.5f, 0.5f, 0.5f,
                       0.0f, TOAST_Y, 1100.0f, 96.0f, 34);
  if (g_toast) {
    root_put(g_toast);
    ((set_int1_t)RVA(R_TEXT_ALIGN))(g_toast, 4, 0);
    ((set_col_t)RVA(R_GRAPHIC_COL))(g_toast, COL_TOAST, 0);
    g_toastGo = ((get_go_t)RVA(R_GETGO))(g_toast, 0);
    if (g_toastGo) UCF_SET_ACTIVE(g_toastGo, 0, 0);
  }
}
/* 方向浮字：准星下方一行（锚点屏幕中心、轴心在上边 → 字在准星下方 58 px）。
 * 只在瞄准有方向的点位时显示；内容不变不重设文本（每帧 x_string_new 会喂 GC）。 */
static void dir_label_build(P canvasTr) {
  g_dirLabel = mk_text_ui(canvasTr, "UCF_HUD_DirText", 0.5f, 0.5f, 0.5f, 1.0f,
                          0.0f, -58.0f, 900.0f, 40.0f, 16);
  g_dirLabelGo = 0;
  g_dirText[0] = 0;
  if (!g_dirLabel) return;
  root_put(g_dirLabel);
  ((set_int1_t)RVA(R_TEXT_ALIGN))(g_dirLabel, 4, 0);      /* MiddleCenter */
  ((set_col_t)RVA(R_GRAPHIC_COL))(g_dirLabel, COL_WHITE, 0);
  g_dirLabelGo = ((get_go_t)RVA(R_GETGO))(g_dirLabel, 0);
  /* 2026-12-10：这个 GameObject 也要钉住。只钉 Text 时，退房后它的托管壳
   * 会被回收，地址被 RectTransform 复用，dir_hide 里 SetActive 就崩。 */
  if (g_dirLabelGo) { root_put(g_dirLabelGo); UCF_SET_ACTIVE(g_dirLabelGo, 0, 0); }
}

/* 弹一条提示：col 决定颜色，ms 决定停留时间；同一条消息 0.5 s 内只刷一次（连按不闪）。 */
static void toast_v(const COL* col, unsigned ms, const char* fmt, va_list ap) {
  char msg[320];
  static char prev[320];
  static unsigned lastMs;
  unsigned now = GetTickCount();
  vsnprintf(msg, sizeof msg, fmt, ap);
  if (!msg[0]) return;
  if (lastMs && !strcmp(prev, msg) && now - lastMs < 500) return;   /* 连按：不重复闪 */
  strncpy(prev, msg, sizeof prev - 1);
  prev[sizeof prev - 1] = 0;
  lastMs = now;
  if (!g_toast || !uobj_live(g_toast)) {
    /* 换图 / 第一次：Canvas 可能整个没了，重建一次 */
    overlay_reset();
    overlay_refresh();
  }
  if (!g_toast || !uobj_live(g_toast)) { elog("toast: ui not ready: %s", msg); return; }
  ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_toast, x_string_new(msg), 0);
  ((set_col_t)RVA(R_GRAPHIC_COL))(g_toast, *col, 0);
  if (g_toastSh && uobj_live(g_toastSh))
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_toastSh, x_string_new(msg), 0);
  if (g_toastGo) UCF_SET_ACTIVE(g_toastGo, 1, 0);
  if (g_toastShGo) UCF_SET_ACTIVE(g_toastShGo, 1, 0);
  g_toastUntil = now + ms;
  elog("toast: %s", msg);
}
/* 两种语义：成功（绿，短）/ 禁止失败（红，长）。
 * 「提示下一步」那类黄字（已选 A、当前类型…）用户明确说不要，已删除 ——
 * 下一步怎么做菜单里本来就写着，屏幕上再弹一遍只会挡视线。 */
void toast_ok(const char* fmt, ...) {
  if (ucf_user_mode()) return;
  va_list ap;
  va_start(ap, fmt);
  toast_v(&COL_TOAST_OK, TOAST_MS_OK, fmt, ap);
  va_end(ap);
}
void toast_bad(const char* fmt, ...) {
  if (ucf_user_mode()) return;
  va_list ap;
  va_start(ap, fmt);
  toast_v(&COL_TOAST, TOAST_MS_ERR, fmt, ap);
  va_end(ap);
}
/* 到点隐藏（主线程 tick 调） */
void toast_tick(void) {
  if (ucf_user_mode()) return;
  if (!g_toastUntil) return;
  if (!g_toast || !uobj_live(g_toast)) { g_toastUntil = 0; return; }
  if ((int)(GetTickCount() - g_toastUntil) >= 0) {
    if (g_toastGo) UCF_SET_ACTIVE(g_toastGo, 0, 0);
    if (g_toastShGo) UCF_SET_ACTIVE(g_toastShGo, 0, 0);
    g_toastUntil = 0;
  }
}
