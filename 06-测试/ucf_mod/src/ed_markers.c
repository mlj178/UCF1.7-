/* ed_markers.c - 标记表（蹲守点 / 守卫点 / 守卫区 / 跳链 / 标签 / 入口 / 逃跑点）与 markers.txt 读写
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_markers.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static P  g_aidMk[MAX_AID];

/* 槽位占用表：g_aidMk 里存的是「marker 下标」，下标 0 和「空槽」都是 0，分不清；
 * 单独记一份，删区/换图时清掉，重建时才不会互相覆盖。 */
static unsigned char g_aidUsed[MAX_AID];

/* ---- 本文件内部用的前置声明 ---- */
static void mk_vis_move(const MK* m);
static int area_fields_ok(P comp);
static void area_register(P comp);
static void refresh_area_guard_dirs(int parent);
static int list_drop_item(P list, P item);
static void jump_unregister(P comp);
static void marker_unregister(MK* m);


/* 方向向量 → 角度（0=北=-Z，90=东=+X）。和朝向工具同一套约定。 */
float yaw_of_dir(const V3* d) {
  float y;
  if (!d) return YAW_NONE;
  if (fabsf(d->x) < 1e-4f && fabsf(d->z) < 1e-4f) return YAW_NONE;   /* 正上/正下：没有水平朝向 */
  y = atan2f(d->x, -d->z) * 57.29578f;
  if (y < 0.0f) y += 360.0f;
  if (y >= 360.0f) y -= 360.0f;
  return y;
}
/* 角度 → 水平单位方向（y 恒 0） */
void dir_of_yaw(float yaw, V3* out) {
  float r = yaw / 57.29578f;
  out->x = sinf(r); out->y = 0.0f; out->z = -cosf(r);
}

float yaw_norm(float yaw) {
  float y = fmodf(yaw, 360.0f);
  if (y < 0.0f) y += 360.0f;
  return y;
}
/* 八分区中文名：北 / 东北 / 东 …，菜单里写「东北 42°」 */
const char* yaw_zh(float yaw) {
  static const char* const cn[8] = { "北","东北","东","东南","南","西南","西","西北" };
  float a;
  int b;
  if (yaw <= YAW_NONE + 1.0f) return "未知";
  a = yaw_norm(yaw) + 22.5f;
  b = (int)(a / 45.0f) % 8;
  return cn[(b < 0) ? 0 : (b > 7 ? 7 : b)];
}

/* ---- marker store ------------------------------------------------------- */
/* 标记球（markers.txt 里的蹲守点 / 守卫点 / 守卫区 / 跳链 / 标签区长得像"小圆球"的
 * 那个可视化物体）的显隐。2026-11-26 用户要求：球必须跟着可视化总开关走，不能是两套。
 * 规则：Ctrl+V 开 且 Ctrl+0 开 → 显示；任一关掉 → 藏起来。
 * 为什么取交集：Ctrl+V 是"整个场景要干净"的总闸，Ctrl+0 只是"编辑时单独把球收掉"
 * 的细开关，各自都要管用。 */
void mk_vis_apply(void) {
  if (ucf_user_mode()) return;
  int i;
  for (i = 0; i < g_n; i++) {
    P v = g_mk[i].vis;
    int on = g_visOn ? 1 : 0;
    if (!v || !uobj_live(v)) continue;
    if (g_mk[i].type == MT_ENTRY) on = on && g_visEntry;
    else if (g_mk[i].type == MT_ESCAPE) on = on && g_visEscape;
    UCF_SET_ACTIVE(v, (unsigned char)on, 0);
  }
}

int add_mk(int type, V3 p, int aid, int parent, int prm, P go, P comp, P vis) {
  MK* m;
  int on;
  if (g_n >= MAXM) { elog("marker store full (%d)", MAXM); return 0; }
  m = &g_mk[g_n];
  m->type = type; m->p = p; m->aid = aid; m->parent = parent; m->prm = prm;
  m->yaw = YAW_NONE;      /* 有朝向的类型由 make_* 自己填（蹲守点 / 守卫点） */
  m->always = 0;          /* 蹲守点由 make_crouch 按菜单选择填；其他类型保持 0 */
  m->go = go; m->comp = comp; m->vis = vis;
  g_n++;
  /* 新点的球也要按当前两个开关摆好：Ctrl+V 关着时建点不能在场景里冒出一个球。
   * 只处理这一个（不调 mk_vis_apply）：读图时几百个点逐个进来，全量刷 = 几十万次
   * SetActive，白等。 */
  on = g_visOn ? 1 : 0;
  if (type == MT_ENTRY) on = on && g_visEntry;
  else if (type == MT_ESCAPE) on = on && g_visEscape;
  if (vis && !on) UCF_SET_ACTIVE(vis, 0, 0);
  g_visDirty = 1;      /* 新建标记后让可视化/计数下一帧重读 */
  return 1;
}

/* 把标记的可视化小球挪到 m->p（spawn_vis 统一把球放在 p.y + 0.45）。
 * 入口 / 逃跑点没有自己的 GameObject（go = 0，数据在区的数组里），
 * 整体移动时球只能靠这里单独挪。 */
static void mk_vis_move(const MK* m) {
  P tr;
  V3 v;
  if (!m || !m->vis || !uobj_live(m->vis)) return;
  tr = get_tr(m->vis);
  if (!tr) return;
  v.x = m->p.x;
  v.y = m->p.y + 0.45f;
  v.z = m->p.z;
  ((set_pos_t)RVA(R_SET_POS))(tr, v, 0);
}
int write_zoom(P comp, const V3* p, float yaw) {
  V3 d, t;
  P arr;
  unsigned h = 0;
  if (!comp || !p) return 0;
  if (yaw <= YAW_NONE + 1.0f) return 0;
  if (!mem_ok(comp, 0x14)) return 0;
  dir_of_yaw(yaw, &d);
  t.x = p->x + d.x * DIR_RANGE;
  t.y = p->y;
  t.z = p->z + d.z * DIR_RANGE;
  arr = vec3_arr_new(&t, 1);
  if (!arr) return 0;
  if (x_gchandle_new) h = x_gchandle_new(arr, 0);          /* 写字段期间先钉住 */
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(comp, (char*)comp + 0x10, arr);
  *(P*)((char*)comp + 0x10) = arr;
  if (h && x_gchandle_free) x_gchandle_free((P)(size_t)h);
  return 1;
}
int read_zoom(P comp, const V3* p, float* out, int cap) {
  P arr;
  int n, i, k = 0;
  if (!comp || !p || !out || cap <= 0) return 0;
  if (!mem_ok(comp, 0x14)) return 0;
  arr = *(P*)((char*)comp + 0x10);
  if (!arr || !mem_ok(arr, 0x14)) return 0;
  n = *(int*)((char*)arr + 0x0C);
  if (n <= 0 || n > 64) return 0;
  if (!mem_ok((char*)arr + 0x10, (size_t)n * 12)) return 0;
  for (i = 0; i < n && k < cap; i++) {
    V3 v = *(V3*)((char*)arr + 0x10 + i * 12);
    V3 d;
    float y;
    d.x = v.x - p->x; d.y = 0.0f; d.z = v.z - p->z;
    if (d.x * d.x + d.z * d.z < 0.25f) continue;           /* 目标贴在点上：没有意义 */
    y = yaw_of_dir(&d);
    if (y <= YAW_NONE + 1.0f) continue;
    if (k > 0 && fabsf(y - out[0]) < 2.0f) continue;       /* 和主方向重复（并入口点常见） */
    out[k++] = y;
  }
  return k;
}

/* 原生 Team：0=BL（潜伏者 / 幽灵）、1=GR（保卫者）、2=Neutral（中立）。
 * 球色是编辑器可视化：红 / 蓝 / 黄；中立写原生 team=2，不另造阵营。 */
int crouch_ball_slot(int team) {
  if (team == CROUCH_TEAM_GR) return CROUCH_BALL_BLUE;
  if (team == CROUCH_TEAM_NT) return CROUCH_BALL_NEUTRAL;
  return CROUCH_BALL_RED;
}
int crouch_team_of_brush(int brush) {
  if (brush == WP_BRUSH_CROUCH_BLUE) return CROUCH_TEAM_GR;
  if (brush == WP_BRUSH_CROUCH_NEUTRAL) return CROUCH_TEAM_NT;
  return CROUCH_TEAM_BL;
}
const char* crouch_ball_name(int ball_slot) {
  if (ball_slot == CROUCH_BALL_BLUE) return "蓝球";
  if (ball_slot == CROUCH_BALL_NEUTRAL) return "黄球";
  return "红球";
}
const char* crouch_team_label(int team) {
  if (team == CROUCH_TEAM_GR) return "蓝球（保卫者）";
  if (team == CROUCH_TEAM_NT) return "黄球（中立）";
  return "红球（潜伏者）";
}

int make_crouch(V3 p, float yaw, int team, int ball_slot, int always) {
  P go, comp;
  if (team < CROUCH_TEAM_BL || team > CROUCH_TEAM_NT) team = CROUCH_TEAM_BL;   /* 只接受原生 0/1/2 */
  if (ball_slot != CROUCH_BALL_RED && ball_slot != CROUCH_BALL_BLUE && ball_slot != CROUCH_BALL_NEUTRAL)
    ball_slot = CROUCH_BALL_RED;   /* 球色只认红 / 蓝 / 黄三档 */
  always = always ? 1 : 0;
  go = new_go("UCF_CrouchPos");
  if (!go) return 0;
  UCF_SET_ACTIVE(go, 0, 0);
  comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_crouchType, 0);
  if (!comp) { elog("crouch: AddComponent failed"); return 0; }
  /* team 要在激活对象（触发 Awake → AddToSpareList）之前写：Awake 按它收进
   * SpareList_BL（0）或 SpareList_GR（1），写晚了人机两边都抽不到。 */
  *(int*)((char*)comp + 0x0C) = team;
  *(unsigned char*)((char*)comp + 0x21) = (unsigned char)always;   /* 原生 Bot_CrouchPos.always：普通 0 / 常驻 1 */
  ((set_pos_t)RVA(R_SET_POS))(get_tr(go), p, 0);
  UCF_SET_ACTIVE(go, 1, 0);
  /* 标记球颜色用调用方传来的球色槽：菜单选红球就红（槽 1），选蓝球就蓝（槽 11）。
   * team 只写给游戏名单，不参与这里选色。 */
  if (!add_mk(1, p, -1, -1, team, go, comp, spawn_vis(p, 0.24f, ball_slot))) return 0;
  g_mk[g_n - 1].yaw = yaw;
  g_mk[g_n - 1].always = always;
  /* 2026-11-27：以前这里不写 zoomPos（null）→ 人机在这个点蹲下后「朝哪架枪」是未定义的。
   * 现在按放置时的相机朝向写一个世界目标点（见文件顶部 zoomPos 说明）。 */
  if (yaw > YAW_NONE + 1.0f && write_zoom(comp, &p, yaw))
    elog("crouch: 朝向 %.0f°（%s）→ zoomPos = p + %.0f m", yaw, yaw_zh(yaw), DIR_RANGE);
  else
    elog("crouch: 朝向未知（不写 zoomPos，人机朝向未定义）");
  elog("crouch #%d at %.2f %.2f %.2f team=%d(%s) ball=%s(slot %d) always=%d(%s) type=%s", g_n, p.x, p.y, p.z, team,
       team == CROUCH_TEAM_GR ? "GR" : (team == CROUCH_TEAM_NT ? "NT" : "BL"),
       crouch_ball_name(ball_slot), ball_slot, always, always ? "常驻" : "普通",
       comp ? type_name(*(P*)comp) : "?");
  overlay_refresh();
  return 1;
}

/* 红 / 蓝升级箱点位（2026-12-01）
 * 箱子不是场景对象：MapManager.Awake 把 pointDic 拆成 SP_RedBox@0x20 / SP_BlueBox@0x24
 * 两个 SpawnPoint[]（元素 16 B = Vector3 + 朝向），另有两个可用索引池
 * IDList_RedBox@0x2C / IDList_BlueBox@0x30。游戏每次掉箱子从索引池随机取一个并移除，
 * 箱子被捡/过期后 ReleaseSupplyBoxPoint 再放回去。
 * 所以这里只记坐标，box_apply() 负责把坐标并进数组并把索引池补成 0..n-1。 */
int make_box(int isBlue, V3 p) {
  int t = isBlue ? MT_BLUEBOX : MT_REDBOX;
  if (!add_mk(t, p, -1, -1, isBlue, 0, 0, spawn_vis(p, 0.30f, isBlue ? 12 : 11))) return 0;
  elog("%s #%d at %.2f %.2f %.2f（进图后由 box_apply 并进 MapManager）",
       isBlue ? "bluebox" : "redbox", g_n, p.x, p.y, p.z);
  overlay_refresh();
  return 1;
}

/* 守卫区四个数组补成空数组：null 会让 Bot_NanoGuardPos.Init() 的 AddRange 抛异常。
 * （GetRandomEscapePos / GetNeighborArea / GetEscapeArea 本身判空，空数组语义相同。） */
static int area_fields_ok(P comp) {
  P a;
  if (!comp) return 0;
  if (!mem_ok(comp, 0x20)) { elog("area: 组件不可读"); return 0; }
  if (!*(P*)((char*)comp + 0x0C)) {                       /* entrancePos */
    if (!(a = vec3_arr_new(0, 0))) return 0;
    *(P*)((char*)comp + 0x0C) = a;
    elog("area: entrancePos 补空数组（运行时 AddComponent 不会初始化它）");
  }
  if (!*(P*)((char*)comp + 0x14)) {                       /* neighborAreas */
    if (!g_areaCls || !x_array_new || !(a = x_array_new(g_areaCls, 0))) return 0;
    *(P*)((char*)comp + 0x14) = a;
  }
  if (!*(P*)((char*)comp + 0x18)) {                       /* escapeAreas */
    if (!g_areaCls || !x_array_new || !(a = x_array_new(g_areaCls, 0))) return 0;
    *(P*)((char*)comp + 0x18) = a;
  }
  if (!*(P*)((char*)comp + 0x1C)) {                       /* escapePos */
    if (!(a = vec3_arr_new(0, 0))) return 0;
    *(P*)((char*)comp + 0x1C) = a;
  }
  if (!*(P*)((char*)comp + 0x10)) {                       /* posList（.ctor 里 new 的） */
    elog("area: posList 是 null（.ctor 没跑？），不能挂守卫点");
    return 0;
  }
  return 1;
}

/* 点位被删空后，游戏在 GetPos 里会自己把守卫区从 SpareAreaList 摘掉；
 * 之后再加点要登记回去，不然人机永远看不到这个区。已在列表里就不重复加。 */
static void area_register(P comp) {
  P f, l = 0;
  if (!comp || !g_areaCls || !x_class_get_field_from_name || !x_field_static_get_value) return;
  f = x_class_get_field_from_name(g_areaCls, "SpareAreaList");
  if (!f) return;
  x_field_static_get_value(f, &l);
  if (!l) return;
  list_add_via(g_nareaListAdd, l, comp, "area: SpareAreaList");
}

int make_area_aid(int scale10, V3 p, int aid) {
  P go, comp, box;
  V3 sc;
  float s = scale10 / 10.0f;
  if (aid < 0 || aid >= MAX_AID) { elog("area: bad aid=%d", aid); return 0; }
  if (g_aidUsed[aid]) {
    /* 老版本存的文件里可能出现重复 aid（删区后 g_areaCount 被减过）。
     * 这种情况下另分配一个空槽，别把别的区的槽位覆盖掉。 */
    elog("area: aid=%d 已被占用，改用新槽位", aid);
    for (aid = 0; aid < MAX_AID && g_aidUsed[aid]; aid++) ;
    if (aid >= MAX_AID) { elog("area limit %d", MAX_AID); return 0; }
  }
  if (s < 1.0f) s = 1.0f;
  go = new_go("UCF_GuardArea");
  if (!go) return 0;
  /* 先不激活：Awake 会 GetComponentsInChildren 数子物体并登记 SpareAreaList。
   * 现在还没字段/没点位就 Awake，人机就会拿到一个 posList 空的守卫区。 */
  UCF_SET_ACTIVE(go, 0, 0);
  sc.x = s; sc.y = s; sc.z = s;
  ((set_scale_t)RVA(R_SET_SCALE))(get_tr(go), sc, 0);
  ((set_pos_t)RVA(R_SET_POS))(get_tr(go), p, 0);
  comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_areaType, 0);
  if (!comp) { elog("area: AddComponent failed"); return 0; }
  if (!area_fields_ok(comp)) { elog("area: 字段补不齐，放弃新建守卫区"); return 0; }
  if (g_boxType) {
    box = ((addcomp_t)RVA(R_ADDCOMP))(go, g_boxType, 0);
    if (box) ((set_trigger_t)RVA(R_IS_TRIGGER))(box, 1, 0);
    else elog("area: BoxCollider add failed");
  }
  g_aidMk[aid] = (P)(g_n);
  g_aidUsed[aid] = 1;
  g_areaLive[aid] = 0;
  if (aid >= g_areaCount) g_areaCount = aid + 1;   /* 上界：下一个新区的默认 aid */
  if (!add_mk(3, p, aid, -1, scale10, go, comp, spawn_vis(p, 0.42f, 3))) return 0;
  g_curArea = g_n - 1;
  elog("area #%d (aid=%d scale=%.1f) at %.2f %.2f %.2f -> current（等第一个守卫点再激活）",
       g_n - 1, aid, s, p.x, p.y, p.z);
  overlay_refresh();
  return 1;
}

int make_area(int scale10, V3 p) {
  int aid = g_areaCount;
  if (aid >= MAX_AID) { elog("area limit %d", MAX_AID); return 0; }
  while (aid < MAX_AID && g_aidUsed[aid]) aid++;     /* 兜底：跳过被占的槽 */
  if (aid >= MAX_AID) { elog("area limit %d", MAX_AID); return 0; }
  return make_area_aid(scale10, p, aid);
}

int make_nanopos(int aid, V3 p, int safety, float yaw) {
  P go, comp, areaGo, areaComp, areaTr, tr, list, za;
  int parent, live, entN;
  (void)yaw;                 /* 2026-11-28：守卫点不再自带方向，靠 area.entrancePos */
  if (aid < 0 || aid >= g_areaCount) { elog("nanopos: no area aid=%d", aid); return 0; }
  parent = (int)(INT_PTR)g_aidMk[aid];
  if (parent < 0 || parent >= g_n || g_mk[parent].type != 3) { elog("nanopos: bad parent aid=%d", aid); return 0; }
  areaGo = g_mk[parent].go;
  areaComp = g_mk[parent].comp;
  if (!areaGo || !uobj_live(areaGo) || !areaComp || !uobj_live(areaComp)) {
    elog("nanopos: 守卫区对象已销毁 aid=%d（先重新建区）", aid);
    return 0;
  }
  if (!area_fields_ok(areaComp)) { elog("nanopos: 守卫区字段补不齐 aid=%d", aid); return 0; }
  go = new_go("UCF_NanoGuardPos");
  if (!go) return 0;
  UCF_SET_ACTIVE(go, 0, 0);
  comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_posType, 0);
  if (!comp) { elog("nanopos: AddComponent failed"); return 0; }
  if (!mem_ok(comp, 0x20)) { elog("nanopos: 组件不可读"); return 0; }
  *(int*)((char*)comp + 0x1C) = safety;                 /* _safety */
  /* 2026-11-28 用户要求：守卫点不再自带方向，改成和原生一样靠 area.entrancePos。
   * Init() 会做 zoomPos = own(空) + entrancePos；没有入口时先自动补一个区中心入口，
   * 否则 zoomPos 空，GetRandomZoomPos() 按下标取会出问题。 */
  entN = vec3_arr_count(*(P*)((char*)areaComp + 0x0C));
  if (entN <= 0) {
    V3 c = g_mk[parent].p;
    if (make_entrance(aid, c))
      elog("nanopos: 区 aid=%d 没有入口，自动补区中心入口（只当张望目标）", aid);
    entN = vec3_arr_count(*(P*)((char*)areaComp + 0x0C));
  }
  za = vec3_arr_new(0, 0);          /* 自己的方向留空：不再写单点 yaw */
  if (!za) { elog("nanopos: zoomPos 分配失败"); return 0; }
  *(P*)((char*)comp + 0x10) = za;
  areaTr = get_tr(areaGo);
  tr = get_tr(go);
  if (areaTr && tr) ((set_parent_t)RVA(R_SET_PARENT))(tr, areaTr, 0, 0);
  if (tr) ((set_pos_t)RVA(R_SET_POS))(tr, p, 0);
  /* Init 只做 area= 和 zoomPos = own(空) + entrancePos；入口已经保证至少 1 个。 */
  ((pos_init_t)RVA(R_POS_INIT))(comp, areaComp, 0);
  if (vec3_arr_count(*(P*)((char*)comp + 0x10)) <= 0) {
    /* 入口数组仍是空（自动补入口失败 / 被删光）：给一个正北兜底，至少不空。 */
    write_zoom(comp, &p, 0.0f);
    elog("nanopos: 区 aid=%d 没有可用入口，方向兜底正北", aid);
  }
  UCF_SET_ACTIVE(go, 1, 0);
  list = *(P*)((char*)areaComp + 0x10);
  live = (aid >= 0 && aid < MAX_AID) ? g_areaLive[aid] : 0;
  if (!live) {
    /* 第一个守卫点：现在才激活守卫区。Awake 的 GetComponentsInChildren 会把刚挂上的
     * 子点收进 posList，同时把自己登记进 SpareAreaList —— 一步到位且不会重复。 */
    UCF_SET_ACTIVE(areaGo, 1, 0);
    if (aid < MAX_AID) g_areaLive[aid] = 1;
    /* 兜底 1：GetComponentsInChildren 没收到这个点（比如激活前子物体刚挂上、
     * 层级还没刷新）就自己挂一次，绝不让守卫区带着空 posList 注册进去。 */
    if (list_count(list) == 0)
      list_add_via(g_nposListAdd, list, comp, "nanopos: posList(Awake 没收到)");
    /* 兜底 2：Awake 没登记成功时补一次（已在列表里会判重） */
    area_register(areaComp);
    elog("area aid=%d 激活（第一个守卫点）posList=%d", aid, list_count(list));
  } else {
    /* Awake 只在激活那一刻数一遍子物体；之后新建的点得自己挂进 posList，
     * 否则 Bot 的 Bot_NanoGuardArea.GetPos() 永远看不到这个点。 */
    list_add_via(g_nposListAdd, list, comp, "nanopos: posList");
    if (list_count(list) == 0) area_register(areaComp);   /* 删空过的区补登记 */
  }
  if (!add_mk(2, p, aid, parent, safety, go, comp, spawn_vis(p, 0.32f, 2))) return 0;
  g_mk[g_n - 1].yaw = YAW_NONE;      /* 守卫点不再有自己的方向 */
  elog("nanopos #%d at %.2f %.2f %.2f aid=%d safety=%d areaPosList=%d（方向靠入口）",
       g_n, p.x, p.y, p.z, aid, safety, list_count(*(P*)((char*)areaComp + 0x10)));
  overlay_refresh();
  return 1;
}

/* 守卫区的 entrancePos / escapePos：两个只是 Vector3[]，游戏不帮扩容。
 * 入口只影响“站到守卫点后往哪看”（Bot_NanoGuardPos.Init 会把它并进 zoomPos），
 * 不决定从哪进区；逃跑点是被压时 GetRandomEscapePos() 随机取的落点。 */
int area_marker_of_aid(int aid) {
  int parent;
  if (aid < 0 || aid >= MAX_AID || !g_aidUsed[aid]) return -1;
  parent = (int)(INT_PTR)g_aidMk[aid];
  if (parent < 0 || parent >= g_n || g_mk[parent].type != MT_AREA) return -1;
  return parent;
}

/* 守卫区编号 A/B/C…：按 aid 升序（= 新建顺序）数还活着的区，所以永远从 A 开始、
 * 没有空号；删掉中间一个区，后面的字母顺延。编号只对 g_mk 里我们自己建的区生效，
 * 原生守卫区不在这张表里（也不能在这里编辑）。cap >= 2（"A"），多字母要 cap >= 3。 */
int area_letter(int ai, char* out, int cap) {
  int aid, i, k = 0;
  if (!out || cap < 2) return 0;
  out[0] = 0;
  if (ai < 0 || ai >= g_n || g_mk[ai].type != MT_AREA) return 0;
  aid = g_mk[ai].aid;
  if (aid < 0 || aid >= MAX_AID || !g_aidUsed[aid]) return 0;
  for (i = 0; i < aid; i++) if (g_aidUsed[i]) k++;
  if (k < 26) {
    out[0] = (char)('A' + k);
    out[1] = 0;
    return 1;
  }
  if (cap < 3) return 0;
  k -= 26;
  out[0] = (char)('A' + (k / 26) % 26);
  out[1] = (char)('A' + k % 26);
  out[2] = 0;
  return 1;
}

/* 这个守卫区下面挂了多少个守卫点（g_mk 的 parent 指向区下标）。 */
int area_guard_count(int ai) {
  int i, c = 0;
  if (ai < 0 || ai >= g_n || g_mk[ai].type != MT_AREA) return 0;
  for (i = 0; i < g_n; i++)
    if (g_mk[i].type == MT_NANOPOS && g_mk[i].parent == ai) c++;
  return c;
}

/* 这个 aid 槽位还活着吗（菜单和头顶标签按 aid 升序遍历用）。 */
int area_aid_live(int aid) {
  return (aid >= 0 && aid < MAX_AID && g_aidUsed[aid]) ? 1 : 0;
}

/* 入口点变了以后，已有守卫点的 zoomPos 已经按旧入口算过；重算一遍，
 * 让新入口立刻参与“往哪看”。自己那一个方向从 g_mk[].yaw 恢复。 */
static void refresh_area_guard_dirs(int parent) {
  P areaComp;
  int i, n = 0;
  if (parent < 0 || parent >= g_n || g_mk[parent].type != MT_AREA) return;
  areaComp = g_mk[parent].comp;
  if (!areaComp || !uobj_live(areaComp)) return;
  for (i = 0; i < g_n; i++) {
    P comp, empty;
    if (g_mk[i].type != MT_NANOPOS || g_mk[i].parent != parent) continue;
    comp = g_mk[i].comp;
    if (!comp || !uobj_live(comp)) continue;
    if (vec3_arr_count(*(P*)((char*)areaComp + 0x0C)) > 0) {
      /* 守卫点自己的方向留空，Init 只并 area.entrancePos */
      empty = vec3_arr_new(0, 0);
      if (!empty) continue;
      *(P*)((char*)comp + 0x10) = empty;
      ((pos_init_t)RVA(R_POS_INIT))(comp, areaComp, 0);
    } else {
      /* 入口被删光：保留一个正北兜底，别让 zoomPos 空 */
      if (!write_zoom(comp, &g_mk[i].p, 0.0f)) continue;
    }
    n++;
  }
  if (n) elog("entrance: refreshed %d guard pos direction(s) for area #%d", n, parent);
}

/* 2026-11-28 用户要求：整体移动守卫区 —— 区 + 区下的守卫点 / 入口 / 逃跑点一起平移。
 * 顺序固定：先移区 transform，再同步子物体和可视化球，最后平移两个世界坐标数组。
 * 反过来先把子物体挪过去、再挪区，守卫点（区的子节点）会被二次位移。
 * 只处理我们自己建的区（g_mk 里的 MT_AREA）；原生区不在表里，保持只读。 */
int area_move_whole(int ai, const V3* to) {
  V3 old, d;
  int i, n = 0;
  P areaGo, areaComp;
  if (ai < 0 || ai >= g_n || g_mk[ai].type != MT_AREA || !to) return 0;
  areaGo = g_mk[ai].go;
  areaComp = g_mk[ai].comp;
  if (!areaGo || !uobj_live(areaGo) || !areaComp || !uobj_live(areaComp)) {
    elog("areamove: 守卫区对象不可用（aid=%d）", g_mk[ai].aid);
    return 0;
  }
  old = g_mk[ai].p;
  d.x = to->x - old.x;
  d.y = to->y - old.y;
  d.z = to->z - old.z;
  if (fabsf(d.x) < 0.001f && fabsf(d.y) < 0.001f && fabsf(d.z) < 0.001f) {
    elog("areamove: 目标位置和现在一样，跳过");
    return 0;
  }
  /* 1) 区本体（BoxCollider 跟 transform 走） */
  g_mk[ai].p = *to;
  if (get_tr(areaGo)) ((set_pos_t)RVA(R_SET_POS))(get_tr(areaGo), *to, 0);
  mk_vis_move(&g_mk[ai]);
  /* 2) 区下的守卫点 / 入口 / 逃跑点：g_mk 位置 + 子物体 + 球 */
  for (i = 0; i < g_n; i++) {
    V3 np;
    if (i == ai || g_mk[i].parent != ai) continue;
    g_mk[i].p.x += d.x;
    g_mk[i].p.y += d.y;
    g_mk[i].p.z += d.z;
    np = g_mk[i].p;
    if (g_mk[i].go && uobj_live(g_mk[i].go) && get_tr(g_mk[i].go))
      ((set_pos_t)RVA(R_SET_POS))(get_tr(g_mk[i].go), np, 0);
    mk_vis_move(&g_mk[i]);
    n++;
  }
  /* 3) 入口 / 逃跑点数组是游戏真正读的世界坐标，必须一起平移 */
  (void)vec3_arr_shift(areaComp, 0x0C, &d);    /* entrancePos */
  (void)vec3_arr_shift(areaComp, 0x1C, &d);    /* escapePos */
  /* 4) 入口挪了，守卫点的 zoomPos（Init 时从 entrancePos 算）重刷一遍 */
  refresh_area_guard_dirs(ai);
  g_visDirty = 1;
  elog("areamove: 守卫区 aid=%d (%.2f %.2f %.2f) -> (%.2f %.2f %.2f) Δ=(%.2f %.2f %.2f)，子项 %d",
       g_mk[ai].aid, old.x, old.y, old.z, to->x, to->y, to->z, d.x, d.y, d.z, n);
  return 1;
}

int make_entrance(int aid, V3 p) {
  int parent = area_marker_of_aid(aid);
  P areaComp;
  if (parent < 0) { elog("entrance: no area aid=%d", aid); return 0; }
  areaComp = g_mk[parent].comp;
  if (!areaComp || !uobj_live(areaComp) || !area_fields_ok(areaComp)) {
    elog("entrance: area comp bad aid=%d", aid);
    return 0;
  }
  if (!vec3_arr_push(areaComp, 0x0C, &p)) { elog("entrance: array push failed"); return 0; }
  if (!add_mk(MT_ENTRY, p, aid, parent, 0, 0, areaComp, spawn_vis(p, 0.20f, 4))) return 0;
  g_mk[g_n - 1].yaw = YAW_NONE;
  refresh_area_guard_dirs(parent);
  elog("entrance #%d at %.2f %.2f %.2f aid=%d entrancePos=%d",
       g_n, p.x, p.y, p.z, aid, vec3_arr_count(*(P*)((char*)areaComp + 0x0C)));
  overlay_refresh();
  return 1;
}

int make_escape(int aid, V3 p) {
  int parent = area_marker_of_aid(aid);
  P areaComp;
  if (parent < 0) { elog("escape: no area aid=%d", aid); return 0; }
  areaComp = g_mk[parent].comp;
  if (!areaComp || !uobj_live(areaComp) || !area_fields_ok(areaComp)) {
    elog("escape: area comp bad aid=%d", aid);
    return 0;
  }
  if (!vec3_arr_push(areaComp, 0x1C, &p)) { elog("escape: array push failed"); return 0; }
  if (!add_mk(MT_ESCAPE, p, aid, parent, 0, 0, areaComp, spawn_vis(p, 0.20f, 5))) return 0;
  g_mk[g_n - 1].yaw = YAW_NONE;
  elog("escape #%d at %.2f %.2f %.2f aid=%d escapePos=%d",
       g_n, p.x, p.y, p.z, aid, vec3_arr_count(*(P*)((char*)areaComp + 0x1C)));
  overlay_refresh();
  return 1;
}

/* 准星落点落在哪个守卫区的 3 m 框里（BoxCollider 半宽 1.5 m，留 0.1 m 容差）。
 * 2026-11-26 用户报「加了守卫点为什么没变绿」：日志里点是 -41.6、区中心在 -55.5
 * （14 m 外）还照样挂过去 —— 因为「加守卫点」只认「当前区」（g_curArea = 最后新建
 * 的那个），站多远都往它里面塞。现在改成按落点归区：落在哪个 3 m 框里就挂哪个；
 * 一个都不在才新建区。返回 g_mk 下标，-1 = 不在任何区里。 */
int area_at(const V3* p) {
  int i, best = -1;
  float bestd = 1e30f;
  for (i = 0; i < g_n; i++) {
    float dx, dy, dz, d;
    if (g_mk[i].type != MT_AREA) continue;
    dx = fabsf(p->x - g_mk[i].p.x);
    dy = fabsf(p->y - g_mk[i].p.y);
    dz = fabsf(p->z - g_mk[i].p.z);
    if (dx > 1.6f || dy > 1.6f || dz > 1.6f) continue;   /* 3 m 框外 */
    d = dx + dy + dz;
    if (d < bestd) { bestd = d; best = i; }               /* 落在两个区交界时取近的 */
  }
  return best;
}

/* 从游戏自己的 List<T> 里摘掉一个元素。
 * 不调用 List.Remove：2026-11-17 的闪退就是 SpareAreaList.Remove →
 * ObjectEqualityComparer.IndexOf 碰到被写花的槽位。这里沿用旧守卫区清理
 * 验证过的做法：显式 4 字节读槽位、只在需要时 4 字节搬，
 * 最后改 _size / _version，不碰泛型比较器。 */
static int list_drop_item(P list, P item) {
  P items;
  int n, i, w = 0, cap;
  if (!list || !item || !mem_ok(list, 0x14)) return 0;
  items = *(P*)((char*)list + 0x08);
  n = *(int*)((char*)list + 0x0C);
  if (!items || n <= 0 || n > 20000 || !mem_ok(items, 0x10)) return 0;
  cap = *(int*)((char*)items + 0x0C);
  if (cap <= 0 || n > cap) return 0;
  for (i = 0; i < n; i++) {
    unsigned tmp = 0;
    memcpy(&tmp, (char*)items + 0x10 + i * 4, 4);
    if ((P)tmp == item) continue;          /* 丢掉这一个 */
    if (w != i) memcpy((char*)items + 0x10 + w * 4, &tmp, 4);
    w++;
  }
  if (w == n) return 0;
  *(int*)((char*)list + 0x0C) = w;
  (*(int*)((char*)list + 0x10))++;         /* _version：让游戏的枚举/缓存失效 */
  return 1;
}

/* 跳链销毁前先把它从 Bot_JumpLink.linkDic 里摘掉。
 * GetLink（0x10B2F5E0）只查字典、不判 Unity 假空：TryGetValue 命中就直接返回 1，
 * 所以不摘的话人机会一直拿到这个已销毁的组件 —— 删除看着成功、跳链照用，
 * 重进图也还在（linkDic 是静态字段）。这里用游戏自己的 Dictionary.Remove 搬桶，
 * 不手写字典布局（2026-11-17 的闪退就是手写 List 摘除踩到写花槽位）。
 * 托管异常走 exc 返回，不往 std::terminate 上撞。 */
static void jump_unregister(P comp) {
  P f, dic = 0, startNode;
  void* args[1];
  P exc = 0;
  if (!comp || !g_jumpCls || !x_field_static_get_value) return;
  if (!uobj_live(comp) || !mem_ok(comp, 0x28)) return;
  startNode = *(P*)((char*)comp + 0x20);          /* Bot_JumpLink.startNode */
  f = x_class_get_field_from_name ? x_class_get_field_from_name(g_jumpCls, "linkDic") : 0;
  if (f) x_field_static_get_value(f, &dic);
  if (!dic || !mem_ok(dic, 0x24)) { elog("jump: linkDic 不可读，跳过反登记"); return; }
  if (!startNode) { elog("jump: startNode 还没解析（OnLatePostScan 没跑），跳过反登记"); return; }
  if (!g_linkDicRemove || !x_runtime_invoke) { elog("jump: Dictionary.Remove 没找到，跳过反登记"); return; }
  args[0] = startNode;
  x_runtime_invoke(g_linkDicRemove, dic, args, &exc);
  if (exc) { elog("jump: linkDic.Remove 抛异常（已吞掉）"); return; }
  elog("jump: 已从 linkDic 摘掉 startNode=%p", (void*)startNode);
}

/* Destroy 之前先把组件从游戏的静态池/父列表里摘掉：
 * 否则 SpareList_BL/GR、SpareAreaList、area.posList 里还挂着已销毁的对象，
 * 人机下一次取点会拿到 Unity 假空指针，可视化也会把死点算进数量。 */
static void marker_unregister(MK* m) {
  int ra, rb;
  if (!m || !m->comp || !uobj_live(m->comp)) return;
  if (m->type == 1) {
    ra = list_drop_item(static_obj(g_crouchCls, "SpareList_BL"), m->comp);
    rb = list_drop_item(static_obj(g_crouchCls, "SpareList_GR"), m->comp);
    if (ra || rb) elog("delete: crouch removed from SpareList (%d/%d)", ra, rb);
  } else if (m->type == 2) {
    if (m->parent >= 0 && m->parent < g_n && g_mk[m->parent].type == 3) {
      P area = g_mk[m->parent].comp;
      if (area && uobj_live(area)) {
        P pl = *(P*)((char*)area + 0x10);  /* Bot_NanoGuardArea.posList */
        if (list_drop_item(pl, m->comp)) elog("delete: nanopos removed from area.posList");
      }
    }
  } else if (m->type == MT_ENTRY || m->type == MT_ESCAPE) {
    int parent = m->parent;
    if (parent >= 0 && parent < g_n && g_mk[parent].type == MT_AREA) {
      P area = g_mk[parent].comp;
      int off = (m->type == MT_ENTRY) ? 0x0C : 0x1C;
      if (area && uobj_live(area)) {
        if (vec3_arr_remove(area, off, &m->p))
          elog("delete: %s removed from area aid=%d",
               (m->type == MT_ENTRY) ? "entrancePos" : "escapePos", m->aid);
        else
          elog("delete: %s not found in area aid=%d",
               (m->type == MT_ENTRY) ? "entrancePos" : "escapePos", m->aid);
        if (m->type == MT_ENTRY) refresh_area_guard_dirs(parent);
      }
    }
  } else if (m->type == 3) {
    if (list_drop_item(static_obj(g_areaCls, "SpareAreaList"), m->comp))
      elog("delete: area removed from SpareAreaList");
  } else if (m->type == MT_JUMP) {
    jump_unregister(m->comp);
  }
}

/* drop_nav=0：调用者自己处理点图清单（撤销跳点用，见 mk_kill_jump）。
 * 其余路径一律 1：删跳链时必须把清单里的 jump add 一起摘掉。 */
void del_index_ex(int idx, int drop_nav) {
  MK m;
  int i;
  if (idx < 0 || idx >= g_n) return;
  /* 子项先删，且从后往前：删子项不会移动父项下标。
   * 旧实现先取 &g_mk[idx] 再 kill_children()，数组一左移，指针就指向了别人的
   * 对象——删守卫区时真正销毁的是下一个标记。 */
  for (i = g_n - 1; i > idx; i--) {
    if (g_mk[i].parent == idx) del_index_ex(i, drop_nav);
  }
  m = g_mk[idx];
  marker_unregister(&m);
  if (m.vis) ((destroy_t)RVA(R_DESTROY))(m.vis, 0);
  if (m.go) ((destroy_t)RVA(R_DESTROY))(m.go, 0);
  if (m.type == 3) {
    if (m.aid >= 0 && m.aid < MAX_AID) {
      g_aidMk[m.aid] = 0;
      g_areaLive[m.aid] = 0;
      g_aidUsed[m.aid] = 0;
    }
    /* 不递减 g_areaCount：它是「已分配 aid 的上界」，递减会让下一个新建的守卫区
     * 拿到别的区还在用的 aid（g_aidMk 互相覆盖，后面加的守卫点就挂到错的区上）。
     * 删掉的槽位就空着，用到 MAX_AID 为止。 */
  }
  if (m.type == MT_JUMP && drop_nav) {
    /* 跳链是点图日志的 jump add 建出来的：不摘掉这条，重进图 nav_apply_jumps
     * 会再建一遍，用户看到的就是"删了又回来"。 */
    if (nav_drop_jump(&m.p)) elog("delete: jump add 已从点图日志摘掉");
    else elog("delete: 点图日志里没有对应 jump add（套包时建的？）");
  }
  /* 撤销记录：被删的标记记一笔（跳链把落点/参数一起记，撤销才能重建） */
  if (drop_nav)
    mke_note_del(&m, (m.type == MT_JUMP && g_lastJump.kind == JADD) ? &g_lastJump : 0);
  for (i = idx; i < g_n - 1; i++) g_mk[i] = g_mk[i + 1];
  g_n--;
  for (i = 0; i < g_n; i++) if (g_mk[i].parent > idx) g_mk[i].parent--;
  for (i = 0; i < MAX_AID; i++) {
    int v = (int)(INT_PTR)g_aidMk[i];
    if (v > idx) g_aidMk[i] = (P)(v - 1);
  }
  if (g_curArea == idx) g_curArea = -1;
  else if (g_curArea > idx) g_curArea--;
  g_visDirty = 1;      /* 让可视化/计数下一帧重读，别留着已删点的圆点 */
}
void del_index(int idx) { del_index_ex(idx, 1); }

const char* mt_name(int t) {
  switch (t) {
    case MT_CROUCH:   return "蹲守点";
    case MT_NANOPOS:  return "守卫点";
    case MT_AREA:     return "守卫区";
    case MT_JUMP:     return "跳跃点/跳链";
    case MT_TAG:      return "标签/范围";
    case MT_SPAWN_BL: return "出生点 BL";
    case MT_SPAWN_GR: return "出生点 GR";
    case MT_SPAWN_NT: return "出生点 中立";
    case MT_ENTRY:    return "守卫区入口";
    case MT_ESCAPE:   return "守卫区逃跑点";
    case MT_REDBOX:   return "红色升级箱点位";
    case MT_BLUEBOX:  return "蓝色升级箱点位";
    case MT_ANY_POINT:return "任意点位";
    default:          return "任意标记";
  }
}
int mt_count(int t) {
  int i, c = 0;
  for (i = 0; i < g_n; i++) if (g_mk[i].type == t) c++;
  return c;
}

/* 删准星最近的标记。want <= 0 = 任意类型；MT_* = 只在这个类型里挑。
 * 2026-11-25 用户要求：蹲守点 / 守卫点 / 守卫区 / 跳跃点 / 标签 分开删 ——
 * 守卫点就落在守卫区那个 3 m 框里，只按"最近"挑很容易删错对象。
 * 判定顺序不变：准星射线偏移 <=1 m -> 落点 12 m 内最近 -> 相机 12 m 内最近。 */
int delete_nearest_of(int want) {
  V3 cp, fw, hp;
  int i, byRay = -1, byHit = -1, target = -1, cand = 0;
  float bestPerp = 1e9f, bestHit = 1e9f, bestCam = 1e9f;
  int haveHit, byCam = -1;
  const char* wn;
  ed_step();                  /* 一次删除 = 一步撤销（守卫区连带它下面的点位算同一组） */
  /* 出生点不在 g_mk 里，单独走数组编辑；其它类型仍走场景标记。 */
  if (want == MT_SPAWN_BL) return editor_spawn_delete(0);
  if (want == MT_SPAWN_GR) return editor_spawn_delete(1);
  if (want == MT_SPAWN_NT) return editor_spawn_delete(2);
  wn = (want == MT_ANY_POINT) ? "任意点位" : (want > 0 ? mt_name(want) : "任意");
  if (!g_n) { elog("delete: no markers"); toast_bad("图里还没有任何标记可删"); return 0; }
  if (!cam_ray(&cp, &fw)) { elog("delete: no camera"); toast_bad("取不到相机，删不了"); return 0; }
  haveHit = cam_point(&hp);
  for (i = 0; i < g_n; i++) {
    float vx, vy, vz, t;
    /* 删除点位页的"任意"不碰守卫区（区域在单独一页删）。 */
    if (want == MT_ANY_POINT) { if (g_mk[i].type == MT_AREA) continue; }
    else if (want > 0 && g_mk[i].type != want) continue;
    cand++;
    vx = g_mk[i].p.x - cp.x; vy = g_mk[i].p.y - cp.y; vz = g_mk[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t > 0.3f && t < 60.0f) {
      float px = vx - fw.x * t, py = vy - fw.y * t, pz = vz - fw.z * t;
      float perp = sqrtf(px * px + py * py + pz * pz);
      if (perp < bestPerp) { bestPerp = perp; byRay = i; }
    }
    if (haveHit) {
      float dx = g_mk[i].p.x - hp.x, dy = g_mk[i].p.y - hp.y, dz = g_mk[i].p.z - hp.z;
      float d2 = dx * dx + dy * dy + dz * dz;
      if (d2 < bestHit) { bestHit = d2; byHit = i; }
    }
    {
      float d2 = vx * vx + vy * vy + vz * vz;
      if (d2 < bestCam) { bestCam = d2; byCam = i; }
    }
  }
  if (!cand) {
    elog("delete: 这张图没有%s标记（共 %d 个标记）", wn, g_n);
    toast_bad("图里没有%s", wn);
    return 0;
  }
  if (byRay >= 0 && bestPerp <= 1.0f) {
    target = byRay;
    elog("delete: aimed at marker #%d (ray offset %.2f m)", byRay, bestPerp);
  } else if (byHit >= 0 && bestHit <= 144.0f) {
    target = byHit;
    elog("delete: nearest marker #%d to aim point (%.2f m)", byHit, sqrt(bestHit));
  } else if (byCam >= 0 && bestCam <= 144.0f) {   /* 相机 12 m 内兜底（原来只有 4 m） */
    target = byCam;
    elog("delete: closest marker #%d to camera (%.2f m)", byCam, sqrt(bestCam));
  } else {
    elog("delete: nothing chosen (want=%s, markers=%d, ray %.2f m, aim %.2f m, cam %.2f m) - aim at a marker",
         wn, g_n,
         byRay >= 0 ? bestPerp : -1.0f,
         haveHit ? sqrt(bestHit) : -1.0f,
         byCam >= 0 ? sqrt(bestCam) : -1.0f);
    toast_bad("没选中%s：准星对准它再按 5", wn);
    return 0;
  }
  if (target >= 0) {
    /* 先记下来：del_index 会让数组左移，删完就取不到名字/坐标了 */
    const char* dname = mt_name(g_mk[target].type);
    V3 dp = g_mk[target].p;
    elog("delete: removing #%d type=%d(%s) at %.2f %.2f %.2f", target, g_mk[target].type,
         dname, dp.x, dp.y, dp.z);
    del_index(target);
    /* 2026-11-25：不再立刻落盘。删掉的点只从当前场景 / 内存清单里消失，
     * Ctrl+S 之后才写 markers.txt；不保存就退房间 = 删了也白删（用户要求）。 */
    editor_dirty_mk();
    if (!strcmp(dname, "红色升级箱点位") || !strcmp(dname, "蓝色升级箱点位")) box_apply();
    elog("delete: 未保存（Ctrl+S 保存，退房间前不存会恢复）");
    toast_ok("已删%s (%.1f %.1f %.1f)：可撤销", dname, dp.x, dp.y, dp.z);
    overlay_refresh();
    return 1;
  }
  return 0;
}
int delete_nearest(void) { return delete_nearest_of(0); }

/* 准星严格删除（2026-11-28 用户要求：删除入口 / 逃跑点只认准星 0.6 m 内）。
 * 入口 / 逃跑点的球只有 0.2，老 delete_nearest_of 的 12 m 兜底很容易删到旁边的点。
 * 选不中就拒绝，不猜。 */
int delete_marker_strict(int want) {
  V3 cp, fw, hp;
  int i, byRay = -1, byHit = -1, target = -1;
  float bestPerp = 1e9f, bestHit = 1e9f;
  int haveHit;
  const char* wn = (want > 0) ? mt_name(want) : "标记";
  if (!g_n) { elog("delete: no markers"); toast_bad("图里还没有任何标记可删"); return 0; }
  if (!cam_ray(&cp, &fw)) { elog("delete: no camera"); toast_bad("取不到相机，删不了"); return 0; }
  haveHit = cam_point(&hp);
  for (i = 0; i < g_n; i++) {
    float vx, vy, vz, t;
    if (g_mk[i].type != want) continue;
    vx = g_mk[i].p.x - cp.x;
    vy = g_mk[i].p.y - cp.y;
    vz = g_mk[i].p.z - cp.z;
    t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t > 0.3f && t < 60.0f) {
      float px = vx - fw.x * t, py = vy - fw.y * t, pz = vz - fw.z * t;
      float perp = sqrtf(px * px + py * py + pz * pz);
      if (perp < bestPerp) { bestPerp = perp; byRay = i; }
    }
    if (haveHit) {
      float dx = g_mk[i].p.x - hp.x, dy = g_mk[i].p.y - hp.y, dz = g_mk[i].p.z - hp.z;
      float d2 = dx * dx + dy * dy + dz * dz;
      if (d2 < bestHit) { bestHit = d2; byHit = i; }
    }
  }
  if (byRay >= 0 && bestPerp <= 0.6f) {
    target = byRay;
    elog("delete: strict aimed at %s #%d (ray offset %.2f m)", wn, byRay, bestPerp);
  } else if (haveHit && byHit >= 0 && bestHit <= 6.25f) {   /* 落点 2.5 m 内 */
    target = byHit;
    elog("delete: strict nearest %s #%d to aim point (%.2f m)", wn, byHit, sqrtf(bestHit));
  } else {
    elog("delete: strict nothing chosen (want=%s, ray %.2f m, aim %.2f m) - aim closer",
         wn, byRay >= 0 ? bestPerp : -1.0f, (haveHit && byHit >= 0) ? sqrtf(bestHit) : -1.0f);
    toast_bad("准星没对准%s：靠近到 0.6 m 内再按 5", wn);
    return 0;
  }
  if (target >= 0) {
    const char* dname = mt_name(g_mk[target].type);
    V3 dp = g_mk[target].p;
    elog("delete: strict removing #%d type=%d(%s) at %.2f %.2f %.2f", target, g_mk[target].type,
         dname, dp.x, dp.y, dp.z);
    ed_step();                /* 一次删除 = 一步撤销（选不中就不占步号） */
    del_index(target);
    editor_dirty_mk();
    if (!strcmp(dname, "红色升级箱点位") || !strcmp(dname, "蓝色升级箱点位")) box_apply();
    elog("delete: 未保存（Ctrl+S 保存，退房间前不存会恢复）");
    toast_ok("已删%s (%.1f %.1f %.1f)：可撤销", dname, dp.x, dp.y, dp.z);
    overlay_refresh();
    return 1;
  }
  return 0;
}

/* 编辑标记（蹲守点 / 守卫点 / 守卫区 / tag）按**地图**分文件夹存（2026-11-24 用户要求）：
 *   <插件目录>\markers\<包名>\markers.txt
 *   例：markers\01_TransportShip运输船\markers.txt
 * 以前是一个 markers\markers.txt 全图共用 —— 换一张图，别的图的蹲守点也会被加载进来
 * （现场就见过 y=+27 的悬空蹲守点，人机选中后原地"到达"不动）。包名 = 中英文地图名。 */
void mk_set_path(void) {
  char base[MAX_PATH], dir[MAX_PATH], cfg[MAX_PATH];
  /* 成品档没有 UCF_PACK，图名来自“按指纹搜到的那个文件夹”（g_mapDirName） */
  const char* name = g_mapDirName[0] ? g_mapDirName : g_packName;
  if (!name[0]) {
    /* 还没进图 / 认不出图：不建目录（插件走 ANSI 路径，中文兜底名会变乱码），
     * 进图后 pack_init / 成品档换图会再调。 */
    g_file[0] = 0;
    return;
  }
  base[0] = 0;
  /* 根目录优先级：UCF_MARKERS_DIR（控制台注入 = 工程端 data\navdata\dev\markers）
   *              > ucf_mod.json 的 markers_dir > <插件目录>\markers（兜底） */
  if (GetEnvironmentVariableA("UCF_MARKERS_DIR", base, sizeof base) <= 0 || !base[0]) {
    cfg[0] = 0;
    cfg_str("markers_dir", "", cfg, sizeof cfg);
    if (cfg[0]) snprintf(base, sizeof base, "%s", cfg);
    else snprintf(base, sizeof base, "%s\\markers", g_dir);
  }
  ucf_mkdir_p(base);
  snprintf(dir, sizeof dir, "%s\\%s", base, name);
  ucf_mkdir_p(dir);
  if (g_navSearch) {
    /* 成品档：优先用成品目录自带的 markers.txt（发布时随 final 一起走，只读也能生效），
     * 没有才退回 edit\output（编辑中的最新数据）。 */
    char fp2[MAX_PATH];
    FILE* probe;
    snprintf(fp2, sizeof fp2, "%s\\final\\markers.txt", dir);
    probe = fopen(fp2, "r");
    if (probe) {
      fclose(probe);
      snprintf(g_file, sizeof g_file, "%s", fp2);
      return;
    }
    snprintf(dir + strlen(dir), sizeof(dir) - strlen(dir), "\\edit\\output");
    ucf_mkdir_p(dir);
  }
  snprintf(g_file, sizeof g_file, "%s\\markers.txt", dir);
}

/* ---- 梯子（插件托管攀爬体积）-------------------------------------------
 * 原生 ClimbArea 是 tag + 触发盒；这个版本没有运行时打 tag 的接口，所以
 * 直接写 Player.climbStair。climbStair 非空 = isClimbing 为真，和原生触发器
 * 进入后写入的是同一个字段。路点由 ed_nav.c 的 climb_build_nodes 生成，
 * 不写进点图草稿；markers.txt 只存一条 climb 记录。 */
static int g_climbMoveArmed;
static int g_climbDelArm;
/* 连续按 ←/→ 调宽 / 高 / 厚：同一根、同一个量、间隔 < 800 ms 并进上一步撤销，
 * 否则按住一秒就是几十条撤销记录，把「撤销一步」变成「撤销 0.1 m」。 */
static DWORD g_climbAdjAt;
static int g_climbAdjTop = -1, g_climbAdjStep = -1, g_climbAdjSlot = -1, g_climbAdjWhat = -1;
/* 移动梯子：选中一根时把它上面连续叠着的一列记下来，确认时整列按同一个位移走。
 * 不记的话只挪下面那根，上面那根留在原地，接缝就裂开了。 */
#define CLIMB_MOVE_MAX (CLIMB_MAX - 1)
static int g_climbMoveN;
static int g_climbMoveSlot[CLIMB_MOVE_MAX];
static V3  g_climbMoveFrom[CLIMB_MOVE_MAX];
static P g_climbBots[64];
static P g_climbBotObjs[64];     /* 同一只人机的 Bot 对象：读 A* 路径判断它是不是真要爬梯子 */
static P g_climbLocal;
static int g_climbBotN;
static DWORD g_climbScanAt;

/* 到顶送出去之后的宽限表（见 climb_top_landing）：换图要一起清。 */
#define CLIMB_GRACE_MS 1500
#define CLIMB_GRACE_MAX 8
static P g_climbGraceP[CLIMB_GRACE_MAX];
static DWORD g_climbGraceAt[CLIMB_GRACE_MAX];
static float g_climbGraceTop[CLIMB_GRACE_MAX];

static void climb_update_ref(CLIMB* c) {
  V3 top, e;
  if (!c || !c->refGo || !c->refTr) return;
  if (!uobj_live(c->refGo) || !uobj_live(c->refTr)) return;
  top = c->p;
  top.y += c->h;
  e.x = 0.0f;
  e.y = 180.0f - c->yaw;   /* 项目约定 0=北(-Z)，Unity Euler 0=+Z */
  e.z = 0.0f;
  ((set_pos_t)RVA(R_SET_POS))(c->refTr, top, 0);
  ((set_pos_t)RVA(R_SET_EULER))(c->refTr, e, 0);
}

CLIMB* climb_sel_get(void) {
  if (g_climbSel < 0 || g_climbSel >= CLIMB_MAX) return 0;
  if (!g_climb[g_climbSel].refGo) return 0;
  return &g_climb[g_climbSel];
}

void climb_cancel_modes(void) {
  g_climbMoveArmed = 0;
  g_climbDelArm = 0;
  g_climbMoveN = 0;          /* 取消移动：上面那列也不再记着一起走 */
}

int climb_move_armed(void) { return g_climbMoveArmed; }

/* 梯子底部落点：准星打在梯子墙面时，落点常在眼睛高度；人站在底部时，把底面压到
 * 脚底。以前这段只在按 5 建的时候跑，虚线预置框看不见这个修正，框会浮在半空；
 * 现在两边共用一份，框在哪、按 5 就建在哪。 */
void climb_place_point(V3* p) {
  V3 feet;
  if (!p) return;
  if (editor_player_feet(&feet) &&
      fabsf(p->x - feet.x) < 2.0f && fabsf(p->z - feet.z) < 2.0f &&
      p->y > feet.y + 0.8f) p->y = feet.y;
}

/* 贴墙：准星打在竖面上时，梯子的正面沿墙面法线（朝玩家），背面贴在墙上。
 * 2026-12-12 用户要求：玩家站位不可能正好垂直于墙，按相机朝向摆出来的梯子会斜着
 * 卡进墙面、和墙留一条缝。改成用命中面的法线定朝向，底面再从墙面往外让半个厚度，
 * 这样人站歪了也还是和墙平行、背面贴墙。
 * 打地面 / 屋顶（法线偏竖直）不动，仍按相机朝向。返回 1 = 按墙面对齐了。
 * depth 传 0 表示只要朝向、不动位置（菜单「朝向」那一项用）。 */
int climb_wall_fit(const V3* nrm, V3* p, float depth, float* yaw) {
  V3 h;
  float len;
  if (!nrm || !p) return 0;
  if (fabsf(nrm->y) > 0.6f) return 0;        /* 地面 / 屋顶：没有可贴的竖面 */
  h.x = nrm->x; h.y = 0.0f; h.z = nrm->z;
  len = sqrtf(h.x * h.x + h.z * h.z);
  if (len < 0.2f) return 0;                  /* 法线几乎竖着：同样是地面 */
  h.x /= len; h.z /= len;
  if (yaw) *yaw = yaw_of_dir(&h);            /* 正面朝法线 = 朝玩家 */
  if (depth > 0.0f) {
    p->x += h.x * (depth * 0.5f);            /* 背面贴墙：中心从墙面往外让半个厚度 */
    p->z += h.z * (depth * 0.5f);
  }
  return 1;
}

/* 连铺：准星落在某个梯子顶端附近时，新梯子接在它上面。
 * 用户要的「叠着放的梯子必须是一条竖直直线」：x/z、朝向、宽高厚全跟下面那根走，
 * 底面就是下面那根的顶端。以前每根都按相机重新摆，叠 4 个就歪出去 0.2 m、
 * 朝向差 30°，看着是一摞斜的。
 * 命中窗口：顶端下方 1.0 m ~ 上方 0.6 m、水平 1.0 m 内，取最近的那根。
 * outP 是接上去之后的底面中心，outYaw 是沿用的朝向（都是可选的）。 */
CLIMB* climb_stack_target(const V3* hit, V3* outP, float* outYaw) {
  CLIMB* best = 0;
  float bd = 1.0f * 1.0f;
  int i;
  if (!hit) return 0;
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    float dx, dz, d2, top;
    if (!c->refGo) continue;
    top = c->p.y + c->h;
    if (hit->y < top - 1.0f || hit->y > top + 0.6f) continue;
    dx = hit->x - c->p.x;
    dz = hit->z - c->p.z;
    d2 = dx * dx + dz * dz;
    if (d2 > bd) continue;
    bd = d2;
    best = c;
  }
  if (!best) return 0;
  if (outP) {
    outP->x = best->p.x;
    outP->y = best->p.y + best->h;   /* 接在顶端：两根梯子严丝合缝 */
    outP->z = best->p.z;
  }
  if (outYaw) *outYaw = best->yaw;
  return best;
}

/* ---- 移动梯子的磁吸 / 整列移动（2026-12-12）---------------------------
 * 新建时 climb_stack_target 会把新梯子吸到下面那根顶面；移动时以前直接
 * c->p = 准星落点，不吸附，也不管上面叠着的几根，原来贴合的上下两根就错开了。
 * 现在移动确认也走同一套窗口；选中一根时把上面连续叠着的一列记下来，
 * 确认时整列按同一个位移走，接缝不会因为只挪下面那根而裂开。 */
static int climb_move_is_carried(int slot) {
  int i;
  for (i = 0; i < g_climbMoveN; i++)
    if (g_climbMoveSlot[i] == slot) return 1;
  return 0;
}

/* 从选中的那根往上找叠着的一列：底面离这根顶面 1 m 内、x/z 0.75 m 内、
 * 朝向差不超过 10°，再继续往上一层一层找。窗口比接缝判定宽，是为了把
 * 以前移动后已经错开 / 留缝的上下两根也收进来，确认时重新贴成一条竖线。 */
static void climb_move_collect(int slot) {
  int seen[CLIMB_MAX];
  int queue[CLIMB_MAX];
  int qn = 0, qh = 0, i;
  g_climbMoveN = 0;
  if (slot < 0 || slot >= CLIMB_MAX) return;
  memset(seen, 0, sizeof seen);
  seen[slot] = 1;
  queue[qn++] = slot;
  while (qh < qn) {
    int cur = queue[qh++];
    CLIMB* base = &g_climb[cur];
    float top = base->p.y + base->h;
    for (i = 0; i < CLIMB_MAX; i++) {
      CLIMB* u = &g_climb[i];
      float dx, dz;
      if (i == cur || seen[i] || !u->refGo || !uobj_live(u->refGo)) continue;
      if (fabsf(u->p.y - top) > 1.0f) continue;
      dx = u->p.x - base->p.x; dz = u->p.z - base->p.z;
      if (dx * dx + dz * dz > 0.5625f) continue;   /* 0.75 m */
      if (fabsf(yaw_norm(u->yaw - base->yaw)) > 10.0f) continue;
      seen[i] = 1;
      queue[qn++] = i;
      if (g_climbMoveN < CLIMB_MOVE_MAX) {
        g_climbMoveSlot[g_climbMoveN] = i;
        g_climbMoveFrom[g_climbMoveN] = u->p;
        g_climbMoveN++;
      }
    }
  }
  /* 从低到高排：确认时按这个顺序往上贴，每根的底面正好接在前一根顶面。 */
  for (i = 1; i < g_climbMoveN; i++) {
    int j2 = i;
    int s = g_climbMoveSlot[i];
    V3 f = g_climbMoveFrom[i];
    while (j2 > 0 && f.y < g_climbMoveFrom[j2 - 1].y) {
      g_climbMoveSlot[j2] = g_climbMoveSlot[j2 - 1];
      g_climbMoveFrom[j2] = g_climbMoveFrom[j2 - 1];
      j2--;
    }
    g_climbMoveSlot[j2] = s;
    g_climbMoveFrom[j2] = f;
  }
}

/* 移动确认：把底面对到附近梯子的顶面。返回吸附到的梯子 id，0 = 没吸附。
 * 和新建 climb_stack_target 用同一个窗口；self 和这次跟着走的整列成员不参与，
 * 否则会把移动中的梯子吸到自己或自己上面那根上。 */
int climb_move_snap(const CLIMB* self, V3* p, float* yaw) {
  int i, best = -1;
  float bestScore = 1.0e9f, bestTop = 0.0f;
  if (!self || !p) return 0;
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* b = &g_climb[i];
    float dx, dz, hd, top, dy, score;
    if (b == self || !b->refGo || !uobj_live(b->refGo)) continue;
    if (climb_move_is_carried(i)) continue;
    dx = p->x - b->p.x;
    dz = p->z - b->p.z;
    hd = sqrtf(dx * dx + dz * dz);
    if (hd > 1.0f) continue;
    top = b->p.y + b->h;
    dy = p->y - top;
    if (dy < -1.0f || dy > 0.6f) continue;
    score = hd + fabsf(dy) * 0.5f;
    if (score < bestScore) {
      bestScore = score;
      best = i;
      bestTop = top;
    }
  }
  if (best < 0) return 0;
  p->x = g_climb[best].p.x;
  p->z = g_climb[best].p.z;
  p->y = bestTop;                       /* 底面贴下面那根的顶面，严丝合缝 */
  if (yaw) *yaw = g_climb[best].yaw;    /* 整列同一朝向 */
  return g_climb[best].id;
}

void climb_reset(void) {
  g_climbN = 0;
  g_climbSel = -1;
  g_climbMoveArmed = 0;
  g_climbDelArm = 0;
  g_climbAdjAt = 0;
  g_climbAdjTop = g_climbAdjStep = g_climbAdjSlot = g_climbAdjWhat = -1;
  g_climbMoveN = 0;
  g_climbBotN = 0;
  g_climbLocal = 0;
  g_climbScanAt = 0;
  memset(g_climbBots, 0, sizeof g_climbBots);
  memset(g_climbBotObjs, 0, sizeof g_climbBotObjs);
  memset(g_climb, 0, sizeof g_climb);
  memset(g_climbGraceP, 0, sizeof g_climbGraceP);   /* 换图后旧 Player 指针作废 */
  memset(g_climbGraceAt, 0, sizeof g_climbGraceAt);
  memset(g_climbGraceTop, 0, sizeof g_climbGraceTop);
  /* 换图 / 重读 markers：梯子槽位整个换掉，撤销记录里的 slot 不再可信 */
  g_climbEdN = 0;
  g_climbRedoN = 0;
}

/* 2026-12-12 用户要求：宽 / 高 / 厚 / 移动 / 删除都要针对**准星对准的那根**梯子。
 * 以前 climb_pick_nearest 拿准星落点比「底部 / 顶部中心的水平距离」，5 m 内取最近：
 *   - 梯子没有碰撞体，准星射线会穿过去打到后面的墙或地面，落点根本不是梯子；
 *   - 只比水平距离，不看竖直和体积，旁边一根更近就会被选中；
 *   - 5 m 内没找到就退回上一次选中的那根，于是一直在操作旧梯子。
 * 现在直接用准星射线和梯子体积（OBB）求交：射线真正穿过谁，就选谁。 */

/* 局部坐标轴（和 draw_climb_vis 的 right / fwd 同一套）：
 *   right = (cos yaw, 0, sin yaw)  -> 宽
 *   fwd   = (sin yaw, 0, -cos yaw) -> 厚
 *   p 是底面中心，竖直范围 0..h。 */
static int climb_ray_box(const CLIMB* c, const V3* o, const V3* d, float* outT) {
  float rad = 0.01745329252f;
  float s = sinf(c->yaw * rad), co = cosf(c->yaw * rad);
  float vx = o->x - c->p.x, vy = o->y - c->p.y, vz = o->z - c->p.z;
  float ox = vx * co + vz * s;
  float oz = vx * s - vz * co;
  float dx = d->x * co + d->z * s;
  float dz = d->x * s - d->z * co;
  float dy = d->y;
  float tmin = -1.0e9f, tmax = 1.0e9f;
  float a, b, t;
  if (c->w <= 0.0f || c->h <= 0.0f || c->d <= 0.0f) return 0;
  /* X：宽 */
  if (fabsf(dx) < 1.0e-6f) {
    if (ox < -c->w * 0.5f || ox > c->w * 0.5f) return 0;
  } else {
    a = (-c->w * 0.5f - ox) / dx;
    b = ( c->w * 0.5f - ox) / dx;
    if (a > b) { t = a; a = b; b = t; }
    if (a > tmin) tmin = a;
    if (b < tmax) tmax = b;
    if (tmin > tmax) return 0;
  }
  /* Y：高（底面 0，顶面 h） */
  if (fabsf(dy) < 1.0e-6f) {
    if (vy < 0.0f || vy > c->h) return 0;
  } else {
    a = (0.0f - vy) / dy;
    b = (c->h - vy) / dy;
    if (a > b) { t = a; a = b; b = t; }
    if (a > tmin) tmin = a;
    if (b < tmax) tmax = b;
    if (tmin > tmax) return 0;
  }
  /* Z：厚 */
  if (fabsf(dz) < 1.0e-6f) {
    if (oz < -c->d * 0.5f || oz > c->d * 0.5f) return 0;
  } else {
    a = (-c->d * 0.5f - oz) / dz;
    b = ( c->d * 0.5f - oz) / dz;
    if (a > b) { t = a; a = b; b = t; }
    if (a > tmin) tmin = a;
    if (b < tmax) tmax = b;
    if (tmin > tmax) return 0;
  }
  if (tmax < 0.05f) return 0;               /* 在相机背后 / 贴脸 */
  if (outT) *outT = (tmin > 0.05f) ? tmin : 0.05f;
  return 1;
}

int climb_pick_crosshair(void) {
  V3 o, d, wallP;
  float wallT = -1.0f;
  int i, best = -1;
  float bestT = 1.0e9f;
  if (!cam_xray(&o, &d)) return -1;
  if (cam_point_ray(&wallP, 0, 0)) {
    float x = wallP.x - o.x, y = wallP.y - o.y, z = wallP.z - o.z;
    float t = x * d.x + y * d.y + z * d.z;
    float perp2 = x * x + y * y + z * z - t * t;
    /* 准星射线打空时 cam_point_ray 会改打一条竖直向下的兜底射线，那个落点不在
     * 准星射线上。拿它当墙会把「梯子后面是天空」全挡掉（偏 10 m 也算墙后）。
     * 只认落在射线上的命中点（垂直距离 0.5 m 内）。 */
    if (perp2 <= 0.25f) wallT = t;
  }
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    float t;
    if (!c->refGo) continue;
    if (!uobj_live(c->refGo)) continue;
    if (!climb_ray_box(c, &o, &d, &t)) continue;
    if (t > 80.0f) continue;                /* 80 m 外屏幕上一个点，不选 */
    /* 被墙挡在后面的梯子不算：射线先打到墙，体积交点在墙后 1 m 以上。
     * 体积背面本来就贴在墙上，正常瞄准时 t 比墙近半个厚度，不会被这条挡掉。 */
    if (wallT > 0.0f && t > wallT + 1.0f) continue;
    /* 连铺的梯子首尾相接，准星停在接缝上时两根的交点几乎同距：取上面那根，
     * 和「刚接上去就想调新那根」的顺序一致；瞄中段时只有一根会中，不受影响。 */
    if (t < bestT - 0.15f ||
        (fabsf(t - bestT) <= 0.15f && best >= 0 && c->p.y > g_climb[best].p.y)) {
      bestT = t;
      best = i;
    }
  }
  return best;
}

void climb_hover_tick(void) {
  int i;
  if (!g_wpMenuOpen || g_wpMenuSub != PG_CLIMB) return;
  if (g_climbMoveArmed || g_climbDelArm) return;   /* 等第二次 5：锁定第一次选中的那根 */
  i = climb_pick_crosshair();
  if (i == g_climbSel) return;
  g_climbSel = i;
  if (i >= 0) elog("climb: hover select #%d", g_climb[i].id);
  g_visDirty = 1;                           /* 金色高亮跟着准星走 */
}

static CLIMB* climb_ensure_sel(void) {
  /* 只认准星压住的那根；压不住就返回 0，让调用者提示「对准要操作的梯子」。
   * 不再退回上一次选中：那正是「宽 / 高 / 移动 / 删除不跟准星」的来源。 */
  int i = climb_pick_crosshair();
  if (i < 0) return 0;
  g_climbSel = i;
  return &g_climb[i];
}

/* 建一个梯子。want >= 0 时优先用那个槽位（撤销「删梯子」要放回原槽，id 别乱跳），
 * 槽位被占就退到第一个空槽。 */
static int climb_make_at(int want, V3 p, float yaw, float w, float h, float d, float step, int flags) {
  int i;
  CLIMB* c = 0;
  if (want >= 0 && want < CLIMB_MAX &&
      (!g_climb[want].refGo || !uobj_live(g_climb[want].refGo))) {
    c = &g_climb[want];
  } else {
    for (i = 0; i < CLIMB_MAX; i++) {
      if (!g_climb[i].refGo) { c = &g_climb[i]; break; }
      if (!uobj_live(g_climb[i].refGo)) { c = &g_climb[i]; break; }
    }
  }
  if (!c) { toast_bad("梯子数量到上限 %d 个", CLIMB_MAX); return -1; }
  memset(c, 0, sizeof *c);
  c->p = p;
  c->yaw = yaw_norm(yaw);
  c->w = (w < 0.6f) ? 0.6f : (w > 6.0f ? 6.0f : w);
  c->h = (h < 2.0f) ? 2.0f : (h > 20.0f ? 20.0f : h);
  c->d = (d < 0.2f) ? 0.2f : (d > 2.0f ? 2.0f : d);
  c->step = (step < 0.5f) ? 0.5f : (step > 4.0f ? 4.0f : step);
  c->flags = flags;
  i = climb_slot_of(c);
  c->id = i + 1;
  c->pending = 1;
  c->tried = 0;
  c->anchorBot = c->anchorTop = -1;
  c->refGo = new_go("UCF_ClimbRef");
  if (!c->refGo) { memset(c, 0, sizeof *c); toast_bad("建梯子失败：new_go 失败"); return -1; }
  c->refTr = get_tr(c->refGo);
  if (!c->refTr) {
    ((destroy_t)RVA(R_DESTROY))(c->refGo, 0);
    memset(c, 0, sizeof *c);
    toast_bad("建梯子失败：Transform 取不到");
    return -1;
  }
  UCF_SET_ACTIVE(c->refGo, 1, 0);
  g_climbSel = i;
  if (i >= g_climbN) g_climbN = i + 1;
  climb_update_ref(c);
  return i;
}

int make_climb(V3 p, float yaw, float w, float h, float d, float step, int flags) {
  return climb_make_at(-1, p, yaw, w, h, d, step, flags);
}

/* ---- 梯子快照 / 撤销恢复（2026-12-12）----------------------------------
 * 快照只抄能落盘的字段；refGo / refTr / 节点链是运行时产物，恢复时重建成
 * 和「重进图读 markers.txt」一样的状态。 */
void climb_snap(CLIMB_SNAP* out, const CLIMB* c) {
  if (!out || !c) return;
  out->p = c->p;
  out->yaw = c->yaw;
  out->w = c->w;
  out->h = c->h;
  out->d = c->d;
  out->step = c->step;
  out->flags = c->flags;
}

int climb_slot_of(const CLIMB* c) {
  if (!c) return -1;
  if (c < g_climb || c >= g_climb + CLIMB_MAX) return -1;
  return (int)(c - g_climb);
}

CLIMB* climb_at(int slot) {
  if (slot < 0 || slot >= CLIMB_MAX) return 0;
  if (!g_climb[slot].refGo) return 0;
  return &g_climb[slot];
}

/* 把快照套到已有梯子上：位置 / 高 / 间距变了才重建节点（宽、厚、朝向只改体积）。 */
void climb_apply_snap(CLIMB* c, const CLIMB_SNAP* s) {
  int need;
  if (!c || !s) return;
  need = (fabsf(c->p.x - s->p.x) > 0.001f ||
          fabsf(c->p.y - s->p.y) > 0.001f ||
          fabsf(c->p.z - s->p.z) > 0.001f ||
          fabsf(c->h - s->h) > 0.001f ||
          fabsf(c->step - s->step) > 0.001f);
  c->p = s->p;
  c->yaw = yaw_norm(s->yaw);
  c->w = (s->w < 0.6f) ? 0.6f : (s->w > 6.0f ? 6.0f : s->w);
  c->h = (s->h < 2.0f) ? 2.0f : (s->h > 20.0f ? 20.0f : s->h);
  c->d = (s->d < 0.2f) ? 0.2f : (s->d > 2.0f ? 2.0f : s->d);
  c->step = (s->step < 0.5f) ? 0.5f : (s->step > 4.0f ? 4.0f : s->step);
  c->flags = s->flags;
  climb_update_ref(c);
  if (need) {
    if (navfix_point_graph() && nav_count(navfix_point_graph()) > 0) {
      climb_rebuild_all();          /* 位置 / 高度变了：叠着的梯子接点一起重算 */
    } else {
      climb_drop_nodes(c);
      c->pending = 1;
      c->tried = 0;
    }
  }
  g_climbSel = climb_slot_of(c);
}

/* 按快照重建一根被撤销掉的梯子；返回实际槽位，-1 = 建不出来。 */
int climb_restore_snap(const CLIMB_SNAP* s, int slot) {
  int i;
  CLIMB* c;
  if (!s) return -1;
  i = climb_make_at(slot, s->p, s->yaw, s->w, s->h, s->d, s->step, s->flags);
  if (i < 0) return -1;
  c = &g_climb[i];
  if (navfix_point_graph() && nav_count(navfix_point_graph()) > 0)
    climb_rebuild_all();            /* 连同上下叠着的梯子一起重接 */
  g_climbSel = i;
  return i;
}

/* 重算所有梯子的节点链：叠着的梯子拿对方的节点当接点，增删 / 移动后只重建
 * 一根会把其它根留成断线。撤销 / 重做和整列移动用。 */
void climb_rebuild_all(void) {
  P g = navfix_point_graph();
  int i;
  if (!g || nav_count(g) <= 0) return;
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    if (!c->refGo || !uobj_live(c->refGo)) continue;
    climb_drop_nodes(c);
    c->pending = 1;
    c->tried = 0;
  }
  /* 从低到高建：上面那根要拿下面那根的节点当接点。按槽位顺序建的话，
   * 撤销「删下面那根」时下层可能被放到更大的槽位，先建上层就接回地面了。 */
  {
    int done[CLIMB_MAX];
    memset(done, 0, sizeof done);
    for (;;) {
      int best = -1;
      float by = 0.0f;
      for (i = 0; i < CLIMB_MAX; i++) {
        CLIMB* c = &g_climb[i];
        if (done[i] || !c->refGo || !uobj_live(c->refGo)) continue;
        if (best < 0 || c->p.y < by) { best = i; by = c->p.y; }
      }
      if (best < 0) break;
      done[best] = 1;
      if (climb_build_nodes(&g_climb[best])) g_climb[best].pending = 0;
      else g_climb[best].tried = 1;
    }
  }
  elog("climb: rebuilt all ladder node chains (structural change)");
}

/* 删掉一个槽位的梯子（撤销「加梯子」、重做「删梯子」都走这里）。 */
int climb_remove_slot(int slot) {
  CLIMB* c;
  if (slot < 0 || slot >= CLIMB_MAX) return 0;
  c = &g_climb[slot];
  if (!c->refGo) return 0;
  climb_drop_nodes(c);
  if (uobj_live(c->refGo)) ((destroy_t)RVA(R_DESTROY))(c->refGo, 0);
  memset(c, 0, sizeof *c);
  if (g_climbSel == slot) g_climbSel = -1;
  while (g_climbN > 0 && !g_climb[g_climbN - 1].refGo) g_climbN--;
  return 1;
}

/* 角色 Transform（胶囊中心）比地面/路点系高约 1.35 m；重力约 29~32 m/s²。 */
#define CLIMB_CENTER_UP 1.35f
#define CLIMB_GRAV      32.0f

static int climb_inside(const CLIMB* c, const V3* pos) {
  float rad = 0.01745329252f;
  float s = sinf(c->yaw * rad), co = cosf(c->yaw * rad);
  float dx = pos->x - c->p.x;
  float dz = pos->z - c->p.z;
  float dy = pos->y - c->p.y;
  float lx = dx * co + dz * s;
  float lz = dx * s - dz * co;
  float mh = 0.35f;
  float my = 0.35f;
  float mtop = 0.35f + CLIMB_CENTER_UP;  /* 顶多留 1.7 m：站在平台/从平台口踩空时中心还在上面 */
  if (dy < -my || dy > c->h + mtop) return 0;
  if (fabsf(lx) > c->w * 0.5f + mh) return 0;
  if (fabsf(lz) > c->d * 0.5f + mh) return 0;
  return 1;
}

static P climb_stair(P pl) {
  return *(P*)((char*)pl + 0x114);
}

static void climb_set_stair(P pl, P tr) {
  ((void (*)(P, P, void*))RVA(R_PL_SETCLIMB))(pl, tr, 0);
}

static void climb_clear_gravity(P pl) {
  P vel = *(P*)((char*)pl + 0x90);
  if (vel) ((void (*)(P, void*))RVA(R_PV_CLEARGRAV))(vel, 0);
}

/* 2026-12-12：到顶那一下要"跨上平台"。人机爬到顶后位置在平台开口里、
 * 比台面低十几厘米，攀爬状态又清不掉（它还在体积里），于是不落、不走、没路径。
 * 做法：到顶但上不去时松手，朝顶上的接地点推一把（水平 + 一点抬升），
 * 再给 1.5 秒宽限，别让它掉回体积里又被挂住。 */
static int climb_grace_on(P pl) {
  int i;
  DWORD now = GetTickCount();
  for (i = 0; i < CLIMB_GRACE_MAX; i++)
    if (g_climbGraceP[i] == pl) return (now - g_climbGraceAt[i]) < CLIMB_GRACE_MS;
  return 0;
}
static float climb_grace_top(P pl) {
  int i;
  for (i = 0; i < CLIMB_GRACE_MAX; i++)
    if (g_climbGraceP[i] == pl) return g_climbGraceTop[i];
  return 0.0f;
}
static void climb_grace_clear(P pl) {
  int i;
  for (i = 0; i < CLIMB_GRACE_MAX; i++)
    if (g_climbGraceP[i] == pl) {
      g_climbGraceP[i] = 0; g_climbGraceAt[i] = 0; g_climbGraceTop[i] = 0.0f;
    }
}
static void climb_grace_set(P pl, float top) {
  int i, slot = 0;
  DWORD now = GetTickCount();
  for (i = 0; i < CLIMB_GRACE_MAX; i++) {
    if (g_climbGraceP[i] == pl) {
      g_climbGraceAt[i] = now; g_climbGraceTop[i] = top; return;
    }
    if (!g_climbGraceP[i]) { slot = i; break; }
    if (now - g_climbGraceAt[i] > CLIMB_GRACE_MS) { slot = i; break; }
  }
  g_climbGraceP[slot] = pl;
  g_climbGraceAt[slot] = now;
  g_climbGraceTop[slot] = top;
}
/* 给速度朝 (dx,dz) 推一下：水平 speed，另外抬一点，帮它跨过平台边沿。 */
static void climb_push(P pl, float dx, float dz, float speed, float up) {
  P vel = *(P*)((char*)pl + PL_VELDATA);
  float len;
  if (!vel || !pr_readable((char*)vel + PV_VELOCITY, 12)) return;
  len = sqrtf(dx * dx + dz * dz);
  if (len < 1e-4f) return;
  *(float*)((char*)vel + PV_VELOCITY) = dx / len * speed;
  *(float*)((char*)vel + PV_VELOCITY + 4) = up;
  *(float*)((char*)vel + PV_VELOCITY + 8) = dz / len * speed;
}

/* 2026-12-15（第二次）：到顶跨平台。
 * climb 行和节点是地面/路点系，而 Player 的 Transform 在胶囊中心、比地面高约 1.35 m：
 * 人机爬梯爬到顶时中心在 y≈25.1，而站上平台需要中心到 25.12+1.35≈26.47，差 1.35 m。
 * 人机到顶后目标（平台路点 y=25.1）已经在脚下，它不会再给"向上"的输入，
 * 光靠一次 2.4 m/s 的小推不够跨这 1.35 m（之前会滑到平台口边上抖动）。
 * 这里改成：到顶停住（vy 很小）时，按到接点的水平距离和到平台站立高度的高差算一段
 * 抛物线——竖直初速按 v=sqrt(2*g*(rise+0.22))，水平速度按 (d+0.15)/上升时间，
 * 跳到接地点上方再落回平台；没跳上去（掉回梯口）由宽限取消 + 重新挂梯兜底。 */
static int climb_top_landing(P pl, CLIMB* c, const V3* pos, int bot) {
  float top, dy, dx, dz, d, rise, vup, hspd, tasc;
  P vel;
  if (!c || !pos) return 0;
  if (c->anchorTop < 0) return 0;
  top = c->p.y + c->h;
  dy = top - pos->y;
  if (dy < -0.50f || dy > 0.85f) return 0;          /* 不在顶端附近 */
  vel = *(P*)((char*)pl + PL_VELDATA);
  if (vel && pr_readable((char*)vel + PV_VELOCITY, 12)) {
    float vy = *(float*)((char*)vel + PV_VELOCITY + 4);
    if (vy > 2.2f || vy < -2.2f) return 0;          /* 还在往上冲 / 正在掉：先别插手 */
  }
  dx = c->anchorTopP.x - pos->x;
  dz = c->anchorTopP.z - pos->z;
  d = sqrtf(dx * dx + dz * dz);
  if (d < 0.05f || d > 2.50f) return 0;
  rise = (c->anchorTopP.y + CLIMB_CENTER_UP) - pos->y;   /* 到平台站立中心的高差 */
  if (rise < 0.05f) rise = 0.05f;
  if (rise > 2.60f) return 0;
  vup = sqrtf(2.0f * CLIMB_GRAV * (rise + 0.22f));
  if (vup > 11.5f) vup = 11.5f;
  tasc = vup / CLIMB_GRAV;
  if (tasc < 0.20f) tasc = 0.20f;
  hspd = (d + 0.15f) / tasc;
  if (hspd < 1.8f) hspd = 1.8f;
  if (hspd > 3.8f) hspd = 3.8f;
  climb_push(pl, dx, dz, hspd, vup);
  climb_set_stair(pl, 0);
  climb_grace_set(pl, top);
  elog("climb: #%d top exit (%s) at %.2f %.2f %.2f -> 接点 (%.2f %.2f %.2f) d=%.2f rise=%.2f v=%.2f h=%.2f",
       c->id, bot ? "bot" : "player", pos->x, pos->y, pos->z,
       c->anchorTopP.x, c->anchorTopP.y, c->anchorTopP.z, d, rise, vup, hspd);
  return 1;
}

/* Player 给的 Transform 在胶囊中心，比地面/路点系高约 1.35 m（站在底层地板时读到 1.27，
 * 地面上 / 路点里是 -0.13；站在顶平台 25.12 时读到 26.42）。
 * 攀爬判定（体积、到顶、宽限）都用这个 Transform 坐标去和 climb 行的地面系数值比，
 * 需要补高差时显式加 CLIMB_CENTER_UP（见 climb_top_landing）。 */
static int climb_pos(P pl, V3* out) {
  P tr;
  if (!pl || !out) return 0;
  if (player_feet_any(pl, out)) return 1;
  tr = ((get_tr_t)RVA(R_COMP_TR))(pl, 0);
  if (!tr) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, out, 0);
  return 1;
}

/* 2026-12-12 用户要求：上下叠着的梯子当"一列"，爬到顶把状态交给上面那根。
 * 三条规则：
 *   1. 取包含脚底、顶最高的那一根（同一列里就是最上面那根），一路交接上去；
 *   2. 顶已经低于脚底的那根不再挂状态（等于"这根据说爬完了"），避免人机到了
 *      一根的顶端又被按钮回攀爬、悬在半空；
 *   3. 原生的 climbStair（不是我们设的）永远优先，绝不抢。 */
/* 2026-12-15：人机只在「A* 路径真要上下楼」时才挂梯子。
 * 路径里有一个点落在某根梯子的生成节点水平 0.25 m 内、且和当前脚底高差 >= 2.4 m → 真爬；
 * 同层路过的、在梯子脚下横穿的、在顶平台上过路的人机都不挂，免得被攀爬体积吸住。
 * 读不到路径（对象没就绪 / 不是人机）返回 1，保持老行为。 */
static int climb_bot_path_wants(P botObj, const CLIMB* c, const V3* feet) {
  P path, lst;
  int n, i, k;
  V3 p;
  if (!botObj || !pr_readable((char*)botObj + 0x80, 4)) return 1;
  path = *(P*)((char*)botObj + 0x80);
  if (!path || !pr_readable(path, 0x40)) return 1;
  lst = *(P*)((char*)path + 0x2C);
  if (!lst || !pr_readable(lst, 0x20)) return 1;
  n = *(int*)((char*)lst + 0xC);
  if (n <= 0) return 0;
  if (n > 512) n = 512;
  for (i = 0; i < n; i++) {
    if (arr_v3(*(P*)((char*)lst + 0x8), i, &p) != 1) break;
    if (fabsf(p.y - feet->y) < 2.0f) continue;
    for (k = 0; k < c->nodeN; k++) {
      float dx = p.x - c->nodePos[k].x, dz = p.z - c->nodePos[k].z;
      if (dx * dx + dz * dz <= 0.0625f) return 1;
    }
  }
  return 0;
}

static void climb_process_one(P pl, P botObj, int bot) {
  P cs;
  V3 pos;
  CLIMB* cur = 0;
  CLIMB* on = 0;
  int i, ours = 0, gnd = 0;
  if (!pl || !uobj_live(pl)) return;
  if (!climb_pos(pl, &pos)) return;        /* pos = 角色 Transform（胶囊中心），地面系数值 + 1.35 */
  gnd = *(unsigned char*)((char*)pl + PL_GROUNDED) ? 1 : 0;
  if (climb_grace_on(pl)) {
    float gtop = climb_grace_top(pl);
    if (!gnd && gtop > 0.0f && pos.y < gtop - 0.45f) {
      climb_grace_clear(pl);               /* 没跨上平台、掉回梯口：取消宽限，允许重新挂 */
    } else {
      return;                              /* 刚从顶上送出去：给它落地 + 重新寻路的时间 */
    }
  }
  cs = climb_stair(pl);
  for (i = 0; i < CLIMB_MAX; i++) {
    if (cs && cs == g_climb[i].refTr) { on = &g_climb[i]; ours = 1; break; }
  }
  /* 到顶但上不去（人机卡在平台开口里）：送一把，朝顶上的接地点跨上去 */
  if (on && climb_top_landing(pl, on, &pos, bot)) return;
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    float top;
    if (!c->refGo || !c->live) continue;
    if (!(c->flags & (bot ? 1 : 2))) continue;
    top = c->p.y + c->h;
    if (pos.y > top + 1.0f) continue;                /* 中心已经高过顶面 1 m 以上（站在平台/跨上去了） */
    if (!ours && gnd && pos.y > top - 0.15f) continue; /* 站在顶面 / 平台上的：不挂 */
    if (!climb_inside(c, &pos)) continue;
    if (!cur || top > (cur->p.y + cur->h)) cur = c;
  }
  if (!cur) {
    if (ours) {
      climb_set_stair(pl, 0);
      elog("climb: #%d exit (%s)", on->id, bot ? "bot" : "player");
    }
    return;
  }
  if (cs && !ours) return;                 /* 原生 / 别人的触发器优先 */
  if (on == cur) return;                   /* 已经挂在正确的那根上 */
  if (!ours && bot) {
    if (!climb_bot_path_wants(botObj, cur, &pos)) {
      float vy = 0.0f;
      P vel = *(P*)((char*)pl + PL_VELDATA);
      if (vel && pr_readable((char*)vel + PV_VELOCITY, 12))
        vy = *(float*)((char*)vel + PV_VELOCITY + 4);
      /* 半空 / 中段（从平台口踩空、顶上一把没跨上去）掉回体积里的：照抓，别自由落体 */
      if (!(!gnd && vy < 0.5f && pos.y - cur->p.y > 2.4f))
        return;
    }
  }
  climb_set_stair(pl, cur->refTr);
  if (!ours) {
    climb_clear_gravity(pl);
    elog("climb: #%d enter (%s) at %.2f %.2f %.2f", cur->id, bot ? "bot" : "player",
         pos.x, pos.y, pos.z);
  } else {
    elog("climb: #%d -> #%d handoff (%s) at %.2f %.2f %.2f",
         on ? on->id : 0, cur->id, bot ? "bot" : "player", pos.x, pos.y, pos.z);
  }
}

void climb_tick(void) {
  P g;
  DWORD now;
  int i;
  unsigned long long ct0 = ucf_perf_us(), ca, cb, cscan = 0;
  g = navfix_point_graph();
  if (!g || nav_count(g) <= 0) return;
  if (!g_prBotType) {
    if (!g_prBotCls) g_prBotCls = find_cls("", "Bot");
    if (g_prBotCls && x_type_get_object && x_class_get_type)
      g_prBotType = x_type_get_object(x_class_get_type(g_prBotCls));
  }
  if (!g_plType) {
    if (!g_plCls) g_plCls = find_cls("", "Player");
    if (g_plCls && x_type_get_object && x_class_get_type)
      g_plType = x_type_get_object(x_class_get_type(g_plCls));
  }
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    if (!c->refGo || !c->pending || c->tried) continue;
    ca = ucf_perf_us();
    if (climb_build_nodes(c)) c->pending = 0;
    else c->tried = 1;
    cb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("climb.build id=%d ok=%d ms=%.3f", c->id, c->pending ? 0 : 1, (double)(cb - ca) / 1000.0);
  }
  if (!g_climbN) return;
  now = GetTickCount();
  if (!g_climbScanAt || now - g_climbScanAt >= 500) {
    P arr;
    int n;
    g_climbScanAt = now;
    g_climbBotN = 0;
    g_climbLocal = 0;
    ca = ucf_perf_us();
    if (g_prBotType) {
      /* 2026-12-26：名单用本拍共享快照（蹲跳/蹲走若已查过就不再 FindObjects）。 */
      P* bots = bots_shared_bots(&n);
      for (i = 0; i < n && i < 64; i++) {
        P b = bots[i];
        P pl;
        if (!b || !uobj_live(b)) continue;
        pl = *(P*)((char*)b + 0x24);   /* Bot.thisPlayer */
        if (pl && uobj_live(pl) && g_climbBotN < 64) {
          g_climbBotObjs[g_climbBotN] = b;
          g_climbBots[g_climbBotN++] = pl;
        }
      }
    }
    if (g_plType) {
      arr = ((find_objs_t)RVA(R_FINDOBJS))(g_plType, 1, 0);
      if (arr) {
        n = *(int*)((char*)arr + 0x0C);
        if (n > 256) n = 256;
        for (i = 0; i < n; i++) {
          P pl = *(P*)((char*)arr + 0x10 + i * 4);
          if (!pl || !uobj_live(pl)) continue;
          if ((unsigned char)((unsigned char (*)(P))RVA(R_PL_ISMY))(pl)) { g_climbLocal = pl; break; }
        }
      }
    }
    cb = ucf_perf_us();
    cscan = cb - ca;
    if (ucf_perf_enabled()) ucf_perf_log("climb.scan bots=%d local=%d ms=%.3f", g_climbBotN, g_climbLocal ? 1 : 0, (double)cscan / 1000.0);
  }
  ca = ucf_perf_us();
  for (i = 0; i < g_climbBotN; i++) climb_process_one(g_climbBots[i], g_climbBotObjs[i], 1);
  if (g_climbLocal) climb_process_one(g_climbLocal, 0, 0);
  cb = ucf_perf_us();
  if (ucf_perf_enabled())
    ucf_perf_log("climb.detail ladders=%d bots=%d process_ms=%.3f total_ms=%.3f", g_climbN, g_climbBotN, (double)(cb - ca) / 1000.0, (double)(cb - ct0) / 1000.0);
}

void climb_adjust(int what, float delta) {
  CLIMB_SNAP before;
  CLIMB* c = climb_ensure_sel();
  float old, nv;
  int slot;
  if (!c) { toast_bad("准星对准要调的梯子，或先新建一根"); return; }
  slot = climb_slot_of(c);
  climb_snap(&before, c);
  old = (what == 0) ? c->w : ((what == 1) ? c->h : c->d);
  nv = old + delta;
  if (what == 0) {
    if (nv < 0.6f) nv = 0.6f;
    if (nv > 6.0f) nv = 6.0f;
  } else if (what == 1) {
    if (nv < 2.0f) nv = 2.0f;
    if (nv > 20.0f) nv = 20.0f;
  } else {
    if (nv < 0.2f) nv = 0.2f;
    if (nv > 2.0f) nv = 2.0f;
  }
  if (fabsf(nv - old) < 1.0e-5f) {
    toast_ok("梯子 #%d：%.1f×%.1f×%.1f（已到上下限）", c->id, c->w, c->h, c->d);
    return;
  }
  if (what == 0) {
    c->w = nv;
  } else if (what == 1) {
    c->h = nv;
    climb_update_ref(c);
    climb_drop_nodes(c);
    c->pending = 1;
    c->tried = 0;
  } else {
    c->d = nv;
  }
  {
    DWORD now = GetTickCount();
    int join = (g_climbEdN > 0 && g_climbAdjTop == g_climbEdN &&
                g_climbAdjSlot == slot && g_climbAdjWhat == what &&
                g_climbEd[g_climbEdN - 1].step == g_climbAdjStep &&
                g_climbEd[g_climbEdN - 1].kind == CED_CHG &&
                (DWORD)(now - g_climbAdjAt) < 800);
    if (join) {
      climb_ed_refresh(slot);             /* 还是这一次连续调整：只更新改后值 */
    } else {
      ed_step();                          /* 一次按键 / 一次连续调整 = 一步撤销 */
      climb_ed_note(CED_CHG, slot, &before);
      g_climbAdjTop = g_climbEdN;
      g_climbAdjStep = g_climbEd[g_climbEdN - 1].step;
      g_climbAdjSlot = slot;
      g_climbAdjWhat = what;
    }
    g_climbAdjAt = now;
  }
  editor_dirty_mk();
  g_visDirty = 1;
  toast_ok("梯子 #%d：%.1f×%.1f×%.1f · 可撤销", c->id, c->w, c->h, c->d);
}

int climb_menu_action(int act) {
  CLIMB* c;
  V3 p;
  if (act == C_NEW) {
    V3 sp, nrm;
    float yaw = yaw_norm(cam_dir_yaw() + 180.0f);
    float w = 1.5f, h = 6.0f, d = 0.6f, step = 2.0f;
    int flags = 7;
    int wall = 0;
    CLIMB* base;
    nrm.x = nrm.y = nrm.z = 0.0f;
    if (!cam_point_normal(&p, &nrm)) { toast_bad("准星没打到地面/墙面，先对准梯子底部"); return 0; }
    climb_place_point(&p);   /* 和虚线预置框同一套落点规则 */
    /* 2026-12-11 用户要求：连铺的梯子必须在同一根竖线上。
     * 准星落在某个梯子顶端时，直接接在它上面：同一个 x/z、同一个朝向、同样的宽高厚。
     * 以前每个都按相机重新摆，叠 4 个就歪出去 0.2 m、朝向差 30°。 */
    base = climb_stack_target(&p, &sp, &yaw);
    if (base) {
      p = sp;
      w = base->w; h = base->h; d = base->d;
      step = base->step; flags = base->flags;
    } else {
      /* 2026-12-12 用户要求：贴墙。人站得再歪，梯子也按墙面法线摆，背面贴在墙上。 */
      wall = climb_wall_fit(&nrm, &p, d, &yaw);
    }
    if (make_climb(p, yaw, w, h, d, step, flags) < 0) return 0;
    ed_step();                            /* 新建一根 = 一步撤销 */
    c = climb_sel_get();
    if (c && navfix_point_graph() && nav_count(navfix_point_graph()) > 0) {
      if (climb_build_nodes(c)) c->pending = 0;
      else c->tried = 1;
    }
    if (c) climb_ed_note(CED_ADD, climb_slot_of(c), 0);
    editor_dirty_mk();
    g_visDirty = 1;
    if (base)
      toast_ok("已接在梯子 #%d 顶端：同一根竖线 %.1f×%.1f×%.1f · 可撤销 · Ctrl+S 保存",
               base->id, w, h, d);
    else if (wall)
      toast_ok("已建梯子 #%d：贴墙 %.1f×%.1f×%.1f（朝向 %.0f°）· 可撤销 · Ctrl+S 保存",
               c ? c->id : 0, w, h, d, yaw);
    else
      toast_ok("已建梯子 #%d：%.1f×%.1f×%.1f · 底/顶自动接路点 · 可撤销 · Ctrl+S 保存",
               c ? c->id : 0, w, h, d);
    return 1;
  }
  if (act == C_YAW) {
    CLIMB_SNAP before;
    V3 hp, nrm;
    int wall = 0, slot;
    float ny = yaw_norm(cam_dir_yaw() + 180.0f);
    c = climb_ensure_sel();
    if (!c) { toast_bad("准星对准要摆朝向的梯子"); return 0; }
    slot = climb_slot_of(c);
    climb_snap(&before, c);
    /* 准星对着墙时按墙面法线摆正（人站歪了也能把已有梯子贴回去）；对着地面就按相机。 */
    nrm.x = nrm.y = nrm.z = 0.0f;
    if (cam_point_normal(&hp, &nrm)) wall = climb_wall_fit(&nrm, &hp, 0.0f, &ny);
    if (fabsf(yaw_norm(before.yaw - ny)) < 0.01f) {
      toast_ok("梯子 #%d 朝向没变：%.0f°", c->id, c->yaw);
      return 1;
    }
    ed_step();
    c->yaw = ny;
    climb_update_ref(c);
    climb_ed_note(CED_CHG, slot, &before);
    editor_dirty_mk();
    g_visDirty = 1;
    toast_ok("梯子 #%d 朝向 %.0f°（%s）· 可撤销", c->id, c->yaw, wall ? "贴墙对齐" : "相机 +180°");
    return 1;
  }
  if (act == C_MOVE) {
    if (!g_climbMoveArmed) {
      c = climb_ensure_sel();
      if (!c) { toast_bad("准星对准要移动的梯子"); return 0; }
      g_climbMoveArmed = 1;
      climb_move_collect(climb_slot_of(c));
      toast_ok("已选梯子 #%d%s：准星挪到新位置，再按 5 确认", c->id,
               g_climbMoveN ? "（上面连着的梯子会一起移动）" : "");
      return 1;
    }
    c = climb_sel_get();
    if (!c) {
      g_climbMoveArmed = 0;
      g_climbMoveN = 0;
      toast_bad("梯子没了，取消移动");
      return 0;
    }
    if (!cam_point(&p)) { toast_bad("准星没打到地面/墙面"); return 0; }
    {
      float ny = c->yaw;
      int snapId = climb_move_snap(c, &p, &ny);
      int slot = climb_slot_of(c);
      int carried = g_climbMoveN;
      int i;
      float stackTop = p.y + c->h;
      char note[96] = "";
      CLIMB_SNAP before;
      if (fabsf(c->p.x - p.x) < 0.001f && fabsf(c->p.y - p.y) < 0.001f &&
          fabsf(c->p.z - p.z) < 0.001f && fabsf(yaw_norm(c->yaw - ny)) < 0.01f &&
          carried == 0) {
        g_climbMoveArmed = 0;
        g_climbMoveN = 0;
        toast_ok("梯子 #%d 位置没变%s", c->id,
                 snapId ? "（已吸附在下面那根顶面）" : "");
        return 1;
      }
      climb_snap(&before, c);
      climb_ed_reserve(carried + 1);      /* 整列一次压下 N 条，先腾位置 */
      ed_step();                          /* 整列移动算一步撤销 */
      c->p = p;
      c->yaw = ny;
      climb_update_ref(c);
      climb_drop_nodes(c);
      c->pending = 1;
      c->tried = 0;
      climb_ed_note(CED_CHG, slot, &before);
      for (i = 0; i < g_climbMoveN; i++) {
        CLIMB* u = climb_at(g_climbMoveSlot[i]);
        CLIMB_SNAP bu;
        if (!u) continue;
        climb_snap(&bu, u);
        /* 按从低到高的顺序重新贴成一条竖线：底面对上一根的顶面，
         * 原来错开 / 留缝的也在这里合上。 */
        u->p.x = p.x;
        u->p.y = stackTop;
        u->p.z = p.z;
        u->yaw = ny;
        stackTop += u->h;
        climb_update_ref(u);
        climb_drop_nodes(u);
        u->pending = 1;
        u->tried = 0;
        climb_ed_note(CED_CHG, g_climbMoveSlot[i], &bu);
      }
      g_climbMoveN = 0;
      g_climbMoveArmed = 0;
      climb_rebuild_all();                /* 整列按低到高重接，接缝不留断线 */
      if (carried) snprintf(note, sizeof note, "，上面 %d 根一起移动", carried);
      if (snapId) {
        int n = (int)strlen(note);
        snprintf(note + n, sizeof note - (size_t)n, "，吸附在梯子 #%d 顶面", snapId);
      }
      editor_dirty_mk();
      g_visDirty = 1;
      toast_ok("梯子 #%d 已移动%s · 可撤销 · Ctrl+S 保存", c->id, note);
      return 1;
    }
  }
  if (act == C_LINK) {
    c = climb_ensure_sel();
    if (!c) { toast_bad("先对准一个梯子"); return 0; }
    climb_drop_nodes(c);
    c->pending = 1;
    c->tried = 0;
    if (climb_build_nodes(c)) c->pending = 0; else c->tried = 1;
    editor_dirty_mk();
    toast_ok("梯子 #%d 路点已重建：%d 点 / 底接点 %d / 顶接点 %d",
             c->id, c->nodeN, c->anchorBot, c->anchorTop);
    return 1;
  }
  if (act == C_WHO) {
    CLIMB_SNAP before;
    int slot;
    c = climb_ensure_sel();
    if (!c) { toast_bad("准星对准要切换的梯子"); return 0; }
    slot = climb_slot_of(c);
    climb_snap(&before, c);
    ed_step();
    c->flags ^= 2;
    climb_ed_note(CED_CHG, slot, &before);
    editor_dirty_mk();
    toast_ok("梯子 #%d：%s · 可撤销", c->id, (c->flags & 2) ? "人机+玩家" : "仅人机");
    return 1;
  }
  if (act == C_DEL) {
    if (!g_climbDelArm) {
      c = climb_ensure_sel();
      if (!c) { toast_bad("准星对准要删的梯子"); return 0; }
      g_climbDelArm = 1;
      toast_bad("再按一次 5 删除梯子 #%d", c->id);
      return 1;
    }
    c = climb_sel_get();
    g_climbDelArm = 0;
    if (!c) return 0;
    {
      CLIMB_SNAP before;
      int slot = climb_slot_of(c);
      int id = c->id;
      climb_snap(&before, c);
      ed_step();                          /* 一次删除 = 一步撤销 */
      climb_ed_note(CED_DEL, slot, &before);
      elog("climb: delete #%d at %.2f %.2f %.2f (undoable)", id, c->p.x, c->p.y, c->p.z);
      climb_remove_slot(slot);
      g_climbSel = -1;
      editor_dirty_mk();
      g_visDirty = 1;
      toast_ok("梯子 #%d 已删 · 可撤销 · Ctrl+S 保存", id);
    }
    return 1;
  }
  toast_bad("宽度/高度/厚度用 ←/→、Shift+←/→、Ctrl+←/→ 调");
  return 0;
}

int save_file(void) {
  FILE* f;
  int i, t, c1 = 0, c2 = 0, c3 = 0, c5 = 0, c6 = 0, c7 = 0, sa = 0, sd = 0, c8 = 0, c9 = 0, c10 = 0;
  if (!g_file[0]) return 0;
  if (g_navReadOnly) {          /* 成品档：守卫点 / 区 / 蹲守 / 标签一律不许游戏内落盘 */
    if (!g_saveWarned) {
      g_saveWarned = 1;
      elog("markers: save blocked - this launch is read-only (UCF_NAV_READONLY)");
    }
    return 0;
  }
  CreateDirectoryA(g_dir, 0);
  {
    char dir[MAX_PATH];
    strcpy(dir, g_file);
    { char* s = strrchr(dir, '\\'); if (s) *s = 0; }
    CreateDirectoryA(dir, 0);
  }
  f = fopen(g_file, "w");
  if (!f) { elog("save: cannot open %s", g_file); return 0; }
  for (i = 0; i < g_n; i++) {
    if (g_mk[i].type == 1) c1++;
    else if (g_mk[i].type == 2) c2++;
    else if (g_mk[i].type == 3) c3++;
    else if (g_mk[i].type == 5) c5++;
    else if (g_mk[i].type == MT_ENTRY) c6++;
    else if (g_mk[i].type == MT_ESCAPE) c7++;
    else if (g_mk[i].type == MT_REDBOX) c8++;
    else if (g_mk[i].type == MT_BLUEBOX) c9++;
  }
  for (t = 0; t < SPAWN_TEAMS; t++) { sa += g_spawnAddN[t]; sd += g_spawnDelN[t]; }
  for (i = 0; i < CLIMB_MAX; i++) if (g_climb[i].refGo) c10++;
  fprintf(f, "# ucf_mod markers v1  crouch=%d nanopos=%d area=%d tag=%d entrance=%d escape=%d spawnadd=%d spawndel=%d redbox=%d bluebox=%d climb=%d\n",
          c1, c2, c3, c5, c6, c7, sa, sd, c8, c9, c10);
  fprintf(f, "# crouch <team 0BL/1GR/2中立> <x> <y> <z> [yaw] [always]   yaw 未知省略；always 省略=0普通，1=常驻\n");
  fprintf(f, "# area <scale*10> <x> <y> <z> [aid]\n");
  fprintf(f, "# nanopos <areaId> <x> <y> <z> <safety>   守卫点不再写 yaw（方向由 entrance 决定）\n");
  fprintf(f, "# entrance <areaId> <x> <y> <z>   守卫区观察方向（并进每个守卫点的 zoomPos）\n");
  fprintf(f, "# escape <areaId> <x> <y> <z>     守卫区被压时的逃跑落点\n");
  fprintf(f, "# tag <tag> <x> <y> <z>\n");
  fprintf(f, "# spawn <team 0BL/1GR/2中立> <x> <y> <z> <yaw>   / spawndel <team> <x> <y> <z>\n");
  fprintf(f, "# redbox <x> <y> <z>    升级箱点位：红箱给幽灵方（62 s 掉），蓝箱给人类方（91 s 掉）\n");
  fprintf(f, "# bluebox <x> <y> <z>\n");
  fprintf(f, "# climb <x> <y> <z> <yaw> <width> <height> <depth> <step> <flags>\n");
  fprintf(f, "# nano_safety %d   新建守卫点的默认安全等级（0~3，菜单里选）\n", g_nanoSafety);
  fprintf(f, "# crouch_always %d   新建蹲守点的默认模式（0普通/1常驻，选中蹲守项按 ←/→ 选）\n", g_crouchAlways ? 1 : 0);
  for (i = 0; i < g_n; i++) {
    MK* m = &g_mk[i];
    if (m->type == 1) {
      /* 第 5 列 = 朝向（度，0=北）；第 6 列可选 always（1=常驻，普通省略）。
       * 普通点保持老格式，旧版插件照样能读；常驻且朝向未知时用 YAW_NONE 占位。 */
      if (m->always) {
        float yaw = (m->yaw > YAW_NONE + 1.0f) ? m->yaw : YAW_NONE;
        fprintf(f, "crouch %d %.3f %.3f %.3f %.1f 1\n", m->prm, m->p.x, m->p.y, m->p.z, yaw);
      } else if (m->yaw > YAW_NONE + 1.0f) {
        fprintf(f, "crouch %d %.3f %.3f %.3f %.1f\n", m->prm, m->p.x, m->p.y, m->p.z, m->yaw);
      } else {
        fprintf(f, "crouch %d %.3f %.3f %.3f\n", m->prm, m->p.x, m->p.y, m->p.z);
      }
    }
    /* 2026-11-25：area 行补上 aid。以前靠「建的顺序」推 aid，删过区再进图，
     * nanopos 的 areaId 就对不上了（点位静默丢失）。旧文件只有 4 列，照样能读。 */
    else if (m->type == 3) fprintf(f, "area %d %.3f %.3f %.3f %d\n", m->prm, m->p.x, m->p.y, m->p.z, m->aid);
    else if (m->type == 2)
      fprintf(f, "nanopos %d %.3f %.3f %.3f %d\n", m->aid, m->p.x, m->p.y, m->p.z, m->prm);
    else if (m->type == 5) fprintf(f, "tag %d %.3f %.3f %.3f\n", m->prm, m->p.x, m->p.y, m->p.z);
    else if (m->type == MT_ENTRY)
      fprintf(f, "entrance %d %.3f %.3f %.3f\n", m->aid, m->p.x, m->p.y, m->p.z);
    else if (m->type == MT_ESCAPE)
      fprintf(f, "escape %d %.3f %.3f %.3f\n", m->aid, m->p.x, m->p.y, m->p.z);
    else if (m->type == MT_REDBOX)
      fprintf(f, "redbox %.3f %.3f %.3f\n", m->p.x, m->p.y, m->p.z);
    else if (m->type == MT_BLUEBOX)
      fprintf(f, "bluebox %.3f %.3f %.3f\n", m->p.x, m->p.y, m->p.z);
  }
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    if (!c->refGo) continue;
    fprintf(f, "climb %.3f %.3f %.3f %.1f %.2f %.2f %.2f %.2f %d\n",
            c->p.x, c->p.y, c->p.z, c->yaw, c->w, c->h, c->d, c->step, c->flags);
  }
  for (t = 0; t < SPAWN_TEAMS; t++) {
    for (i = 0; i < g_spawnAddN[t]; i++)
      fprintf(f, "spawn %d %.3f %.3f %.3f %.1f\n", t,
              g_spawnAdd[t][i].p.x, g_spawnAdd[t][i].p.y, g_spawnAdd[t][i].p.z,
              g_spawnAdd[t][i].yaw);
    for (i = 0; i < g_spawnDelN[t]; i++)
      fprintf(f, "spawndel %d %.3f %.3f %.3f\n", t,
              g_spawnDel[t][i].p.x, g_spawnDel[t][i].p.y, g_spawnDel[t][i].p.z);
  }
  fclose(f);
  elog("saved %d markers (crouch=%d nanopos=%d area=%d tag=%d entrance=%d escape=%d spawnadd=%d spawndel=%d climb=%d) -> %s",
       g_n, c1, c2, c3, c5, c6, c7, sa, sd, c10, g_file);
  overlay_refresh();
  return 1;
}

void reset_markers(void) {
  g_n = 0;
  g_areaCount = 0;
  g_curArea = -1;
  g_areaMoveAid = -1;               /* 换图：待移动的区随旧场景一起作废 */
  memset(g_aidMk, 0, sizeof(g_aidMk));
  memset(g_areaLive, 0, sizeof(g_areaLive));   /* 换图：旧守卫区随场景销毁，激活标记一起清 */
  memset(g_aidUsed, 0, sizeof(g_aidUsed));
  /* 出生点：换图后 MapManager 是新的，原生快照/写回指针全部作废，等下次进图重拍。
   * 新增/删除清单来自 markers.txt，由 load_file() 重新读进来。 */
  memset(g_spawnOrigN, 0, sizeof(g_spawnOrigN));
  memset(g_spawnOrigOk, 0, sizeof(g_spawnOrigOk));
  memset(g_spawnAddN, 0, sizeof(g_spawnAddN));
  memset(g_spawnDelN, 0, sizeof(g_spawnDelN));
  memset(g_spawnWritten, 0, sizeof(g_spawnWritten));
  memset(g_spawnCaptured, 0, sizeof(g_spawnCaptured));
  /* 红蓝箱：换图后 MapManager 是新的，原生快照同样作废 */
  memset(g_box, 0, sizeof g_box);
  climb_reset();
  g_spawnGap = 0.0f;
  g_spawnGapOk = 0;
  g_spawnHeightsFixed = 0;
}

/* markers.txt 里只跟出生点有关的两行（load_file 和「开局抢跑」共用一份解析）：
 *   spawn <team> <x> <y> <z> <yaw>   /   spawndel <team> <x> <y> <z>
 * 返回 1 = 这行是出生点（已经记进 g_spawnAdd / g_spawnDel）。 */
int spawn_parse_line(const char* line) {
  float x, y, z, yaw = 0.0f;
  int a;
  if (!line) return 0;
  if (sscanf(line, "spawndel %d %f %f %f", &a, &x, &y, &z) == 4) {
    if (a >= 0 && a < SPAWN_TEAMS && g_spawnDelN[a] < MAX_SPAWN_EDIT) {
      SPT* s = &g_spawnDel[a][g_spawnDelN[a]++];
      memset(s, 0, sizeof *s);
      s->p.x = x; s->p.y = y; s->p.z = z;
    }
    return 1;
  }
  if (sscanf(line, "spawn %d %f %f %f %f", &a, &x, &y, &z, &yaw) == 5) {
    if (a >= 0 && a < SPAWN_TEAMS && g_spawnAddN[a] < MAX_SPAWN_EDIT) {
      SPT* s = &g_spawnAdd[a][g_spawnAddN[a]++];
      s->p.x = x; s->p.y = y; s->p.z = z; s->yaw = yaw;
    }
    return 1;
  }
  return 0;
}

int load_file(void) {
  FILE* f = 0;
  char line[256];
  int made = 0;
  size_t mlen = 0;
  const char* mem;
  const char* mp = 0;
  const char* mend = 0;
  int from_mem;
  if (!g_file[0]) return 0;
  /* 2026-12-26：后台预读成品 markers.txt；有缓存就只解析内存，省掉主线程读盘。
   * 创建守卫区/守卫点等引擎对象仍在主线程逐条执行，不改变创建顺序。 */
  mem = nav_precache_raw(g_file, &mlen);
  from_mem = (mem && mlen > 0);
  if (from_mem) { mp = mem; mend = mem + mlen; }
  else {
    f = fopen(g_file, "r");
    if (!f) { elog("load: no markers file yet (%s)", g_file); return 0; }
  }
  for (;;) {
    float x, y, z, yaw = YAW_NONE;      /* yaw：crouch / nanopos 的可选朝向列 */
    if (from_mem) {
      const char* eol;
      size_t len;
      if (mp >= mend) break;
      eol = mp;
      while (eol < mend && *eol != '\n') eol++;
      len = (size_t)(eol - mp);
      if (len > sizeof(line) - 1) len = sizeof(line) - 1;
      memcpy(line, mp, len);
      line[len] = 0;
      if (len > 0 && line[len - 1] == '\r') line[len - 1] = 0;
      mp = (eol < mend) ? eol + 1 : eol;
    } else if (!fgets(line, sizeof(line), f)) break;
    if (line[0] == 0 || line[0] == '\r') continue;
    float cw, ch, cd, cstep;
    int a, b, cflags, al = 0;
    if (sscanf(line, "# nano_safety %d", &a) == 1) {
      g_nanoSafety = (a >= 0 && a <= 3) ? a : 3;
      continue;
    }
    if (sscanf(line, "# crouch_always %d", &a) == 1) {
      g_crouchAlways = a ? 1 : 0;
      continue;
    }
    if (line[0] == '#' || line[0] == '\n' || line[0] == '\r') continue;
    if (spawn_parse_line(line)) continue;   /* spawn / spawndel */
    if (sscanf(line, "climb %f %f %f %f %f %f %f %f %d",
               &x, &y, &z, &yaw, &cw, &ch, &cd, &cstep, &cflags) == 9) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_climb(p, yaw, cw, ch, cd, cstep, cflags) >= 0) made++;
    } else if (sscanf(line, "area %d %f %f %f %d", &a, &x, &y, &z, &b) == 5) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_area_aid(a, p, b)) made++;
    } else if (sscanf(line, "area %d %f %f %f", &a, &x, &y, &z) == 4) {
      V3 p; p.x = x; p.y = y; p.z = z;          /* 旧文件：没有 aid 列，按顺序分配 */
      if (make_area(a, p)) made++;
    } else if (sscanf(line, "nanopos %d %f %f %f %d", &a, &x, &y, &z, &b) >= 5) {
      /* 5 列；老文件的第 6 列 yaw 已经不再使用（守卫点方向由 entrance 决定） */
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_nanopos(a, p, b, YAW_NONE)) made++;
    } else if (sscanf(line, "entrance %d %f %f %f", &a, &x, &y, &z) == 4) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_entrance(a, p)) made++;
    } else if (sscanf(line, "escape %d %f %f %f", &a, &x, &y, &z) == 4) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_escape(a, p)) made++;
    } else if (sscanf(line, "redbox %f %f %f", &x, &y, &z) == 3) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_box(0, p)) made++;
    } else if (sscanf(line, "bluebox %f %f %f", &x, &y, &z) == 3) {
      V3 p; p.x = x; p.y = y; p.z = z;
      if (make_box(1, p)) made++;
    } else if (sscanf(line, "crouch %d %f %f %f %f %d", &a, &x, &y, &z, &yaw, &al) >= 4) {
      V3 p; p.x = x; p.y = y; p.z = z;
      /* 存档存原生 team：0=BL（红球）/ 1=GR（蓝球）/ 2=Neutral（黄球）；
       * 第 6 列 always 省略或 0 = 普通，1 = 常驻；老文件 0/1 与无 always 原义不变。 */
      if (make_crouch(p, yaw, a, crouch_ball_slot(a), al ? 1 : 0)) made++;
    } else if (sscanf(line, "tag %d %f %f %f", &a, &x, &y, &z) == 4) {
      V3 p; p.x = x; p.y = y; p.z = z;
      make_tag(p, a, 3.0f);
      made++;
    }
  }
  if (f) fclose(f);
  elog("loaded %d markers from %s%s", made, g_file, from_mem ? " [preloaded text]" : "");
  overlay_refresh();
  return made;
}

/* how many crouch markers this editor created (so navfix can tell them apart
 * from the map's own points before deciding to bulk-inject its draft grid) */
int editor_crouch_made(void) {
  int i, c = 0;
  for (i = 0; i < g_n; i++) if (g_mk[i].type == 1) c++;
  return c;
}
void make_tag(V3 p, int tag, float radius) {
  P g = navfix_point_graph();
  int i, n, hit = 0;
  if (!g) return;
  n = nav_count(g);
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    V3 q;
    if (!nd) continue;
    nav_pos(nd, &q);
    if (nav_d2(&p, &q) <= radius * radius) { nav_set_tag(nd, tag); hit++; }
  }
  add_mk(5, p, -1, -1, tag, 0, 0, spawn_vis(p, 0.30f, 5));
  elog("wpmenu: tag zone tag=%d radius=%.1f nodes=%d", tag, radius, hit);
  g_visDirty = 1;
}
