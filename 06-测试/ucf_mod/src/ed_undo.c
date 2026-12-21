/* ed_undo.c - 点图与标记的撤销 / 重做（统一步号）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_undo.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static NAVED g_redo[NAV_ED_MAX];

static MKE g_mkeRedo[MKE_MAX];

static int g_mkeMute;      /* 撤销/重做自己增删标记时不要再记一笔 */

/* ---- 本文件内部用的前置声明 ---- */
static int nav_undo_one(P g, NAVED* e);
static int nav_redo_one(P g, NAVED* e);
static void nav_redo(void);
static void mke_push(const MKE* src);
static int spawn_mt_of_team(int team);
static int spawn_team_of_mt(int t);
static int spawn_add_index(int team, const V3* p);
static void spawn_add_remove(int team, int k);
static void spawn_add_insert(int team, int k, const V3* p, float yaw);
static int spawn_del_index(int team, const V3* p);
static void spawn_del_remove(int team, int k);
static void spawn_del_append(int team, const V3* p);
static int mk_find(int type, const V3* p);
static int mk_recreate(const MKE* e);
static int mke_undo_one(const MKE* e);
static int mke_redo_one(const MKE* e);
static void mke_undo(void);
static void mke_redo(void);
static int climb_undo_one(CED* e);
static int climb_redo_one(CED* e);
static void climb_undo(void);
static void climb_redo(void);
static CLIMB* climb_match(int slot, const CLIMB_SNAP* s);

void ed_step(void) { g_edStep++; }
/* 换图 / 换包 / 图被重扫：编辑清单整个换掉，撤销 + 重做历史必须一起作废。
 * 不清的话「重做」会把上一张图的条目重新套到新图上（标记也一样）。 */
void ed_history_reset(void) {
  g_redoN = 0;
  g_mkeN = 0;
  g_mkeRedoN = 0;
  g_climbEdN = 0;          /* 换图：梯子撤销记录指向的槽位也一起作废 */
  g_climbRedoN = 0;
  nmrect_undo_reset();     /* 可走面补块 / 挖洞的撤销记录一起清掉 */
  g_dropNext = 0;
}

/* 跳链组件不会自己消失：撤销跳点必须真把场景里那条 Bot_JumpLink 删掉，
 * 否则按撤销什么都不会变。按起跳点坐标找到标记，走 del_index 同一套清理
 * （linkDic 反登记 + Destroy），但不碰点图清单（调用者正在处理 JADD 条目）。 */
int mk_kill_jump(const V3* takeoff, const V3* landing) {
  int i;
  for (i = 0; i < g_n; i++) {
    if (g_mk[i].type != MT_JUMP) continue;
    if (nav_d2(&g_mk[i].p, takeoff) > 0.0025f) continue;
    del_index_ex(i, 0);
    jump_unsee(takeoff, landing);
    elog("naved: undo jump: 跳链已销毁（起跳点 %.2f %.2f %.2f）",
         takeoff->x, takeoff->y, takeoff->z);
    return 1;
  }
  elog("naved: undo jump: 场景里没有这条跳链（可能已经删过）");
  return 0;
}

/* 菜单里显示「最近一步是什么」 */
void nav_ed_desc(const NAVED* e, char* out, int cap) {
  const char* dirn = "";
  if (!out || cap <= 0) return;
  if (!e) { snprintf(out, (size_t)cap, "（点图没有可撤销的编辑）"); return; }
  if (e->dir == 1) dirn = " 单向A->B";
  else if (e->dir == 2) dirn = " 单向B->A";
  switch (e->kind) {
    case NADD:    snprintf(out, (size_t)cap, "加点 (%.1f %.1f %.1f)", e->a.x, e->a.y, e->a.z); break;
    case NDEL:    snprintf(out, (size_t)cap, "删点 (%.1f %.1f %.1f)", e->a.x, e->a.y, e->a.z); break;
    case NMOVE:   snprintf(out, (size_t)cap, "贴地 y %.1f -> %.1f", e->a.y, e->b.y); break;
    case NMOVEP:  snprintf(out, (size_t)cap, "移点 (%.1f %.1f %.1f) -> (%.1f %.1f %.1f)",
                           e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z); break;
    case NPOPADD: snprintf(out, (size_t)cap, "删掉自己加的点 (%.1f %.1f %.1f)", e->a.x, e->a.y, e->a.z); break;
    case JADD:    snprintf(out, (size_t)cap, "跳点 (%.1f %.1f %.1f)->(%.1f %.1f %.1f)",
                           e->a.x, e->a.y, e->a.z, e->b.x, e->b.y, e->b.z); break;
    case EADD:    snprintf(out, (size_t)cap, "连边%s", dirn); break;
    default:      snprintf(out, (size_t)cap, "断边%s", dirn); break;
  }
}

/* 反做一条。返回 1 = 图上确实变了（0 = 这条本来就没东西可反做，要如实说）。 */
static int nav_undo_one(P g, NAVED* e) {
  int ia;
  switch (e->kind) {
    case NADD:
      ia = nav_find(g, &e->a, 0.35f);
      if (ia < 0) {
        elog("naved: undo add: 图上没有这个可走点 (%.2f %.2f %.2f)，跳过",
             e->a.x, e->a.y, e->a.z);
        return 0;
      }
      nav_kill_node(g, nav_node(g, ia));
      return 1;
    case NDEL:
      /* 死点被挪到地下（可能挪过不止一次）：按整数倍高度把原来那个槽位找回来，
       * 再把它自己的连线从底图快照搬回来，最后用清单里剩下的边记录校正一遍。 */
      ia = nav_find_dead_at(g, &e->a);
      if (ia < 0) {
        ia = nav_add_node(g, &e->a);
        if (ia < 0) { elog("naved: undo del: 找不到原点，也没有空槽位可用，跳过"); return 0; }
        elog("naved: undo del: 原点不在图上，按坐标补了一个空点（原来的连线找不回来）");
        return 1;
      }
      nav_put_pos(nav_node(g, ia), &e->a);
      nav_set_walk(nav_node(g, ia), 1);
      if (nav_base_restore_conns(g, ia)) nav_apply_edges(g);
      else elog("naved: undo del: 没有底图快照，只把点放回来（连线要自己重连）");
      return 1;
    case NMOVE:
      ia = nav_find_any(g, &e->b, 0.35f);
      if (ia < 0) ia = nav_find_any(g, &e->a, 0.35f);
      if (ia < 0) { elog("naved: undo move: 找不到被贴地的点，跳过"); return 0; }
      nav_put_pos(nav_node(g, ia), &e->a);
      return 1;
    case NMOVEP:
      /* 落盘的 node move：点、清单坐标、跳链 / 接面网物体一起挪回去。 */
      if (!nav_move_point(&e->b, &e->a)) {
        elog("naved: undo node move: 新位置 (%.2f %.2f %.2f) 上没有点，跳过",
             e->b.x, e->b.y, e->b.z);
        return 0;
      }
      return 1;
    case NPOPADD:
      ia = nav_find_dead_at(g, &e->a);
      if (ia < 0) ia = nav_add_node(g, &e->a);
      if (ia < 0) { elog("naved: undo del-added: 补不回这个点（没有空槽位）"); return 0; }
      nav_put_pos(nav_node(g, ia), &e->a);
      nav_set_walk(nav_node(g, ia), 1);
      {
        /* 把删点时摘掉的 node add / 边条目补回清单（顺序照旧） */
        int d = e->dir, k;
        NAVDROP* dp = (d >= 0 && d < NAVDROP_MAX && g_drop[d].step == e->grp) ? &g_drop[d] : 0;
        if (dp) {
          for (k = 0; k < dp->n; k++)
            if (g_nedN < NAV_ED_MAX) g_ned[g_nedN++] = dp->e[k];
        } else {
          elog("naved: undo del-added: 摘掉的条目已过期，只把点放回来");
        }
      }
      return 1;
    case JADD:
      return mk_kill_jump(&e->a, &e->b);
    default:                       /* EADD / EDEL */
      if (!nav_conn_apply(g, e, e->kind == EDEL)) {
        elog("naved: undo edge: 端点已经不在图上（或这条边本来就是这个状态），跳过");
        return 0;
      }
      return 1;
  }
}

/* 再做一遍（重做）。返回 1 = 图上确实变了。 */
static int nav_redo_one(P g, NAVED* e) {
  int ia;
  switch (e->kind) {
    case NADD:
      ia = nav_add_live(g, &e->a);
      if (ia < 0) { elog("naved: redo add: 加点失败（没有空槽位）"); return 0; }
      return 1;
    case NDEL:
      ia = nav_find(g, &e->a, 0.35f);
      if (ia < 0) { elog("naved: redo del: 图上没有这个可走点，跳过"); return 0; }
      nav_kill_node(g, nav_node(g, ia));
      return 1;
    case NMOVE:
      ia = nav_find_any(g, &e->a, 0.35f);
      if (ia < 0) ia = nav_find_any(g, &e->b, 0.35f);
      if (ia < 0) { elog("naved: redo move: 找不到点，跳过"); return 0; }
      nav_put_pos(nav_node(g, ia), &e->b);
      return 1;
    case NMOVEP:
      if (!nav_move_point(&e->a, &e->b)) {
        elog("naved: redo node move: 原位置 (%.2f %.2f %.2f) 上没有点，跳过",
             e->a.x, e->a.y, e->a.z);
        return 0;
      }
      return 1;
    case NPOPADD:
      ia = nav_find(g, &e->a, 0.35f);
      if (ia < 0) { elog("naved: redo del-added: 图上没有这个点，跳过"); return 0; }
      nav_kill_node(g, nav_node(g, ia));
      if (nav_drop_add(&e->a)) {         /* 再摘一遍清单，重新记槽位（撤销还要用） */
        int d = g_dropNext;
        g_dropNext = (g_dropNext + 1) % NAVDROP_MAX;
        g_drop[d] = g_lastDrop;
        g_drop[d].step = e->grp;
        e->dir = d;
      }
      return 1;
    case JADD:
      if (jump_seen(&e->a, &e->b)) return 1;
      return make_jump_link_ex(e->a, e->b, e->jspeed, e->jacc, e->jdir) ? 1 : 0;
    default:                       /* EADD / EDEL */
      if (!nav_conn_apply(g, e, e->kind == EADD)) {
        elog("naved: redo edge: 端点已经不在图上，跳过");
        return 0;
      }
      return 1;
  }
}

/* 撤销：一次「用户动作」整组反做（同 grp 的连续条目）。 */
void nav_undo(void) {
  P g = navfix_point_graph();
  int n = 0, changed = 0, grp;
  char desc[128];
  if (!g || !g_nedN) {
    wp_hint("撤销：点图没有可撤销的编辑");
    elog("naved: nothing to undo");
    return;
  }
  grp = g_ned[g_nedN - 1].grp;
  nav_ed_desc(&g_ned[g_nedN - 1], desc, sizeof desc);
  while (g_nedN > 0 && n < 128) {
    NAVED* e = &g_ned[g_nedN - 1];
    NAVED rec;
    if (grp > 0 && e->grp != grp) break;
    rec = *e;
    g_nedN--;                 /* 先出栈：反做时可能要往清单里补回条目 */
    if (nav_undo_one(g, &rec)) changed++;
    if (g_redoN < NAV_ED_MAX) g_redo[g_redoN++] = rec;
    n++;
    if (grp <= 0) break;      /* 读盘的旧条目没有步号：一次只撤一条 */
  }
  nav_refresh(g);
  editor_dirty_nav();         /* 手动保存：Ctrl+S 才写 <指纹>.txt */
  wp_hint("撤销 %d 条（%s）：%s", n, desc, changed ? "已生效" : "图上没有可反做的变化");
  if (changed) toast_ok("已撤销 %d 条：%s", n, desc);
  else toast_bad("撤销了 %d 条，但图上没有变化（%s）", n, desc);
  elog("naved: undo %d edit(s), %d applied, %d left (redo=%d) 未保存（Ctrl+S）",
       n, changed, g_nedN, g_redoN);
}

/* 重做：按撤销时记下的顺序整组再做一遍。 */
static void nav_redo(void) {
  P g = navfix_point_graph();
  int n = 0, changed = 0, grp;
  char desc[128];
  if (!g || !g_redoN) { wp_hint("恢复：没有可恢复的编辑"); elog("naved: nothing to redo"); return; }
  grp = g_redo[g_redoN - 1].grp;
  nav_ed_desc(&g_redo[g_redoN - 1], desc, sizeof desc);
  while (g_redoN > 0 && n < 128) {
    NAVED e;
    if (grp > 0 && g_redo[g_redoN - 1].grp != grp) break;
    e = g_redo[g_redoN - 1];
    g_redoN--;
    if (nav_redo_one(g, &e)) changed++;
    if (g_nedN < NAV_ED_MAX) g_ned[g_nedN++] = e;
    n++;
    if (grp <= 0) break;
  }
  nav_refresh(g);
  editor_dirty_nav();         /* 手动保存：Ctrl+S 才写 <指纹>.txt */
  wp_hint("恢复 %d 条（%s）：%s", n, desc, changed ? "已生效" : "图上没有可恢复的变化");
  if (changed) toast_ok("已重做 %d 条：%s", n, desc);
  else toast_bad("重做了 %d 条，但图上没有变化（%s）", n, desc);
  elog("naved: redo %d edit(s), %d applied, %d left (redo=%d) 未保存（Ctrl+S）",
       n, changed, g_nedN, g_redoN);
}

/* ======================= 标记 / 出生点撤销（2026-11-26）=======================
 * 记录在 mke_note_* 里（del_index_ex / spawn_add_point / editor_spawn_delete /
 * wp_place / 守卫区工具 调用），反做在 mke_undo_one / mke_redo_one 里。
 * 重建走 load_file 同一套 make_*，所以和重进图读 markers.txt 的结果一致。 */
static void mke_push(const MKE* src) {
  MKE* m;
  if (g_mkeMute || !src) return;
  if (g_mkeN >= MKE_MAX) {              /* 满了丢最老的：保证最近的动作能撤 */
    memmove(g_mke, g_mke + 1, sizeof(MKE) * (MKE_MAX - 1));
    g_mkeN = MKE_MAX - 1;
  }
  m = &g_mke[g_mkeN++];
  *m = *src;
  m->step = g_edStep;
  g_mkeRedoN = 0;
  g_redoN = 0;                          /* 新动作：三套重做栈一起作废 */
  g_climbRedoN = 0;
}
/* 【first, g_n) 是这次动作新建出来的标记（守卫点没现成区时会一次建 2 个） */
void mke_note_add(int first) {
  int i;
  if (g_mkeMute) return;
  for (i = first; i < g_n; i++) {
    MK* mk = &g_mk[i];
    MKE e;
    if (mk->type == MT_JUMP) continue;  /* 跳点由点图 jump add 那条负责撤销 */
    memset(&e, 0, sizeof e);
    e.kind = MKE_ADD;
    e.type = mk->type;
    e.p = mk->p; e.aid = mk->aid; e.parent = mk->parent; e.prm = mk->prm;
    e.yaw = mk->yaw;                    /* 蹲守点 / 守卫点：撤销重建时朝向要一起回来 */
    e.always = mk->always;              /* 蹲守点：普通 / 常驻也要一起回来 */
    mke_push(&e);
  }
}
void mke_note_del(const MK* mk, const NAVED* jump) {
  MKE e;
  if (g_mkeMute || !mk) return;
  memset(&e, 0, sizeof e);
    e.kind = MKE_DEL;
    e.type = mk->type;
    e.p = mk->p; e.aid = mk->aid; e.parent = mk->parent; e.prm = mk->prm;
    e.always = mk->always;
  if (mk->type == MT_JUMP && jump) {    /* 删跳链时清单里的 jump add 被摘掉了 */
    e.b = jump->b;
    e.jspeed = jump->jspeed; e.jacc = jump->jacc; e.jdir = jump->jdir;
  }
  mke_push(&e);
}
/* 整体移动守卫区：p = 旧中心，b = 新中心；撤销/重做都按 aid 找回区再平移回去。 */
void mke_note_area_move(int ai, const V3* oldp, const V3* newp) {
  MKE e;
  if (g_mkeMute || !oldp || !newp) return;
  if (ai < 0 || ai >= g_n || g_mk[ai].type != MT_AREA) return;
  memset(&e, 0, sizeof e);
  e.kind = MKE_MOVE;
  e.type = MT_AREA;
  e.aid = g_mk[ai].aid;
  e.p = *oldp;
  e.b = *newp;
  mke_push(&e);
}
/* 出生点队号 <-> 撤销记录里的类型（team 2 = 中立） */
static int spawn_mt_of_team(int team) {
  if (team == 1) return MT_SPAWN_GR;
  if (team == 2) return MT_SPAWN_NT;
  return MT_SPAWN_BL;
}
static int spawn_team_of_mt(int t) {
  if (t == MT_SPAWN_GR) return 1;
  if (t == MT_SPAWN_NT) return 2;
  return 0;
}
void mke_note_spawn_add(int team, const SPT* s, int idx) {
  MKE e;
  if (g_mkeMute || !s) return;
  memset(&e, 0, sizeof e);
  e.kind = MKE_ADD;
  e.type = spawn_mt_of_team(team);
  e.p = s->p; e.yaw = s->yaw; e.spawnIdx = idx;
  mke_push(&e);
}
void mke_note_spawn_del(int team, const SPT* s, int wasAdd, int idx) {
  MKE e;
  if (g_mkeMute || !s) return;
  memset(&e, 0, sizeof e);
  e.kind = MKE_DEL;
  e.type = spawn_mt_of_team(team);
  e.p = s->p; e.yaw = s->yaw; e.wasAdd = wasAdd; e.spawnIdx = idx;
  mke_push(&e);
}
/* 出生点：新增清单的下标 / 摘除 / 插入 / 删除清单同上 */
static int spawn_add_index(int team, const V3* p) {
  int i;
  for (i = 0; i < g_spawnAddN[team]; i++)
    if (nav_d2(&g_spawnAdd[team][i].p, p) < 0.0025f) return i;
  return -1;
}
static void spawn_add_remove(int team, int k) {
  int i;
  if (k < 0 || k >= g_spawnAddN[team]) return;
  for (i = k; i < g_spawnAddN[team] - 1; i++) g_spawnAdd[team][i] = g_spawnAdd[team][i + 1];
  g_spawnAddN[team]--;
}
static void spawn_add_insert(int team, int k, const V3* p, float yaw) {
  int i;
  if (g_spawnAddN[team] >= MAX_SPAWN_EDIT) return;
  if (k < 0 || k > g_spawnAddN[team]) k = g_spawnAddN[team];
  for (i = g_spawnAddN[team]; i > k; i--) g_spawnAdd[team][i] = g_spawnAdd[team][i - 1];
  g_spawnAdd[team][k].p = *p;
  g_spawnAdd[team][k].yaw = yaw;
  g_spawnAddN[team]++;
}
static int spawn_del_index(int team, const V3* p) {
  int i;
  for (i = 0; i < g_spawnDelN[team]; i++)
    if (nav_d2(&g_spawnDel[team][i].p, p) < 0.0025f) return i;
  return -1;
}
static void spawn_del_remove(int team, int k) {
  int i;
  if (k < 0 || k >= g_spawnDelN[team]) return;
  for (i = k; i < g_spawnDelN[team] - 1; i++) g_spawnDel[team][i] = g_spawnDel[team][i + 1];
  g_spawnDelN[team]--;
}
static void spawn_del_append(int team, const V3* p) {
  SPT* s;
  if (g_spawnDelN[team] >= MAX_SPAWN_EDIT) return;
  s = &g_spawnDel[team][g_spawnDelN[team]++];
  memset(s, 0, sizeof *s);
  s->p = *p;
}
/* 按类型 + 坐标找标记（数组下标会随删除左移，不能存下标） */
static int mk_find(int type, const V3* p) {
  int i;
  for (i = 0; i < g_n; i++) {
    if (g_mk[i].type != type) continue;
    if (nav_d2(&g_mk[i].p, p) > 0.0025f) continue;
    return i;
  }
  return -1;
}
/* 重建一个被删掉的标记。返回 1 = 建回来了。 */
static int mk_recreate(const MKE* e) {
  int ok = 0;
  switch (e->type) {
    case MT_CROUCH:
      ok = make_crouch(e->p, e->yaw, e->prm, crouch_ball_slot(e->prm), e->always);
      break;
    case MT_TAG:
      make_tag(e->p, e->prm, 3.0f);
      ok = 1;
      break;
    case MT_AREA:
      ok = make_area_aid(e->prm, e->p, e->aid);
      break;
    case MT_NANOPOS:
      ok = make_nanopos(e->aid, e->p, e->prm, YAW_NONE);
      break;
    case MT_ENTRY:
      ok = make_entrance(e->aid, e->p);
      break;
    case MT_ESCAPE:
      ok = make_escape(e->aid, e->p);
      break;
    case MT_REDBOX:
      ok = make_box(0, e->p);
      break;
    case MT_BLUEBOX:
      ok = make_box(1, e->p);
      break;
    case MT_JUMP:
      /* 落点没记下来（这条跳链是套包时建的、清单里没有 jump add）：不能凭原点瞎建一个 */
      if (nav_d2(&e->b, &e->p) < 2.25f) {
        elog("mkundo: 这条跳链没有落点记录，重建跳过（重进图会按包文件重建）");
        return 0;
      }
      ok = make_jump_link_ex(e->p, e->b, e->jspeed, e->jacc, e->jdir) ? 1 : 0;
      if (ok) {
        /* 清单里也补回 jump add，重进图才会自动重建 */
        if (g_nedN < NAV_ED_MAX) {
          NAVED n;
          memset(&n, 0, sizeof n);
          n.kind = JADD; n.a = e->p; n.b = e->b;
          n.jspeed = e->jspeed; n.jacc = e->jacc; n.jdir = e->jdir;
          n.grp = e->step;
          g_ned[g_nedN++] = n;
        }
        if (g_jumpSeenN < JSEEN_MAX) {
          g_jumpSeenA[g_jumpSeenN] = e->p;
          g_jumpSeenB[g_jumpSeenN] = e->b;
          g_jumpSeenN++;
        }
      }
      break;
    default: break;
  }
  return ok;
}
void mke_desc(const MKE* e, char* out, int cap) {
  const char* what = "";
  char whatbuf[96];
  if (!out || cap <= 0) return;
  if (!e) { snprintf(out, (size_t)cap, "（没有可撤销的标记编辑）"); return; }
  if (e->kind == MKE_MOVE) {
    snprintf(out, (size_t)cap, "移动 守卫区 (%.1f %.1f %.1f) -> (%.1f %.1f %.1f)",
             e->p.x, e->p.y, e->p.z, e->b.x, e->b.y, e->b.z);
    return;
  }
  switch (e->type) {
    case MT_CROUCH:
      what = (e->prm == CROUCH_TEAM_GR) ? "蹲守点 蓝球（保卫者）"
           : (e->prm == CROUCH_TEAM_NT) ? "蹲守点 黄球（中立）" : "蹲守点 红球（潜伏者）";
      break;
    case MT_NANOPOS:  what = "守卫点"; break;
    case MT_AREA:     what = "守卫区"; break;
    case MT_JUMP:     what = "跳链"; break;
    case MT_TAG:      what = "标签区"; break;
    case MT_SPAWN_BL: what = "出生点 BL"; break;
    case MT_SPAWN_GR: what = "出生点 GR"; break;
    case MT_SPAWN_NT: what = "出生点 中立"; break;
    case MT_ENTRY:    what = "守卫区入口"; break;
    case MT_ESCAPE:   what = "守卫区逃跑点"; break;
    case MT_REDBOX:   what = "红箱点位"; break;
    case MT_BLUEBOX:  what = "蓝箱点位"; break;
    default:          what = "标记"; break;
  }
  if (e->type == MT_CROUCH && e->always) {
    snprintf(whatbuf, sizeof whatbuf, "%s·常驻", what);
    what = whatbuf;
  }
  snprintf(out, (size_t)cap, "%s %s (%.1f %.1f %.1f)",
           e->kind == MKE_ADD ? "加" : "删", what, e->p.x, e->p.y, e->p.z);
}
static int mke_undo_one(const MKE* e) {
  int idx, ok = 0;
  g_mkeMute = 1;
  if (e->kind == MKE_MOVE) {
    int ai = area_marker_of_aid(e->aid);
    if (ai >= 0) ok = area_move_whole(ai, &e->p);
  } else if (e->type == MT_SPAWN_BL || e->type == MT_SPAWN_GR || e->type == MT_SPAWN_NT) {
    int team = spawn_team_of_mt(e->type);
    if (e->kind == MKE_ADD) {
      idx = spawn_add_index(team, &e->p);
      if (idx >= 0) { spawn_add_remove(team, idx); ok = 1; }
    } else if (e->wasAdd) {
      spawn_add_insert(team, e->spawnIdx, &e->p, e->yaw);
      ok = 1;
    } else {
      idx = spawn_del_index(team, &e->p);
      if (idx >= 0) { spawn_del_remove(team, idx); ok = 1; }
    }
    if (ok) spawn_apply();
  } else if (e->kind == MKE_ADD) {
    idx = mk_find(e->type, &e->p);
    if (idx >= 0) { del_index_ex(idx, 1); ok = 1; }
  } else {
    ok = mk_recreate(e);
  }
  if (e->type == MT_REDBOX || e->type == MT_BLUEBOX) box_apply();
  g_mkeMute = 0;
  return ok;
}
static int mke_redo_one(const MKE* e) {
  int idx, ok = 0;
  g_mkeMute = 1;
  if (e->kind == MKE_MOVE) {
    int ai = area_marker_of_aid(e->aid);
    if (ai >= 0) ok = area_move_whole(ai, &e->b);
  } else if (e->type == MT_SPAWN_BL || e->type == MT_SPAWN_GR || e->type == MT_SPAWN_NT) {
    int team = spawn_team_of_mt(e->type);
    if (e->kind == MKE_ADD) {
      spawn_add_insert(team, -1, &e->p, e->yaw);
      ok = 1;
    } else if (e->wasAdd) {
      idx = spawn_add_index(team, &e->p);
      if (idx >= 0) { spawn_add_remove(team, idx); ok = 1; }
    } else {
      spawn_del_append(team, &e->p);
      ok = 1;
    }
    if (ok) spawn_apply();
  } else if (e->kind == MKE_ADD) {
    ok = mk_recreate(e);
  } else {
    idx = mk_find(e->type, &e->p);
    if (idx >= 0) { del_index_ex(idx, 1); ok = 1; }
  }
  if (e->type == MT_REDBOX || e->type == MT_BLUEBOX) box_apply();
  g_mkeMute = 0;
  return ok;
}
/* 撤销/重做一组标记动作（同 step）。 */
static void mke_undo(void) {
  int n = 0, changed = 0, step;
  char desc[128];
  if (!g_mkeN) return;
  step = g_mke[g_mkeN - 1].step;
  mke_desc(&g_mke[g_mkeN - 1], desc, sizeof desc);
  while (g_mkeN > 0 && n < 64 && g_mke[g_mkeN - 1].step == step) {
    MKE e = g_mke[--g_mkeN];
    if (mke_undo_one(&e)) changed++;
    if (g_mkeRedoN < MKE_MAX) g_mkeRedo[g_mkeRedoN++] = e;
    n++;
  }
  if (changed) { editor_dirty_mk(); g_visDirty = 1; overlay_refresh(); }
  wp_hint("撤销 %d 个标记动作（%s）：%s", n, desc, changed ? "已生效" : "没有变化");
  if (changed) toast_ok("已撤销 %d 个标记动作：%s", n, desc);
  else toast_bad("撤销了 %d 个标记动作，但没有变化（%s）", n, desc);
  elog("mkundo: %d action(s), %d applied -> markers=%d 未保存（Ctrl+S）", n, changed, g_n);
}
static void mke_redo(void) {
  int n = 0, changed = 0, step;
  char desc[128];
  if (!g_mkeRedoN) return;
  step = g_mkeRedo[g_mkeRedoN - 1].step;
  mke_desc(&g_mkeRedo[g_mkeRedoN - 1], desc, sizeof desc);
  while (g_mkeRedoN > 0 && n < 64 && g_mkeRedo[g_mkeRedoN - 1].step == step) {
    MKE e = g_mkeRedo[--g_mkeRedoN];
    if (mke_redo_one(&e)) changed++;
    if (g_mkeN < MKE_MAX) g_mke[g_mkeN++] = e;
    n++;
  }
  if (changed) { editor_dirty_mk(); g_visDirty = 1; overlay_refresh(); }
  wp_hint("恢复 %d 个标记动作（%s）：%s", n, desc, changed ? "已生效" : "没有变化");
  if (changed) toast_ok("已重做 %d 个标记动作：%s", n, desc);
  else toast_bad("重做了 %d 个标记动作，但没有变化（%s）", n, desc);
  elog("mkredo: %d action(s), %d applied -> markers=%d 未保存（Ctrl+S）", n, changed, g_n);
}
/* ======================= 梯子撤销（2026-12-12）=============================
 * 梯子以前只 editor_dirty_mk()，没有撤销记录：按「撤销一步」撤的是更早的点图 /
 * 标记动作，梯子本身不动（用户原话「梯子的相关操作不在撤销的范围」）。
 * 现在每次改 g_climb 都记一条 CED，和 NAVED / MKE 共用 g_edStep：
 *   CED_ADD：撤销 = 删掉那根；重做 = 按快照重建
 *   CED_DEL：撤销 = 按快照重建；重做 = 删掉
 *   CED_CHG：撤销 / 重做 = 把快照套回去（尺寸 / 朝向 / 位置 / 影响对象）
 * 恢复走 climb_restore_snap / climb_apply_snap，和读 markers.txt 一样重建节点链。 */
void climb_ed_note(int kind, int slot, const CLIMB_SNAP* before) {
  CLIMB* c = climb_at(slot);
  CED* e;
  if (!c) return;
  if (kind == CED_CHG && !before) {
    elog("climbundo: note kind=CHG 但没有改前快照，跳过");
    return;
  }
  if (g_climbEdN >= CLIMB_ED_MAX) {       /* 满了丢最老的：最近的动作要能撤 */
    memmove(g_climbEd, g_climbEd + 1, sizeof(CED) * (CLIMB_ED_MAX - 1));
    g_climbEdN = CLIMB_ED_MAX - 1;
  }
  e = &g_climbEd[g_climbEdN++];
  memset(e, 0, sizeof *e);
  e->step = g_edStep;
  e->kind = kind;
  e->slot = slot;
  e->id = c->id;
  if (before) e->a = *before;
  if (kind != CED_DEL) climb_snap(&e->b, c);
  g_climbRedoN = 0;
  g_redoN = 0;                            /* 新动作：三套重做栈一起作废 */
  g_mkeRedoN = 0;
  elog("climbundo: note kind=%d slot=%d id=%d step=%d (undo=%d)",
       kind, slot, e->id, e->step, g_climbEdN);
}

void climb_ed_reserve(int n) {
  int drop;
  if (n <= 0 || !g_climbEdN) return;
  if (n > CLIMB_ED_MAX) n = CLIMB_ED_MAX;
  drop = g_climbEdN + n - CLIMB_ED_MAX;
  if (drop <= 0) return;
  if (drop > g_climbEdN) drop = g_climbEdN;
  memmove(g_climbEd, g_climbEd + drop, sizeof(CED) * (size_t)(g_climbEdN - drop));
  g_climbEdN -= drop;
  elog("climbundo: reserve %d slot(s): dropped %d oldest record(s), left %d", n, drop, g_climbEdN);
}

void climb_ed_refresh(int slot) {
  CLIMB* c = climb_at(slot);
  if (!c || !g_climbEdN) return;
  if (g_climbEd[g_climbEdN - 1].slot != slot) return;
  climb_snap(&g_climbEd[g_climbEdN - 1].b, c);
}

void climb_ed_desc(const CED* e, char* out, int cap) {
  if (!out || cap <= 0) return;
  if (!e) { snprintf(out, (size_t)cap, "（没有可撤销的梯子编辑）"); return; }
  if (e->kind == CED_ADD) {
    snprintf(out, (size_t)cap, "加梯子 #%d (%.1f %.1f %.1f)", e->id, e->b.p.x, e->b.p.y, e->b.p.z);
    return;
  }
  if (e->kind == CED_DEL) {
    snprintf(out, (size_t)cap, "删梯子 #%d (%.1f %.1f %.1f)", e->id, e->a.p.x, e->a.p.y, e->a.p.z);
    return;
  }
  if (fabsf(e->a.p.x - e->b.p.x) > 0.001f || fabsf(e->a.p.y - e->b.p.y) > 0.001f ||
      fabsf(e->a.p.z - e->b.p.z) > 0.001f) {
    snprintf(out, (size_t)cap, "移梯子 #%d (%.1f %.1f %.1f -> %.1f %.1f %.1f)",
             e->id, e->a.p.x, e->a.p.y, e->a.p.z, e->b.p.x, e->b.p.y, e->b.p.z);
  } else if (fabsf(yaw_norm(e->a.yaw - e->b.yaw)) > 0.01f) {
    snprintf(out, (size_t)cap, "转梯子 #%d 朝向 %.0f° -> %.0f°", e->id, e->a.yaw, e->b.yaw);
  } else if (e->a.flags != e->b.flags) {
    snprintf(out, (size_t)cap, "梯子 #%d 影响对象：%s -> %s", e->id,
             (e->a.flags & 2) ? "人机+玩家" : "仅人机",
             (e->b.flags & 2) ? "人机+玩家" : "仅人机");
  } else {
    snprintf(out, (size_t)cap, "改梯子 #%d 尺寸 %.1f×%.1f×%.1f -> %.1f×%.1f×%.1f",
             e->id, e->a.w, e->a.h, e->a.d, e->b.w, e->b.h, e->b.d);
  }
}

/* 按槽位找同一根梯子；槽位被换过就按坐标找（0.2 m 内）。 */
static CLIMB* climb_match(int slot, const CLIMB_SNAP* s) {
  CLIMB* c;
  int i;
  if (!s) return 0;
  c = climb_at(slot);
  if (c && nav_d2(&c->p, &s->p) <= 0.04f) return c;
  for (i = 0; i < CLIMB_MAX; i++) {
    c = &g_climb[i];
    if (!c->refGo || !uobj_live(c->refGo)) continue;
    if (nav_d2(&c->p, &s->p) <= 0.04f) return c;
  }
  return 0;
}

static int climb_undo_one(CED* e) {
  CLIMB* c;
  int slot;
  switch (e->kind) {
    case CED_ADD:
      c = climb_match(e->slot, &e->b);
      if (!c) { elog("climbundo: undo add: 找不到梯子 #%d（可能已经删过）", e->id); return 0; }
      slot = climb_slot_of(c);
      e->slot = slot;
      if (!climb_remove_slot(slot)) return 0;
      climb_rebuild_all();              /* 上面叠着的梯子重新找接点 */
      return 1;
    case CED_DEL:
      slot = climb_restore_snap(&e->a, e->slot);
      if (slot < 0) { elog("climbundo: undo del: 没有空槽位，梯子 #%d 放不回来", e->id); return 0; }
      e->slot = slot;
      e->id = g_climb[slot].id;
      return 1;
    case CED_CHG:
      c = climb_match(e->slot, &e->b);
      if (!c) { elog("climbundo: undo change: 找不到梯子 #%d", e->id); return 0; }
      e->slot = climb_slot_of(c);
      climb_apply_snap(c, &e->a);
      e->id = c->id;
      return 1;
    default:
      return 0;
  }
}

static int climb_redo_one(CED* e) {
  CLIMB* c;
  int slot;
  switch (e->kind) {
    case CED_ADD:
      slot = climb_restore_snap(&e->b, e->slot);
      if (slot < 0) { elog("climbundo: redo add: 没有空槽位"); return 0; }
      e->slot = slot;
      e->id = g_climb[slot].id;
      return 1;
    case CED_DEL:
      c = climb_match(e->slot, &e->a);
      if (!c) { elog("climbundo: redo del: 找不到梯子 #%d", e->id); return 0; }
      slot = climb_slot_of(c);
      e->slot = slot;
      if (!climb_remove_slot(slot)) return 0;
      climb_rebuild_all();
      return 1;
    case CED_CHG:
      c = climb_match(e->slot, &e->a);
      if (!c) { elog("climbundo: redo change: 找不到梯子 #%d", e->id); return 0; }
      e->slot = climb_slot_of(c);
      climb_apply_snap(c, &e->b);
      e->id = c->id;
      return 1;
    default:
      return 0;
  }
}

/* 撤销一组梯子动作（同 step）。 */
static void climb_undo(void) {
  int n = 0, changed = 0, step;
  char desc[128];
  CED e;
  if (!g_climbEdN) return;
  climb_cancel_modes();             /* 撤销会改对象：先退出移动 / 删除的二次确认 */
  step = g_climbEd[g_climbEdN - 1].step;
  climb_ed_desc(&g_climbEd[g_climbEdN - 1], desc, sizeof desc);
  while (g_climbEdN > 0 && n < 64 && g_climbEd[g_climbEdN - 1].step == step) {
    e = g_climbEd[--g_climbEdN];
    if (climb_undo_one(&e)) changed++;
    if (g_climbRedoN < CLIMB_ED_MAX) g_climbRedo[g_climbRedoN++] = e;
    n++;
  }
  if (changed) { editor_dirty_mk(); g_visDirty = 1; overlay_refresh(); }
  wp_hint("撤销 %d 个梯子动作（%s）：%s", n, desc, changed ? "已生效" : "没有变化");
  if (changed) toast_ok("已撤销 %d 个梯子动作：%s", n, desc);
  else toast_bad("撤销了 %d 个梯子动作，但没有变化（%s）", n, desc);
  elog("climbundo: undo %d action(s), %d applied, %d left (redo=%d)",
       n, changed, g_climbEdN, g_climbRedoN);
}

static void climb_redo(void) {
  int n = 0, changed = 0, step;
  char desc[128];
  CED e;
  if (!g_climbRedoN) return;
  climb_cancel_modes();
  step = g_climbRedo[g_climbRedoN - 1].step;
  climb_ed_desc(&g_climbRedo[g_climbRedoN - 1], desc, sizeof desc);
  while (g_climbRedoN > 0 && n < 64 && g_climbRedo[g_climbRedoN - 1].step == step) {
    e = g_climbRedo[--g_climbRedoN];
    if (climb_redo_one(&e)) changed++;
    if (g_climbEdN < CLIMB_ED_MAX) g_climbEd[g_climbEdN++] = e;
    n++;
  }
  if (changed) { editor_dirty_mk(); g_visDirty = 1; overlay_refresh(); }
  wp_hint("恢复 %d 个梯子动作（%s）：%s", n, desc, changed ? "已生效" : "没有变化");
  if (changed) toast_ok("已重做 %d 个梯子动作：%s", n, desc);
  else toast_bad("重做了 %d 个梯子动作，但没有变化（%s）", n, desc);
  elog("climbundo: redo %d action(s), %d applied, %d left (redo=%d)",
       n, changed, g_climbEdN, g_climbRedoN);
}
/* ---- 统一入口：点图 / 标记 / 梯子共用一个步号，撤销永远反做「最近那一步」---- */
int ed_top_nav(void) { return g_nedN > 0 ? g_ned[g_nedN - 1].grp : -1; }
int ed_top_mke(void) { return g_mkeN > 0 ? g_mke[g_mkeN - 1].step : -1; }
void ed_undo(void) {
  int cn = g_nedN > 0 ? g_ned[g_nedN - 1].grp : -1;
  int cm = g_mkeN > 0 ? g_mke[g_mkeN - 1].step : -1;
  int cc = g_climbEdN > 0 ? g_climbEd[g_climbEdN - 1].step : -1;
  int cr = nmrect_undo_step();
  if (cn < 0 && cm < 0 && cc < 0 && cr < 0) {
    wp_hint("撤销：没有可撤销的编辑");
    toast_bad("没有可撤销的编辑");
    elog("naved: nothing to undo");
    return;
  }
  /* 四套栈里取步号最大的 = 最近那一步；同一步号时补块优先，其次梯子 / 点图。 */
  if (cr >= cn && cr >= cm && cr >= cc) nmrect_undo();
  else if (cc >= cm && cc >= cn) climb_undo();
  else if (cm > cn) mke_undo();
  else nav_undo();
}
void ed_redo(void) {
  int a = g_redoN > 0 ? (g_redo[g_redoN - 1].grp > 0 ? g_redo[g_redoN - 1].grp : 0) : 0x7fffffff;
  int b = g_mkeRedoN > 0 ? g_mkeRedo[g_mkeRedoN - 1].step : 0x7fffffff;
  int c = g_climbRedoN > 0 ? g_climbRedo[g_climbRedoN - 1].step : 0x7fffffff;
  int d = nmrect_redo_step();
  if (d < 0) d = 0x7fffffff;
  if (a == 0x7fffffff && b == 0x7fffffff && c == 0x7fffffff && d == 0x7fffffff) {
    wp_hint("恢复：没有可恢复的编辑");
    toast_bad("没有可重做的编辑");
    elog("naved: nothing to redo");
    return;
  }
  /* 重做从最早被撤销的那一步开始：四套重做栈里取步号最小的。 */
  if (d <= a && d <= b && d <= c) nmrect_redo();
  else if (c < a && c < b) climb_redo();
  else if (b < a) mke_redo();
  else nav_redo();
}

/* 删掉自己加的点时，把清单里对应的 node add / 相关边一起摘掉。
 * 否则重进图会先 node del 再 node add，点又活过来（空白底图尤其明显）。
 * 摘掉的条目同时抄进 g_lastDrop：以前只摘不记，用户按「撤销一步」会弹到更早的
 * 一步去撤别的，删掉的点永远回不来（2026-11-26 用户报的「撤销没撤回来」）。 */
int nav_drop_add(const V3* p) {
  int i, j = 0, hit = 0;
  g_lastDrop.n = 0;
  g_lastDrop.step = g_edStep;
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    int isAdd = (e->kind == NADD && nav_d2(&e->a, p) <= 0.0025f);
    int isEdge = (e->kind == EADD || e->kind == EDEL || e->kind == NMOVE) &&
                 (nav_d2(&e->a, p) <= 0.0025f || nav_d2(&e->b, p) <= 0.0025f);
    if (isAdd || isEdge) {
      if (isAdd) hit = 1;
      if (g_lastDrop.n < NAVDROP_SLOTS) g_lastDrop.e[g_lastDrop.n++] = *e;
      continue;
    }
    g_ned[j++] = *e;
  }
  g_nedN = j;
  return hit;
}
/* 删跳链：把点图日志里对应那条 jump add 摘掉，重进图 nav_apply_jumps 就不会再建。
 * 只按起点坐标匹配（jump add 的第一个点就是起跳点，标记 m.p 也是它）。 */
int nav_drop_jump(const V3* takeoff) {
  int i, j = 0, hit = 0;
  memset(&g_lastJump, 0, sizeof g_lastJump);
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    if (e->kind == JADD && nav_d2(&e->a, takeoff) <= 0.0025f) {
      if (!hit) g_lastJump = *e;      /* 撤销「删跳链」要把落点/参数带回来 */
      hit = 1;
      continue;
    }
    g_ned[j++] = *e;
  }
  if (!hit) return 0;
  g_nedN = j;
  editor_dirty_nav();         /* 2026-11-25：删跳链也只改内存，Ctrl+S 才落盘 */
  return 1;
}
/* 记录一条编辑：只改内存 / 当前图，Ctrl+S 才落盘（2026-11-25 用户要求） */
void nav_push(int kind, const V3* a, const V3* b) {
  NAVED* e;
  if (g_nedN >= NAV_ED_MAX) { elog("naved: edit list full"); return; }
  e = &g_ned[g_nedN++];
  e->kind = kind;
  e->dir = 0;
  e->jct0 = -1.0f;
  e->jct1 = -1.0f;
  e->jctb = -1;                 /* 菜单里手建的跳链没有蹲信息 */
  e->crouch = 0;                /* 菜单里手加的点不是蹲着走过来的（2026-12-03） */
  e->jspeed = 0.0f;             /* 不做速度要求 */
  e->jacc = 0.0f;               /* 不做方向要求 */
  e->jdir = 0;                  /* 沿 A->B */
  e->a = *a;
  if (b) e->b = *b; else memset(&e->b, 0, sizeof(e->b));
  e->grp = g_edStep;
  g_redoN = 0;
  g_mkeRedoN = 0;             /* 有新的编辑动作：三套重做栈一起作废 */
  g_climbRedoN = 0;
  editor_dirty_nav();
}
void nav_push_dir(int kind, const V3* a, const V3* b, int dir) {
  nav_push(kind, a, b);        /* 内部已 mark dirty；dir 补齐后不需要再存一次 */
  if (g_nedN > 0) g_ned[g_nedN - 1].dir = dir;
}
