/* ed_spawn.c - 出生点三阵营、红蓝升级箱、MapManager.GetSpawnPoint 整函数替换
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_spawn.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static const int  SPAWN_OFF[SPAWN_TEAMS] = { 0x10, 0x14, 0x18 };   /* MapManager 字段偏移 */

static const char* SPAWN_NAME[SPAWN_TEAMS] = { "BL", "GR", "中立" };

static SPT g_spawnOrig[SPAWN_TEAMS][MAX_SPAWN_ORIG];

static int  g_hookOn;                    /* 取点钩子是否已装上（早 tick 要读） */

/* ---- 红 / 蓝升级箱注入（2026-12-01）---------------------------------------
 * MapManager 里四个跟升级箱有关的字段：
 *   SP_RedBox@0x20 / SP_BlueBox@0x24   SpawnPoint[]（元素 16 B = Vector3 + 朝向）
 *   IDList_RedBox@0x2C / IDList_BlueBox@0x30   List<int>，可用点位索引池
 * 掉落时 GetSupplyBoxPoint 从索引池随机取一个 index 并移除，再用 index 去数组取坐标；
 * 箱子被捡/过期后 ReleaseSupplyBoxPoint 把 index 放回。
 * 空数组 = 不掉箱子（storm 原生就是这样），所以这里把 markers 的坐标追加进去，
 * 再把索引池重建成 0..n-1。幂等：数组内容一样就不重写。 */
static const int BOX_OFF_ARR[2] = { 0x20, 0x24 };

static const int BOX_OFF_IDS[2] = { 0x2C, 0x30 };

static const char* BOX_NAME[2] = { "红箱", "蓝箱" };

/* ---- 开局抢跑（2026-11-27）---------------------------------------------
 * 现象：进房间第一波人机**先**在原生点出生（连删掉的原生点也照样被用），
 *       打死之后才在改过的点上复活。
 * 原因：出生点数组以前只在 editor_on_scene 里套 —— 那是 navfix 的"场景通知"，
 *       要等 PointGraph 扫完（换图后常要 1~3 s），而人机第一次出生早就过去了。
 * 做法：不等场景通知。主线程高频 tick（hi-res WM_TIMER ≈15 ms，兜底 4 Hz）里盯着
 *       MapManager 实例：一换实例（= 新的一局 / 换图）且 SP_* 已经拆出来（Awake 跑过），
 *       立刻只从 markers 里读 spawn / spawndel 两行并写回数组。
 *       其他标记（蹲守/守卫区/标签）仍等 editor_on_scene，那些要等组件就绪。 */
static P g_spawnEarlyMm;      /* 已经抢跑过的 MapManager 实例（只比指针，不解引用） */

static int g_hookId[SPAWN_TEAMS];    /* 我们自己的取点轮转（对应游戏的 SPID_*） */

static unsigned char g_hookSave[5];

/* 这张图的钩子数据必须对得上：MapManager 换了实例 = 新的一局 / 换图，
 * 旧图的原生快照和编辑清单都不能再用（否则第一波会拿到上一张图的坐标）。 */
static P g_hookMm;

/* ---- 本文件内部用的前置声明 ---- */
static P mm_inst(void);
static void spawn_fix_heights_all(void);
static void spawn_capture(int team, P arr);
static int spawn_effective(int team, SPT* out, int* addIdx, int cap);
static int spawn_arr_same(P arr, const SPT* pts, int n);
static void spawn_clear_ids(void);
static int spawn_write(int team, P mm, const SPT* pts, int n);
static int box_marker_type(int kind);
static int box_ids_fill(P list, int n);
static int box_arr_same(P arr, const SPT* pts, int n);
static int spawn_early_load(void);
static void hook_sync(void);
static int hook_points(int team, SPT* out, int cap);
static void* __cdecl spawn_hook_get(SPT* ret, int team, void* method);

/* ================= 出生点编辑：MapManager.SP_BL / SP_GR / SP_Netural =================
 * 数据来源：0x10 = SP_BL（team 0 幽灵/潜伏者）、0x14 = SP_GR（team 1 保卫者）、
 * 0x18 = SP_Netural（team 2 中立；个人竞技里 gameMode=DeathMatch，AddPlayer 会把全员
 * 设成 Neutral，重生只读这个数组 —— 只改 BL/GR 时个人竞技"加了点也没人出生"）；
 * 数组头和 IL2CPP 数组一样：长度 +0xC，元素 +0x10 起、每个 16 B。
 * 原生点只在进图时拍一次快照（g_spawnOrig），之后所有改动都在
 * 「新增（优先）- 原生去删除」上重算；不碰场景里的 pointDic，也不写原图。
 *
 * 2026-11-27 反编译核实（GameAssembly RVA）：
 *   Player.Spawn（0xB53760，内联了 <Spawn>g__MoveToRespawnPos）每次重生都
 *   call MapManager.GetSpawnPoint(team)（0xAEB6E0），人机也是走这条路
 *   （Mode_TeamDeath/Mode_DeathMatch.DeathEvent -> Player.Respawn -> 协程 -> Player.Spawn）。
 *   取点用静态计数器 SPID_*：MapManager.NewGameRoundStart 每回合把它设成
 *   Random.Range(0, len)，之后顺序轮转。所以新增点必须排在数组前面，
 *   否则要轮完一遍原生点才轮到它，看起来就是"加了没用"。 */

static P mm_inst(void) {
  P mm = 0;
  if (g_mmInstField && x_field_static_get_value) x_field_static_get_value(g_mmInstField, &mm);
  if (mm && !uobj_live(mm)) mm = 0;
  return mm;
}

/* 从 p 上方 up 米往下打一条射线取脚下地面（返回碰撞点 y）。
 * normal_y 可选：RaycastHit.normal.y（0..1），跟随采样用它筛掉斜坡/凹凸。
 * 层掩码 1 和 cam_point_ray / 贴地用的同一条（地图地面在 Default 层）。 */
int ground_below_n(V3 p, float up, float maxd, V3* out, float* normal_y) {
  V3 o, d;
  char hit[128];
  raycast_t rc = (raycast_t)RVA(R_RAYCAST);
  o.x = p.x; o.y = p.y + up; o.z = p.z;
  d.x = 0.0f; d.y = -1.0f; d.z = 0.0f;
  if (!rc(o, d, hit, maxd, 1, 0)) return 0;
  if (out) *out = *(V3*)hit;
  if (normal_y) *normal_y = *(float*)(hit + 16);   /* RaycastHit.normal.y */
  return 1;
}

int ground_below(V3 p, float up, float maxd, V3* out) {
  return ground_below_n(p, up, maxd, out, 0);
}

/* 本图"原生出生点比地面高多少"：拿原生点逐个往下打射线，取平均。
 * 只采样"明显站在地面上"的点（-0.5 ~ 3 m），量不到就退回 0.05 m（老行为）。 */
float spawn_height_gap(void) {
  int team, i, n = 0;
  float sum = 0.0f;
  if (g_spawnGapOk) return g_spawnGap;
  for (team = 0; team < SPAWN_TEAMS && n < 12; team++) {
    for (i = 0; i < g_spawnOrigN[team] && n < 12; i++) {
      V3 s = g_spawnOrig[team][i].p, g;
      float d;
      if (!ground_below(s, 1.5f, 40.0f, &g)) continue;
      d = s.y - g.y;
      if (d < -0.5f || d > 3.0f) continue;
      sum += d; n++;
    }
  }
  g_spawnGap = (n > 0) ? (sum / (float)n) : 0.05f;
  if (!(g_spawnGap > 0.02f && g_spawnGap < 3.0f)) g_spawnGap = 0.05f;
  g_spawnGapOk = (n > 0) ? 1 : 0;
  if (n > 0)
    elog("spawn: 高度基准 = 脚下地面 + %.2f m（按 %d 个原生出生点测得）", g_spawnGap, n);
  return g_spawnGap;
}

/* 把新增点抬到和游戏原生点一样高：地面 + gap。底下是空的（平台外/虚空）就不动，
 * 免得把一个本来就该悬空/在别处的点拽到看不见的地方。 */
void spawn_fix_height(V3* p) {
  V3 g;
  float want, gap;
  if (!p) return;
  if (!ground_below(*p, 1.0f, 40.0f, &g)) return;
  gap = spawn_height_gap();
  want = g.y + gap;
  if (fabsf(p->y - want) < 0.02f) { p->y = want; return; }
  elog("spawn: 高度对齐 y %.2f → %.2f（地面 %.2f + 原生高度 %.2f）",
       p->y, want, g.y, gap);
  p->y = want;
}

/* 原生点抓到之后跑一次：把 markers 里读进来的历史新增点（旧版本存的低高度）一起对齐。 */
static void spawn_fix_heights_all(void) {
  int team, i, k = 0;
  for (team = 0; team < SPAWN_TEAMS; team++)
    for (i = 0; i < g_spawnAddN[team]; i++) {
      float y0 = g_spawnAdd[team][i].p.y;
      spawn_fix_height(&g_spawnAdd[team][i].p);
      if (g_spawnAdd[team][i].p.y != y0) k++;
    }
  if (k) elog("spawn: 已把 %d 个新增出生点的高度对齐到原生高度（Ctrl+S 后落盘）", k);
}

static void spawn_capture(int team, P arr) {
  int n = 0;
  if (arr && mem_ok(arr, 0x10)) {
    n = *(int*)((char*)arr + 0xC);
    if (n < 0) n = 0;
    if (n > MAX_SPAWN_ORIG) {
      elog("spawn: 原生 team=%d 有 %d 个，超过上限 %d，只取前 %d 个",
           team, n, MAX_SPAWN_ORIG, MAX_SPAWN_ORIG);
      n = MAX_SPAWN_ORIG;
    }
    if (n && !mem_ok((char*)arr + 0x10, (size_t)n * 16)) {
      elog("spawn: 原生 team=%d 数据不可读，按 0 个处理", team);
      n = 0;
    }
    if (n) memcpy(g_spawnOrig[team], (char*)arr + 0x10, (size_t)n * 16);
  }
  g_spawnOrigN[team] = n;
  g_spawnOrigOk[team] = 1;
  g_spawnCaptured[team] = arr;
  elog("spawn: 原生快照 team=%d n=%d", team, n);
}

/* 新增点排前面 + 原生（去掉删掉的）按原顺序接在后面；addIdx 回填新增点在
 * g_spawnAdd 里的下标（-1 = 原生点），删除时据此决定摘哪一边。
 * 为什么新增优先：游戏的 SPID_* 每回合随机起头再顺序轮转，新增点排在末尾时要
 * 轮到它得先走完一串原生点，玩家看到的就是"出生点没用"。 */
static int spawn_effective(int team, SPT* out, int* addIdx, int cap) {
  unsigned char drop[MAX_SPAWN_ORIG];
  int i, j, n = 0;
  memset(drop, 0, sizeof drop);
  for (i = 0; i < g_spawnDelN[team]; i++) {
    for (j = 0; j < g_spawnOrigN[team]; j++) {
      if (drop[j]) continue;
      if (fabsf(g_spawnOrig[team][j].p.x - g_spawnDel[team][i].p.x) < 0.02f &&
          fabsf(g_spawnOrig[team][j].p.y - g_spawnDel[team][i].p.y) < 0.02f &&
          fabsf(g_spawnOrig[team][j].p.z - g_spawnDel[team][i].p.z) < 0.02f) {
        drop[j] = 1;
        break;
      }
    }
  }
  for (i = 0; i < g_spawnAddN[team] && n < cap; i++) {
    out[n] = g_spawnAdd[team][i];
    if (addIdx) addIdx[n] = i;
    n++;
  }
  for (j = 0; j < g_spawnOrigN[team] && n < cap; j++) {
    if (drop[j]) continue;
    out[n] = g_spawnOrig[team][j];
    if (addIdx) addIdx[n] = -1;
    n++;
  }
  return n;
}

int spawn_count(int team) {
  unsigned char drop[MAX_SPAWN_ORIG];
  int i, j, n = 0;
  if (team < 0 || team >= SPAWN_TEAMS || !g_spawnOrigOk[team]) return -1;
  memset(drop, 0, sizeof drop);
  for (i = 0; i < g_spawnDelN[team]; i++)
    for (j = 0; j < g_spawnOrigN[team]; j++)
      if (!drop[j] &&
          fabsf(g_spawnOrig[team][j].p.x - g_spawnDel[team][i].p.x) < 0.02f &&
          fabsf(g_spawnOrig[team][j].p.y - g_spawnDel[team][i].p.y) < 0.02f &&
          fabsf(g_spawnOrig[team][j].p.z - g_spawnDel[team][i].p.z) < 0.02f) {
        drop[j] = 1;
        break;
      }
  for (j = 0; j < g_spawnOrigN[team]; j++) if (!drop[j]) n++;
  return n + g_spawnAddN[team];
}

static int spawn_arr_same(P arr, const SPT* pts, int n) {
  int i;
  if (!arr || !mem_ok(arr, 0x10)) return n == 0;
  if (*(int*)((char*)arr + 0xC) != n) return 0;
  if (n <= 0) return 1;
  if (!mem_ok((char*)arr + 0x10, (size_t)n * 16)) return 0;
  for (i = 0; i < n; i++)
    if (memcmp((char*)arr + 0x10 + i * 16, &pts[i], 16) != 0) return 0;
  return 1;
}

/* 三个取点计数器一起清零：数组长度可能变短，SPID 越界会让 GetSpawnPoint 抛异常；
 * 长度变长时清零也正好让"下一次取点"从第 1 个（= 新增点）开始。 */
static void spawn_clear_ids(void) {
  int t, zero = 0;
  if (!x_field_static_set_value) return;
  for (t = 0; t < SPAWN_TEAMS; t++)
    if (g_spidFld[t]) x_field_static_set_value(g_spidFld[t], &zero);
}

static int spawn_write(int team, P mm, const SPT* pts, int n) {
  P na;
  unsigned h = 0;
  int off = SPAWN_OFF[team];
  if (!g_spawnCls || !x_array_new || !mm) return 0;
  if (n <= 0) return 0;
  if (sizeof(SPT) != 16) {
    elog("spawn: SPT 大小 %d != 16，禁用以防写花托管堆", (int)sizeof(SPT));
    return 0;
  }
  na = x_array_new(g_spawnCls, (unsigned)n);
  if (!na) { elog("spawn: array_new(%d) 失败", n); return 0; }
  if (*(int*)((char*)na + 0xC) != n) {
    elog("spawn: 新数组长度 %d != %d，放弃写入", *(int*)((char*)na + 0xC), n);
    return 0;
  }
  /* 最硬的防线：数组字节长度必须正好 n*16。元素类拿错时这里会拦住，
   * 不会把 memcpy 写到托管堆外面。 */
  if (x_array_get_byte_length && x_array_get_byte_length(na) != n * 16) {
    elog("spawn: 数组字节长度 %d != %d（元素不是 16 B），放弃写入",
         x_array_get_byte_length(na), n * 16);
    return 0;
  }
  /* 填数据期间先拿句柄钉住：这段是原生代码，GC 不知道 na 是活的。
   * （plugin.c 注入数组时也是同一套做法。） */
  if (x_gchandle_new) h = x_gchandle_new(na, 0);
  memcpy((char*)na + 0x10, pts, (size_t)n * 16);
  /* 和 navfix / plugin.c 同一套写法：先写屏障再显式写字段。 */
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(mm, (char*)mm + off, na);
  *(P*)((char*)mm + off) = na;
  if (h && x_gchandle_free) x_gchandle_free((P)(size_t)h);
  /* 数组长度变了：SPID_* 可能已经超过新长度（取点函数会越界检查），
   * 每写一次就清零 —— 新增点现在排在最前面，清零 = 下一次重生就用第 1 个新增点。
   * 还原原生数组（spawn_restore_orig）也走这里，同样安全。 */
  spawn_clear_ids();
  g_spawnWritten[team] = na;
  return 1;
}

int spawn_apply(void) {
  SPT fin[MAX_SPAWN_ORIG + MAX_SPAWN_EDIT];
  P mm;
  int team, ok = 1, edits = 0;
  for (team = 0; team < SPAWN_TEAMS; team++)
    if (g_spawnAddN[team] || g_spawnDelN[team]) edits = 1;
  if (!edits) return 1;
  mm = mm_inst();
  if (!mm) return 0;
  for (team = 0; team < SPAWN_TEAMS; team++) {
    P cur;
    int n;
    if (!g_spawnAddN[team] && !g_spawnDelN[team]) continue;
    cur = *(P*)((char*)mm + SPAWN_OFF[team]);
    /* 指针既不是我们写回去的那份、也不是拍快照时那份 = 游戏重建了数组
     * （最典型：进图时我们先写、MapManager.Awake 后跑）。重新拍快照。 */
    if (!g_spawnOrigOk[team] ||
        (cur != g_spawnWritten[team] && cur != g_spawnCaptured[team])) {
      spawn_capture(team, cur);
      g_spawnWritten[team] = 0;
    }
    if (!g_spawnHeightsFixed && g_spawnOrigOk[team]) {
      spawn_fix_heights_all();      /* 旧值（+0.05）在这里一次性改正 */
      g_spawnHeightsFixed = 1;
    }
    n = spawn_effective(team, fin, 0, (int)(sizeof fin / sizeof fin[0]));
    if (n <= 0) {
      /* 原生还没读到（进图瞬间）时安静等着；真把点删空了才值得报一行。 */
      if (g_spawnOrigN[team] > 0)
        elog("spawn: team=%s 结果为空，保留原生 %d 个（空数组会让游戏越界）",
             SPAWN_NAME[team], g_spawnOrigN[team]);
      continue;
    }
    if (spawn_arr_same(cur, fin, n)) { g_spawnWritten[team] = cur; continue; }
    if (!spawn_write(team, mm, fin, n)) { ok = 0; continue; }
    elog("spawn: team=%s 写回 新增 %d + 原生 %d - 删除 %d = %d 个；"
         "顺序[0]=%0.2f %0.2f %0.2f，SPID 清零（下一次取点 = 第 1 个）",
         SPAWN_NAME[team], g_spawnAddN[team], g_spawnOrigN[team], g_spawnDelN[team], n,
         fin[0].p.x, fin[0].p.y, fin[0].p.z);
  }
  return ok;
}

/* 每 tick 保活：没编辑时也拍一次原生快照（删除页要显示计数/找目标）；
 * 有编辑时核对数组，被游戏重建就自动重套。场景切换后等几帧再碰 MapManager。 */
void spawn_tick(void) {
  P mm;
  int team, edits = 0;
  /* 2026-11-27：进图第 1 个心跳就套（以前等 4 拍 ≈1 s）—— 死亡重生 2 s 后才取点，
   * 但开局那一轮可能在等待窗口里就 spawn 完了，越早套上越不会"第一轮没生效"。 */
  if (!g_inited || g_sceneAge < 1) return;
  mm = mm_inst();
  if (!mm) return;
  for (team = 0; team < SPAWN_TEAMS; team++) {
    P cur = *(P*)((char*)mm + SPAWN_OFF[team]);
    if (!g_spawnOrigOk[team] && cur) spawn_capture(team, cur);
    if (g_spawnAddN[team] || g_spawnDelN[team]) edits = 1;
  }
  if (edits) spawn_apply();
}

static int box_marker_type(int kind) { return kind ? MT_BLUEBOX : MT_REDBOX; }

/* List<int> 重建：items = 0..n-1，size = n，version++。
 * version 不动的话，枚举器/内部缓存会认为没变。 */
static int box_ids_fill(P list, int n) {
  P items, na;
  P intCls = g_i32Cls;
  int i;
  if (!list) return 0;
  items = list_items(list);
  if (!intCls && items && *(P*)items && x_class_get_element_class)
    intCls = x_class_get_element_class(*(P*)items);
  if (!intCls || !x_array_new) { elog("box: 找不到 int 类，索引池补不了"); return 0; }
  na = x_array_new(intCls, (unsigned)n);
  if (!na) { elog("box: int 数组分配失败 n=%d", n); return 0; }
  if (*(int*)((char*)na + 0xC) != n || !mem_ok((char*)na + 0x10, (size_t)n * 4)) {
    elog("box: int 数组长度校验失败"); return 0;
  }
  for (i = 0; i < n; i++) *(int*)((char*)na + 0x10 + i * 4) = i;
  if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(list, (char*)list + 0x8, na);
  *(P*)((char*)list + 0x8) = na;                       /* items */
  *(int*)((char*)list + 0xC) = n;                      /* size */
  *(int*)((char*)list + 0x10) = *(int*)((char*)list + 0x10) + 1;   /* version */
  return 1;
}

static int box_arr_same(P arr, const SPT* pts, int n) {
  int i;
  if (!arr || !mem_ok(arr, 0x10)) return n == 0;
  if (*(int*)((char*)arr + 0xC) != n) return 0;
  if (n <= 0) return 1;
  if (!mem_ok((char*)arr + 0x10, (size_t)n * 16)) return 0;
  for (i = 0; i < n; i++)
    if (memcmp((char*)arr + 0x10 + i * 16, &pts[i], 16) != 0) return 0;
  return 1;
}

int box_apply(void) {
  P mm = mm_inst();
  int kind, ok = 1;
  if (!mm) return 0;
  for (kind = 0; kind < 2; kind++) {
    BOXSTATE* st = &g_box[kind];
    SPT fin[BOX_NATIVE_MAX + 64];
    P cur = *(P*)((char*)mm + BOX_OFF_ARR[kind]);
    P ids = *(P*)((char*)mm + BOX_OFF_IDS[kind]);
    int n = 0, i, added = 0, h;
    /* 指针既不是我们写回的、也不是拍快照那份 = 游戏重建了数组（重进图 / Awake） */
    if (!st->captured || (cur != st->written && cur != st->captured)) {
      st->nn = 0;
      if (cur && mem_ok(cur, 0x10)) {
        int m = *(int*)((char*)cur + 0xC);
        if (m > BOX_NATIVE_MAX) m = BOX_NATIVE_MAX;
        if (m > 0 && mem_ok((char*)cur + 0x10, (size_t)m * 16)) {
          memcpy(st->n, (char*)cur + 0x10, (size_t)m * 16);
          st->nn = m;
        }
      }
      st->captured = cur;
      st->written = 0;
    }
    for (i = 0; i < st->nn && n < BOX_NATIVE_MAX + 64; i++) fin[n++] = st->n[i];
    for (i = 0; i < g_n && n < BOX_NATIVE_MAX + 64; i++) {
      int dup = 0, j;
      if (g_mk[i].type != box_marker_type(kind)) continue;
      /* 坐标去重：进图瞬间游戏可能重建数组，把上一帧写进去的点又当成"原生"拍下来，
       * 不去重就会越写越多（4 -> 8 -> 12）。同一坐标 5 cm 内视为同一个点。 */
      for (j = 0; j < n; j++) {
        if (fabsf(fin[j].p.x - g_mk[i].p.x) < 0.05f &&
            fabsf(fin[j].p.y - g_mk[i].p.y) < 0.05f &&
            fabsf(fin[j].p.z - g_mk[i].p.z) < 0.05f) { dup = 1; break; }
      }
      if (dup) continue;
      memset(&fin[n], 0, sizeof fin[n]);
      fin[n].p = g_mk[i].p;
      fin[n].yaw = 0.0f;
      n++;
      added++;
    }
    if (n <= 0) continue;                  /* 没有原生也没有 marker：不动 */
    if (!ids) {
      /* 这张图原生没有红/蓝箱点位时，MapManager.Awake 可能没建索引池：
       * 现造一个 List<int> 挂回字段，否则游戏根本不会去取点。 */
      if (g_boxListCls[kind] && x_object_new) {
        ids = x_object_new(g_boxListCls[kind]);
        if (ids) {
          *(P*)((char*)ids + 0x8) = 0;
          *(int*)((char*)ids + 0xC) = 0;
          *(int*)((char*)ids + 0x10) = 0;
          if (x_gc_wbarrier_set_field)
            x_gc_wbarrier_set_field(mm, (char*)mm + BOX_OFF_IDS[kind], ids);
          *(P*)((char*)mm + BOX_OFF_IDS[kind]) = ids;
          elog("box: %s 的 IDList 原本是 null，已现造一个 List<int>", BOX_NAME[kind]);
        }
      }
      if (!ids) {
        elog("box: %s 的 IDList 是 null 且造不出来（List 类没取到），跳过", BOX_NAME[kind]);
        continue;
      }
    }
    if (box_arr_same(cur, fin, n)) {
      st->written = cur;
      /* 索引池完全交给游戏管：Attach 时取走一个，箱子被捡/过期后 ReleaseSupplyBoxPoint 放回。
       * 以前这里在 size==0 时自动补满 —— 4 个箱子全在场时池正好是空的，补满 = 无限刷箱。 */
      continue;
    }
    if (!g_spawnCls || !x_array_new) { ok = 0; continue; }
    {
      P na = x_array_new(g_spawnCls, (unsigned)n);
      if (!na) { elog("box: %s 数组分配失败 n=%d", BOX_NAME[kind], n); ok = 0; continue; }
      if (*(int*)((char*)na + 0xC) != n ||
          (x_array_get_byte_length && x_array_get_byte_length(na) != n * 16)) {
        elog("box: %s 数组长度校验失败", BOX_NAME[kind]); ok = 0; continue;
      }
      h = x_gchandle_new ? (int)x_gchandle_new(na, 0) : 0;
      memcpy((char*)na + 0x10, fin, (size_t)n * 16);
      if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(mm, (char*)mm + BOX_OFF_ARR[kind], na);
      *(P*)((char*)mm + BOX_OFF_ARR[kind]) = na;
      if (h && x_gchandle_free) x_gchandle_free((P)(size_t)h);
      st->written = na;
      if (!box_ids_fill(ids, n)) ok = 0;
      elog("box: %s 写回 %d 个（原生 %d + 新增 %d），索引池重置为 0..%d",
           BOX_NAME[kind], n, st->nn, added, n - 1);
    }
  }
  return ok;
}

/* 每 tick 保活：和 spawn_tick 一样，数组被游戏重建会自动重套 */
void box_tick(void) {
  int i, any = 0;
  if (!g_inited || g_sceneAge < 1) return;
  for (i = 0; i < g_n; i++)
    if (g_mk[i].type == MT_REDBOX || g_mk[i].type == MT_BLUEBOX) { any = 1; break; }
  if (!any) return;
  box_apply();
}

float cam_yaw(void) {
  V3 cp, fw;
  if (!cam_ray(&cp, &fw)) return 0.0f;
  return atan2f(fw.x, fw.z) * 57.29578f;
}

/* 相机朝向，按「方向」那套约定给（0=北 90=东，和屏幕罗盘 / 朝向工具页同一个数）。
 * 出生点仍然用 cam_yaw（游戏里 SpawnPoint.yaw 是另一套：atan2(x,z)，0=+Z），别混用。 */
float cam_dir_yaw(void) {
  V3 cp, fw;
  if (!cam_ray(&cp, &fw)) return YAW_NONE;
  return yaw_of_dir(&fw);
}

int spawn_add_point(int team, V3 p, float yaw) {
  int n;
  if (team < 0 || team >= SPAWN_TEAMS) return 0;
  if (!g_spawnCls) { elog("spawn: SpawnPoint 类没找到，不能加出生点"); return 0; }
  if (g_spawnAddN[team] >= MAX_SPAWN_EDIT) {
    elog("spawn: team=%d 新增到上限 %d", team, MAX_SPAWN_EDIT);
    return 0;
  }
  n = spawn_count(team);
  if (n >= MAX_SPAWN_ORIG + MAX_SPAWN_EDIT - 1) {
    elog("spawn: team=%d 总数到上限 %d", team, MAX_SPAWN_ORIG + MAX_SPAWN_EDIT);
    return 0;
  }
  spawn_fix_height(&p);          /* 和游戏原生出生点同高（地面 + gap） */
  g_spawnAdd[team][g_spawnAddN[team]].p = p;
  g_spawnAdd[team][g_spawnAddN[team]].yaw = yaw;
  g_spawnAddN[team]++;
  mke_note_spawn_add(team, &g_spawnAdd[team][g_spawnAddN[team] - 1], g_spawnAddN[team] - 1);
  if (!spawn_apply()) elog("spawn: MapManager 还没就绪，进图后自动重试");
  /* 新增点已经排到数组第 1 个：计数器再清一次，保证"下一次重生"就落到这个点上，
   * 不用等游戏把原生点轮一遍（用户按完 5 抬头就能看到人机从这里出生）。 */
  spawn_clear_ids();
  editor_dirty_mk();          /* 手动保存：Ctrl+S 才写 markers.txt */
  g_visDirty = 1;
  elog("spawn: 新增 %s (%0.2f %0.2f %0.2f) yaw=%.0f（地面 + 原生高度 %.2f），本图 %s 新增 %d 个（未保存，Ctrl+S）",
       SPAWN_NAME[team], p.x, p.y, p.z, yaw, g_spawnGap, SPAWN_NAME[team], g_spawnAddN[team]);
  return 1;
}

/* 准星最近的一个出生点：和 delete_nearest_of 同一套判定
 * （射线偏移 <=1 m -> 落点 12 m 内 -> 相机 12 m 内）。
 * 命中原生点记 spawndel；命中自己新增的点直接摘新增清单。 */
int editor_spawn_delete(int team) {
  SPT eff[MAX_SPAWN_ORIG + MAX_SPAWN_EDIT];
  int addIdx[MAX_SPAWN_ORIG + MAX_SPAWN_EDIT];
  int n, i, target = -1, byRay = -1, byHit = -1, byCam = -1;
  float bestPerp = 1e9f, bestHit = 1e9f, bestCam = 1e9f;
  V3 cp, fw, hp;
  int haveHit;
  if (team < 0 || team >= SPAWN_TEAMS) return 0;
  if (!g_spawnOrigOk[team]) {
    /* 菜单刚打开 / 进图不到 1 s：现场补拍一次，别让"删除"第一下落空。 */
    P mm = mm_inst();
    if (mm) {
      P cur = *(P*)((char*)mm + SPAWN_OFF[team]);
      if (cur) spawn_capture(team, cur);
    }
  }
  if (!g_spawnOrigOk[team] && !g_spawnAddN[team]) {
    elog("spawn: team=%s 的数组还没读到（进图后再试）", SPAWN_NAME[team]);
    toast_bad("出生点还没读到，进图后再试");
    return 0;
  }
  n = spawn_effective(team, eff, addIdx, (int)(sizeof eff / sizeof eff[0]));
  if (n <= 0) { elog("spawn: team=%s 没有出生点可删", SPAWN_NAME[team]); toast_bad("这个阵营没有出生点可删"); return 0; }
  if (n <= 1) {
    elog("spawn: team=%s 只剩 1 个出生点，不能再删（空数组会让游戏越界）", SPAWN_NAME[team]);
    toast_bad("只剩 1 个出生点了：再删游戏会崩，不允许");
    return 0;
  }
  if (!cam_ray(&cp, &fw)) { elog("spawn: no camera"); toast_bad("取不到相机，删不了"); return 0; }
  haveHit = cam_point(&hp);
  for (i = 0; i < n; i++) {
    float vx = eff[i].p.x - cp.x, vy = eff[i].p.y - cp.y, vz = eff[i].p.z - cp.z;
    float t = vx * fw.x + vy * fw.y + vz * fw.z;
    if (t > 0.3f && t < 60.0f) {
      float px = vx - fw.x * t, py = vy - fw.y * t, pz = vz - fw.z * t;
      float perp = sqrtf(px * px + py * py + pz * pz);
      if (perp < bestPerp) { bestPerp = perp; byRay = i; }
    }
    if (haveHit) {
      float dx = eff[i].p.x - hp.x, dy = eff[i].p.y - hp.y, dz = eff[i].p.z - hp.z;
      float d2 = dx * dx + dy * dy + dz * dz;
      if (d2 < bestHit) { bestHit = d2; byHit = i; }
    }
    {
      float d2 = vx * vx + vy * vy + vz * vz;
      if (d2 < bestCam) { bestCam = d2; byCam = i; }
    }
  }
  if (byRay >= 0 && bestPerp <= 1.0f) target = byRay;
  else if (byHit >= 0 && bestHit <= 144.0f) target = byHit;
  else if (byCam >= 0 && bestCam <= 144.0f) target = byCam;
  if (target < 0) {
    elog("spawn: team=%s 没选中（%d 个点，射线偏移 %.2f m）—— 准星对准出生点再按 5",
         SPAWN_NAME[team], n, byRay >= 0 ? bestPerp : -1.0f);
    toast_bad("没选中出生点：准星对准它再按 5");
    return 0;
  }
  if (addIdx[target] >= 0) {
    int k = addIdx[target];
    elog("spawn: 删除新增 team=%s idx=%d (%.2f %.2f %.2f)", SPAWN_NAME[team], k,
         eff[target].p.x, eff[target].p.y, eff[target].p.z);
    mke_note_spawn_del(team, &eff[target], 1, k);
    for (i = k; i < g_spawnAddN[team] - 1; i++) g_spawnAdd[team][i] = g_spawnAdd[team][i + 1];
    g_spawnAddN[team]--;
  } else {
    if (g_spawnDelN[team] >= MAX_SPAWN_EDIT) {
      elog("spawn: team=%s 删除记录到上限 %d", SPAWN_NAME[team], MAX_SPAWN_EDIT);
      toast_bad("出生点删除记录到上限（%d）", MAX_SPAWN_EDIT);
      return 0;
    }
    elog("spawn: 删除原生 team=%s (%.2f %.2f %.2f)", SPAWN_NAME[team],
         eff[target].p.x, eff[target].p.y, eff[target].p.z);
    mke_note_spawn_del(team, &eff[target], 0, -1);
    g_spawnDel[team][g_spawnDelN[team]] = eff[target];
    g_spawnDel[team][g_spawnDelN[team]].yaw = 0.0f;
    g_spawnDelN[team]++;
  }
  if (!spawn_apply()) elog("spawn: MapManager 还没就绪，进图后自动重试");
  editor_dirty_mk();          /* 手动保存：Ctrl+S 才写 markers.txt */
  g_visDirty = 1;
  elog("spawn: 删除已生效，未保存（Ctrl+S 保存，退房间前不存会恢复）");
  toast_ok("已删出生点 %s (%.1f %.1f %.1f)：可撤销", SPAWN_NAME[team],
           eff[target].p.x, eff[target].p.y, eff[target].p.z);
  overlay_refresh();
  return 1;
}

static int spawn_early_load(void) {
  FILE* f;
  char line[256];
  if (!g_file[0]) return 0;
  memset(g_spawnAddN, 0, sizeof g_spawnAddN);
  memset(g_spawnDelN, 0, sizeof g_spawnDelN);
  f = fopen(g_file, "r");
  if (!f) return 0;             /* 这张图没存过 markers：清空即可（没有编辑） */
  while (fgets(line, sizeof line, f)) spawn_parse_line(line);
  fclose(f);
  return 1;
}

void spawn_early_tick(void) {
  P mm;
  int t, edits = 0, ready = 0;
  if (!g_inited || !g_file[0]) return;
  mm = mm_inst();
  if (!mm) return;
  for (t = 0; t < SPAWN_TEAMS; t++)
    if (*(P*)((char*)mm + SPAWN_OFF[t])) ready = 1;
  if (!ready) return;           /* MapManager.Awake 还没把 SP_* 拆出来 */
  if (mm != g_spawnEarlyMm) {
    g_spawnEarlyMm = mm;
    for (t = 0; t < SPAWN_TEAMS; t++) {
      g_spawnOrigN[t] = 0; g_spawnOrigOk[t] = 0;
      g_spawnWritten[t] = 0; g_spawnCaptured[t] = 0;
    }
    g_spawnGap = 0.0f; g_spawnGapOk = 0; g_spawnHeightsFixed = 0;
    if (!spawn_early_load()) return;
    elog("spawn: 开局抢跑 MapManager=%p  markers 出生点 新增 %d+%d+%d / 删除 %d+%d+%d",
         (void*)mm, g_spawnAddN[0], g_spawnAddN[1], g_spawnAddN[2],
         g_spawnDelN[0], g_spawnDelN[1], g_spawnDelN[2]);
  }
  if (!g_hookOn) spawn_hook_install();   /* 兜底重试：直到装上（失败过就不再刷屏） */
  for (t = 0; t < SPAWN_TEAMS; t++)
    if (g_spawnAddN[t] || g_spawnDelN[t]) edits = 1;
  if (edits) spawn_apply();     /* 数组被游戏重建时也在这里自愈 */
}

/* 高频 tick 入口（navfix 的 hi-res WM_TIMER 和 4 Hz 的 editor_tick 都会调） */
void editor_spawn_tick(void) { spawn_early_tick(); }

/* markers 里的 spawn/spawndel 不依赖场景：初始化时就先读进来，
 * 这样「第一波出生」——它比任何 tick 都早——钩子手里已经有数据。 */
void spawn_preload(void) {
  int t, any = 0;
  for (t = 0; t < SPAWN_TEAMS; t++) if (g_spawnAddN[t] || g_spawnDelN[t]) any = 1;
  if (any) return;                    /* 已经读过：别把用户正在编的改动冲掉 */
  if (!spawn_early_load()) return;
  elog("spawn: 预读 markers 出生点 新增 %d+%d+%d / 删除 %d+%d+%d",
       g_spawnAddN[0], g_spawnAddN[1], g_spawnAddN[2],
       g_spawnDelN[0], g_spawnDelN[1], g_spawnDelN[2]);
}

static void hook_sync(void) {
  P mm = mm_inst();
  int t;
  if (!mm) return;
  if (mm == g_hookMm) return;
  g_hookMm = mm;
  for (t = 0; t < SPAWN_TEAMS; t++) {
    g_spawnOrigN[t] = 0; g_spawnOrigOk[t] = 0;
    g_spawnWritten[t] = 0; g_spawnCaptured[t] = 0;
  }
  g_spawnGap = 0.0f; g_spawnGapOk = 0; g_spawnHeightsFixed = 0;
  spawn_early_load();                 /* 只读这张图 markers 里的 spawn / spawndel */
  memset(g_hookId, 0, sizeof g_hookId);
  elog("spawn: hook 换图 → 重读 markers 出生点 新增 %d+%d+%d / 删除 %d+%d+%d",
       g_spawnAddN[0], g_spawnAddN[1], g_spawnAddN[2],
       g_spawnDelN[0], g_spawnDelN[1], g_spawnDelN[2]);
}

/* 取 team 的生效点。数组换了（新图 / 游戏 Awake 重建）就重拍原生快照；
 * 这张图本来没有这个数组（例：团队图没有 Neutral）但我们有新增点，就按"原生 0 个"算。 */
static int hook_points(int team, SPT* out, int cap) {
  P mm, arr;
  int has;
  if (team < 0 || team >= SPAWN_TEAMS) return 0;
  mm = mm_inst();
  if (!mm) return 0;
  arr = *(P*)((char*)mm + SPAWN_OFF[team]);
  has = (arr && mem_ok(arr, 0x10)) ? 1 : 0;
  if (!has && !g_spawnAddN[team] && !g_spawnDelN[team]) return 0;
  if (has && (!g_spawnOrigOk[team] ||
              (arr != g_spawnCaptured[team] && arr != g_spawnWritten[team]))) {
    spawn_capture(team, arr);         /* 新图 / 游戏 Awake 重建：以它为原生 */
    g_spawnWritten[team] = 0;
    g_hookId[team] = 0;
  } else if (!has && !g_spawnOrigOk[team]) {
    g_spawnOrigN[team] = 0;
    g_spawnOrigOk[team] = 1;
    g_spawnCaptured[team] = 0;
  }
  return spawn_effective(team, out, 0, cap);
}

/* 注意返回值：这是 16 B 结构体的 sret 调用方（Player.Spawn / MoveToRespawnPos）在
 * call 之后是 `movups xmm0,[eax]` —— 要求把返回缓冲区指针放在 EAX。
 * 所以这个钩子必须原样把 ret 返回，不能是 void（否则 [eax] 取到垃圾，直接崩/乱出生）。 */
static void* __cdecl spawn_hook_get(SPT* ret, int team, void* method) {
  static SPT pts[MAX_SPAWN_ORIG + MAX_SPAWN_EDIT];
  int t, n, k;
  (void)method;
  if (!ret) return 0;
  g_hookCalls++;
  hook_sync();
  t = (team == 0 || team == 1) ? team : 2;
  n = hook_points(t, pts, (int)(sizeof pts / sizeof pts[0]));
  if (n <= 0 && t == 2) {             /* 个人竞技图没有 Neutral：借用 BL/GR（和模式兜底同一套） */
    n = hook_points(0, pts, (int)(sizeof pts / sizeof pts[0]));
    if (n <= 0) n = hook_points(1, pts, (int)(sizeof pts / sizeof pts[0]));
    /* 轮转仍记在请求的队上（t 不变），只是数据来自借用队 */
  }
  if (n <= 0) {
    memset(ret, 0, 16);
    if (g_hookLogs < 8) {
      g_hookLogs++;
      elog("spawn: hook team=%d 没有可用出生点（这张图没数据？）→ 返回零点", team);
    }
    return ret;
  }
  k = g_hookId[t];
  if (k < 0 || k >= n) k = 0;
  g_hookId[t] = (k + 1 >= n) ? 0 : (k + 1);
  *ret = pts[k];
  if (g_hookLogs < 10) {
    g_hookLogs++;
    elog("spawn: hook GetSpawnPoint team=%d → #%d/%d (%.2f %.2f %.2f)",
         team, k, n, ret->p.x, ret->p.y, ret->p.z);
  }
  return ret;
}

/* 打补丁：入口 5 字节改成 E9 rel32，跳到 spawn_hook_get。只在初始化、场景未加载时做。 */
int spawn_hook_install(void) {
  static int warnedNoGa, tried;
  unsigned char* p;
  DWORD old;
  long rel;
  if (g_hookOn) return 1;
  if (tried) return 0;                  /* 校验/改页失败过：别再重试刷屏 */
  if (!g_ga) {
    if (!warnedNoGa) {                  /* 初始化还没跑完：下一拍再装（别静默） */
      warnedNoGa = 1;
      elog("spawn: hook 等 GameAssembly 基址（ed_init 还没跑），下一拍再装");
    }
    return 0;
  }
  p = (unsigned char*)RVA(R_GET_SPAWN);
  if (!p) return 0;
  if (!(p[0] == 0x55 && p[1] == 0x8B && p[2] == 0xEC)) {
    tried = 1;
    elog("spawn: hook 放弃 —— 0x%X 处不是 push ebp;mov ebp,esp（字节 %02X %02X %02X），版本对不上？",
         (unsigned)R_GET_SPAWN, p[0], p[1], p[2]);
    return 0;
  }
  memcpy(g_hookSave, p, 5);
  rel = (long)((unsigned char*)(void*)spawn_hook_get - (p + 5));
  if (!VirtualProtect(p, 16, PAGE_EXECUTE_READWRITE, &old)) {
    tried = 1;
    elog("spawn: hook VirtualProtect 失败 err=%lu", GetLastError());
    return 0;
  }
  p[0] = 0xE9;
  { int r32 = (int)rel; memcpy(p + 1, &r32, 4); }
  VirtualProtect(p, 16, old, &old);
  FlushInstructionCache(GetCurrentProcess(), p, 16);
  g_hookOn = 1;
  elog("spawn: hook GetSpawnPoint @%p → %p（原字节 %02X %02X %02X %02X %02X）",
       (void*)p, (void*)&spawn_hook_get,
       g_hookSave[0], g_hookSave[1], g_hookSave[2], g_hookSave[3], g_hookSave[4]);
  return 1;
}

/* Ctrl+7「重读 markers」前把数组还原成原生：否则 reset 之后会把
 * 我们写回去的（含新增点的）数组当成原生快照，再套一遍就重复了。 */
void spawn_restore_orig(void) {
  P mm = mm_inst();
  int team;
  if (!mm) return;
  for (team = 0; team < SPAWN_TEAMS; team++) {
    int off = SPAWN_OFF[team];
    P cur = *(P*)((char*)mm + off);
    if (!g_spawnOrigOk[team] || !g_spawnWritten[team] || cur != g_spawnWritten[team]) continue;
    if (g_spawnOrigN[team] > 0 &&
        spawn_write(team, mm, g_spawnOrig[team], g_spawnOrigN[team]))
      elog("spawn: 重读前还原原生 team=%s %d 个", SPAWN_NAME[team], g_spawnOrigN[team]);
    else if (g_spawnOrigN[team] <= 0) {
      /* 这张图本来没有这个数组（例：团队图没有 Neutral）：我们把新增点写进去过，
       * 还原就得写回 null，否则"原生 0 个"留在场上。 */
      if (x_gc_wbarrier_set_field) x_gc_wbarrier_set_field(mm, (char*)mm + off, 0);
      *(P*)((char*)mm + off) = 0;
      elog("spawn: 重读前还原原生 team=%s（原生 0 个 → 字段写回 null）", SPAWN_NAME[team]);
    }
    g_spawnWritten[team] = 0;
    g_spawnCaptured[team] = 0;
    g_spawnOrigOk[team] = 0;
  }
}
