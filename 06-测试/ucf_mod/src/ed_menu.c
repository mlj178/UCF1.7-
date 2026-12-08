/* ed_menu.c - F2 路点菜单、笔刷、朝向工具、菜单键位
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"
#define MENU_HI_ON  "<color=#FFD24A>"
#define MENU_HI_OFF "</color>"

/* ---- 本文件独占的状态（ed_menu.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
/* 路点菜单里显示「上一手到底做了什么」。撤销/重做没有可见变化时，
 * 用户至少能在菜单上看到原因（以前只有控制台日志里有一行）。 */
static char g_wpHint[192];

static int g_wpMenuSel;

/* 删除页当前选中的类型：-1 还没选，MT_* = 只删这个类型，
 * MT_ANY_POINT = 任意点位（不含守卫区）。2026-11-25 用户要求按类型分开选，
 * 别靠"最近"盲删；2026-11-25 再拆成「删除点位 / 删除区域」两页。 */
static int g_delType = -1;

static DWORD g_wpHoldAt;          /* 长按 T 的按下时刻（2026-12-08 由 F 换成 T） */

static int g_wpHoldFired;


/* main-thread tick: keeps the labels glued to their world positions */
/* ======================= 路点菜单（SyPB 式） =======================
 * F2 开关；长按 T 0.45 s 也可（2026-12-08 用户要求由 F 换成 T）。
 * 菜单只做「选操作 → 调已有的 naved / make_* 函数」，不改游戏行为层。
 */
/* 2026-11-20：删掉原第 2 项「设置笔刷 / 标记」——它和「添加点位」走的是
 * 同一条「选类型 → 左键放置」路径，纯重复。类型统一在「添加点位」子菜单选。
 * 2026-11-25：守卫点 / 守卫区 从「添加点位」移回「守卫区工具」——
 * 同一件事只留一个入口，不再两处都能新建。 */
/* 2026-11-27：主菜单加第 9 项「朝向工具」（蹲守点 / 守卫点的朝向）。
 * 放在「显示图层」前面 = 数字键 9 给朝向工具，「显示图层」挪到第 10 项（8/2 移过去），
 * 1-8 的数字键完全不变，不会打乱已经用熟的手感。 */
static const char* WP_MENU[13] = {
  "添加点位", "建立路径", "守卫区工具", "删除点图连线 / 路点",
  "删除点位（按类型选）", "删除区域（守卫区）", "落地 / 贴地", "撤销 / 恢复 / 保存",
  "朝向工具（蹲守点）", "显示图层", "删除可走面（区域）", "移动点位（点图节点）",
  "关闭菜单（Esc 逐级返回）"
};

static const char* WP_TYPES[WP_TYPE_N] = {
  "普通路点（可走的 PointNode）",
  "跳跃点（Bot_JumpLink）",
  "蹲守点（Bot_CrouchPos）",
  "出生点 BL（幽灵 / 潜伏者）",
  "出生点 GR（保卫者 / 人类）",
  "出生点 中立（个人竞技全员 / 缺 BL、GR 时兜底）",
  "红色升级箱（幽灵方 · 62 s 掉）",
  "蓝色升级箱（人类方 · 91 s 掉）"
};

/* 子菜单序号 → 实际笔刷编号（3=守卫点、4=守卫区、5=标签区 不在这里） */
static const int WP_TYPE_BRUSH[WP_TYPE_N] = { 0, 1, 2, 6, 7, 8, 9, 10 };

static const char* WP_PATHS[4] = { "双向", "单向 A -> B", "单向 B -> A",
                                  "接面网（1 选路点，2 选面网）" };

static const char* WP_AREAS[7] = {
  "新建守卫区（Bot_NanoGuardArea）", "加守卫点（Bot_NanoGuardPos）",
  "加入口（站定后朝这看）", "加逃跑点（被压时跑这）",
  "删除入口（准星对准 · 可撤销）", "删除逃跑点（准星对准 · 可撤销）",
  "整体移动守卫区（连带守卫点/入口/逃跑点）"
};

/* 删除可走面（sub 12）：1-3 选半径，5 在准星处删一块，4 清空本图删除区 */
static const char* WP_NAVCUT[5] = {
  "半径 1.0 m", "半径 2.0 m", "半径 4.0 m",
  "删除准星处一块（按当前半径）", "清空本图所有删除区"
};
static const float WP_NAVCUT_R[3] = { 1.0f, 2.0f, 4.0f };
static float g_navCutR = 2.0f;

/* 加守卫点子页（sub 10）：1-4 直接切安全等级，5 放一个；Esc 回守卫区工具。 */
static const char* WP_GADD[5] = {
  "安全等级 0", "安全等级 1", "安全等级 2", "安全等级 3",
  "放一个守卫点"
};

/* 2026-11-25：保存改成唯一入口 Ctrl+S；菜单文字直接写出来，别再藏「保存到文件」。
 * 2026-11-26 用户要求：第 2 项「重做一步」改名「恢复」并带一句解释（撤销的反操作）；
 * 「重读并套用」整项删除 —— 想重读走控制台的「重新应用 / 载入到游戏」。 */
static const char* WP_EDIT[3] = { "撤销一步", "恢复（撤销的反操作）", "保存（Ctrl+S）" };

static const char* WP_LAYERS[3] = { "路点/连线", "可走面", "路点总开关" };

static const char* WP_DIR[WP_DIR_N] = {
  "设为相机朝向（你看着哪，它就朝哪）",
  "顺时针 +15°（→ 连续转，Shift 精调 1°）",
  "逆时针 -15°（← 连续转，Shift 精调 1°）",
  "清空方向（回到未知：画虚线，人机朝向不确定）",
  "显示样式：射线 / 扇形 / 关"
};

static const char* WP_DEL[2] = { "删除点图连线（A-B）", "删除路点（A* 节点）" };

static const char* WP_DELPT[WP_DELPT_N] = {
  "蹲守点（Bot_CrouchPos）",
  "守卫点（Bot_NanoGuardPos）",
  "跳跃点 / 跳链（Bot_JumpLink）",
  "标签 / 范围（tag，只删标记）",
  "出生点 BL（幽灵 / 潜伏者）",
  "出生点 GR（保卫者 / 人类）",
  "出生点 中立（个人竞技全员）",
  "红色升级箱点位",
  "蓝色升级箱点位",
  "任意点位（准星最近 · 老行为）"
};

static const int WP_DELPT_TYPE[WP_DELPT_N] = {
  MT_CROUCH, MT_NANOPOS, MT_JUMP, MT_TAG, MT_SPAWN_BL, MT_SPAWN_GR, MT_SPAWN_NT,
  MT_REDBOX, MT_BLUEBOX, MT_ANY_POINT
};

/* 删除区域页：目前只有守卫区（旧的 Bot_GuardArea 是死数据，不单列）。 */
static const char* WP_DELAREA[1] = { "守卫区（连带它下面的守卫点）" };

/* ---- 本文件内部用的前置声明 ---- */
static int wp_type_index(int brush);
static int wp_type_brush(int idx);
static const char* wp_brush_label(int brush);
static void menu_sub_title(char* out, int cap);
static int menu_sub_count(void);
static const char* menu_sub_label(int i);
static void menu_toggle(void);
static void menu_back(void);
static void menu_move(int delta);
static const char* brush_name(int b);
static int dir_apply(float yaw, const char* why);
static int dir_rotate(float delta);
static int guard_add_place(void);
static void menu_confirm(void);
static int menu_sys_key(unsigned vk);

void wp_hint(const char* fmt, ...) {
  va_list ap;
  va_start(ap, fmt);
  vsnprintf(g_wpHint, sizeof g_wpHint, fmt, ap);
  va_end(ap);
}

static int wp_type_index(int brush) {
  int i;
  for (i = 0; i < WP_TYPE_N; i++) if (WP_TYPE_BRUSH[i] == brush) return i;
  return 0;
}
static int wp_type_brush(int idx) {
  return (idx >= 0 && idx < WP_TYPE_N) ? WP_TYPE_BRUSH[idx] : 0;
}
/* 提示文字用：按笔刷编号取名字（含菜单里不提供的守卫点/守卫区） */
static const char* wp_brush_label(int brush) {
  switch (brush) {
    case 1: return WP_TYPES[1];
    case 2: return WP_TYPES[2];
    case 3: return "守卫点（Bot_NanoGuardPos）";
    case 4: return "守卫区（Bot_NanoGuardArea）";
    case 5: return "标签区";
    case 6: return "出生点 BL（幽灵 / 潜伏者）";
    case 7: return "出生点 GR（保卫者 / 人类）";
    case 8: return "出生点 中立（个人竞技全员）";
    case 9: return "红色升级箱（幽灵方 · 62 s 掉）";
    case 10: return "蓝色升级箱（人类方 · 91 s 掉）";
    default: return WP_TYPES[0];
  }
}

/* ---- 入口 / 逃跑点归哪个守卫区（2026-12-03 修）----------------------------
 * 旧规则：先看准星落点在不在某个区的 3 m 框里，不在就退回 g_curArea。
 * 但 g_curArea 是「最后新建 / 最后加过守卫点的区」，而入口点本来就常对着门窗外，
 * 落点大概率在区外 —— 结果就是站进 A 区、准星看着门外按 5，点被静默加到最后一个区。
 * 新规则：归属只看「你站在哪个区里」；站不进去时退一步看准星落点；
 * 两者都不在区里就拒绝，不猜。准星始终只决定入口/逃跑点的坐标（可以落在区外）。
 * src：1 = 按站位，2 = 按准星落点，0 = 没找到。 */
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

static void menu_sub_title(char* out, int cap) {
  const char* s = "路点菜单";
  /* 2026-11-20 用户需求：选定类型后停在「连续编辑」页，不要回主菜单。
   * 标题直接写清楚现在是哪种模式；Esc 才一级一级往回退。 */
  if (g_wpMenuSub == 1) s = g_wpArm ? "添加点位：连续放置中" : "添加点位：选类型";
  else if (g_wpMenuSub == 2) s = g_wpLinkStep ? "建立路径：连续连线中" : "建立路径：选方向 / 接面网";
  else if (g_wpMenuSub == 3) s = "守卫区工具（虚线框 = 预置落点）";
  else if (g_wpMenuSub == 10) {
    snprintf(out, (size_t)cap, "加守卫点：安全等级 %d（1-4 切，5 放）", g_nanoSafety);
    return;
  }
  else if (g_wpMenuSub == 4) s = "撤销 / 恢复 / 保存";
  else if (g_wpMenuSub == 5) s = "显示图层";
  else if (g_wpMenuSub == 6) s = "删除：选类型（可连续删）";
  else if (g_wpMenuSub == 7) {
    if (g_delType < 0) s = "删除点位：先选类型（1-9，第 10 项用上下键）";
    else if (g_delType == MT_ANY_POINT) s = "删除点位：任意点位（准星最近）";
    else {
      snprintf(out, (size_t)cap, "删除点位：%s（5/Delete 删）", mt_name(g_delType));
      return;
    }
  }

  else if (g_wpMenuSub == 8) s = "删除区域：守卫区（5/Delete 删）";
  else if (g_wpMenuSub == 9) s = "朝向工具（准星对着你放的蹲守点）";
  else if (g_wpMenuSub == 11) s = nav_move_active()
      ? "移动点位：8/2/4/6 平移，7/9 升降，5 结束"
      : "移动点位：准星对着点按 5 选中（普通 / 跳跃端点一起动）";
  else if (g_wpMenuSub == 12) {
    snprintf(out, (size_t)cap, "删除可走面：当前半径 %.1f m（1-3 选，4 删一块，5 清空）", g_navCutR);
    return;
  }
  snprintf(out, (size_t)cap, "%s", s);
}

static int menu_sub_count(void) {
  if (g_wpMenuSub == 1) return WP_TYPE_N;
  if (g_wpMenuSub == 2) return 4;
  if (g_wpMenuSub == 3) return 7;
  if (g_wpMenuSub == 10) return 5;
  if (g_wpMenuSub == 4) return 3;
  if (g_wpMenuSub == 5) return 3;
  if (g_wpMenuSub == 6) return 2;
  if (g_wpMenuSub == 7) return WP_DELPT_N;
  if (g_wpMenuSub == 8) return 1;
  if (g_wpMenuSub == 9) return WP_DIR_N;
  if (g_wpMenuSub == 11) return 1;
  if (g_wpMenuSub == 12) return 5;
  return WP_MENU_N;
}

static const char* menu_sub_label(int i) {
  if (g_wpMenuSub == 1) return (i >= 0 && i < WP_TYPE_N) ? WP_TYPES[i] : "";
  if (g_wpMenuSub == 2) return (i >= 0 && i < 4) ? WP_PATHS[i] : "";
  if (g_wpMenuSub == 3) {
    static char ent[96], esc[96];
    if (i == 2 || i == 3) {
      char L[8] = "?";
      int src = 0, ai;
      ai = area_owner_for_entry(g_ghostPvOk ? &g_ghostPv : 0, &src);
      if (ai >= 0) area_letter(ai, L, sizeof L);
      snprintf(i == 2 ? ent : esc, sizeof ent, "%s%s%s",
               i == 2 ? "加入口（站定后朝这看）" : "加逃跑点（被压时跑这）",
               ai >= 0 ? " → 归属 " : " → 归属未定",
               ai >= 0 ? L : "");
      return i == 2 ? ent : esc;
    }
    return (i >= 0 && i < 7) ? WP_AREAS[i] : "";
  }
  if (g_wpMenuSub == 10) {
    static char gadd[64];
    if (i >= 0 && i < 4) return WP_GADD[i];
    if (i == 4) {
      snprintf(gadd, sizeof gadd, "放一个守卫点（安全等级 %d）", g_nanoSafety);
      return gadd;
    }
    return "";
  }
  if (g_wpMenuSub == 4) return (i >= 0 && i < 3) ? WP_EDIT[i] : "";
  if (g_wpMenuSub == 5) return (i >= 0 && i < 3) ? WP_LAYERS[i] : "";
  if (g_wpMenuSub == 6) return (i >= 0 && i < 2) ? WP_DEL[i] : "";
  if (g_wpMenuSub == 7) return (i >= 0 && i < WP_DELPT_N) ? WP_DELPT[i] : "";
  if (g_wpMenuSub == 8) return (i >= 0 && i < 1) ? WP_DELAREA[i] : "";
  if (g_wpMenuSub == 9) {
    /* 第 5 项动态写当前样式，省得再进一页 */
    static char sty[64];
    if (i < 0 || i >= WP_DIR_N) return "";
    if (i != 4) return WP_DIR[i];
    snprintf(sty, sizeof sty, "%s（当前：%s）", WP_DIR[4],
             g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
    return sty;
  }
  if (g_wpMenuSub == 11)
    return nav_move_active() ? "已在移动中：8/2/4/6 平移，7/9 升降，5 结束"
                             : "选中准星下的点（5）；普通路点 / 跳跃端点一起动";
  if (g_wpMenuSub == 12) {
    static char buf[80];
    if (i < 0 || i >= 5) return "";
    if (i < 3) {
      snprintf(buf, sizeof buf, "%s%s", WP_NAVCUT[i],
               (g_navCutR == WP_NAVCUT_R[i]) ? "（当前）" : "");
      return buf;
    }
    return WP_NAVCUT[i];
  }
  return "";
}

void menu_refresh(void) {
  char s[2048];
  char title[64];
  int i, n, off = 0;
  if (g_menu && !uobj_live(g_menu)) overlay_reset();
  /* 2026-11-20 现场反馈「编辑一次菜单就没了」：换图 / overlay_reset 之后 g_menu 会被
   * 置 0，而 g_wpMenuOpen 还是 1。以前这里直接 return，菜单就凭空消失：按 F2 的第一下
   * 只是把 open 清掉（看着像关了），第二下才重新出现。现在缺对象就地重建，别让菜单
   * 自己"退出"。 */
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
  if (!g_wpMenuOn || !g_wpMenuOpen) {
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menu, x_string_new(""), 0);
    return;
  }
  menu_sub_title(title, sizeof title);
  /* 2026-11-25：菜单第一行常驻保存状态 —— 用户要求「必须手动保存」，
   * 不能等退房间才发现没存。 */
  off += snprintf(s + off, sizeof s - (size_t)off,
                  "%s   [F2/长按T 关]   %s\n", title,
                  editor_unsaved() ? "● 未保存 · Ctrl+S 保存" : "已保存 · Ctrl+S 保存");
  if (g_wpMenuSub == 0) {
    for (i = 0; i < WP_MENU_N && off < (int)sizeof s - 80; i++) {
      /* 主菜单最后一项是「关闭菜单」：显示成 0（数字键 0 也走这一项）。
       * 2026-11-26 用户要求：选中项整行变黄，别只靠行首那个 "> " 认。 */
      int key = (i == WP_MENU_N - 1) ? 0 : i + 1;
      int on = (i == g_wpMenuSel);
      off += snprintf(s + off, sizeof s - (size_t)off, "%s%s%d  %s%s\n",
                      on ? MENU_HI_ON : "", on ? "> " : "  ", key, WP_MENU[i],
                      on ? MENU_HI_OFF : "");
    }
  } else {
    n = menu_sub_count();
    for (i = 0; i < n && off < (int)sizeof s - 80; i++) {
      int on = (i == g_wpMenuSubSel);
      off += snprintf(s + off, sizeof s - (size_t)off, "%s%s%d  %s%s\n",
                      on ? MENU_HI_ON : "", on ? "> " : "  ", i + 1, menu_sub_label(i),
                      on ? MENU_HI_OFF : "");
    }
    /* 这几页的数字键只是选中，得写出来，不然用户会以为按了没反应 */
    if ((g_wpMenuSub == 4 || g_wpMenuSub == 6) && off < (int)sizeof s - 160)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "1-%d / 8/2 只切换选中 · 5 / 左键 / 回车 才执行\n", n);
  }
  /* 主菜单停在「6 落地 / 贴地」时提示一句：按 6 只是选中，按 5 才贴 */
  if (g_wpMenuSub == 0 && g_wpMenuSel == 6 && off < (int)sizeof s - 160)
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n落地 / 贴地：按 6 只是选中，按 5 / 左键 才执行（改点图 Y，可撤销一步）\n");
  if (g_wpMenuSub == 4 && off < (int)sizeof s - 400) {
    char desc[160];
    if (ed_top_mke() > ed_top_nav()) mke_desc(&g_mke[g_mkeN - 1], desc, sizeof desc);
    else nav_ed_desc(g_nedN > 0 ? &g_ned[g_nedN - 1] : 0, desc, sizeof desc);
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n撤销栈：点图 %d 条 · 标记 %d 个（可恢复 点图 %d / 标记 %d）\n"
                    "最近一步：%s\n"
                    "撤销：反做最近一步（点 / 线 / 跳链 / 标记，同一次动作一起撤）\n"
                    "恢复：把刚撤销的那一步原样放回来；做过新的编辑后就不能恢复了\n"
                    "Ctrl+S 保存全部（点图 + 标记 / 出生点）；不保存就退房间 = 改动丢弃\n",
                    g_nedN, g_mkeN, g_redoN, g_mkeRedoN, desc);
  }
  if (g_wpMenuSub == 7) {
    char bls[12], grs[12], nts[12];
    int bl = spawn_count(0), gr = spawn_count(1), nt = spawn_count(2);
    if (bl < 0) strcpy(bls, "?"); else snprintf(bls, sizeof bls, "%d", bl);
    if (gr < 0) strcpy(grs, "?"); else snprintf(grs, sizeof grs, "%d", gr);
    if (nt < 0) strcpy(nts, "?"); else snprintf(nts, sizeof nts, "%d", nt);
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n图里现有：蹲守 %d · 守卫点 %d · 跳链 %d · 标签 %d · 红箱 %d · 蓝箱 %d · 出生点 BL %s / GR %s / 中立 %s\n",
                    mt_count(MT_CROUCH), mt_count(MT_NANOPOS), mt_count(MT_JUMP),
                    mt_count(MT_TAG), mt_count(MT_REDBOX), mt_count(MT_BLUEBOX), bls, grs, nts);
    if (off < (int)sizeof s - 300)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "1-9 选类型（第 10 项用上下键）· 准星对准对象按 小键盘5 / Enter / Delete 删除（可连续）· 0 返回\n"
                      "出生点按坐标匹配原生数组，至少保留 1 个；加/删只改内存，Ctrl+S 才写文件\n");
  }
  if (g_wpMenuSub == 8) {
    char lst[200];
    area_letter_list(lst, sizeof lst);
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n图里现有：守卫区 %d（%s）\n", mt_count(MT_AREA), lst);
    if (off < (int)sizeof s - 160)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "准星对准守卫区按 5/Delete 删除（连同它下面的守卫点）· 0 返回\n");
  }
  if (g_wpMenuSub == 2 && off < (int)sizeof s - 120) {
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n类型：点图连线（PointNode.connections）\n");
  }
  if (g_wpArm) {
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n[%s] 小键盘5 / 左键 放置 · 可以一直放\n", wp_brush_label(g_wpBrush));
    if (g_wpBrush == 1 && off < (int)sizeof s - 96) {
      if (g_nedHasA) {
        P pg = navfix_point_graph();
        int ai = pg ? nav_find(pg, &g_nedA, 0.6f) : -1;
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "起点 A #%d (%.1f %.1f %.1f)：对准落点再按 5（落点没路点会自动补一个 + 补 A->B 连线）\n",
                        ai, g_nedA.x, g_nedA.y, g_nedA.z);
      }
      else
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "两次点击：第 1 次对准起跳处（要在路点上），第 2 次对准落点\n");
    }
    if (off < (int)sizeof s - 96)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "换类型：1-5 直选或 8/2 · 结束放置：0 / Esc（菜单不会关）\n");
  } else if (g_wpLinkStep == 1) {
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n对准起点（准星框变绿 = 就是它），小键盘5 选 A\n"
                    "连完一条 A 会自动前进到落点，接着连下一个\n");
    if (off < (int)sizeof s - 96)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "换方向：1-3 直选或 8/2 · 结束连线：0 / Esc（菜单不会关）\n");
  } else if (g_wpLinkStep == 2) {
    P pg = navfix_point_graph();
    int ai = pg ? nav_find(pg, &g_nedA, 0.6f) : -1;
    const char* mode = g_wpPath == 1 ? "单向 A->B" : (g_wpPath == 2 ? "单向 B->A" : "双向");
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n起点 A #%d (%.1f %.1f %.1f)\n", ai, g_nedA.x, g_nedA.y, g_nedA.z);
    if (g_ghostPvOk && off < (int)sizeof s - 160) {
      float dm = sqrtf(nav_d2(&g_nedA, &g_ghostPv));
      if (g_ghostPvIdx >= 0)
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "终点 B #%d (%.1f %.1f %.1f)  %.1f m  %s\n",
                        g_ghostPvIdx, g_ghostPv.x, g_ghostPv.y, g_ghostPv.z, dm, mode);
      else
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "终点 B 新点 (%.1f %.1f %.1f)  %.1f m  %s\n",
                        g_ghostPv.x, g_ghostPv.y, g_ghostPv.z, dm, mode);
    } else if (off < (int)sizeof s - 96) {
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "终点 B：准星压在路点方块上（绿 = 起点，红 = 终点；没压中就画灰）\n");
    }
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "按 5 连边 · 连完 A 前进到落点 · 0 / Esc 结束连线\n");
  } else if (g_wpMenuSub != 3 && g_wpMenuSub != 7 && g_wpMenuSub != 8) {
    off += snprintf(s + off, sizeof s - (size_t)off, "\n当前笔刷: %s  A: %s\n",
                    wp_brush_label(g_wpBrush), g_nedHasA ? "已选" : "未选");
  }
  /* 守卫区工具：写清「选中的这一项按下去会建什么、建在哪」（2026-11-26）。
   * 以前这一页只有四项名字，光看菜单根本不知道准星会落在哪，也没有任何预览。 */
  if (g_wpMenuSub == 3 && off < (int)sizeof s - 460) {
    /* 待移动的区可能已经被删（Delete / 删区域）：刷新时先校验一次 aid */
    if (g_areaMoveAid >= 0 && area_marker_of_aid(g_areaMoveAid) < 0) g_areaMoveAid = -1;
    if (g_wpMenuSubSel == 0) {
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "\n虚线框 = 预置落点：守卫区 3.0 m 见方（BoxCollider 中心在准星落点）\n"
                      "按 5 / 左键 才真正创建；蓝色框 = 守卫区\n"
                      "建好后场上立刻出现金色线框；挂上第一个守卫点才变绿框（激活，人机才认）\n");
    } else if (g_wpMenuSubSel == 1) {
      /* 2026-11-26 起「加守卫点」按落点归区（area_at），不再认「当前区」：
       * 站远处加点会挂到别的区上，用户看到的就是「加了点也没变绿」。 */
      int ai = g_ghostPvOk ? area_at(&g_ghostPv) : -1;
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "\n虚线框 = 预置落点：守卫点（Bot_NanoGuardPos，标记 0.32，绿色框）\n"
                      "挂了点，这个点所在的守卫区就被激活：金色线框 → 绿框\n");
      if (ai >= 0) {
        char L[8];
        area_letter(ai, L, sizeof L);
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "准星在守卫区 %s（aid=%d）里：按 5 进入加守卫点子页（先选安全等级）\n",
                        L, g_mk[ai].aid);
      } else
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "准星不在任何守卫区里：按 5 不会建点（守卫点只挂在区里）—— 先按 1 建区，再回来加点\n");
    } else if (g_wpMenuSubSel == 2 || g_wpMenuSubSel == 3) {
      /* 归属按「你站在哪个区」算（见 area_owner_for_entry 的注释）。
       * 这里只显示，不改 g_curArea；真正按 5 时才同步当前区。 */
      int src = 0;
      int ai = area_owner_for_entry(g_ghostPvOk ? &g_ghostPv : 0, &src);
      if (ai >= 0) {
        char L[8] = "?";
        P ac = g_mk[ai].comp;
        int ne = ac ? vec3_arr_count(*(P*)((char*)ac + 0x0C)) : 0;
        int nx = ac ? vec3_arr_count(*(P*)((char*)ac + 0x1C)) : 0;
        area_letter(ai, L, sizeof L);
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n归属区 %s（aid=%d，%s）：守卫点 %d · 入口 %d · 逃跑点 %d\n"
                        "按 5 加到 %s；坐标 = 准星落点，可以落在区外（入口本来就常对着门外）\n"
                        "归属只看你站在哪个区里；站不进去时看准星落在哪个区的 3 m 框里\n"
                        "入口只影响站定后的张望方向，不决定从哪进区\n"
                        "逃跑点在“被压且没有更安全守卫点”时随机取一个跑过去\n",
                        L, g_mk[ai].aid, src == 1 ? "按你的站位" : "按准星落点",
                        area_guard_count(ai), ne, nx, L);
      } else {
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n归属区未定：先站进目标守卫区，或把准星对到区的 3 m 框里\n"
                        "按 5 不会加点（旧版会静默加到最后一个建成的区，已改掉）\n");
      }
    } else if (g_wpMenuSubSel == 4 || g_wpMenuSubSel == 5) {
      /* 2026-11-28：删除入口 / 逃跑点（严格准星 0.6 m，见 delete_marker_strict） */
      int want = (g_wpMenuSubSel == 4) ? MT_ENTRY : MT_ESCAPE;
      int cnt = mt_count(want);
      int ai = g_curArea;
      if (ai < 0 || ai >= g_n || g_mk[ai].type != MT_AREA)
        ai = g_ghostPvOk ? area_at(&g_ghostPv) : -1;
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "\n%s：图里现有 %d 个（%s）\n"
                      "准星对准要删的那个，0.6 m 内按 5 / Delete 删除；对不准会拒绝\n"
                      "只从 area.%s 摘掉这一个，不连带守卫点 / 区；删完可撤销一步\n",
                      (want == MT_ENTRY) ? "删除入口" : "删除逃跑点", cnt,
                      (want == MT_ENTRY) ? "黄球" : "白球",
                      (want == MT_ENTRY) ? "entrancePos" : "escapePos");
      if (ai >= 0 && ai < g_n && g_mk[ai].type == MT_AREA) {
        char L[8] = "?";
        P ac = g_mk[ai].comp;
        area_letter(ai, L, sizeof L);
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "当前区 %s（aid=%d）：入口 %d 个 · 逃跑点 %d 个\n",
                        L, g_mk[ai].aid,
                        ac ? vec3_arr_count(*(P*)((char*)ac + 0x0C)) : 0,
                        ac ? vec3_arr_count(*(P*)((char*)ac + 0x1C)) : 0);
      }
    } else if (g_wpMenuSubSel == 6) {
      /* 2026-11-28：整体移动守卫区（两步确认；连带守卫点 / 入口 / 逃跑点） */
      int ai = (g_areaMoveAid >= 0) ? area_marker_of_aid(g_areaMoveAid) : -1;
      if (ai >= 0 && ai < g_n) {
        char L[8] = "?";
        int ne, nx;
        P ac = g_mk[ai].comp;
        area_letter(ai, L, sizeof L);
        ne = ac ? vec3_arr_count(*(P*)((char*)ac + 0x0C)) : 0;
        nx = ac ? vec3_arr_count(*(P*)((char*)ac + 0x1C)) : 0;
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n已选守卫区 %s（aid=%d）：守卫点 %d · 入口 %d · 逃跑点 %d\n"
                        "准星处的蓝框 = 新区中心；再按 5 确认整体移动（0 / Esc 取消）\n",
                        L, g_mk[ai].aid, area_guard_count(ai), ne, nx);
        if (g_ghostPvOk)
          off += snprintf(s + off, sizeof s - (size_t)off,
                          "位移 Δ=(%.1f %.1f %.1f) m（入口 / 逃跑点数组一起挪）\n",
                          g_ghostPv.x - g_mk[ai].p.x,
                          (g_ghostPv.y - 0.02f) - g_mk[ai].p.y,
                          g_ghostPv.z - g_mk[ai].p.z);
      } else {
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n整体移动守卫区：准星照着区的 3 m 框按 5 选中（第 1 次 5）\n"
                        "然后走到新位置、准星瞄地面，再按 5 确认（第 2 次 5）；0 / Esc 取消\n"
                        "守卫点 / 入口 / 逃跑点会和区一起平移，相对布局、safety 不变；一步可撤销\n");
      }
    }
    if (off < (int)sizeof s - 300) {
      char lst[200];
      area_letter_list(lst, sizeof lst);
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "场上守卫区：%s（编号后 = 区内守卫点数，场上的 A/B/C 标签同号）\n",
                      lst);
    }
    if (off < (int)sizeof s - 120)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "1-7 / 8/2 只切换选中 · 5 / 左键 / 回车 才真正执行\n");
    if (g_wpMenuSubSel <= 1 && !g_ghostPvOk && off < (int)sizeof s - 200)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "准星没打到地面（朝天 / 太远）：虚线框不显示\n");
    if (g_wpMenuSubSel == 6 && !g_ghostPvOk && off < (int)sizeof s - 200)
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "准星没打到地面（朝天 / 太远）：虚线框不显示，按 5 也会拒绝移动\n");
  }
  if (g_wpMenuSub == 10 && off < (int)sizeof s - 420) {
    int ai = g_ghostPvOk ? area_at(&g_ghostPv) : -1;
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "\n当前安全等级：%d（0~3，越大越靠里/越安全）\n"
                    "按 1-4 直接切换（不用 Esc）；按 5 / 回车放一个守卫点\n"
                    "放完还留在这页，可连续放；Esc 回守卫区工具\n"
                    "想让人机被压往里退：外层 1 / 中层 2 / 里层 3\n",
                    g_nanoSafety);
    if (ai >= 0) {
      char L[8];
      area_letter(ai, L, sizeof L);
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "准星在守卫区 %s（aid=%d）里：按 5 就挂进这个区\n",
                      L, g_mk[ai].aid);
    } else
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "准星不在任何守卫区里：按 5 不会建点（先按 1 建区）\n");
  }
  /* 准星处那个虚线框的坐标（ghost_tick 每帧更新，文字 ~5 Hz 刷新）：
   * 位置不合法（附近没路点 / 离起点太近）时框变灰，这里也直说。 */
  {
    /* wp_guard_preview() 现算一遍：8/2 挪到「入口 / 逃跑点」时，上一帧的
     * g_ghostPrev 还是 1，别让文字里多留一行过期坐标。 */
    int prev = (g_ghostPrev && wp_guard_preview());
    if ((g_wpArm || g_wpLinkStep || prev) && g_ghostPvOk && off < (int)sizeof s - 128)
      off += snprintf(s + off, sizeof s - (size_t)off, "预置 (%.1f %.1f %.1f)%s%s\n",
                      g_ghostPv.x, g_ghostPv.y, g_ghostPv.z,
                      g_ghostValid ? "" : "  × 这里按下去会被拒绝",
                      prev ? (g_areaMoveAid >= 0 ? "  仅预览 · 按 5 确认移动"
                            : ((g_wpMenuSub == 3 && g_wpMenuSubSel == 6)
                                   ? "  仅预览 · 按 5 选中这个区" : "  仅预览 · 按 5 创建")) : "");
  }
  /* 朝向工具页（2026-11-27）：把「准星现在对着谁、它朝哪」写在菜单里，
   * 不然按 5 之前完全不知道会改哪个点。 */
  if (g_wpMenuSub == 9 && off < (int)sizeof s - 700) {
    if (g_dirSrc == 1 && g_dirIdx >= 0 && g_dirIdx < g_n) {
      const MK* m = &g_mk[g_dirIdx];
      const char* nm2 = (m->type == MT_CROUCH) ? "蹲守点" : "守卫点";
      if (m->yaw > YAW_NONE + 1.0f)
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n准星：%s #%d  朝向 %s %.0f°\n", nm2, g_dirIdx, yaw_zh(m->yaw), m->yaw);
      else
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n准星：%s #%d  朝向未知（还没设）\n", nm2, g_dirIdx);
    } else if (g_dirSrc == 2 && g_dirIdx >= 0) {
      int nn = g_vf[g_dirIdx].nyaw;
      if (nn > 0)
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n准星：原生%s  朝向 %s %.0f°%s（原生点不能改）\n",
                        g_vf[g_dirIdx].kind == K_CROUCH ? "蹲守点" : "守卫点",
                        yaw_zh(g_vf[g_dirIdx].yaw[0]), g_vf[g_dirIdx].yaw[0],
                        nn > 1 ? " · 多个方向" : "");
      else
        off += snprintf(s + off, sizeof s - (size_t)off,
                        "\n准星：原生%s  朝向未知（zoomPos 是空的）\n",
                        g_vf[g_dirIdx].kind == K_CROUCH ? "蹲守点" : "守卫点");
    } else {
      off += snprintf(s + off, sizeof s - (size_t)off,
                      "\n准星没对着蹲守点：先把准星移过去（守卫点不再单独设方向）\n");
    }
    off += snprintf(s + off, sizeof s - (size_t)off,
                    "← / → 直接转（Shift 1°，普通 15°）· 5 执行选中项 · 0 返回\n"
                    "方向写进 zoomPos（世界目标点 = 点位 + 朝向×10 m，同高）：\n"
                    "  人机站到点上没敌人时，就朝这个方向张望\n");
  }
  /* 上一手到底做了什么（撤销/重做没有可见变化时，这里能看见原因） */
  if (g_wpHint[0] && off < (int)sizeof s - 220)
    off += snprintf(s + off, sizeof s - (size_t)off, "· %s\n", g_wpHint);
  if (off < (int)sizeof s - 80)
    off += snprintf(s + off, sizeof s - (size_t)off, "小键盘 8/2 上下   5 确认   0 返回   数字直选\n");
  ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_menu, x_string_new(s), 0);
}

void menu_open(void) {
  if (!g_wpMenuOn) { elog("wpmenu: disabled by cfg wp_menu=0"); return; }
  if (g_menu && !uobj_live(g_menu)) overlay_reset();
  if (!g_menu) overlay_init();
  g_wpMenuOpen = 1;
  g_wpMenuSel = 0;
  g_wpMenuSub = 0;
  g_wpMenuSubSel = 0;
  g_wpArm = 0;
  g_wpLinkStep = 0;
  g_areaMoveAid = -1;                  /* 重开菜单：待移动的区不跨次保留 */
  elog("wpmenu: open");
  /* 准星射线自检（2026-11-26）：屏幕中心射线和 transform.forward 差多少度。
   * 0.00° = 投影本来就居中，以前选不中全是「落点不在方块那层表面」；
   * 明显不是 0 = 旧实现拿 forward 当准星使确实整体偏，这条就是修复的证据。 */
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
  nav_link_cancel();               /* 接面网只选了路点没选面：关菜单就作废 */
  if (nav_move_active()) nav_move_key(VK_ESCAPE);   /* 关菜单 = 结束移动 */
  g_wpMenuOpen = 0;
  g_wpArm = 0;
  g_wpLinkStep = 0;
  g_wpMenuSub = 0;
  g_areaMoveAid = -1;
  elog("wpmenu: close");
  menu_refresh();
}

static void menu_toggle(void) {
  if (g_wpMenuOpen) menu_close(); else menu_open();
}

static void menu_back(void) {
  /* 接面网只按了第一步（选了路点、还没选面）：Esc 先取消这件事，人留在方向页 */
  if (nav_link_cancel()) {
    toast_bad("已取消接面网：还没选面");
    menu_refresh();
    return;
  }
  /* 连续模式下的 Esc / 0：只结束"当前这种动作"，人停在类型页/方向页，
   * 想换类型直接 1-6、想换方向直接 1-3，不用重开菜单（2026-11-20 用户需求：
   * "保持某一种类型的编辑，除非想换种类再 Esc 回退一下"）。 */
  /* 整体移动只按了第一次 5：Esc / 0 先取消移动，人留在这一页 */
  if (g_areaMoveAid >= 0) {
    g_areaMoveAid = -1;
    elog("wpmenu: 取消整体移动（没按第二次 5）");
    toast_bad("已取消：守卫区没有移动");
    menu_refresh();
    return;
  }
  if (g_wpArm) {
    g_wpArm = 0;
    if (g_wpMenuSub != 1) g_wpMenuSub = 1;
    elog("wpmenu: 结束连续放置（类型 %s 记着，Esc 再按一次回主菜单）", wp_brush_label(g_wpBrush));
    menu_refresh();
    return;
  }
  if (g_wpLinkStep) {
    g_wpLinkStep = 0;
    g_nedHasA = 0;
    if (g_wpMenuSub != 2) g_wpMenuSub = 2;
    elog("wpmenu: 结束连续连线（方向 %s 记着，Esc 再按一次回主菜单）", WP_PATHS[g_wpPath]);
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 10) {                  /* 子页 -> 守卫区工具 */
    g_wpMenuSub = 3;
    g_wpMenuSubSel = 1;
    menu_refresh();
    return;
  }
  if (g_wpMenuSub) { g_wpMenuSub = 0; g_wpMenuSubSel = 0; menu_refresh(); return; }
  menu_close();
}

static void menu_move(int delta) {
  int n = g_wpMenuSub ? menu_sub_count() : WP_MENU_N;
  if (!n) return;
  if (g_wpMenuSub) {
    g_wpMenuSubSel = (g_wpMenuSubSel + delta + n) % n;
    /* 8/2 离开「整体移动」项：待移动状态作废，免得在别的项上按 5 误移 */
    if (g_wpMenuSub == 3 && g_areaMoveAid >= 0 && g_wpMenuSubSel != 6) {
      g_areaMoveAid = -1;
      elog("wpmenu: 离开「整体移动」项，取消待移动");
    }
    /* 加守卫点子页：8/2 移到 0~3 也直接换安全等级，和数字键一致 */
    if (g_wpMenuSub == 10 && g_wpMenuSubSel < 4) {
      g_nanoSafety = g_wpMenuSubSel;
      editor_dirty_mk();
    }
    /* 连续模式里 8/2 就是"换类型 / 换方向"：高亮一变就生效，
     * 否则 8/2 挪了高亮、按 5 放的却还是旧类型，很容易放错。 */
    if (g_wpMenuSub == 1 && g_wpArm) {
      set_brush(wp_type_brush(g_wpMenuSubSel));
    } else if (g_wpMenuSub == 2 && g_wpLinkStep) {
      if (g_wpMenuSubSel < 3) {
        g_wpPath = g_wpMenuSubSel;
        g_nedHasA = 0;
        g_wpLinkStep = 1;
        elog("wpmenu: 换方向 dir=%d（A 清掉，重新选起点）", g_wpPath);
      } else {
        g_wpLinkStep = 0;
        g_nedHasA = 0;
        elog("wpmenu: 接面网不是连续连线，已退出连续模式");
      }
    } else if (g_wpMenuSub == 7) {
      /* 高亮即选中：8/2 挪到哪一类，5/Delete 就删哪一类 */
      g_delType = WP_DELPT_TYPE[g_wpMenuSubSel];
      elog("wpmenu: 删除类型 = %s", mt_name(g_delType));
    } else if (g_wpMenuSub == 8) {
      g_delType = MT_AREA;
      elog("wpmenu: 删除区域 = 守卫区");
    } else if (g_wpMenuSub == 12) {
      if (g_wpMenuSubSel < 3) g_navCutR = WP_NAVCUT_R[g_wpMenuSubSel];
    }
    /* 接面网只选了路点、还没选面：挪到别的项就作废，免得下次按 5 接错 */
    if (g_wpMenuSub == 2 && g_wpMenuSubSel != 3 && nav_link_cancel())
      elog("wpmenu: 离开接面网项，已取消待接面网");
  } else {
    g_wpMenuSel = (g_wpMenuSel + delta + n) % n;
  }
  elog("wpmenu: %s=%d", g_wpMenuSub ? "subsel" : "sel",
       g_wpMenuSub ? g_wpMenuSubSel : g_wpMenuSel);
  menu_refresh();
}

int brush_from_name(const char* name) {
  if (!name) return 0;
  if (!strcmp(name, "jump")) return 1;
  if (!strcmp(name, "crouch")) return 2;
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
  static const char* n[WP_BRUSH_N] = { "normal", "jump", "crouch", "guard", "area", "tag",
                                       "spawn_bl", "spawn_gr", "spawn_nt",
                                       "redbox", "bluebox" };
  return (b >= 0 && b < WP_BRUSH_N) ? n[b] : "normal";
}

void set_brush(int b) {
  if (b < 0 || b >= WP_BRUSH_N) b = 0;
  g_wpBrush = b;
  strncpy(g_wpBrushName, brush_name(b), sizeof g_wpBrushName - 1);
  g_wpBrushName[sizeof g_wpBrushName - 1] = 0;
  elog("wpmenu: brush=%s", g_wpBrushName);
  menu_refresh();
}

/* ---- 朝向工具：把准星对着的那个点位改朝向（2026-11-27）--------------------
 * 只改**我们自己放的蹲守点**（g_mk）：原生点是场景资产，改了不落盘、重进图就没了。
 * 2026-11-28 用户要求：守卫点不再自带方向，方向统一由 area.entrancePos 提供。
 * 写游戏 = zoomPos 一个元素 {p + dir*10 m, 同高}；见文件顶部 zoomPos 说明。 */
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
    /* 清空：游戏要求 zoomPos 至少 1 个（AddRange / GetRandomZoomPos 都会碰它），
     * 所以留一个正北兜底，但**我们不认这个值**：MK.yaw = 未知，显示照旧画虚线。
     * 这样既不崩，也不骗人 —— 菜单/浮字写「未知」。 */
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
  g_dirSig = 0;                 /* 强制下一帧重建方向层 */
  menu_refresh();
  return 1;
}
static int dir_rotate(float delta) {
  float base;
  if (g_dirSrc != 1 || g_dirIdx < 0 || g_dirIdx >= g_n) {
    dir_apply(0.0f, "?");       /* 走同一条提示（会 toast 原因） */
    return 0;
  }
  base = (g_mk[g_dirIdx].yaw > YAW_NONE + 1.0f) ? g_mk[g_dirIdx].yaw : 0.0f;
  return dir_apply(base + delta, delta > 0 ? "顺时针" : "逆时针");
}

/* 加守卫点子页：按 5 放一个（当前 g_nanoSafety）。成功 = 建了点、进撤销栈、标未保存。 */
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

/* 菜单确认：主菜单进子菜单 / 子菜单执行；不关菜单，便于连续操作。 */
void menu_activate(void) {
  int i;
  if (g_wpMenuSub == 0) {
    if (g_wpArm || g_wpLinkStep) {
      g_wpArm = 0;
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      elog("wpmenu: placement cancelled by menu");
    }
    i = g_wpMenuSel;
    if (i == 0) { g_wpMenuSub = 1; g_wpMenuSubSel = wp_type_index(g_wpBrush); menu_refresh(); return; }
    if (i == 1) { g_wpMenuSub = 2; g_wpMenuSubSel = g_wpPath; menu_refresh(); return; }
    /* 2026-11-25 用户要求：守卫区工具从第 6 项挪到第 3 项（建立路径之后、
     * 删除点图连线之前）——新建/加点用得最多，别每次往下数到 6。 */
    if (i == 2) {
      g_wpMenuSub = 3;
      g_wpMenuSubSel = 0;
      elog("wpmenu: 守卫区工具 —— 选中项在准星处画虚线预置框（只预览），按 5 才创建");
      menu_refresh();
      return;
    }
    if (i == 3) { g_wpMenuSub = 6; g_wpMenuSubSel = 0; menu_refresh(); return; }
    if (i == 4) {
      /* 删除点位：先进类型页，别在"最近"上盲删（2026-11-25 用户要求）。
       * 这里只切类型；真正删除要再按 5 / Delete，防手滑。 */
      int k;
      g_wpMenuSub = 7;
      g_wpMenuSubSel = -1;
      for (k = 0; k < WP_DELPT_N; k++) if (WP_DELPT_TYPE[k] == g_delType) g_wpMenuSubSel = k;
      /* 刚从「删除区域」页过来时 g_delType 还是 MT_AREA：点位页没有这个类型，
       * 不清掉的话按 5 会在点位页里把守卫区删了。 */
      if (g_wpMenuSubSel < 0) g_delType = -1;
      menu_refresh();
      return;
    }
    if (i == 5) {
      /* 删除区域：单独一页，默认就是守卫区。 */
      g_wpMenuSub = 8;
      g_wpMenuSubSel = 0;
      g_delType = MT_AREA;
      menu_refresh();
      return;
    }
    if (i == 6) { nav_ground_here(); menu_refresh(); return; }
    if (i == 7) { g_wpMenuSub = 4; g_wpMenuSubSel = 0; menu_refresh(); return; }
    if (i == 8) {
      g_wpMenuSub = 9;
      g_wpMenuSubSel = 0;
      elog("wpmenu: 朝向工具 —— 准星对着你放的蹲守点，5 执行；←/→ 直接转（Shift 1°）");
      menu_refresh();
      return;
    }
    if (i == 9) { g_wpMenuSub = 5; g_wpMenuSubSel = 0; menu_refresh(); return; }   /* 显示图层 */
    if (i == 10) {
      g_wpMenuSub = 12;
      g_wpMenuSubSel = 0;
      elog("wpmenu: 删除可走面 —— 1-3 选半径，5 在准星处删一块，4 清空");
      menu_refresh();
      return;
    }
    if (i == 11) {
      g_wpMenuSub = 11;
      g_wpMenuSubSel = 0;
      elog("wpmenu: 移动点位 —— 准星对着点按 5 选中；之后 8/2/4/6 平移，7/9 升降，5 结束");
      menu_refresh();
      return;
    }
    if (i == 12) { menu_close(); return; }
    return;
  }
  i = g_wpMenuSubSel;
  if (g_wpMenuSub == 1) {                 /* 类型：停在类型页，连续放置 */
    g_wpArm = 1;                          /* 先置位再 set_brush：它内部会重画一次 */
    g_wpMenuSubSel = i;
    set_brush(wp_type_brush(i));          /* 不再 g_wpMenuSub = 0：换类型不用重开菜单 */
    return;
  }
  if (g_wpMenuSub == 2) {                 /* 路径方向 / 接面网 */
    if (i == 3) {
      g_wpLinkStep = 0;
      g_nedHasA = 0;
      nav_link_manual();
      g_wpMenuSubSel = 3;
      menu_refresh();
      return;
    }
    g_wpPath = i;
    g_wpMenuSubSel = i;
    g_wpLinkStep = 1;
    g_nedHasA = 0;
    elog("wpmenu: path dir=%d 连续连线：先按 5 选 A（Esc 结束）", g_wpPath);
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 10) {                /* 加守卫点子页：1-4 等级，5 放点 */
    if (i >= 0 && i < 4) {
      g_nanoSafety = i;
      g_wpMenuSubSel = i;
      elog("wpmenu: 守卫点安全等级 -> %d（放完仍在这页，1-4 可直接换）", g_nanoSafety);
      editor_dirty_mk();
      menu_refresh();
      return;
    }
    if (i == 4) {
      guard_add_place();
      g_wpMenuSubSel = 4;
      menu_refresh();
      return;
    }
    return;
  }
  if (g_wpMenuSub == 3) {                 /* 守卫区 */
    V3 p;
    int n0, ai = -1;
    if (i == 1) {                         /* 进加守卫点子页，不直接放 */
      g_wpMenuSub = 10;
      g_wpMenuSubSel = 4;
      elog("wpmenu: 加守卫点子页（当前安全等级 %d）；1-4 切换，5 放点", g_nanoSafety);
      menu_refresh();
      return;
    }
    /* 2026-11-28：删除入口 / 逃跑点走严格准星（0.6 m），不需要地面点；
     * 这两个只看准星射线，所以放在 cam_point 之前。 */
    if (i == 4 || i == 5) {
      delete_marker_strict((i == 4) ? MT_ENTRY : MT_ESCAPE);
      menu_refresh();
      return;
    }
    if (!cam_point(&p)) {
      elog("wpmenu: no ground under crosshair");
      toast_bad("准星没打到地面：对准地面再按 5");
      menu_refresh();
      return;
    }
    if (i == 6) {                         /* 整体移动守卫区：两步（选中 -> 确认） */
      if (g_areaMoveAid < 0) {
        ai = area_at(&p);
        if (ai < 0) {
          elog("wpmenu: 移动守卫区：准星不在任何守卫区里（%.2f %.2f %.2f）", p.x, p.y, p.z);
          toast_bad("准星对着要整体移动的守卫区（3 m 框）再按 5");
          menu_refresh();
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
        menu_refresh();
        return;
      }
      ai = area_marker_of_aid(g_areaMoveAid);
      if (ai < 0) {
        elog("wpmenu: 移动守卫区：aid=%d 已经不在了，取消", g_areaMoveAid);
        toast_bad("那个守卫区已经不在了（被删了？），重新选一次");
        g_areaMoveAid = -1;
        menu_refresh();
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
        menu_refresh();
        return;
      }
    }
    if (i == 2 || i == 3) {
      /* 归属：站进哪个区就挂哪个区（准星只决定落点，入口可以落在区外）；
       * 站不进区时看准星落点；都不在就拒绝，不再退回 g_curArea 猜。 */
      int src = 0;
      ai = area_owner_for_entry(&p, &src);
      if (ai < 0) {
        elog("wpmenu: 入口/逃跑点：站位和准星都不在守卫区里（%.2f %.2f %.2f）", p.x, p.y, p.z);
        toast_bad("入口/逃跑点要挂在守卫区上：站进目标区，或把准星对到区的 3 m 框里再按 5");
        menu_refresh();
        return;
      }
      g_curArea = ai;
      elog("wpmenu: %s -> 守卫区 #%d（aid=%d，%s）",
           (i == 2) ? "入口" : "逃跑点", ai, g_mk[ai].aid,
           (src == 1) ? "按站位" : "按准星落点");
    }
    ed_step();
    n0 = g_n;
    p.y += 0.05f;
    if (i == 0) {
      make_area(30, p);
    } else if (i == 2 || i == 3) {
      int ok, np;
      char L[8] = "?";
      P ac = g_mk[ai].comp;
      area_letter(ai, L, sizeof L);
      ok = (i == 2) ? make_entrance(g_mk[ai].aid, p) : make_escape(g_mk[ai].aid, p);
      np = ac ? vec3_arr_count(*(P*)((char*)ac + (i == 2 ? 0x0C : 0x1C))) : 0;
      if (ok)
        toast_ok("%s已加到守卫区 %s（aid=%d）· 现在 %d 个 · Ctrl+S 保存",
                 (i == 2) ? "入口" : "逃跑点", L, g_mk[ai].aid, np);
      else
        toast_bad("%s没加上（守卫区对象不可用？看日志）", (i == 2) ? "入口" : "逃跑点");
    }
    mke_note_add(n0);                   /* 守卫区 / 入口 / 逃跑点都进撤销栈 */
    editor_dirty_mk();                  /* 手动保存：Ctrl+S 才写 markers.txt */
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 4) {                 /* 撤销 / 恢复 / 保存 */
    if (i == 0) ed_undo();
    else if (i == 1) ed_redo();
    else if (i == 2) editor_save_all();   /* 唯一保存入口：点图 + 标记一起写 */
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 5) {                 /* 显示 */
    if (i == 0) vis_toggle_nodes();
    else if (i == 1) nm_toggle();
    else vis_toggle();
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 6) {                 /* 删除：路径 / 路点（连续删，不弹回主菜单） */
    if (i == 0) nav_unlink_here();
    else nav_del_here();
    g_wpMenuSubSel = i;
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 7) {                 /* 删除点位：先选类型，真正删要再按 5/Delete */
    /* 2026-12-01：上限写死过 7，加进来的红箱(7)/蓝箱(8) 全被这行拦掉，按 8/9 没反应。
     * 改成跟 WP_DELPT_N 走，以后再加类型就不用动这里。 */
    if (i < 0 || i >= WP_DELPT_N) return;
    g_delType = WP_DELPT_TYPE[i];
    g_wpMenuSubSel = i;
    elog("wpmenu: 删除类型 = %s（准星对准对象后 5 / Delete 删除，可连续）", mt_name(g_delType));
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 8) {                 /* 删除区域：守卫区 */
    if (i < 0 || i >= 1) return;
    g_delType = MT_AREA;
    g_wpMenuSubSel = 0;
    elog("wpmenu: 删除区域 = 守卫区（准星对准区后 5 / Delete 删除）");
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 9) {                 /* 朝向工具 */
    if (i < 0 || i >= WP_DIR_N) return;
    g_wpMenuSubSel = i;
    if (i == 0) dir_apply(cam_dir_yaw(), "（相机朝向）");
    else if (i == 1) dir_rotate(+15.0f);
    else if (i == 2) dir_rotate(-15.0f);
    else if (i == 3) dir_apply(YAW_NONE, "清空");
    else {
      /* 射线 -> 扇形 -> 关 -> 射线：一次按键切一档，菜单里直接看当前值 */
      g_dirStyle = (g_dirStyle == 1) ? 2 : ((g_dirStyle == 2) ? 0 : 1);
      g_dirSig = 0;
      elog("wpmenu: 方向显示样式 -> %s", g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
      toast_ok("方向显示：%s", g_dirStyle == 0 ? "关" : (g_dirStyle == 2 ? "扇形" : "射线"));
    }
    menu_refresh();
    return;
  }
}

/* 菜单打开时，Enter / 左键：先放点，再执行当前项 */
static void menu_confirm(void) {
  if (!g_wpMenuOpen) return;
  if (g_wpArm) { wp_place(); menu_refresh(); return; }
  if (g_wpLinkStep) { nav_link_one(); menu_refresh(); return; }
  if (g_wpMenuSub == 10) {                      /* 加守卫点子页：5 = 放一个，不管高亮在哪 */
    guard_add_place();
    g_wpMenuSubSel = 4;
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 11) {                      /* 移动点位：5 = 选中准星下的点 */
    nav_move_pick();
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 12) {                      /* 删除可走面 */
    int k = g_wpMenuSubSel;
    if (k >= 0 && k < 3) {
      g_navCutR = WP_NAVCUT_R[k];
      elog("wpmenu: 可走面删除半径 -> %.1f m", g_navCutR);
    } else if (k == 3) {
      nav_cut_here(g_navCutR);
    } else if (k == 4) {
      nav_cut_clear();
    }
    menu_refresh();
    return;
  }
  if (g_wpMenuSub == 7 || g_wpMenuSub == 8) {   /* 删除页：5 = 删当前选中的类型 */
    if (g_delType < 0) { elog("wpmenu: 先选删除类型（1-9）再按 5"); toast_bad("先选删除类型（1-9）再按 5"); }
    else if (!delete_nearest_of(g_delType))
      elog("wpmenu: 没删到（类型 %s）", mt_name(g_delType));
    menu_refresh();
    return;
  }
  menu_activate();
}

/* 菜单打开时：菜单键（数字/回车/Esc/小键盘等）先在插件里处理并吞掉；
 * 移动键 W/A/S/D/空格/Shift/Ctrl 留给游戏（选完 A 要能走到 B 再连边）；
 * 其余游戏键（Q/R/G/T/Tab 等）拦掉，避免菜单开着时误触。
 * 2026-11-18 二次调整：用户反馈 Enter/Esc/W/S 与游戏内按键冲突；
 * 菜单主操作改为小键盘 8/2/5/0，W/S 不再控制菜单。 */
static int menu_sys_key(unsigned vk) {
  if (vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU) return 1;
  if (vk == VK_LWIN || vk == VK_RWIN || vk == VK_APPS) return 1;
  if (vk == VK_CAPITAL || vk == VK_NUMLOCK || vk == VK_SCROLL) return 1;
  if (vk == VK_SNAPSHOT) return 1;
  /* Tab/F4/Enter/Space 的 Alt 组合放行；普通 Tab/F4/Enter 仍归菜单，
   * 普通 Space 在下面当移动键放行（跳跃）。 */
  if (vk == VK_TAB || vk == VK_F4 || vk == VK_SPACE || vk == VK_RETURN)
    return (GetAsyncKeyState(VK_MENU) & 0x8000) ? 1 : 0;
  return 0;
}

int editor_menu_key(unsigned vk, int ext) {
  if (ucf_user_mode()) return 0;
  (void)ext;
  /* Win 组合键交给系统（Win+L / Win+Tab 等） */
  if ((GetAsyncKeyState(VK_LWIN) & 0x8000) || (GetAsyncKeyState(VK_RWIN) & 0x8000))
    return 0;
  if (vk == VK_F2) { menu_toggle(); return 1; }
  if (vk == 'T') {
    if (g_wpMenuOn && !g_wpHoldAt) { g_wpHoldAt = GetTickCount(); g_wpHoldFired = 0; }
    return 1;   /* T 只给菜单长按（0.45 s 开/关） */
  }
  if (!g_wpMenuOpen) return 0;
  /* Ctrl+Shift+Esc 留给任务管理器 */
  if (vk == VK_ESCAPE &&
      (GetAsyncKeyState(VK_CONTROL) & 0x8000) &&
      (GetAsyncKeyState(VK_SHIFT) & 0x8000)) return 0;
  if (menu_sys_key(vk)) return 0;

  /* 移动点位：8/2/4/6 平移、7/9 升降、5/Esc 结束；移动中这些键不走菜单导航 */
  if (nav_move_active() && nav_move_key(vk)) return 1;

  /* 菜单开着时旧版把其余键全部吞掉：Delete 根本到不了编辑器，蹲守点就“删不了”。
   * 这里直接走和游戏内 Delete 同一条路径；删除标记页里只删当前选中的类型。 */
  if (vk == VK_DELETE) {
    if (g_wpMenuSub == 7 || g_wpMenuSub == 8) {
      if (g_delType < 0) { elog("wpmenu: 先选删除类型（1-9）再按 Delete"); toast_bad("先选删除类型（1-9）再按 Delete"); }
      else if (!delete_nearest_of(g_delType))
        elog("wpmenu: 没删到（类型 %s）", mt_name(g_delType));
      menu_refresh();
    } else if (g_wpMenuSub == 3 && (g_wpMenuSubSel == 4 || g_wpMenuSubSel == 5)) {
      /* 守卫区工具停在「删除入口 / 删除逃跑点」时，Delete 也走严格准星 */
      delete_marker_strict((g_wpMenuSubSel == 4) ? MT_ENTRY : MT_ESCAPE);
      menu_refresh();
    } else {
      editor_delete_nearest();
    }
    return 1;
  }

  /* 朝向工具页：← / → 直接转准星对着的那个点（Shift = 1°，普通 = 15°）。
   * 这两个键在菜单里原本是空着的（菜单只用 8/2/5/0），不会和移动、开火冲突。 */
  if (g_wpMenuSub == 9 && (vk == VK_LEFT || vk == VK_RIGHT)) {
    float step = (GetAsyncKeyState(VK_SHIFT) & 0x8000) ? 1.0f : 15.0f;
    dir_rotate(vk == VK_RIGHT ? step : -step);
    return 1;
  }
  /* 加守卫点子页：1-4 直接换等级并保持，5 直接放一个；不用 Esc */
  if (g_wpMenuSub == 10 && vk >= '1' && vk <= '5') {
    int gi = (int)(vk - '1');
    if (gi < 4) {
      g_nanoSafety = gi;
      g_wpMenuSubSel = gi;
      elog("wpmenu: 守卫点安全等级 -> %d（1-4 直接换，5 放点）", g_nanoSafety);
      editor_dirty_mk();
      menu_refresh();
    } else {
      g_wpMenuSubSel = 4;
      guard_add_place();
      menu_refresh();
    }
    return 1;
  }
  if (vk == VK_NUMPAD8 || vk == VK_UP) { menu_move(-1); return 1; }
  if (vk == VK_NUMPAD2 || vk == VK_DOWN) { menu_move(1); return 1; }
  if (vk == VK_NUMPAD5 || vk == VK_CLEAR || vk == VK_RETURN) { menu_confirm(); return 1; }
  if (vk == VK_ESCAPE) {
    menu_back();
    return 1;
  }
  if (vk >= '0' && vk <= '9') {
    int i = (int)(vk - '1');
    if (vk == '0') {
      if (g_wpMenuSub) menu_back();
      else { g_wpMenuSel = WP_MENU_N - 1; menu_activate(); }
      return 1;
    }
    if (g_wpMenuSub) {
      if (i < menu_sub_count()) {
        g_wpMenuSubSel = i;
        if (g_wpMenuSub == 3 && g_areaMoveAid >= 0 && i != 6) {
          g_areaMoveAid = -1;
          elog("wpmenu: 取消整体移动（切到别的项）");
        }
        /* 2026-11-26 用户要求：这几页的数字键只是「切换选中」，5 / 左键 / 回车才执行 ——
         *   3 守卫区工具：想选 1 结果直接建了一个区；
         *   4 撤销 / 恢复 / 保存：按 1 就直接撤销；
         *   6 删除点图连线 / 路点：按 1 就直接断边（破坏性最强）。
         * 添加点位(1)/建立路径(2) 不在此列：那里数字键=选类型/方向并上膛，是效率来源。 */
        if (g_wpMenuSub == 3 || g_wpMenuSub == 4 || g_wpMenuSub == 6 || g_wpMenuSub == 12) {
          elog("wpmenu: 选中 %d（%s）—— 按 5 / 左键 才执行", i + 1, menu_sub_label(i));
          menu_refresh();
        } else {
          menu_activate();
        }
      }
    } else if (i >= 0 && i < WP_MENU_N) {
      g_wpMenuSel = i;
      /* 主菜单里只有第 6 项「落地 / 贴地」是直接改数据的动作：也先选，5 才执行。
       * 1-5 / 7 / 8 是进子页、9 是关菜单，属于导航，按数字照旧立刻生效。 */
      if (i == 6) {
        elog("wpmenu: 选中 6（落地 / 贴地）—— 按 5 / 左键 才执行");
        menu_refresh();
      } else {
        menu_activate();
      }
    }
    return 1;
  }
  /* 移动键留给游戏：选完 A 可以走到 B，再按小键盘5 连边。
   * 只拦菜单键和会误触的武器/功能键（Q/R/G/F/Tab/小键盘等）。 */
  if (vk == 'W' || vk == 'A' || vk == 'S' || vk == 'D' ||
      vk == VK_SPACE || vk == VK_SHIFT || vk == VK_CONTROL) return 0;
  return 1;
}

/* 兼容旧调用：WM_APP+0x53 测试钩子仍走这里 */
void editor_on_key_plain(unsigned vk) { (void)editor_menu_key(vk, 0); }

int editor_on_mouse(int btn) {
  if (ucf_user_mode()) return 0;
  if (g_wpMenuOpen) {
    if (btn == 1) menu_confirm();
    else if (btn == 2) menu_back();
    return 1;
  }
  /* 寻路测试点选：F8 打开后才接管左/右键 */
  if (pathtest_click(btn)) return 1;
  /* 人机路线查看：F9 打开后左键选人机、右键取消 */
  if (botroute_click(btn)) return 1;
  return 0;
}

void editor_menu_wheel(int delta) {
  if (ucf_user_mode()) return;
  if (!g_wpMenuOpen) return;
  menu_move(delta > 0 ? -1 : 1);
}

int editor_menu_is_open(void) { return ucf_user_mode() ? 0 : g_wpMenuOpen; }


/* 每 tick：长按 T 计时 + 菜单文本刷新（0.3 s 一次） */
void menu_tick(void) {
  static int tick;
  tick++;
  /* 抬起 T 无条件复位。以前这行藏在 !g_wpHoldFired 里面，第一次长按成功后
   * 标志一直是 1，复位永远执行不到，按下时刻再也清不掉，
   * 于是整个进程里长按只有第一次有效。 */
  if (!(GetAsyncKeyState('T') & 0x8000)) { g_wpHoldAt = 0; g_wpHoldFired = 0; }
  if (g_wpMenuOn && g_wpHoldAt && !g_wpHoldFired) {
    if (GetTickCount() - g_wpHoldAt >= 450) {
      g_wpHoldFired = 1;
      menu_toggle();
    }
  }
  if (g_wpMenuOpen && (tick % 3) == 0) menu_refresh();
}
