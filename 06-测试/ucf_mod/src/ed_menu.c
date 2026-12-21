/* ed_menu.c - F2 路点菜单（A 方案，2026-12-10）
 *
 * 结构：主菜单 6 项 + 0 关闭
 *   点图 / 路线 / 标记 / 守卫区 / 可走面 / 编辑
 * 显示（3 个图层开关）不在 F2，只在控制台「可视化」页。
 *
 * 按键：数字只选；小键盘 5 / Enter / 左键执行；0 / Esc 返回；
 *       小键盘 8/2（或方向键）上下；←/→ 调安全等级 / 转朝向。
 * 两列：左边命令（16px），右边状态 / 后果（16px 灰，g_menuHint）。
 * 页面 / 条目全部在 PAGES 表里；新增动作加一行，不改状态机。
 */
#include "ucf.h"

#define MENU_HI_ON   "<color=#FFD24A>"
#define MENU_HI_OFF  "</color>"
#define MENU_DIM_ON  "<color=#9FB0C0>"
#define MENU_DIM_OFF "</color>"
#define MENU_SEP_ON  "<color=#4F5B69>"
#define MENU_OK_ON   "<color=#59F273>"

/* ---- 本文件独占状态 ---- */
static char g_wpHint[192];
static int  g_wpMenuSel;        /* 主菜单选中项（g_wpMenuSub == PG_MAIN 时用） */
static DWORD g_wpHoldAt;        /* 长按 T 的按下时刻 */
static int  g_wpHoldFired;

/* ---- 动作号 ---- */
enum {
  OP_NONE = 0,
  OP_NAV, OP_BACK, OP_CLOSE,
  OP_PLACE, OP_MOVE, OP_GROUND, OP_DEL_POINT,
  OP_LINK, OP_MESH, OP_JUMP, OP_UNLINK,
  OP_MARK, OP_GUARD, OP_NAVCUT,
  OP_UNDO, OP_REDO, OP_SAVE,
  OP_DIR, OP_DELTYPE, OP_CLIMB, OP_DEL_NODELINK,
  OP_NMRECT, OP_NAVMERGE
};

/* 守卫区动作 */
enum {
  G_NEW = 0, G_ADDPOS, G_ENTRY, G_ESCAPE, G_DELPOS,
  G_DELENTRY, G_DELESCAPE, G_MOVE, G_DELAREA
};

typedef struct {
  const char* label;
  const char* hint;
  int op;
  int arg;
} WMI;

typedef struct {
  const WMI* items;
  int count;
  const char* help;
} WMP;

#define NITEMS(a) ((int)(sizeof(a) / sizeof((a)[0])))

static const WMI MAIN_ITEMS[] = {
  { "点图", "", OP_NAV, PG_POINT },
  { "路线", "", OP_NAV, PG_ROUTE },
  { "标记", "", OP_NAV, PG_MARKS },
  { "守卫区", "", OP_NAV, PG_GUARD },
  { "可走面", "", OP_NAV, PG_NAV },
  { "编辑", "", OP_NAV, PG_EDIT },
  { "关闭菜单", "", OP_CLOSE, 0 }
};

static const WMI POINT_ITEMS[] = {
  { "普通路点", "5 放置 · 可连续", OP_PLACE, 0 },
  { "移动点位", "5 选中 · 8/2/4/6 平移", OP_MOVE, 0 },
  { "贴地", "5 贴准星最近节点", OP_GROUND, 0 },
  { "删除路点", "5 / Delete 删", OP_DEL_POINT, 0 },
  { "返回", "", OP_BACK, 0 }
};

static const WMI ROUTE_ITEMS[] = {
  { "双向连线 A↔B", "5 选 A → 5 选 B", OP_LINK, 0 },
  { "单向连线 A→B", "5 选 A → 5 选 B", OP_LINK, 1 },
  { "接面网", "5 选点 → 5 选面", OP_MESH, 0 },
  { "跳跃链", "5 选起跳 → 5 选落点", OP_JUMP, 0 },
  { "删除连线 / 跳链 / 接面网", "按类型选", OP_NAV, PG_DELROUTE },
  { "返回", "", OP_BACK, 0 }
};

static const WMI MARKS_ITEMS[] = {
  /* 蹲守点三个独立条目：球色直接跟所选菜单项走（蓝球项排第一并默认选中，红球第二，黄球中立第三）。
   * 蓝球写 team=1（保卫者，SpareList_GR）；红球写 team=0（潜伏者 / 幽灵，SpareList_BL）；
   * 黄球写原生 team=2（Neutral），原生 AddToSpareList 仍把它收进 SpareList_BL。
   * 列表共 12 行：前 9 项有数字键 1-9；删除标记、梯子没有数字键，用 8/2 或滚轮选。 */
  { "蹲守点 蓝球（保卫者）", "5 放 · 朝向=相机", OP_MARK, WP_BRUSH_CROUCH_BLUE },
  { "蹲守点 红球（潜伏者）", "5 放 · 朝向=相机", OP_MARK, WP_BRUSH_CROUCH_RED },
  { "蹲守点 黄球（中立）", "5 放 · 朝向=相机", OP_MARK, WP_BRUSH_CROUCH_NEUTRAL },
  { "出生点 BL", "5 放置", OP_MARK, 6 },
  { "出生点 GR", "5 放置", OP_MARK, 7 },
  { "出生点 中立", "5 放置", OP_MARK, 8 },
  { "红色升级箱", "5 放置", OP_MARK, 9 },
  { "蓝色升级箱", "5 放置", OP_MARK, 10 },
  { "蹲守朝向", "按类型选", OP_NAV, PG_CROUCHDIR },
  { "删除标记", "按类型选", OP_NAV, PG_DELMARK },
  { "梯子", "8/2 选中 · 5 进入建/调/删", OP_NAV, PG_CLIMB },
  { "返回", "", OP_BACK, 0 }
};

static const WMI CLIMB_ITEMS[] = {
  { "新建梯子", "5 在准星处建 1.5×6×0.6", OP_CLIMB, C_NEW },
  { "宽度", "←/→ 调 0.1", OP_CLIMB, C_W },
  { "高度", "Shift+←/→ 调 0.5", OP_CLIMB, C_H },
  { "厚度", "Ctrl+←/→ 调 0.1", OP_CLIMB, C_D },
  { "朝向", "5 贴墙 / 相机+180°", OP_CLIMB, C_YAW },
  { "移动梯子", "5 选中 · 5 确认", OP_CLIMB, C_MOVE },
  { "重新接地点", "5 执行", OP_CLIMB, C_LINK },
  { "影响对象", "5 切换 人机+玩家 / 仅人机", OP_CLIMB, C_WHO },
  { "删除梯子", "5 两次确认", OP_CLIMB, C_DEL },
  { "返回", "", OP_BACK, 0 }
};

static const WMI GUARD_ITEMS[] = {
  { "新建守卫区", "5 在准星处建 3 m 区", OP_GUARD, G_NEW },
  { "加守卫点", "", OP_GUARD, G_ADDPOS },
  { "加入口", "5 加到站位所在区", OP_GUARD, G_ENTRY },
  { "加逃跑点", "5 加到站位所在区", OP_GUARD, G_ESCAPE },
  { "删除守卫点", "5 删 · 准星对准它", OP_GUARD, G_DELPOS },
  { "删除入口", "准星 0.6 m · 5 删", OP_GUARD, G_DELENTRY },
  { "删除逃跑点", "准星 0.6 m · 5 删", OP_GUARD, G_DELESCAPE },
  { "整体移动守卫区", "5 选中 · 5 确认", OP_GUARD, G_MOVE },
  { "删除守卫区", "5 删 · 连带守卫点", OP_GUARD, G_DELAREA },
  { "返回", "", OP_BACK, 0 }
};

/* 2026-12-13：可走面页拆成「补块编辑」+「挖面」两层。
 * 补块 = navedit.txt 的 add 行；挖面 = 直接从 navmesh.bin 里删三角形（2026-12-14）。 */
static const WMI NAV_ITEMS[] = {
  { "画补块", "5 定角 / 按住左键拖", OP_NMRECT, 0 },
  { "移动补块", "5 选中 · 再按 5 落位", OP_NMRECT, 1 },
  { "删除补块", "准星对准 · 5 删", OP_NMRECT, 2 },
  { "重新贴地", "准星对准 · 5 重采", OP_NMRECT, 3 },
  { "挖面（删 bin 的面）", "→ 半径 / 挖穿", OP_NAV, PG_NAVCUT },
  { "返回", "", OP_BACK, 0 }
};

static const WMI NAVCUT_ITEMS[] = {
  { "半径 1.0 m", "", OP_NAVCUT, 0 },
  { "半径 2.0 m", "", OP_NAVCUT, 1 },
  { "半径 4.0 m", "", OP_NAVCUT, 2 },
  { "删除准星处一块", "5 执行 · 直接删 bin", OP_NAVCUT, 3 },
  { "挖穿（地底 / 夹层）", "5 切换 · 不限高度", OP_NAVCUT, 5 },
  { "返回", "", OP_BACK, 0 }
};

static const WMI EDIT_ITEMS[] = {
  { "撤销一步", "", OP_UNDO, 0 },
  { "恢复上一步", "", OP_REDO, 0 },
  { "保存（Ctrl+S）", "", OP_SAVE, 0 },
  { "合并可走面到 bin", "5 两次确认 · 先备份", OP_NAVMERGE, 0 },
  { "返回", "", OP_BACK, 0 }
};

static const WMI DIR_ITEMS[] = {
  { "设为相机朝向", "你看着哪，它就朝哪", OP_DIR, 0 },
  { "顺时针 +15°", "← / → 连续转 · Shift 1°", OP_DIR, 1 },
  { "逆时针 -15°", "← / → 连续转 · Shift 1°", OP_DIR, 2 },
  { "清空方向", "回到未知，画虚线", OP_DIR, 3 },
  { "显示样式", "", OP_DIR, 4 },
  { "返回", "", OP_BACK, 0 }
};

static const WMI DELROUTE_ITEMS[] = {
  { "点图连线（A-B）", "5 / Delete 删", OP_UNLINK, 0 },
  { "跳跃点 / 跳链", "5 / Delete 删", OP_DELTYPE, MT_JUMP },
  { "接面网（点→面）", "准星对绿线 / 路点 · 5 / Delete 删", OP_DEL_NODELINK, 0 },
  { "返回", "", OP_BACK, 0 }
};

static const WMI DELMARK_ITEMS[] = {
  { "蹲守点", "5 / Delete 删", OP_DELTYPE, MT_CROUCH },
  { "出生点 BL", "5 / Delete 删", OP_DELTYPE, MT_SPAWN_BL },
  { "出生点 GR", "5 / Delete 删", OP_DELTYPE, MT_SPAWN_GR },
  { "出生点 中立", "5 / Delete 删", OP_DELTYPE, MT_SPAWN_NT },
  { "红色升级箱", "5 / Delete 删", OP_DELTYPE, MT_REDBOX },
  { "蓝色升级箱", "5 / Delete 删", OP_DELTYPE, MT_BLUEBOX },
  { "标签 / 范围", "只删标记", OP_DELTYPE, MT_TAG },
  { "任意点位", "准星最近 · 不含守卫区", OP_DELTYPE, MT_ANY_POINT },
  { "返回", "", OP_BACK, 0 }
};

static const WMP PAGES[PG_COUNT] = {
  { MAIN_ITEMS, NITEMS(MAIN_ITEMS), "选中一项，按 5 进入；0 关闭菜单。数字键只移动选中项，不会改数据。" },
  { POINT_ITEMS, NITEMS(POINT_ITEMS), "点图只管点：放点、移点、贴地、删点。连边、接面网、跳链在「路线」页。" },
  { ROUTE_ITEMS, NITEMS(ROUTE_ITEMS), "路线只管线：双向、单向、接面网、跳链、删线。点、移动、贴地在「点图」页。" },
  { MARKS_ITEMS, NITEMS(MARKS_ITEMS), "蹲守点三个独立条目，球色跟菜单项走：1 蓝球（保卫者，GR）默认选中，2 红球（潜伏者，BL），3 黄球（中立，team=2，与 BL 同名单）；选中后按 5 连续放置。选中任一种蹲守点后按 ← 选普通、→ 选常驻，只影响之后新放的点，每个点分别记住。列表共 12 行：前 9 项按 1-9 直选；删除标记和梯子用 8/2（↑↓ / 滚轮）选中，0 返回。" },
  { GUARD_ITEMS, NITEMS(GUARD_ITEMS), "守卫区连同守卫点、入口、逃跑点在这一页处理。" },
  { NAV_ITEMS, NITEMS(NAV_ITEMS), "补块：5 定第一角、再按 5 落块；按住左键拖也行。←/→ 转 15°（Shift 1°），Ctrl+←/→ 改格距。朝向自动对齐附近补块或面网边。地形起伏大时落块会自动加密格距；加密后还贴不上会拒绝，不落悬空块。落块后画面上出现一圈青色实线网格：那是已经落盘、还没进面网的块，要重进图才生效（当场生效暂时关闭）；面网里真正能走的只有绿色线框。Ctrl+S 只负责落盘。挖面按半径：直接从 navmesh.bin 里删三角形，不碰补块，删完立刻写回文件（写前备份），撤销一步能还原；A* 要重进图才认。" },
  { EDIT_ITEMS, NITEMS(EDIT_ITEMS), "保存是唯一入口，点图 + 标记一起写；不保存就退房间，改动丢弃。" },
  { DIR_ITEMS, NITEMS(DIR_ITEMS), "← / → 直接转（Shift 1°）；只改自己放的蹲守点，原生点只读。" },
  { DELROUTE_ITEMS, NITEMS(DELROUTE_ITEMS), "准星对准对象；删完留在这页，可连续。跳跃点 / 跳链是 Bot_JumpLink；接面网是点→面的绿线，准星对绿线或起点路点都行。" },
  { DELMARK_ITEMS, NITEMS(DELMARK_ITEMS), "准星对准对象；出生点至少保留 1 个。任意点位是现状菜单的兜底。" },
  { CLIMB_ITEMS, NITEMS(CLIMB_ITEMS), "梯子：新建后自动生成路点。选中「新建梯子」时准星处画青色虚线框，框里就是按 5 会建出来的体积；准星对着墙时按墙面法线贴墙（人站歪也会和墙平行），准星对准已有梯子顶端时直接接在它上面（同一根竖线）。←/→ 宽，Shift+←/→ 高，Ctrl+←/→ 厚；宽 / 高 / 厚 / 移动 / 删除都以准星压住的那根为准。移动时靠近别的梯子顶面会磁吸，选下面那根时上面连着的整列一起走。改错了到「编辑」页撤销一步（梯子也进撤销栈）；Ctrl+S 保存。" },
  { NAVCUT_ITEMS, NITEMS(NAVCUT_ITEMS), "挖面按半径：准星对着要挖的地面按 5，半径内、上下 1.5 m 的底座三角形从 navmesh.bin 里直接删掉，删完马上写盘（先备份到 bake 目录）。只删 bin 的面，补块不动，压在补块上会提示去「删除补块」。地底 / 夹层的面够不着，先把「挖穿」打开（不限高度，准星下面整列都删）。删错了到「编辑」页撤销一步，面会回到内存和 bin 里。" }
};

static const int PAGE_PARENT[PG_COUNT] = {
  PG_MAIN, PG_MAIN, PG_MAIN, PG_MAIN, PG_MAIN,
  PG_MAIN, PG_MAIN, PG_MARKS, PG_ROUTE, PG_MARKS, PG_MARKS, PG_NAV
};

static const float WP_NAVCUT_R[3] = { 1.0f, 2.0f, 4.0f };
static float g_navCutR = 2.0f;

/* 前置声明 */
void menu_refresh(void);
static void menu_back(void);
static void menu_move(int delta);
static void menu_confirm(void);
static int  menu_sys_key(unsigned vk);
static int  dir_apply(float yaw, const char* why);
static int  dir_rotate(float delta);
static int  guard_add_place(void);
static void guard_do(int arg);
static const char* brush_name(int b);

void wp_hint(const char* fmt, ...) {
  va_list ap;
  va_start(ap, fmt);
  vsnprintf(g_wpHint, sizeof g_wpHint, fmt, ap);
  va_end(ap);
}

/* ---- 计数 / 状态行 ---- */
static int menu_node_count(void) {
  P g = navfix_point_graph();
  return g ? nav_count(g) : 0;
}

static int menu_edge_count(void) {
  P g = navfix_point_graph();
  int n = g ? nav_count(g) : 0, i, sum = 0;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    int c = nd ? nav_conn_get(nd, 0) : 0;
    if (c > 0) sum += c;
  }
  return sum / 2;                 /* connections 两边各存一次 */
}

static int menu_jump_count(void) { return mt_count(MT_JUMP); }
static int menu_redblue_count(void) { return mt_count(MT_REDBOX) + mt_count(MT_BLUEBOX); }

static int menu_birth_count(void) {
  int i, n = 0;
  for (i = 0; i < 3; i++) {
    int c = spawn_count(i);
    if (c > 0) n += c;
  }
  return n;
}

/* 我们放的蹲守点按原生 team 计数：蓝球=1 GR，红球=0 BL，黄球=2 中立。 */
static int menu_crouch_team_count(int team) {
  int i, n = 0;
  for (i = 0; i < g_n; i++)
    if (g_mk[i].type == MT_CROUCH && g_mk[i].prm == team) n++;
  return n;
}
static int menu_crouch_always_count(void) {
  int i, n = 0;
  for (i = 0; i < g_n; i++)
    if (g_mk[i].type == MT_CROUCH && g_mk[i].always) n++;
  return n;
}
/* 三个蹲守球色笔刷共用同一套放置逻辑；普通 / 常驻由 g_crouchAlways 单独决定。 */
static int is_crouch_brush(int b) {
  return b == WP_BRUSH_CROUCH_RED || b == WP_BRUSH_CROUCH_BLUE || b == WP_BRUSH_CROUCH_NEUTRAL;
}
static int is_crouch_item(const WMI* it) {
  return it && it->op == OP_MARK && is_crouch_brush(it->arg);
}

static void menu_map_name(char* out, int cap) {
  out[0] = 0;
  editor_map_name(out, cap);
  if (!out[0]) snprintf(out, (size_t)cap, "当前地图");
}

/* ---- 选中项 ---- */
static int* menu_sel_ptr(void) {
  return g_wpMenuSub == PG_MAIN ? &g_wpMenuSel : &g_wpMenuSubSel;
}
static int menu_sel(void) { return *menu_sel_ptr(); }
static int menu_count(void) {
  if (g_wpMenuSub < 0 || g_wpMenuSub >= PG_COUNT) return 0;
  return PAGES[g_wpMenuSub].count;
}

/* 置笔刷（只改状态 + 日志；刷新由调用者做）。
 * 2026-12-20：连续放置中改选另一项也要立刻调用它，否则高亮换了、g_wpBrush 还是旧颜色。 */
static void brush_assign(int b) {
  if (b < 0 || b >= WP_BRUSH_N) b = 0;
  if (g_wpBrush == b && g_wpBrushName[0]) return;
  g_wpBrush = b;
  strncpy(g_wpBrushName, brush_name(b), sizeof g_wpBrushName - 1);
  g_wpBrushName[sizeof g_wpBrushName - 1] = 0;
  elog("wpmenu: brush=%s", g_wpBrushName);
}

/* 菜单文本行高（px）。2026-12-20 实机 1920x1171 截图量到每行 18 px（标题 356、首条 392、次条 410…），
 * 第一行盒顶 = 0.5*H - 230 = 355.5。只用来把鼠标点击落成菜单行。 */
#define MENU_LINE_H 18.0f
#define MENU_RECT_X 14.0f
#define MENU_RECT_Y 30.0f
#define MENU_RECT_W 560.0f
#define MENU_RECT_H 400.0f
/* 鼠标客户端坐标 → 菜单文本行号（0 标题、1 分隔线、2 起是条目）；不在菜单内返回 -1。
 * 返回值只管“点到哪一行”，真正选中哪一项仍走 menu_select → menu_confirm 同一套逻辑。 */
static int menu_line_at_click(int cx, int cy, float* outDy) {
  HWND hwnd = navfix_hwnd();
  RECT rc;
  float cw, ch, ux, uy, dx, dy, top;
  int sw, sh, line;
  if (outDy) *outDy = -1.0f;
  if (!hwnd || !g_wpMenuOpen || !g_menu) return -1;
  if (!GetClientRect(hwnd, &rc)) return -1;
  cw = (float)(rc.right - rc.left); ch = (float)(rc.bottom - rc.top);
  if (cw < 8.0f || ch < 8.0f) return -1;
  sw = ((screen_dim_t)RVA(R_SCREEN_W))(0); sh = ((screen_dim_t)RVA(R_SCREEN_H))(0);
  if (sw <= 0 || sh <= 0) { sw = (int)cw; sh = (int)ch; }
  /* lParam 客户端坐标（左上原点）→ Unity 屏幕坐标（左下原点）；窗口缩放时按比例换算到 Screen 像素 */
  ux = (float)cx * (float)sw / cw;
  uy = (float)(ch - (float)cy - (float)rc.top) * (float)sh / ch;
  top = 0.5f * (float)sh + MENU_RECT_Y + 0.5f * MENU_RECT_H;   /* 左列 RectTransform：anchor/pivot y=0.5, y=+30, h=400 */
  dx = ux - MENU_RECT_X;
  dy = top - uy;
  if (outDy) *outDy = dy;
  if (dx < 0.0f || dx > MENU_RECT_W || dy < 0.0f) return -1;
  line = (int)(dy / MENU_LINE_H);
  return line;
}

static void menu_select(int i) {
  int n = menu_count();
  if (!n) return;
  if (i < 0) i = 0;
  if (i >= n) i = n - 1;
  *menu_sel_ptr() = i;
  /* 连续放置中也跟着菜单选中的项走：高亮红球那行 -> 下一颗就是红球（不用先按 0 退出再进）。 */
  if (g_wpArm && g_wpMenuSub == PG_MARKS) {
    const WMI* it = &PAGES[g_wpMenuSub].items[i];
    if (it->op == OP_MARK) brush_assign(it->arg);
    else {
      g_wpArm = 0;
      elog("wpmenu: 连续放置中选到非放置项 -> 结束放置");
    }
  }
  if (g_wpMenuSub == PG_GUARD && g_areaMoveAid >= 0 && i != G_MOVE) {
    g_areaMoveAid = -1;
    elog("wpmenu: 离开「整体移动」项，取消待移动");
  }
  if (g_wpMenuSub == PG_CLIMB) climb_cancel_modes();
  if (g_wpMenuSub == PG_NAV) {
    int st = nmrect_state();
    if ((st == 1 || st == 2) && i != 0) nmrect_cancel();
    else if (st == 3 && i != 1) nmrect_cancel();
  }
  if (g_wpMenuSub == PG_EDIT && i != 3) nmrect_cancel();
}

/* ---- 取消当前模式 ---- */
static void menu_cancel_modes(void) {
  if (g_areaMoveAid >= 0) g_areaMoveAid = -1;
  if (g_wpArm) g_wpArm = 0;
  if (g_wpLinkStep) { g_wpLinkStep = 0; g_nedHasA = 0; }
  nav_link_cancel();
  if (nav_move_active()) nav_move_key(VK_ESCAPE);
  climb_cancel_modes();
  nmrect_cancel();
}

static void menu_go_page(int page) {
  if (page < 0 || page >= PG_COUNT) return;
  menu_cancel_modes();
  g_wpMenuSub = page;
  g_wpMenuSubSel = 0;
  elog("wpmenu: page=%d", page);
  menu_refresh();
}

/* ---- 动态标题 / 行文字 / 右列 / 摘要 / 帮助 ---- */
static void menu_title(char* out, int cap) {
  const char* s = "路点菜单";
  switch (g_wpMenuSub) {
    case PG_MAIN: s = "路点菜单"; break;
    case PG_POINT: s = g_wpArm ? "点图：连续放置中" : "点图 › 选动作"; break;
    case PG_ROUTE:
      if (g_wpLinkStep) s = "路线：连续连线中";
      else if (g_wpArm) s = "路线：跳跃链";
      else s = "路线 › 选动作";
      break;
    case PG_MARKS:
      if (g_wpArm && is_crouch_brush(g_wpBrush)) {
        snprintf(out, (size_t)cap, "标记：蹲守点 %s·%s 连续放置中",
                 crouch_team_label(crouch_team_of_brush(g_wpBrush)), g_crouchAlways ? "常驻" : "普通");
        return;
      }
      s = g_wpArm ? "标记：连续放置中" : "标记 › 选动作";
      break;
    case PG_GUARD: s = "守卫区 › 选动作"; break;
    case PG_NAV:
      if (nmrect_state() == 1) s = "可走面 › 画补块（等第一个角）";
      else if (nmrect_state() == 2) s = "可走面 › 拉框（再按 5 落块）";
      else if (nmrect_state() == 3) s = "可走面 › 移动补块（再按 5 落位）";
      else s = "可走面 › 选动作";
      break;
    case PG_NAVCUT: s = "可走面 › 挖面"; break;
    case PG_EDIT: s = "编辑 › 撤销 / 保存"; break;
    case PG_CROUCHDIR: s = "蹲守朝向 › 选动作"; break;
    case PG_DELROUTE: s = "删除连线 / 跳链 / 接面网 › 选类型"; break;
    case PG_DELMARK: s = "删除标记 › 选类型"; break;
    case PG_CLIMB:
      /* 2026-12-11：选中「新建梯子 / 移动梯子」时准星处有青色虚线框，标题直说，别让人找 */
      if (g_wpMenuSubSel == 0) s = "梯子 › 新建（虚线框 = 落点）";
      else if (g_wpMenuSubSel == 5 && climb_move_armed()) s = "梯子 › 移动（虚线框 = 新位置）";
      else s = "梯子 › 准星对准哪根改哪根";
      break;
    default: break;
  }
  snprintf(out, (size_t)cap, "%s", s);
}

static void menu_status(char* out, int cap) {
  if (editor_unsaved())
    snprintf(out, (size_t)cap, "%s● 未保存 · Ctrl+S%s", MENU_HI_ON, MENU_HI_OFF);
  else
    snprintf(out, (size_t)cap, "%s已保存 · Ctrl+S%s", MENU_OK_ON, MENU_HI_OFF);
}

/* ---- 入口 / 逃跑点归哪个守卫区（沿用 2026-12-03 规则） ----
 * 只看「你站在哪个区里」；站不进去时看准星落点；两者都不在就拒绝，不猜。
 * 准星始终只决定入口/逃跑点的坐标（可以落在区外）。 */
static int area_owner_for_entry(const V3* hit, int* src) {
  V3 feet;
  int ai;
  if (src) *src = 0;
  if (editor_player_feet(&feet) && (ai = area_at(&feet)) >= 0) {
    if (src) *src = 1;
    return ai;
  }
  if (hit && (ai = area_at(hit)) >= 0) {
    if (src) *src = 2;
    return ai;
  }
  return -1;
}

/* 一行列出场上所有守卫区：A·5点 / B·2点 / …（超过 8 个用 … 收尾） */
static void area_letter_list(char* out, int cap) {
  int aid, n = 0, off = 0;
  if (!out || cap <= 0) return;
  out[0] = 0;
  for (aid = 0; aid < MAX_AID; aid++) {
    int ai;
    char L[8];
    if (!area_aid_live(aid)) continue;
    ai = area_marker_of_aid(aid);
    if (ai < 0 || !area_letter(ai, L, sizeof L)) continue;
    if (off >= cap - 32) { snprintf(out + off, (size_t)(cap - off), " / …"); break; }
    off += snprintf(out + off, (size_t)(cap - off), "%s%s·%d点",
                    n ? " / " : "", L, area_guard_count(ai));
    if (++n >= 8) { snprintf(out + off, (size_t)(cap - off), " / …"); break; }
  }
  if (n == 0) snprintf(out, (size_t)cap, "还没有守卫区");
}

static void menu_label(int page, int i, char* out, int cap) {
  const WMI* it;
  if (page < 0 || page >= PG_COUNT || i < 0 || i >= PAGES[page].count) { out[0] = 0; return; }
  it = &PAGES[page].items[i];
  snprintf(out, (size_t)cap, "%s", it->label);
  if (page == PG_GUARD && (i == 2 || i == 3)) {
    char L[8] = "?";
    int src = 0, ai = area_owner_for_entry(g_ghostPvOk ? &g_ghostPv : 0, &src);
    if (ai >= 0) area_letter(ai, L, sizeof L);
    snprintf(out, (size_t)cap, "%s%s%s", it->label,
             ai >= 0 ? " → 归属 " : " → 归属未定", ai >= 0 ? L : "");
  }
}

static void menu_hint(int page, int i, char* out, int cap) {
  const WMI* it;
  if (page < 0 || page >= PG_COUNT || i < 0 || i >= PAGES[page].count) { out[0] = 0; return; }
  it = &PAGES[page].items[i];
  snprintf(out, (size_t)cap, "%s", it->hint);
  if (page == PG_MAIN) {
    switch (i) {
      case 0: snprintf(out, (size_t)cap, "%d 点 · %d 边", menu_node_count(), menu_edge_count()); break;
      case 1: snprintf(out, (size_t)cap, "%d 边 · 跳链 %d", menu_edge_count(), menu_jump_count()); break;
      case 2: snprintf(out, (size_t)cap, "蹲 %d · 出生 %d · 箱 %d",
                       mt_count(MT_CROUCH), menu_birth_count(), menu_redblue_count()); break;
      case 3: area_letter_list(out, cap); break;
      case 4: {
        int nn = 0, vv = 0, iso = 0, ee = 0;
        nmrect_stats(&nn, &vv, &iso, &ee);
        snprintf(out, (size_t)cap, "补块 %d", nn);
        break;
      }
      case 5: snprintf(out, (size_t)cap, "撤销 %d 步 · %s", g_nedN + g_mkeN + g_climbEdN,
                       editor_unsaved() ? "未保存" : "已保存"); break;
      default: out[0] = 0; break;
    }
  } else if (page == PG_POINT && i == 1) {
    snprintf(out, (size_t)cap, "%s", nav_move_active() ? "移动中 · 8/2/4/6" : "5 选中 · 8/2/4/6 平移");
  } else if (page == PG_MARKS && i >= 0 && i < PAGES[PG_MARKS].count &&
             is_crouch_item(&PAGES[PG_MARKS].items[i])) {
    snprintf(out, (size_t)cap, "5 放 · 当前%s · ←普通 →常驻", g_crouchAlways ? "常驻" : "普通");
  } else if (page == PG_GUARD && i == 1) {
    snprintf(out, (size_t)cap, "安全 %d · ←/→ · 5 放", g_nanoSafety);
  } else if (page == PG_NAV) {
    if (i == 0) snprintf(out, (size_t)cap, "←/→ 转 · Ctrl+←/→ 格距 %.2f", nmrect_cell());
    else if (i == 4) {
      int nn = 0, vv = 0, iso = 0, ee = 0;
      nmrect_stats(&nn, &vv, &iso, &ee);
      snprintf(out, (size_t)cap, "%d 块 · 接边 %d · 孤立 %d", nn, ee, iso);
    }
  } else if (page == PG_NAVCUT) {
    if (i >= 0 && i < 3)
      snprintf(out, (size_t)cap, "%s", (g_navCutR == WP_NAVCUT_R[i]) ? "当前" : "");
  } else if (page == PG_EDIT) {
    if (i == 0) snprintf(out, (size_t)cap, "点图 %d · 标记 %d · 梯子 %d", g_nedN, g_mkeN, g_climbEdN);
    else if (i == 1) snprintf(out, (size_t)cap, "可恢复 %d 步", g_redoN + g_mkeRedoN + g_climbRedoN);
    else if (i == 2) snprintf(out, (size_t)cap, "%s", editor_unsaved() ? "● 未保存" : "已保存");
  } else if (page == PG_CROUCHDIR && i == 4) {
    snprintf(out, (size_t)cap, "%s（当前）",
             g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
  } else if (page == PG_CLIMB) {
    CLIMB* c = climb_sel_get();
    if (!c) { snprintf(out, (size_t)cap, "先新建或对准一个梯子"); return; }
    if (i == 1) snprintf(out, (size_t)cap, "%.1f m · ←/→", c->w);
    else if (i == 2) snprintf(out, (size_t)cap, "%.1f m · Shift+←/→", c->h);
    else if (i == 3) snprintf(out, (size_t)cap, "%.1f m · Ctrl+←/→", c->d);
    else if (i == 4) snprintf(out, (size_t)cap, "%.0f° · 5 贴墙 / 相机", c->yaw);
    else if (i == 5) snprintf(out, (size_t)cap, "%s",
                              climb_move_armed() ? "已选中 · 再按 5 确认" : "5 选中；再按 5 确认");
    else if (i == 6) snprintf(out, (size_t)cap, "%d 点 · 接点 %d/%d", c->nodeN, c->anchorBot, c->anchorTop);
    else if (i == 7) snprintf(out, (size_t)cap, "%s", (c->flags & 2) ? "人机+玩家" : "仅人机");
    else if (i == 8) snprintf(out, (size_t)cap, "5 两次确认");
  }
}

static void menu_summary(int page, char* out, int cap) {
  char map[64], areas[200];
  menu_map_name(map, sizeof map);
  area_letter_list(areas, sizeof areas);
  switch (page) {
    case PG_MAIN:
      snprintf(out, (size_t)cap,
               "本图 %s · %d 点 / %d 边\n标记 蹲守 %d · 出生 %d · 箱 %d · 标签 %d\n守卫区 %s",
               map, menu_node_count(), menu_edge_count(),
               mt_count(MT_CROUCH), menu_birth_count(), menu_redblue_count(),
               mt_count(MT_TAG), areas);
      break;
    case PG_POINT:
      snprintf(out, (size_t)cap, "点图 %d 点 · 跳链 %d", menu_node_count(), menu_jump_count());
      break;
    case PG_ROUTE:
      snprintf(out, (size_t)cap, "%d 边 · 接面网 %d · 跳链 %d",
               menu_edge_count(), nav_nodelink_vis_count(), menu_jump_count());
      break;
    case PG_MARKS:
      snprintf(out, (size_t)cap, "蹲守 %d（蓝球 %d / 红球 %d / 黄球 %d · 常驻 %d）· 出生 %d · 箱 %d · 标签 %d · 梯子 %d",
               mt_count(MT_CROUCH), menu_crouch_team_count(CROUCH_TEAM_GR),
               menu_crouch_team_count(CROUCH_TEAM_BL), menu_crouch_team_count(CROUCH_TEAM_NT),
               menu_crouch_always_count(),
               menu_birth_count(), menu_redblue_count(), mt_count(MT_TAG), g_climbN);
      break;
    case PG_GUARD:
      snprintf(out, (size_t)cap, "守卫区 %d 个 · %s", mt_count(MT_AREA), areas);
      break;
    case PG_NAV: {
      int nn = 0, vv = 0, iso = 0, ee = 0;
      char pv[160], al[40];
      nmrect_stats(&nn, &vv, &iso, &ee);
      nmrect_align_text(al, sizeof al);
      nmrect_preview_text(pv, sizeof pv);
      snprintf(out, (size_t)cap,
               "补块 %d 块（待生效 %d）· 顶点 %d/%d · 接边 %d · 孤立 %d\n"
               "挖面 %.1f m · 挖穿 %s · 对齐 %s",
               nn, nmrect_pending_count(), vv, 4095, ee, iso, g_navCutR,
               nav_cut_through() ? "开" : "关", al);
      if (pv[0]) {
        size_t len = strlen(out);
        snprintf(out + len, (size_t)cap - len, "\n%s", pv);
      }
      break;
    }
    case PG_NAVCUT:
      snprintf(out, (size_t)cap, "挖面：半径 %.1f m · 挖穿 %s · 只删 bin，不碰补块",
               g_navCutR, nav_cut_through() ? "开（不限高度）" : "关（上下 1.5 m）");
      break;
    case PG_EDIT:
      snprintf(out, (size_t)cap, "撤销栈 点图 %d · 标记 %d · 梯子 %d · 可恢复 %d",
               g_nedN, g_mkeN, g_climbEdN, g_redoN + g_mkeRedoN + g_climbRedoN);
      break;
    case PG_CROUCHDIR:
      if (g_dirSrc == 1 && g_dirIdx >= 0 && g_dirIdx < g_n) {
        const MK* m = &g_mk[g_dirIdx];
        const char* ct = crouch_ball_name(crouch_ball_slot(m->prm));
        if (m->type != MT_CROUCH) {
          snprintf(out, (size_t)cap, "准星：守卫点（方向来自入口）");
        } else if (m->yaw > YAW_NONE + 1.0f) {
          snprintf(out, (size_t)cap, "当前：蹲守点 %s #%d · 朝向 %s %.0f°",
                   ct, g_dirIdx, yaw_zh(m->yaw), m->yaw);
        } else {
          snprintf(out, (size_t)cap, "当前：蹲守点 %s #%d · 朝向未知", ct, g_dirIdx);
        }
      } else if (g_dirSrc == 2) {
        snprintf(out, (size_t)cap, "准星：原生蹲守点 %s（只读）",
                 crouch_ball_name(crouch_ball_slot((g_dirIdx >= 0 && g_dirIdx < g_vfN) ? g_vf[g_dirIdx].aux : 0)));
      } else {
        snprintf(out, (size_t)cap, "准星对着你放的蹲守点");
      }
      break;
    case PG_DELROUTE:
      snprintf(out, (size_t)cap, "%d 边 · 接面网 %d · 命中后 5 / Delete 删",
               menu_edge_count(), nav_nodelink_vis_count());
      break;
    case PG_DELMARK:
      snprintf(out, (size_t)cap, "蹲守 %d（蓝球 %d / 红球 %d / 黄球 %d · 常驻 %d）· 出生 %d · 箱 %d · 标签 %d",
               mt_count(MT_CROUCH), menu_crouch_team_count(CROUCH_TEAM_GR),
               menu_crouch_team_count(CROUCH_TEAM_BL), menu_crouch_team_count(CROUCH_TEAM_NT),
               menu_crouch_always_count(),
               menu_birth_count(), menu_redblue_count(), mt_count(MT_TAG));
      break;
    case PG_CLIMB: {
      CLIMB* c = climb_sel_get();
      int pv = wp_climb_preview();
      if (pv && !g_ghostPvOk)
        snprintf(out, (size_t)cap,
                 "准星没打到地面 / 墙面：虚线框不显示\n%s：对准梯子底部再按 5",
                 (pv == 2) ? "移动梯子" : "新建梯子");
      else if (pv) {
        /* 新建永远按默认 1.5×6.0×0.6；移动跟那个梯子自己的尺寸走（框就是这么画的） */
        float pw = (pv == 2 && c) ? c->w : 1.5f;
        float ph = (pv == 2 && c) ? c->h : 6.0f;
        float pd = (pv == 2 && c) ? c->d : 0.6f;
        V3 sp;
        float syaw = 0.0f;
        CLIMB* base = (pv == 1) ? climb_stack_target(&g_ghostPv, &sp, &syaw) : 0;
        if (base) {
          /* 连铺：准星在某根梯子顶端，新梯子接上去，x/z 和朝向都跟下面那根走 */
          pw = base->w; ph = base->h; pd = base->d;
          snprintf(out, (size_t)cap,
                   "预置 (%.2f %.2f %.2f) · %.1f×%.1f×%.1f · 接在梯子 #%d 顶端\n"
                   "同一根竖线：x/z 和朝向跟下面那根，按 5 接上去",
                   g_ghostPv.x, g_ghostPv.y, g_ghostPv.z, pw, ph, pd, base->id);
        } else {
          snprintf(out, (size_t)cap,
                   "预置 (%.2f %.2f %.2f) · %.1f×%.1f×%.1f · %s\n"
                   "青色虚线框 = 梯子体积，底边贴这个点，朝向取相机+180°",
                   g_ghostPv.x, g_ghostPv.y, g_ghostPv.z, pw, ph, pd,
                   (pv == 2) ? "再按 5 确认移动" : "按 5 建在这里");
        }
      } else if (c)
        snprintf(out, (size_t)cap, "梯子 #%d · %.1f×%.1f×%.1f · %d 点 · 底/顶接点 %d/%d · %s",
                 c->id, c->w, c->h, c->d, c->nodeN, c->anchorBot, c->anchorTop,
                 (c->flags & 2) ? "人机+玩家" : "仅人机");
      else if (g_climbN > 0)
        snprintf(out, (size_t)cap, "准星没对准梯子：移到要操作的那根上（金色框）");
      else
        snprintf(out, (size_t)cap, "还没有梯子；5 在准星处新建");
      break;
    }
    default:
      out[0] = 0;
      break;
  }
}

static void menu_help(int page, char* out, int cap) {
  char areas[200];
  area_letter_list(areas, sizeof areas);
  switch (page) {
    case PG_POINT:
      snprintf(out, (size_t)cap, "%s", g_wpArm
               ? "放置中：5 放；0 结束；换类型先按 0。"
               : PAGES[page].help);
      break;
    case PG_ROUTE:
      if (g_wpLinkStep)
        snprintf(out, (size_t)cap, "连线中：5 选 A / B；0 结束；换方向先按 0。");
      else if (g_wpArm)
        snprintf(out, (size_t)cap, "跳跃链：5 选起跳 / 落点；0 结束。");
      else
        snprintf(out, (size_t)cap, "%s", PAGES[page].help);
      break;
    case PG_MARKS:
      snprintf(out, (size_t)cap, "%s", g_wpArm
               ? "放置中：5 放；0 结束；换类型先按 0。"
               : PAGES[page].help);
      break;
    case PG_GUARD:
      snprintf(out, (size_t)cap,
               "场上守卫区：%s。\n选中 2 时，准星在区内才放；← / → 调安全等级 0-3。",
               areas);
      break;
    case PG_NAV:
      snprintf(out, (size_t)cap, "%s", PAGES[page].help);
      break;
    default:
      snprintf(out, (size_t)cap, "%s", PAGES[page].help);
      break;
  }
}

/* ---- 文本拼接：左列 / 右列逐行对齐 ---- */
static void add_line(char* buf, size_t cap, int* off, const char* text) {
  int n;
  if (!buf || !off || *off < 0 || (size_t)*off >= cap - 2) return;
  n = snprintf(buf + *off, cap - (size_t)*off, "%s\n", text ? text : "");
  if (n > 0) *off += n;
}

static void add_pair(char* l, char* r, size_t lcap, size_t rcap,
                     int* lo, int* ro, const char* lt, const char* rt) {
  add_line(l, lcap, lo, lt);
  add_line(r, rcap, ro, rt);
}

static void add_block_dim(char* l, char* r, size_t lcap, size_t rcap,
                          int* lo, int* ro, const char* text) {
  const char* p = text;
  while (p && *p) {
    const char* e = strchr(p, '\n');
    int len = e ? (int)(e - p) : (int)strlen(p);
    char line[768], wrapped[800];
    if (len > (int)sizeof(line) - 1) len = (int)sizeof(line) - 1;
    memcpy(line, p, (size_t)len);
    line[len] = 0;
    snprintf(wrapped, sizeof wrapped, "%s%s%s", MENU_DIM_ON, line, MENU_DIM_OFF);
    add_pair(l, r, lcap, rcap, lo, ro, wrapped, "");
    if (!e) break;
    p = e + 1;
  }
}

void menu_refresh(void) {
  char s[4096], s2[2048];
  char title[96], status[128], lab[256], hint[256], sum[1024], help[1024], foot[256];
  int i, n, off = 0, off2 = 0;

  if (g_menu && !uobj_live(g_menu)) overlay_reset();
  if (!g_menu && g_wpMenuOpen && g_wpMenuOn) {
    static unsigned lastTry;
    unsigned now = GetTickCount();
    if (now - lastTry >= 1000) {
      lastTry = now;
      if (!overlay_init()) return;
    } else {
      return;
    }
  }
  if (!g_menu) return;
  if (g_wpMenuSub < 0 || g_wpMenuSub >= PG_COUNT) g_wpMenuSub = PG_MAIN;
  if (!g_wpMenuOn || !g_wpMenuOpen) {
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menu, x_string_new(""), 0);
    if (g_menuHint && uobj_live(g_menuHint))
      ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menuHint, x_string_new(""), 0);
    return;
  }

  menu_title(title, sizeof title);
  menu_status(status, sizeof status);
  add_pair(s, s2, sizeof s, sizeof s2, &off, &off2, title, status);
  add_pair(s, s2, sizeof s, sizeof s2, &off, &off2,
           MENU_SEP_ON "----------------------------------------" MENU_DIM_OFF, "");

  n = PAGES[g_wpMenuSub].count;
  for (i = 0; i < n; i++) {
    int on = (i == menu_sel());
    char keybuf[8];
    char left[512], right[320];
    /* 数字键只有 1-9：前 9 项标 1..9，最后一项返回标 0；夹在中间的无数字键项（标记页
     * 加入中立蹲点后的删除标记、梯子）标「-」，用 8/2 / ↑↓ / 滚轮选中。 */
    if (i == n - 1) snprintf(keybuf, sizeof keybuf, "0");
    else if (i < 9) snprintf(keybuf, sizeof keybuf, "%d", i + 1);
    else snprintf(keybuf, sizeof keybuf, "-");
    menu_label(g_wpMenuSub, i, lab, sizeof lab);
    menu_hint(g_wpMenuSub, i, hint, sizeof hint);
    snprintf(left, sizeof left, "%s%s%-2s %s%s",
             on ? MENU_HI_ON : "", on ? "> " : "  ", keybuf, lab, on ? MENU_HI_OFF : "");
    snprintf(right, sizeof right, "%s%s%s",
             on ? MENU_HI_ON : "", hint, on ? MENU_HI_OFF : "");
    add_pair(s, s2, sizeof s, sizeof s2, &off, &off2, left, right);
  }

  menu_summary(g_wpMenuSub, sum, sizeof sum);
  add_block_dim(s, s2, sizeof s, sizeof s2, &off, &off2, sum);

  menu_help(g_wpMenuSub, help, sizeof help);
  add_block_dim(s, s2, sizeof s, sizeof s2, &off, &off2, help);

  if (g_wpHint[0]) {
    char hintline[256];
    snprintf(hintline, sizeof hintline, "· %s", g_wpHint);
    add_block_dim(s, s2, sizeof s, sizeof s2, &off, &off2, hintline);
  }

  snprintf(foot, sizeof foot, "%s小键盘 5 / Enter 执行 · 0 返回 · 1-9 直选 · 8/2 选择 · F2 关%s",
           MENU_DIM_ON, MENU_DIM_OFF);
  add_pair(s, s2, sizeof s, sizeof s2, &off, &off2, foot, "");

  ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menu, x_string_new(s), 0);
  if (g_menuHint && uobj_live(g_menuHint))
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menuHint, x_string_new(s2), 0);
}

/* ---- 动作 ---- */
static void dir_style_toggle(void) {
  g_dirStyle = (g_dirStyle == 1) ? 2 : ((g_dirStyle == 2) ? 0 : 1);
  g_dirSig = 0;
  elog("wpmenu: 方向显示样式 -> %s", g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
  toast_ok("方向显示：%s", g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
}

static int dir_apply(float yaw, const char* why) {
  MK* m;
  if (g_dirSrc != 1 || g_dirIdx < 0 || g_dirIdx >= g_n) {
    if (g_dirSrc == 2) toast_bad("这是原生点位，朝向改不了（只能改自己放的蹲守点）");
    else toast_bad("准星先对着你放的蹲守点");
    elog("dir: 无法设置朝向（src=%d idx=%d why=%s）", g_dirSrc, g_dirIdx, why ? why : "?");
    return 0;
  }
  m = &g_mk[g_dirIdx];
  if (m->type != MT_CROUCH) {
    toast_bad("这个点上没有朝向（守卫点已改为靠入口，不再单独设方向）");
    return 0;
  }
  if (yaw <= YAW_NONE + 1.0f) {
    m->yaw = YAW_NONE;
    if (m->comp) write_zoom(m->comp, &m->p, 0.0f);
    elog("dir: #%d 朝向清空（游戏侧兜底正北，插件按未知显示）", g_dirIdx);
    toast_ok("已清空朝向：显示为未知（游戏里兜底朝北）");
  } else {
    m->yaw = yaw_norm(yaw);
    if (m->comp) write_zoom(m->comp, &m->p, m->yaw);
    elog("dir: #%d 朝向 -> %.0f°（%s）", g_dirIdx, m->yaw, yaw_zh(m->yaw));
    toast_ok("朝向 %s %.0f° %s", yaw_zh(m->yaw), m->yaw, why ? why : "");
  }
  editor_dirty_mk();
  g_dirSig = 0;
  return 1;
}

static int dir_rotate(float delta) {
  float base;
  if (g_dirSrc != 1 || g_dirIdx < 0 || g_dirIdx >= g_n) {
    dir_apply(0.0f, "?");
    return 0;
  }
  base = (g_mk[g_dirIdx].yaw > YAW_NONE + 1.0f) ? g_mk[g_dirIdx].yaw : 0.0f;
  return dir_apply(base + delta, delta > 0 ? "顺时针" : "逆时针");
}

/* 加守卫点：按当前 g_nanoSafety 在准星所在区放一个 */
static int guard_add_place(void) {
  V3 p;
  int ai, n0;
  if (!cam_point(&p)) {
    elog("wpmenu: no ground under crosshair (guard add)");
    toast_bad("准星没打到地面：先对准地面再按 5");
    return 0;
  }
  ai = area_at(&p);
  if (ai < 0) {
    toast_bad("这里没有守卫区：先按 1 建区，再在区里加点");
    elog("wpmenu: 加守卫点：准星不在任何区里（%.2f %.2f %.2f）", p.x, p.y, p.z);
    return 0;
  }
  ed_step();
  n0 = g_n;
  p.y += 0.05f;
  g_curArea = ai;
  elog("wpmenu: 加守卫点 safety=%d -> 区 #%d（aid=%d）", g_nanoSafety, ai, g_mk[ai].aid);
  make_nanopos(g_mk[ai].aid, p, g_nanoSafety, YAW_NONE);
  mke_note_add(n0);
  editor_dirty_mk();
  return 1;
}

static void guard_do(int arg) {
  V3 p;
  int n0, ai = -1;

  if (arg == G_ADDPOS) { guard_add_place(); return; }
  if (arg == G_DELENTRY) { delete_marker_strict(MT_ENTRY); return; }
  if (arg == G_DELESCAPE) { delete_marker_strict(MT_ESCAPE); return; }
  if (arg == G_DELPOS) { delete_nearest_of(MT_NANOPOS); return; }
  if (arg == G_DELAREA) { delete_nearest_of(MT_AREA); return; }

  if (!cam_point(&p)) {
    elog("wpmenu: no ground under crosshair");
    toast_bad("准星没打到地面：对准地面再按 5");
    return;
  }

  if (arg == G_MOVE) {
    if (g_areaMoveAid < 0) {
      ai = area_at(&p);
      if (ai < 0) {
        elog("wpmenu: 移动守卫区：准星不在任何守卫区里（%.2f %.2f %.2f）", p.x, p.y, p.z);
        toast_bad("准星对着要整体移动的守卫区（3 m 框）再按 5");
        return;
      }
      g_areaMoveAid = g_mk[ai].aid;
      {
        int ne = 0, nx = 0, np2 = 0, k;
        P ac = g_mk[ai].comp;
        if (ac) {
          ne = vec3_arr_count(*(P*)((char*)ac + 0x0C));
          nx = vec3_arr_count(*(P*)((char*)ac + 0x1C));
        }
        for (k = 0; k < g_n; k++)
          if (g_mk[k].type == MT_NANOPOS && g_mk[k].parent == ai) np2++;
        elog("wpmenu: 已选中守卫区 #%d（aid=%d）：守卫点 %d · 入口 %d · 逃跑点 %d；移到新位置再按 5 确认",
             ai, g_mk[ai].aid, np2, ne, nx);
        toast_ok("已选守卫区 aid=%d（点 %d / 入口 %d / 逃跑 %d）；移到新位置按 5",
                 g_mk[ai].aid, np2, ne, nx);
      }
      return;
    }
    ai = area_marker_of_aid(g_areaMoveAid);
    if (ai < 0) {
      elog("wpmenu: 移动守卫区：aid=%d 已经不在了，取消", g_areaMoveAid);
      toast_bad("那个守卫区已经不在了（被删了？），重新选一次");
      g_areaMoveAid = -1;
      return;
    }
    {
      V3 old = g_mk[ai].p;
      int ok;
      p.y += 0.05f;
      ed_step();
      ok = area_move_whole(ai, &p);
      if (ok) {
        mke_note_area_move(ai, &old, &p);
        g_curArea = ai;
        editor_dirty_mk();
        elog("wpmenu: 整体移动守卫区 #%d（aid=%d）完成；未保存（Ctrl+S）", ai, g_mk[ai].aid);
        toast_ok("守卫区已整体移动（守卫点/入口/逃跑点一起）· 可撤销 · Ctrl+S 保存");
      } else {
        toast_bad("没移动：目标位置和现在一样，或区对象不可用");
      }
      g_areaMoveAid = -1;
      return;
    }
  }

  if (arg == G_ENTRY || arg == G_ESCAPE) {
    int src = 0;
    ai = area_owner_for_entry(&p, &src);
    if (ai < 0) {
      elog("wpmenu: 入口/逃跑点：站位和准星都不在守卫区里（%.2f %.2f %.2f）", p.x, p.y, p.z);
      toast_bad("入口/逃跑点要挂在守卫区上：站进目标区，或把准星对到区的 3 m 框里再按 5");
      return;
    }
    g_curArea = ai;
    elog("wpmenu: %s -> 守卫区 #%d（aid=%d，%s）",
         (arg == G_ENTRY) ? "入口" : "逃跑点", ai, g_mk[ai].aid,
         (src == 1) ? "按站位" : "按准星落点");
  }

  ed_step();
  n0 = g_n;
  p.y += 0.05f;
  if (arg == G_NEW) {
    make_area(30, p);
  } else if (arg == G_ENTRY || arg == G_ESCAPE) {
    int ok, np;
    char L[8] = "?";
    P ac = g_mk[ai].comp;
    area_letter(ai, L, sizeof L);
    ok = (arg == G_ENTRY) ? make_entrance(g_mk[ai].aid, p) : make_escape(g_mk[ai].aid, p);
    np = ac ? vec3_arr_count(*(P*)((char*)ac + (arg == G_ENTRY ? 0x0C : 0x1C))) : 0;
    if (ok)
      toast_ok("%s已加到守卫区 %s（aid=%d）· 现在 %d 个 · Ctrl+S 保存",
               (arg == G_ENTRY) ? "入口" : "逃跑点", L, g_mk[ai].aid, np);
    else
      toast_bad("%s没加上（守卫区对象不可用？看日志）", (arg == G_ENTRY) ? "入口" : "逃跑点");
  }
  mke_note_add(n0);
  editor_dirty_mk();
}

static void menu_do(const WMI* it, int clear_arm) {
  switch (it->op) {
    case OP_NAV:
      menu_go_page(it->arg);
      return;
    case OP_BACK:
      menu_back();
      return;
    case OP_CLOSE:
      menu_close();
      return;
    case OP_PLACE:
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      g_wpArm = 1;
      set_brush(0);
      break;
    case OP_MARK:
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      g_wpArm = 1;
      set_brush(it->arg);
      break;
    case OP_JUMP:
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      g_wpArm = 1;
      set_brush(1);
      break;
    case OP_LINK:
      g_wpArm = 0;
      g_wpPath = it->arg;
      g_wpLinkStep = 1;
      g_nedHasA = 0;
      elog("wpmenu: path dir=%d 连续连线：先按 5 选 A（0 结束）", g_wpPath);
      break;
    case OP_MESH:
      g_wpArm = 0;
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      nav_link_manual();
      break;
    case OP_MOVE:
      g_wpArm = 0;
      g_wpLinkStep = 0;
      nav_link_cancel();
      nav_move_pick();
      break;
    case OP_GROUND:
      nav_ground_here();
      break;
    case OP_DEL_POINT:
      nav_del_here();
      break;
    case OP_UNLINK:
      nav_unlink_here();
      break;
    case OP_DELTYPE:
      delete_nearest_of(it->arg);
      break;
    case OP_DEL_NODELINK:
      nav_nodelink_delete_here();
      break;
    case OP_GUARD:
      guard_do(it->arg);
      break;
    case OP_CLIMB:
      climb_menu_action(it->arg);
      break;
    case OP_NMRECT:
      nmrect_menu(it->arg);
      break;
    case OP_NAVMERGE:
      nmrect_menu(5);
      break;
    case OP_NAVCUT:
      if (it->arg >= 0 && it->arg < 3) {
        g_navCutR = WP_NAVCUT_R[it->arg];
        elog("wpmenu: 挖面半径 -> %.1f m", g_navCutR);
      } else if (it->arg == 3) {
        nav_cut_here(g_navCutR);
      } else if (it->arg == 5) {
        nav_cut_set_through(!nav_cut_through());
        if (nav_cut_through()) toast_ok("挖穿：开（不限高度，准星下面整列都能挖）");
        else toast_ok("挖穿：关（回到上下 1.5 m）");
        elog("wpmenu: 挖穿 -> %d", nav_cut_through());
      }
      break;
    case OP_UNDO: ed_undo(); break;
    case OP_REDO: ed_redo(); break;
    case OP_SAVE: editor_save_all(); break;
    case OP_DIR:
      if (it->arg == 0) dir_apply(cam_dir_yaw(), "（相机朝向）");
      else if (it->arg == 1) dir_rotate(+15.0f);
      else if (it->arg == 2) dir_rotate(-15.0f);
      else if (it->arg == 3) dir_apply(YAW_NONE, "清空");
      else if (it->arg == 4) dir_style_toggle();
      break;
    default:
      break;
  }
  menu_refresh();
}

void menu_activate(void) {
  int page = g_wpMenuSub;
  int sel = menu_sel();
  const WMP* pg;
  const WMI* it;
  if (page < 0 || page >= PG_COUNT) return;
  pg = &PAGES[page];
  if (sel < 0 || sel >= pg->count) return;
  it = &pg->items[sel];
  menu_do(it, 0);
}

static void menu_confirm(void) {
  if (!g_wpMenuOpen) return;
  if (g_wpArm) { wp_place(); menu_refresh(); return; }
  if (g_wpLinkStep) { nav_link_one(); menu_refresh(); return; }
  if (nav_move_active()) { nav_move_key(VK_NUMPAD5); menu_refresh(); return; }
  menu_activate();
}

static int menu_delete_selected(void) {
  const WMP* pg;
  const WMI* it;
  if (g_wpMenuSub < 0 || g_wpMenuSub >= PG_COUNT) return 0;
  pg = &PAGES[g_wpMenuSub];
  if (menu_sel() < 0 || menu_sel() >= pg->count) return 0;
  it = &pg->items[menu_sel()];
  switch (it->op) {
    case OP_DEL_POINT: nav_del_here(); return 1;
    case OP_UNLINK: nav_unlink_here(); return 1;
    case OP_DELTYPE: delete_nearest_of(it->arg); return 1;
    case OP_DEL_NODELINK: nav_nodelink_delete_here(); return 1;
    case OP_NMRECT:
      if (it->arg == 2) { nmrect_menu(2); return 1; }
      return 0;
    case OP_NAVCUT:
      if (it->arg == 3) { nav_cut_here(g_navCutR); return 1; }
      return 0;
    case OP_GUARD:
      if (it->arg == G_DELPOS || it->arg == G_DELENTRY ||
          it->arg == G_DELESCAPE || it->arg == G_DELAREA) {
        guard_do(it->arg);
        return 1;
      }
      return 0;
    case OP_CLIMB:
      if (it->arg == C_DEL) { climb_menu_action(C_DEL); return 1; }
      return 0;
    default:
      return 0;
  }
}

/* ---- 开关 / 返回 / 移动 ---- */
void menu_open(void) {
  if (!g_wpMenuOn) { elog("wpmenu: disabled by cfg wp_menu=0"); return; }
  if (g_menu && !uobj_live(g_menu)) overlay_reset();
  if (!g_menu) overlay_init();
  g_wpMenuOpen = 1;
  g_wpMenuSub = PG_MAIN;
  g_wpMenuSel = 0;
  g_wpMenuSubSel = 0;
  g_wpArm = 0;
  g_wpLinkStep = 0;
  g_areaMoveAid = -1;
  climb_cancel_modes();
  elog("wpmenu: open");

  {
    V3 o, d;
    char cn[64] = "?";
    P cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
    if (cam) {
      P go = ((get_go_t)RVA(R_GETGO))(cam, 0);
      P nm = go ? ((get_name_t)RVA(R_OBJ_NAME))(go, 0) : 0;
      if (nm) str_ascii(nm, cn, sizeof cn);
    }
    if (cam_xray(&o, &d))
      elog("wpmenu: 准星射线 o=(%.2f %.2f %.2f) d=(%.2f %.2f %.2f)，和 forward 差 %.2f°（相机 '%s'）",
           o.x, o.y, o.z, d.x, d.y, d.z, g_xrAng, cn);
    else
      elog("wpmenu: 准星射线取不到（Camera.main / ScreenPointToRay 失败），选点退回 forward");
  }
  menu_refresh();
}

void menu_close(void) {
  if (!g_wpMenuOpen) return;
  nav_link_cancel();
  if (nav_move_active()) nav_move_key(VK_ESCAPE);
  g_wpMenuOpen = 0;
  g_wpArm = 0;
  g_wpLinkStep = 0;
  g_wpMenuSub = PG_MAIN;
  g_wpMenuSel = 0;
  g_wpMenuSubSel = 0;
  g_areaMoveAid = -1;
  climb_cancel_modes();
  nmrect_cancel();
  elog("wpmenu: close");
  menu_refresh();
}

static void menu_toggle(void) {
  if (g_wpMenuOpen) menu_close(); else menu_open();
}

static void menu_back(void) {
  if (nmrect_state()) {
    nmrect_cancel();
    toast_bad("已取消：补块没落地 / 没移动");
    menu_refresh();
    return;
  }
  if (nav_link_cancel()) {
    toast_bad("已取消接面网：还没选面");
    menu_refresh();
    return;
  }
  if (g_areaMoveAid >= 0) {
    g_areaMoveAid = -1;
    elog("wpmenu: 取消整体移动（没按第二次 5）");
    toast_bad("已取消：守卫区没有移动");
    menu_refresh();
    return;
  }
  if (g_wpArm) {
    g_wpArm = 0;
    elog("wpmenu: 结束连续放置");
    menu_refresh();
    return;
  }
  if (g_wpLinkStep) {
    g_wpLinkStep = 0;
    g_nedHasA = 0;
    elog("wpmenu: 结束连续连线");
    menu_refresh();
    return;
  }
  if (nav_move_active()) {
    nav_move_key(VK_ESCAPE);
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == PG_EDIT) nmrect_cancel();
  if (g_wpMenuSub == PG_MAIN) { menu_close(); return; }
  g_wpMenuSub = PAGE_PARENT[g_wpMenuSub];
  g_wpMenuSubSel = 0;
  menu_refresh();
}

static void menu_move(int delta) {
  int n = menu_count();
  if (!n) return;
  menu_select((menu_sel() + delta + n) % n);
  menu_refresh();
}

/* ---- 笔刷 ---- */
int brush_from_name(const char* name) {
  if (!name) return 0;
  if (!strcmp(name, "jump")) return 1;
  /* 蹲守点笔刷按球色命名：crouch_red / crouch_blue；老配置里的 crouch / crouch_bl / crouch_gr 继续认 */
  if (!strcmp(name, "crouch_red") || !strcmp(name, "crouchred") || !strcmp(name, "crouch_bl") ||
      !strcmp(name, "crouchbl") || !strcmp(name, "crouch")) return WP_BRUSH_CROUCH_RED;
  if (!strcmp(name, "crouch_blue") || !strcmp(name, "crouchblue") || !strcmp(name, "crouch_gr") ||
      !strcmp(name, "crouchgr")) return WP_BRUSH_CROUCH_BLUE;
  if (!strcmp(name, "crouch_neutral") || !strcmp(name, "crouchneutral") ||
      !strcmp(name, "crouch_nt") || !strcmp(name, "crouchnt") ||
      !strcmp(name, "crouch_yellow") || !strcmp(name, "crouchyellow")) return WP_BRUSH_CROUCH_NEUTRAL;
  if (!strcmp(name, "guard")) return 3;
  if (!strcmp(name, "area")) return 4;
  if (!strcmp(name, "tag")) return 5;
  if (!strcmp(name, "spawn_bl") || !strcmp(name, "spawnbl")) return 6;
  if (!strcmp(name, "spawn_gr") || !strcmp(name, "spawngr")) return 7;
  if (!strcmp(name, "spawn_nt") || !strcmp(name, "spawnnt")) return 8;
  if (!strcmp(name, "spawn_neutral") || !strcmp(name, "neutral")) return 8;
  if (!strcmp(name, "redbox") || !strcmp(name, "red")) return 9;
  if (!strcmp(name, "bluebox") || !strcmp(name, "blue")) return 10;
  return 0;
}

static const char* brush_name(int b) {
  static const char* n[WP_BRUSH_N] = { "normal", "jump", "crouch_red", "guard", "area", "tag",
                                       "spawn_bl", "spawn_gr", "spawn_nt",
                                       "redbox", "bluebox", "crouch_blue", "crouch_neutral" };
  return (b >= 0 && b < WP_BRUSH_N) ? n[b] : "normal";
}

void set_brush(int b) {
  brush_assign(b);
  menu_refresh();
}

/* ---- 菜单键 ---- */
static int menu_sys_key(unsigned vk) {
  if (vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU) return 1;
  if (vk == VK_LWIN || vk == VK_RWIN || vk == VK_APPS) return 1;
  if (vk == VK_CAPITAL || vk == VK_NUMLOCK || vk == VK_SCROLL) return 1;
  if (vk == VK_SNAPSHOT) return 1;
  if (vk == VK_TAB || vk == VK_F4 || vk == VK_SPACE || vk == VK_RETURN)
    return (GetAsyncKeyState(VK_MENU) & 0x8000) ? 1 : 0;
  return 0;
}

int editor_menu_key(unsigned vk, int ext) {
  (void)ext;
  if (ucf_user_mode()) return 0;
  if ((GetAsyncKeyState(VK_LWIN) & 0x8000) || (GetAsyncKeyState(VK_RWIN) & 0x8000))
    return 0;
  if (vk == VK_F2) { menu_toggle(); return 1; }
  if (vk == 'T') {
    if (g_wpMenuOn && !g_wpHoldAt) { g_wpHoldAt = GetTickCount(); g_wpHoldFired = 0; }
    return 1;
  }
  if (!g_wpMenuOpen) return 0;
  if (vk == VK_ESCAPE &&
      (GetAsyncKeyState(VK_CONTROL) & 0x8000) &&
      (GetAsyncKeyState(VK_SHIFT) & 0x8000)) return 0;
  if (menu_sys_key(vk)) return 0;

  /* 可走面：画框 / 移动中按 Esc 只取消这一步，不退页 */
  if (nmrect_state() && vk == VK_ESCAPE) {
    nmrect_cancel();
    toast_bad("已取消");
    menu_refresh();
    return 1;
  }

  if (nav_move_active() && nav_move_key(vk)) return 1;

  if (vk == VK_DELETE) {
    if (!menu_delete_selected())
      toast_bad("Delete 只在删除页生效");
    menu_refresh();
    return 1;
  }

  /* 标记页：选中任一蹲守项时，← 选普通、→ 选常驻。只改之后新放点的默认值，
   * 已放的点各自保留原模式；连续放置中也能直接切，不中断当前笔刷。 */
  if (g_wpMenuSub == PG_MARKS && (vk == VK_LEFT || vk == VK_RIGHT)) {
    int i = menu_sel();
    if (i >= 0 && i < PAGES[PG_MARKS].count && is_crouch_item(&PAGES[PG_MARKS].items[i])) {
      int want = (vk == VK_RIGHT) ? 1 : 0;
      if (g_crouchAlways != want) {
        g_crouchAlways = want;
        editor_dirty_mk();
        elog("wpmenu: 新建蹲守点模式 -> %s（always=%d）", want ? "常驻" : "普通", want);
      }
      toast_ok("新建蹲守点：%s（%s）", want ? "常驻" : "普通",
               want ? "有敌人也不因遇敌结束蹲守" : "有敌人目标时结束蹲守");
      menu_refresh();
      return 1;
    }
  }

  if (g_wpMenuSub == PG_CROUCHDIR && (vk == VK_LEFT || vk == VK_RIGHT)) {
    float step = (GetAsyncKeyState(VK_SHIFT) & 0x8000) ? 1.0f : 15.0f;
    dir_rotate(vk == VK_RIGHT ? step : -step);
    menu_refresh();
    return 1;
  }
  if (g_wpMenuSub == PG_GUARD && menu_sel() == 1 && (vk == VK_LEFT || vk == VK_RIGHT)) {
    if (vk == VK_LEFT) g_nanoSafety = (g_nanoSafety > 0) ? g_nanoSafety - 1 : 0;
    else g_nanoSafety = (g_nanoSafety < 3) ? g_nanoSafety + 1 : 3;
    editor_dirty_mk();
    elog("wpmenu: 守卫点安全等级 -> %d", g_nanoSafety);
    menu_refresh();
    return 1;
  }
  if (g_wpMenuSub == PG_NAV && (vk == VK_LEFT || vk == VK_RIGHT)) {
    int i = menu_sel();
    if (i == 0) {
      if (GetAsyncKeyState(VK_CONTROL) & 0x8000) nmrect_cell_step(vk == VK_RIGHT);
      else nmrect_rotate(vk == VK_RIGHT ? 1 : -1);
      menu_refresh();
      return 1;
    }
  }
  if (g_wpMenuSub == PG_CLIMB && (vk == VK_LEFT || vk == VK_RIGHT)) {
    float d = (vk == VK_RIGHT) ? 1.0f : -1.0f;
    if (GetAsyncKeyState(VK_CONTROL) & 0x8000) climb_adjust(2, d * 0.1f);
    else if (GetAsyncKeyState(VK_SHIFT) & 0x8000) climb_adjust(1, d * 0.5f);
    else climb_adjust(0, d * 0.1f);
    menu_refresh();
    return 1;
  }

  if (vk == VK_NUMPAD8 || vk == VK_UP) { menu_move(-1); return 1; }
  if (vk == VK_NUMPAD2 || vk == VK_DOWN) { menu_move(1); return 1; }
  if (vk == VK_NUMPAD5 || vk == VK_CLEAR || vk == VK_RETURN) { menu_confirm(); return 1; }
  if (vk == VK_ESCAPE) { menu_back(); return 1; }
  if (vk == VK_NUMPAD0) { menu_back(); return 1; }

  if (vk >= '0' && vk <= '9') {
    if (vk == '0') { menu_back(); return 1; }
    {
      int i = (int)(vk - '1');
      if (i < menu_count()) {
        menu_select(i);
        menu_refresh();
      }
    }
    return 1;
  }

  if (vk == 'W' || vk == 'A' || vk == 'S' || vk == 'D' ||
      vk == VK_SPACE || vk == VK_SHIFT || vk == VK_CONTROL) return 0;
  return 1;
}

void editor_on_key_plain(unsigned vk) { (void)editor_menu_key(vk, 0); }

int editor_on_mouse(int btn, int cx, int cy) {
  if (ucf_user_mode()) return 0;
  if (g_wpMenuOpen) {
    if (nmrect_mouse(btn)) return 1;
    if (btn == 1) {
      float dy = -1.0f;
      int line = menu_line_at_click(cx, cy, &dy);
      if (line >= 2) {
        int row = line - 2;
        int n = menu_count();
        if (row >= 0 && row < n) {
          int wasArm = g_wpArm, prev = menu_sel();
          const WMI* it = &PAGES[g_wpMenuSub].items[row];
          /* 连续放置中点到另一项蹲守笔刷：只切球色/笔刷，不把这次点击当成放点 */
          int switch_only = (wasArm && row != prev && g_wpMenuSub == PG_MARKS && it->op == OP_MARK);
          elog("wpmenu: click line=%d dy=%.1f -> row=%d %s%s", line, dy, row, it->label,
               switch_only ? "（切笔刷）" : "");
          menu_select(row);
          if (!switch_only) menu_confirm();
          menu_refresh();
          return 1;
        }
      }
      if (line >= 0) elog("wpmenu: click at (%d,%d) line=%d dy=%.1f（不在条目行）", cx, cy, line, dy);
      menu_confirm();
    }
    else if (btn == 2) menu_back();
    return 1;
  }
  if (pathtest_click(btn)) return 1;
  if (botroute_click(btn)) return 1;
  return 0;
}

void editor_menu_wheel(int delta) {
  if (ucf_user_mode()) return;
  if (!g_wpMenuOpen) return;
  menu_move(delta > 0 ? -1 : 1);
}

int editor_menu_is_open(void) { return ucf_user_mode() ? 0 : g_wpMenuOpen; }

void menu_tick(void) {
  static int tick;
  tick++;
  nmrect_tick();
  if (!(GetAsyncKeyState('T') & 0x8000)) { g_wpHoldAt = 0; g_wpHoldFired = 0; }
  if (g_wpMenuOn && g_wpHoldAt && !g_wpHoldFired) {
    if (GetTickCount() - g_wpHoldAt >= 450) {
      g_wpHoldFired = 1;
      menu_toggle();
    }
  }
  if (g_wpMenuOpen && (tick % 3) == 0) {
    /* 梯子页：先让 g_climbSel 跟着准星走，再刷菜单（右列尺寸 / 金色高亮才对得上） */
    if (g_wpMenuSub == PG_CLIMB) climb_hover_tick();
    menu_refresh();
  }
}
