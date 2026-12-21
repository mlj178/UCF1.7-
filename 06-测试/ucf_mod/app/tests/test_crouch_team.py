#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：蹲守点三种球色、原生 team 0/1/2、中立存档与朝向配色（2026-12-20）。

跑法：python app/tests/test_crouch_team.py

原生 Team：0=BL 潜伏者/幽灵，1=GR 保卫者，2=Neutral 中立。
原生 AddToSpareList：team=1 进 SpareList_GR，team=0/2 进 SpareList_BL。
菜单三项：蓝球（保卫者）->team=1；红球（潜伏者）->team=0；黄球（中立）->team=2。
球色由所选笔刷显式决定；team 只写 Bot_CrouchPos.team 供原生名单使用。
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)

FAIL = []


def check(cond, what):
    if cond:
        print("  OK   " + what)
    else:
        print("  !!   " + what)
        FAIL.append(what)


def read(rel):
    with open(os.path.join(UCF_ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + 1)
    return src[i:j] if j > i else src[i:]


def block(src, start, end='\n};'):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i)
    return src[i:j] if j > i else src[i:]


def main():
    h = read(os.path.join("src", "ucf.h"))
    state = read(os.path.join("src", "ed_state.c"))
    unity = read(os.path.join("src", "ucf_unity.c"))
    mk = read(os.path.join("src", "ed_markers.c"))
    undo = read(os.path.join("src", "ed_undo.c"))
    ghost = read(os.path.join("src", "ed_ghost.c"))
    menu = read(os.path.join("src", "ed_menu.c"))
    hud = read(os.path.join("src", "ed_hud.c"))
    vis = read(os.path.join("src", "ed_vis.c"))
    cfg = read(os.path.join("src", "cfg.c"))
    consts = read(os.path.join("app", "ui", "consts.py"))
    js = read(os.path.join("app", "workbench", "web", "nav-studio-app.js"))
    nav = read(os.path.join("src", "navfix.c"))
    guide = read(os.path.join("docs", "guide", "00-游戏事实与标准-蹲守点规则.md"))

    print("[1] 三种球色是显式常量，与原生 team 分开")
    for line, what in (("#define WP_BRUSH_CROUCH_RED  2", "红球笔刷=2"),
                       ("#define WP_BRUSH_CROUCH_BLUE 11", "蓝球笔刷=11"),
                       ("#define WP_BRUSH_CROUCH_NEUTRAL 12", "黄球笔刷=12"),
                       ("#define CROUCH_BALL_RED  1", "红球槽=1"),
                       ("#define CROUCH_BALL_BLUE 11", "蓝球槽=11"),
                       ("#define CROUCH_BALL_NEUTRAL 14", "黄球槽=14"),
                       ("#define CROUCH_TEAM_BL 0", "原生 BL=0"),
                       ("#define CROUCH_TEAM_GR 1", "原生 GR=1"),
                       ("#define CROUCH_TEAM_NT 2", "原生 Neutral=2")):
        check(line in h, "ucf.h：" + what)
    check("#define WP_BRUSH_CROUCH_BL " not in h and "#define WP_BRUSH_CROUCH_GR " not in h and "COL_CROUCH_GR" not in h,
          "笔刷 / 颜色常量不用 BL / GR 阵营名命名")
    check("#define WP_BRUSH_N 13" in h, "笔刷总数 13")
    check("g_crouchTeam" not in h and "g_crouchTeam" not in state and "g_crouchTeam" not in menu and "g_team" not in state,
          "没有共享的当前阵营选择状态")
    for sym in ("COL_CROUCH", "COL_CROUCH_BLUE", "COL_CROUCH_NEUTRAL"):
        check(("extern const COL %s;" % sym) in h and ("const COL %s =" % sym) in state, "导出颜色 " + sym)
    cblue = next((l for l in state.splitlines() if "const COL COL_CROUCH_BLUE =" in l), "")
    cred = next((l for l in state.splitlines() if "const COL COL_CROUCH =" in l), "")
    cneu = next((l for l in state.splitlines() if "const COL COL_CROUCH_NEUTRAL =" in l), "")
    check("0.15f, 0.40f, 1.00f" in cblue and "1.00f, 0.15f, 0.12f" in cred, "蓝 {0.15,0.40,1.0} / 红 COL_CROUCH {1.0,0.15,0.12}")
    check("1.00f, 0.85f, 0.20f" in cneu, "中立黄 COL_CROUCH_NEUTRAL {1.0,0.85,0.20}")
    check("case 14: return &COL_CROUCH_NEUTRAL;" in unity, "槽 14 用导出的中立黄材质")

    print("[2] team / 球色映射与 make_crouch")
    helpers = section(mk, "int crouch_ball_slot(int team) {", "int make_crouch(V3 p, float yaw, int team, int ball_slot) {")
    check("if (team == CROUCH_TEAM_GR) return CROUCH_BALL_BLUE;" in helpers
          and "if (team == CROUCH_TEAM_NT) return CROUCH_BALL_NEUTRAL;" in helpers
          and "return CROUCH_BALL_RED;" in helpers, "crouch_ball_slot：GR→蓝，Neutral→黄，BL→红")
    check("if (brush == WP_BRUSH_CROUCH_BLUE) return CROUCH_TEAM_GR;" in helpers
          and "if (brush == WP_BRUSH_CROUCH_NEUTRAL) return CROUCH_TEAM_NT;" in helpers
          and "return CROUCH_TEAM_BL;" in helpers, "crouch_team_of_brush：蓝笔刷→GR1，黄笔刷→Neutral2，红笔刷→BL0")
    check('return "黄球（中立）";' in helpers and 'return "蓝球（保卫者）";' in helpers and 'return "红球（潜伏者）";' in helpers,
          "crouch_team_label 三个名称齐全")
    for sym in ("int crouch_ball_slot(int team);", "int crouch_team_of_brush(int brush);",
                "const char* crouch_ball_name(int ball_slot);", "const char* crouch_team_label(int team);"):
        check(sym in h, "ucf.h 导出 " + sym)
    check("int make_crouch(V3 p, float yaw, int team, int ball_slot, int always);" in h,
          "make_crouch 收 team + ball_slot + always 三个独立参数")
    mc = section(mk, "int make_crouch(V3 p, float yaw, int team, int ball_slot, int always) {", "/* 红 / 蓝升级箱点位")
    check("team < CROUCH_TEAM_BL || team > CROUCH_TEAM_NT" in mc, "team 只接受原生 0/1/2，越界归 0")
    check("ball_slot != CROUCH_BALL_RED && ball_slot != CROUCH_BALL_BLUE && ball_slot != CROUCH_BALL_NEUTRAL" in mc,
          "ball_slot 只认红 / 蓝 / 黄三档")
    check("always = always ? 1 : 0;" in mc, "always 只归一成 0 / 1")
    check("*(int*)((char*)comp + 0x0C) = team;" in mc, "team 照旧写 Bot_CrouchPos.team@0x0C")
    check("*(unsigned char*)((char*)comp + 0x21) = (unsigned char)always;" in mc,
          "always 写原生 Bot_CrouchPos.always@0x21")
    iw, ia = mc.find("= team;"), mc.find("UCF_SET_ACTIVE(go, 1, 0);")
    check(0 <= iw < ia, "team 在激活对象（Awake → AddToSpareList）之前写入")
    aw = mc.find("+ 0x21) = (unsigned char)always;")
    check(0 <= aw < ia, "always 也在激活前写入")
    check("add_mk(1, p, -1, -1, team," in mc, "标记记录 prm 存完整原生 team（含 2）")
    check("g_mk[g_n - 1].always = always;" in mc, "标记记录 always 供存档 / 撤销 / 计数")
    check("spawn_vis(p, 0.24f, ball_slot)" in mc and "team ? 11 : 1" not in mc,
          "自建球颜色直接用传入的 ball_slot，不由 team 反推")
    check("team == CROUCH_TEAM_GR ? \"GR\" : (team == CROUCH_TEAM_NT ? \"NT\" : \"BL\")" in mc
          and "crouch_ball_name(ball_slot)" in mc and "always=%d(%s)" in mc
          and 'always ? "常驻" : "普通"' in mc, "创建日志写明 BL/GR/NT、红/蓝/黄球槽位与普通/常驻")

    print("[3] F2 标记页：蓝、红、黄三个独立条目")
    marks = block(menu, "static const WMI MARKS_ITEMS[] = {")
    labels = re.findall(r'\{\s*"([^"]+)"', marks)
    expect = ["蹲守点 蓝球（保卫者）", "蹲守点 红球（潜伏者）", "蹲守点 黄球（中立）", "出生点 BL", "出生点 GR", "出生点 中立",
              "红色升级箱", "蓝色升级箱", "蹲守朝向", "删除标记", "梯子", "返回"]
    check(labels == expect, "标记页 12 行：蓝、红、黄三个蹲守项在前，其余顺序见 %r" % (labels,))
    for lab, brush in (("蓝球（保卫者）", "WP_BRUSH_CROUCH_BLUE"), ("红球（潜伏者）", "WP_BRUSH_CROUCH_RED"),
                       ("黄球（中立）", "WP_BRUSH_CROUCH_NEUTRAL")):
        check(('"蹲守点 %s",' % lab) in marks and ("OP_MARK, " + brush) in marks, lab + " = 独立 OP_MARK 条目")
    go = section(menu, "static void menu_go_page(int page) {", "/* ---- 动态标题")
    check("g_wpMenuSubSel = 0;" in go, "进标记页默认选中下标 0 = 蓝球项")
    check('"蹲守点 BL"' not in marks and '"蹲守点 GR"' not in marks, "蹲守项用球色名称")
    keys = section(menu, "int editor_menu_key(unsigned vk, int ext) {", "void editor_on_key_plain")
    check("g_wpMenuSub == PG_MARKS && (vk == VK_LEFT || vk == VK_RIGHT)" in keys
          and "int want = (vk == VK_RIGHT) ? 1 : 0;" in keys and "g_crouchAlways = want;" in keys,
          "标记页蹲守项：← 选普通 0，→ 选常驻 1")
    check("is_crouch_item(&PAGES[PG_MARKS].items[i])" in keys and "editor_dirty_mk();" in keys,
          "只有选中三个蹲守行之一时才切模式，并记未保存")
    check("if (g_crouchAlways != want)" in keys and "want ? \"常驻\" : \"普通\"" in keys,
          "模式变化写日志 / 提示，重复按同方向不重复改")
    title = section(menu, "static void menu_title(char* out, int cap) {", "static void menu_status(")
    check("g_wpArm && is_crouch_brush(g_wpBrush)" in title
          and "crouch_team_label(crouch_team_of_brush(g_wpBrush)), g_crouchAlways ? \"常驻\" : \"普通\"" in title,
          "放置中标题同时显示球色名称与当前普通/常驻模式")
    cnt = section(menu, "static int menu_crouch_team_count", "static void menu_map_name")
    check("g_mk[i].type == MT_CROUCH" in cnt and "g_mk[i].prm == team" in cnt, "汇总按完整 team 计数，不把 2 当成 1")
    check("static int menu_crouch_always_count(void)" in cnt and "g_mk[i].always" in cnt, "汇总另数常驻点")
    check("static int is_crouch_brush(int b)" in cnt and "static int is_crouch_item(const WMI* it)" in cnt,
          "三个球色笔刷共用蹲守项判定")
    sum_ = section(menu, "static void menu_summary(int page, char* out, int cap) {", "static void menu_help(")
    check(sum_.count("蓝球 %d / 红球 %d / 黄球 %d · 常驻 %d") >= 2 and "BL %d / GR %d" not in sum_,
          "标记页 / 删除页汇总显示三色数量与常驻数")
    check(sum_.count("menu_crouch_team_count(CROUCH_TEAM_NT)") >= 2, "汇总传入中立计数")
    check(sum_.count("menu_crouch_always_count()") >= 2, "汇总传入常驻计数")
    hint = section(menu, "static void menu_hint(int page, int i, char* out, int cap) {", "static void menu_summary(")
    check("5 放 · 当前%s · ←普通 →常驻" in hint and "g_crouchAlways ? \"常驻\" : \"普通\"" in hint,
          "三个蹲守行右列显示当前模式与左右键含义")
    check("蹲守点三个独立条目" in menu and "列表共 12 行" in menu and "按 ← 选普通、→ 选常驻" in menu,
          "PAGES 帮助说明三个蹲守项、12 行与左右选择模式")

    print("[4] 笔刷名与放置：预览、箭头、保存标记都支持黄球")
    bf = section(menu, "int brush_from_name(const char* name) {", "static const char* brush_name")
    check('!strcmp(name, "crouch_red")' in bf and '!strcmp(name, "crouch_bl")' in bf and "return WP_BRUSH_CROUCH_RED;" in bf,
          "crouch_red（及旧别名 crouch_bl / crouch）→ 红球笔刷")
    check('!strcmp(name, "crouch_blue")' in bf and '!strcmp(name, "crouch_gr")' in bf and "return WP_BRUSH_CROUCH_BLUE;" in bf,
          "crouch_blue（及旧别名 crouch_gr）→ 蓝球笔刷")
    check('!strcmp(name, "crouch_neutral")' in bf and '!strcmp(name, "crouch_nt")' in bf
          and "return WP_BRUSH_CROUCH_NEUTRAL;" in bf, "crouch_neutral / crouch_nt / crouch_yellow → 黄球笔刷")
    bn = section(menu, "static const char* brush_name(int b) {", "void set_brush(int b) {")
    arr = bn[bn.find("n[WP_BRUSH_N] = {"):bn.find("};")]
    names = re.findall(r'"([a-z_]+)"', arr)
    check(len(names) == 13 and names[2] == "crouch_red" and names[11] == "crouch_blue" and names[12] == "crouch_neutral",
          "13 个笔刷名：2=红，11=蓝，12=crouch_neutral")
    gs = section(ghost, "static float ghost_size(int brush) {", "/* 预置框用什么颜色槽")
    check("case WP_BRUSH_CROUCH_NEUTRAL: return 0.50f;" in gs, "三种蹲守点预览框同为 0.50 m")
    gs2 = section(ghost, "static int ghost_slot(int brush) {", "static int ghost_mesh_key")
    check("case WP_BRUSH_CROUCH_NEUTRAL: return CROUCH_BALL_NEUTRAL;" in gs2, "黄球笔刷预览框用中立黄槽")
    gk = section(ghost, "static int ghost_mesh_key(int brush) {", "static P ghost_box_mesh")
    check("if (brush == WP_BRUSH_CROUCH_BLUE || brush == WP_BRUSH_CROUCH_NEUTRAL)" in gk
          and "return WP_BRUSH_CROUCH_RED;" in gk, "红 / 蓝 / 黄共用同一个虚线框网格")
    tick = section(ghost, "void ghost_tick(void) {", "static int make_jump_link_ex")
    check("brush == WP_BRUSH_CROUCH_RED || brush == WP_BRUSH_CROUCH_BLUE" in tick
          and "brush == WP_BRUSH_CROUCH_NEUTRAL" in tick, "三种蹲守点预览都画朝向箭头")
    wp = section(ghost, "void wp_place(void) {", "/* 2026-11-25：蹲守 / 守卫")
    cb = section(wp, "case WP_BRUSH_CROUCH_RED:", "case 3: {")
    check("case WP_BRUSH_CROUCH_BLUE:" in cb and "case WP_BRUSH_CROUCH_NEUTRAL:" in cb, "wp_place 三个蹲守笔刷各走进入口")
    check("int ct = crouch_team_of_brush(g_wpBrush);" in cb and "int ball = crouch_ball_slot(ct);" in cb,
          "当前笔刷先定 team，再取对应球色；不读玩家 / 人机阵营")
    check("const char* label = crouch_team_label(ct);" in cb and "const char* mode = g_crouchAlways ? \"常驻\" : \"普通\";" in cb
          and "make_crouch(p, yw, ct, ball, g_crouchAlways)" in cb
          and 'toast_ok("蹲守点 %s 已放' in cb and "toast_bad(\"蹲守点 %s 没放上" in cb,
          "team / ball_slot / g_crouchAlways 传给 make_crouch，toast 写三色名称与普通/常驻")
    tail = ghost[ghost.find("void wp_place(void) {"):]
    check("g_wpBrush == WP_BRUSH_CROUCH_RED || g_wpBrush == WP_BRUSH_CROUCH_BLUE || g_wpBrush == WP_BRUSH_CROUCH_NEUTRAL" in tail,
          "三种放置都记未保存")

    print("[5] 存档 / 撤销 / 读档保留 team=2 与每点 always")
    save = section(mk, "int save_file(void) {", "void reset_markers(void)")
    check('"crouch %d %.3f %.3f %.3f %.1f' in save and "m->prm" in save, "crouch 行第 1 列写完整 m->prm（team 0/1/2）")
    check("crouch <team 0BL/1GR/2中立>" in save and "[yaw] [always]" in save, "存档头注释写明 team=2 中立与可选 always")
    check('"crouch %d %.3f %.3f %.3f %.1f 1\\n"' in save and "if (m->always)" in save,
          "常驻点写第 6 列 1；普通点省略保持老格式")
    check("m->yaw > YAW_NONE + 1.0f) ? m->yaw : YAW_NONE" in save, "常驻且朝向未知时用 YAW_NONE 占位，不伪造北向")
    check("# crouch_always %d" in save and "g_crouchAlways ? 1 : 0" in save,
          "存档头写 # crouch_always，记住下次新建的默认模式")
    load = section(mk, "int load_file(void) {", "/* how many crouch markers")
    check('sscanf(line, "crouch %d %f %f %f %f %d", &a, &x, &y, &z, &yaw, &al) >= 4' in load,
          "读档同时解析可选第 6 列 always")
    check("if (make_crouch(p, yaw, a, crouch_ball_slot(a), al ? 1 : 0)) made++;" in load,
          "读档：team 0/1/2、球色与 always 原样恢复；老文件无第 6 列按普通 0")
    check('sscanf(line, "# crouch_always %d", &a) == 1' in load and "g_crouchAlways = a ? 1 : 0;" in load,
          "读档恢复下次新建的默认模式")
    check("savedTeam" not in load and "g_team" not in load, "读档不靠临时改全局变量")
    rec = section(undo, "static int mk_recreate(const MKE* e) {", "static void mke_desc(")
    check("ok = make_crouch(e->p, e->yaw, e->prm, crouch_ball_slot(e->prm), e->always);" in rec,
          "撤销 / 重做重建保留 team=2、原球色与常驻模式")
    check(undo.count("e.always = mk->always;") >= 2, "记新增 / 删除撤销时都复制 always 快照")
    desc = section(undo, "void mke_desc(const MKE* e", "static void mke_undo_one")
    check("蹲守点 黄球（中立）" in desc and "蹲守点 蓝球（保卫者）" in desc and "蹲守点 红球（潜伏者）" in desc,
          "撤销提示写清红 / 蓝 / 黄三种蹲守点")
    check("if (e->type == MT_CROUCH && e->always)" in desc and '"%s·常驻"' in desc,
          "撤销提示给常驻点加「·常驻」")
    print("[6] 朝向层、名单图层、控制台与工作台")
    dd = section(hud, "static void dir_draw(void) {", "static void dir_label_set")
    check("crouch_ball_slot(m->prm)" in dd and "crouch_ball_slot(v->aux)" in dd,
          "朝向射线 / 箭头按 team 取红 / 蓝 / 黄槽")
    dt = section(hud, "void dir_tick(void) {", "/* ---- 临时实验开关")
    check("crouch_ball_name(crouch_ball_slot(team))" in dt and "&COL_CROUCH_NEUTRAL" in dt,
          "准星浮字显示三色名称，黄球用中立黄字")
    rc = section(vis, "static void read_crouch(void) {", "void read_spawns(void)")
    check("int team = *(int*)((char*)c + 0x0C);" in rc and "(team == CROUCH_TEAM_NT) ? CROUCH_TEAM_NT : k" in rc,
          "名单图层读取原生 team，把 Neutral 标成 aux=2")
    check("draw_vf_aux(K_CROUCH, 0, 1," in vis and "draw_vf_aux(K_CROUCH, 1, 11," in vis
          and "draw_vf_aux(K_CROUCH, 2, 14," in vis, "名单图层：BL 红 / GR 蓝 / 中立黄")
    check("潜伏者 BL 红色 / 保卫者 GR 蓝色 / 中立 Neutral 金黄色" in consts
          and '"vis_crouch": ("#FF261F", "#2666FF", "#FFD933")' in consts, "控制台可视化图例三色同步")
    check('"#FFD933", "黄", "蹲守点 中立' in consts and '"红", "蹲守点 BL（潜伏者 / 幽灵）"' in consts
          and '"蓝", "蹲守点 GR（保卫者 / 人类）"' in consts, "点位小球图例红 BL / 蓝 GR / 黄中立")
    check("菜单红球=BL红，蓝球=GR蓝，黄球=中立黄且与BL同名单" in cfg, "cfg.c 的 vis_crouch 说明同步")
    check("crouch_neutral: '#ffd933'" in js and "f.aux === 2 ? 'crouch_neutral'" in js
          and "key: 'crouch_neutral'" in js and "crouch_neutral: '蹲守中立'" in js,
          "工作台：保存的 team=2 标为中立黄并单独计数")

    print("[7] 实机交互修复沿用：连续放置中改选立即换球色 + 鼠标点行")
    asg = section(menu, "static void brush_assign(int b) {", "static void menu_select(int i) {")
    check("g_wpBrush = b;" in asg and 'elog("wpmenu: brush=%s"' in asg, "brush_assign 统一改笔刷并记日志")
    sel = section(menu, "static void menu_select(int i) {", "/* ---- 取消当前模式")
    check("if (g_wpArm && g_wpMenuSub == PG_MARKS)" in sel and "if (it->op == OP_MARK) brush_assign(it->arg);" in sel
          and "g_wpArm = 0;" in sel, "连续放置中选中任一蹲守项立即换笔刷；选到非放置项结束放置")
    sb = section(menu, "void set_brush(int b) {", "/* ---- 菜单键 ----")
    check("brush_assign(b);" in sb and "menu_refresh();" in sb, "set_brush 复用 brush_assign")
    click = section(menu, "static int menu_line_at_click(int cx, int cy, float* outDy) {", "static void menu_select(int i) {")
    check("#define MENU_LINE_H 18.0f" in menu and "#define MENU_RECT_X 14.0f" in menu
          and "0.5f * (float)sh + MENU_RECT_Y + 0.5f * MENU_RECT_H" in click, "菜单行高 18 px、矩形位置对齐")
    ev = section(menu, "int editor_on_mouse(int btn, int cx, int cy) {", "void editor_menu_wheel(int delta) {")
    check("menu_line_at_click(cx, cy, &dy)" in ev and "int row = line - 2;" in ev, "左键按客户端坐标定位菜单条目行")
    check("int switch_only = (wasArm && row != prev && g_wpMenuSub == PG_MARKS && it->op == OP_MARK);" in ev
          and "if (!switch_only) menu_confirm();" in ev, "连续放置中点另一蹲守项只切笔刷，不把点击误当放点")
    check("int editor_on_mouse(int, int, int);" in nav and "(int)(short)LOWORD(l), (int)(short)HIWORD(l)" in nav,
          "navfix 把 WM_LBUTTONDOWN 的客户端坐标传给编辑器")

    print("[8] 新建蹲守点：← 选普通 / → 选常驻")
    check("extern int g_crouchAlways;" in h and "int  g_crouchAlways = 0;" in state,
          "g_crouchAlways 全局默认 0 = 普通")
    check("m->always = 0;" in mk and "g_mk[g_n - 1].always = always;" in mc,
          "普通标记初始化 always=0，蹲守点按创建参数存 1/0")
    check('toast_ok("新建蹲守点：%s（%s）"' in keys and '"有敌人也不因遇敌结束蹲守" : "有敌人目标时结束蹲守"' in keys,
          "按键 toast 说明普通会遇敌结束、常驻不会因遇敌结束")
    check("只影响之后新放的点" in menu and "每个点分别记住" in menu,
          "菜单帮助说明切换只改之后新放的点，已有点保留各自模式")
    readme = read("README.md")
    check("← 选普通" in readme and "→ 选常驻" in readme, "README 说明蹲守行左右键选择普通 / 常驻")

    print("[9] 蹲守点规则文档记录常驻开关、原生中立与三色菜单")
    for phrase in ("always", "haveEnemy", "team == 2", "Neutral", "SpareList_BL", "SpareList_GR",
                   "小型工厂", "椰岛之巅", "蹲守点 黄球（中立）", "常驻"):
        check(phrase in guide, "规则文档含「%s」" % phrase)

    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for f in FAIL:
            print("  - " + f)
        raise SystemExit(1)
    print("全部通过")


if __name__ == "__main__":
    main()
