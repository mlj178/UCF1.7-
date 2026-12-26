/* ed_vis.c - 可视化层 A-E、批量网格、A* 可走面线框、数据读取器
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_vis.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */

static VN g_vn[VIS_MAXN];

static VE g_ve[VIS_MAXE];

static int g_veN;

/* 2026-12-04：路线有没有接面网（只给可视化上色用）。
 * read_nav 扫 GraphNode.connections 时，目标节点不在本点图里（pm_get < 0）且能读，
 * 就是跨图连接（NodeLink 连到面网三角形）。再按 g_ve 把标记传遍整个连通块：
 * 一条路线只要有一头接了面网，整条都算「已接」。 */
static unsigned char g_vnLink[VIS_MAXN];
static int g_vnPar[VIS_MAXN];
static unsigned char g_vnRootLink[VIS_MAXN];
static int g_linkRoutes;          /* 已接面网的路线（连通块）条数，日志用 */

static int g_nN;

static int g_eN;
static V3 g_escP[VIS_NBMAX];     /* 原生守卫区的 escapePos：白色小方块 */
static int g_escN;

/* 人机路径/目标/行为：准星选中一只，Ctrl+B 钉住 / 切下一只 */
#define BOT_PATH_MAX 128
static P  g_botSel;
static V3 g_botPath[BOT_PATH_MAX];
static int g_botPathN;
static V3 g_botGoal;
static int g_botHasGoal;

/* 2026-12-05：人机路线查看（F9）。只画选中的那一只：
 *   青色粗线 = 它当前的 A* vectorPath
 *   白 -> 蓝 -> 灰 = 最近约 12 秒实际走过的轨迹（10 Hz 采样）
 *   黄块 = 它真正想去的位置
 * 2026-12-06 用户要求：只显示选中的那一只，不再给所有活人机画细线；
 * 没选中时只留左侧提示。左键选、滚轮切、右键取消。 */
#define BR_TRAIL_MAX 128
#define BR_TRAIL_HZ_MS 100
static int g_botRouteView;
static V3 g_brTrail[BR_TRAIL_MAX];
static DWORD g_brTrailT[BR_TRAIL_MAX];
static int g_brTrailN;
static DWORD g_brLastSample;
static P g_brLastSel;
static int g_brHi;
static int g_visQuiet;      /* 人机路线批量建网格时不逐条打 vis: mesh 日志 */
char g_botRouteLine[320];

/* 全员状态标签：每只人机头顶写「现在在干什么」（不汇总）
 * 2026-12-03 用户要求：原来的「有路 / 终点偏 / 没路 / 无目标」只说明 A* 算没算出来，
 * 看不出人机在干什么，也不说清「顶墙」到底是没路还是走不动。改成两行：
 *   第一行 = 行为（闲逛 / 去区A / 找点A / 守点A / 蹲守 / 追敌 / 捡箱 / 逃跑…）
 *   第二行只在出问题时出现：没路（A* 没算出路径）/ 顶墙（有路，2 s 没挪地方） */
#define BOTALL_MAX 64
#define BOTACT_IDLE       0   /* 没有可读的动作 */
#define BOTACT_SAUNTER    1   /* 闲逛（Saunter） */
#define BOTACT_GOTO_AREA  2   /* 去守卫区，还没进区 */
#define BOTACT_GOTO_POS   3   /* 已进区，去区内那个守卫点 */
#define BOTACT_GUARD      4   /* 已站定守卫点 */
#define BOTACT_CROUCH     5   /* 去蹲守点 */
#define BOTACT_DEST       6   /* Destination 指派 / 只有一条路径可跟 */
#define BOTACT_CHASE      7   /* 有敌人 */
#define BOTACT_BOX        8   /* 捡升级箱：BA_PickUpUpgradeBox.target 有盒子 */
#define BOTACT_INFECT     9   /* 想被感染：BA_WantInfected.goDie = 1 */
#define BOTACT_WATCH     10   /* 盯队友：BA_Nano_WatchOutTeammate.teammate 非空 */
#define BOTACT_ESCAPE    11   /* 守卫区逃跑 */
#define BOTBAD_NONE       0
#define BOTBAD_NOPATH     1   /* 有目的地，但 A* 连续两次没给出路径 */
#define BOTBAD_WALL       2   /* 有路径，但 2 s 原地没动（顶墙 / 卡住） */
typedef struct {
  P  b;
  V3 pos;
  V3 goal;
  V3 anchor;     /* 「没挪地方」的起点：离它超过 0.3 m 就重置 */
  int hasGoal;
  int hasPath;   /* 这一拍到底有没有路径（没路 = hasGoal 且 !hasPath） */
  int act;       /* BOTACT_* */
  int letter;    /* 守卫区字母 'A'..'Z'；0 = 原生区或不是我们的区 */
  int needMove;  /* 1 = 还有该走到却没走到的目的地（顶墙/没路只在这种人身上判） */
  int trouble;   /* BOTBAD_* */
  int still;     /* 连续原地不动采样次数（1 次 = 0.5 s） */
  int noPath;    /* 连续没路径采样次数 */
  DWORD logAt;   /* 上次为它打诊断日志的时间，防刷屏 */
} BOTALL;
static BOTALL g_ba[BOTALL_MAX];
static int g_baN;
static P g_baTxt[BOTALL_MAX];
static P g_baTxtGo[BOTALL_MAX];
static P g_baTxtTr[BOTALL_MAX];
static char g_baTxtLast[BOTALL_MAX][48];
static const COL* g_baTxtCol[BOTALL_MAX];
static int g_baHi;          /* 是否已占用 10 ms 高精度定时器（标签跟位置用） */
static int g_baDbg;         /* 首次建标签 / 首次投影只打一行日志，别刷屏 */
static int g_baDbg2;
static int g_baDbg3;        /* 首次看到人机后打一份原始字段快照，供核对偏移 */
static int g_baSnap;        /* 快照计时：第 5 次采样（约 2.5 s）才拍 */

static int g_jN;

/* 现场跳链的参数（read_jump 里按 Link 结构读出来，和 g_jA/g_jB 同一个下标）：
 * needSpeed / accuracy / direction。悬停浮字用它显示原生跳链的指标 ——
 * 包里的 jump add 有更全的蹲信息，优先用 g_ned 那条。 */
static float g_jSpeed[512];
static float g_jAcc[512];
static V3    g_jDirV[512];

static V3 g_tp[512];

static int g_tpN;


static P g_visObj[80];

static P g_edgeArrowGo;      /* 单向边箭头层：跟随路点层常显（橙） */
static P g_edgeBiArrowGo;    /* 双向边箭头层（青） */

static int g_edgeArrowOn = -1;
static int g_edgeBiArrowOn = -1;

static P   g_nmObj[16];           /* 可走面自己的网格对象（和可视化对象分开） */

static int g_nmObjN;


/* --- geometry batch ----------------------------------------------------- */
static V3 g_bV[MB_MAXV];

static int g_bI[MB_MAXI];


static unsigned g_areaSig;

static int g_areaWatchN = -2;

static int g_areaWatchP = -1;  /* 上一次打出来的「守卫区里还剩几个守卫点」 */

static int g_areaTicks;

static int g_areaBad;          /* 已经报过同一种坏状态，别刷屏 */

static PMAP g_pm;

static P g_nanoSeen[NANO_SEEN_MAX];

static int g_nanoSeenN;

static unsigned g_pendSig[2];              /* 各自集合的指纹（变了才重建网格） */

static unsigned char g_pendShownA[2];


/* 2026-11-28：离线烘焙的可走面 -> 运行时 NavMeshGraph。分三步，每步之间打日志：
 * 建 Mesh -> 挂图 -> 扫图。第一版一口气做完直接闪退，拆开才知道崩在哪一步。 */
/* 解析出来的原始数据留一份：Mesh 那条路失败时用 ReplaceTile 直接兜底。
 * 2026-12-13：指针挪到 ed_state.c（ed_nmrect.c 合并补块时也要用）。 */
static P g_int3Cls;

/* ---- 本文件内部用的前置声明 ---- */
static int bs_v(V3 p);
static void bs_tri(int a, int b, int c);
static void bs_wbox(V3 c, V3 h, float w);
static int flush_mesh_to(const char* name, int slot, int items, P* list, int* count, int cap);
static int vis_flush_mesh(const char* name, int slot, int items);
static void draw_vf(int kind, int slot, int wire, float sx, float sy, float sz);
static int vf_add(V3 p, int kind, int aux, const char* name);
static unsigned pm_hash(P k);
static void pm_reset(void);
static void pm_put(P k, int v);
static int pm_get(P k);
static void read_nano(int blank_map);
static void read_crouch(void);
static void read_jump(void);
static float wpi_d3(const V3* a, const V3* b);   /* 悬停信息的距离：定义在 vis_draw 后面 */
static void read_tags(void);
static void edge_arrow(V3 a, V3 b);
static void vis_draw(void);
static void botroute_draw(void);
static void botroute_status(void);
static void botroute_cycle(int dir);
static int  bot_path_read(P b, V3* out, int cap);
static void pend_draw_set(int k, const V3* pos, int n, int slot, unsigned sig);
static void vis_clear(void);
static unsigned long long fnv_u32(unsigned long long h, unsigned int v);
static int qcm(float v);
static P mapmanager_instance(void);
static void nm_walk(int draw);       /* 只统计 = 0 / 画 = 1 */
static void nm_clear(void);
static void nm_build(void);
static void nm_log_tile(const char* tag, P g);
static int nm_force_tile(P g, P vertsArr, P trisArr);
static int nm_tile_tris(P g);
static P nm_int3_array(const float* v, int nv);
static P nm_build_mesh(const float* verts, int nv, const unsigned* tris, int nt);
static int nm_init_navmesh_nodes(P graph);
/* 2026-12-13：ReplaceTile 抛过一次之后 tile 会半坏，再调就是空引用；
 * 置位后本图不再试，等重进图（新图）清掉。 */
static int g_nmReplaceBroken;
/* 2026-12-13：Scan 出来的 tile 顶点如果不是世界坐标，ReplaceTile 按世界坐标喂就会整张歪掉。 */
static int g_nmTileSpace;


void bs_reset(void) { g_bNV = 0; g_bNI = 0; }

/* 当前批还能不能再放 addv 个顶点 / addi 个索引。
 * 一个实心块 = 24 顶点 / 72 索引，一条线 = 8 顶点 / 24 索引。
 * 路点图超过一批时由 vis_draw 分块落成多个 Mesh；之前只建一个 Mesh，
 * 到 MB_MAXV / MB_MAXI 就静默丢掉后面的点，日志里的 items 却还是全量。 */
static int bs_room_for(int addv, int addi) {
  return g_bNV + addv <= MB_MAXV && g_bNI + addi <= MB_MAXI;
}

static int bs_v(V3 p) {
  if (g_bNV >= MB_MAXV) return -1;
  g_bV[g_bNV] = p;
  return g_bNV++;
}

static void bs_tri(int a, int b, int c) {
  if (a < 0 || b < 0 || c < 0) return;
  if (g_bNI + 3 > MB_MAXI) return;
  g_bI[g_bNI++] = a; g_bI[g_bNI++] = b; g_bI[g_bNI++] = c;
}

/* double sided quad: winding does not matter, always visible */
void bs_face(V3 a, V3 b, V3 c, V3 d) {
  int i = bs_v(a), j = bs_v(b), k = bs_v(c), l = bs_v(d);
  bs_tri(i, j, k); bs_tri(i, k, l);
  bs_tri(i, k, j); bs_tri(i, l, k);
}

void bs_solid(V3 c, V3 h) {
  V3 a = { c.x - h.x, c.y - h.y, c.z - h.z };
  V3 b = { c.x + h.x, c.y - h.y, c.z - h.z };
  V3 d = { c.x + h.x, c.y + h.y, c.z - h.z };
  V3 e = { c.x - h.x, c.y + h.y, c.z - h.z };
  V3 f = { c.x - h.x, c.y - h.y, c.z + h.z };
  V3 g = { c.x + h.x, c.y - h.y, c.z + h.z };
  V3 i2 = { c.x + h.x, c.y + h.y, c.z + h.z };
  V3 j2 = { c.x - h.x, c.y + h.y, c.z + h.z };
  bs_face(a, b, d, e);
  bs_face(f, g, i2, j2);
  bs_face(a, f, j2, e);
  bs_face(b, g, i2, d);
  bs_face(a, b, g, f);
  bs_face(e, d, i2, j2);
}

void bs_line(V3 a, V3 b, float w) {
  V3 d, u, v, ua, va;
  float len, h, ul, vl;
  d.x = b.x - a.x; d.y = b.y - a.y; d.z = b.z - a.z;
  len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
  if (len < 0.0005f) return;
  h = w * 0.5f;
  if (fabsf(d.y) < 0.9f * len) { u.x = 0.0f; u.y = -d.z; u.z = d.y; }
  else { u.x = -d.z; u.y = 0.0f; u.z = d.x; }
  ul = sqrtf(u.x * u.x + u.y * u.y + u.z * u.z);
  /* 水平且沿 X 的边 (dy==dz==0) 在第一个分支里得到 (0,0,0)：必须回退到
   * 另一个轴的构造，否则所有「纯 X 方向」的边会被静默丢掉（路点图看起来
   * 只剩一排排平行的横线）。 */
  if (ul < 1e-6f) {
    u.x = -d.z; u.y = 0.0f; u.z = d.x;
    ul = sqrtf(u.x * u.x + u.y * u.y + u.z * u.z);
    if (ul < 1e-6f) return;
  }
  u.x /= ul; u.y /= ul; u.z /= ul;
  v.x = d.y * u.z - d.z * u.y;
  v.y = d.z * u.x - d.x * u.z;
  v.z = d.x * u.y - d.y * u.x;
  vl = sqrtf(v.x * v.x + v.y * v.y + v.z * v.z);
  if (vl < 1e-6f) return;
  v.x /= vl; v.y /= vl; v.z /= vl;
  ua.x = u.x * h; ua.y = u.y * h; ua.z = u.z * h;
  va.x = v.x * h; va.y = v.y * h; va.z = v.z * h;
  {
    V3 p1 = { a.x - ua.x, a.y - ua.y, a.z - ua.z };
    V3 p2 = { a.x + ua.x, a.y + ua.y, a.z + ua.z };
    V3 p3 = { b.x + ua.x, b.y + ua.y, b.z + ua.z };
    V3 p4 = { b.x - ua.x, b.y - ua.y, b.z - ua.z };
    bs_face(p1, p2, p3, p4);
  }
  {
    V3 p1 = { a.x - va.x, a.y - va.y, a.z - va.z };
    V3 p2 = { a.x + va.x, a.y + va.y, a.z + va.z };
    V3 p3 = { b.x + va.x, b.y + va.y, b.z + va.z };
    V3 p4 = { b.x - va.x, b.y - va.y, b.z - va.z };
    bs_face(p1, p2, p3, p4);
  }
}

static void bs_wbox(V3 c, V3 h, float w) {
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
  for (i = 0; i < 12; i++) bs_line(p[eg[i][0]], p[eg[i][1]], w);
}

/* --- one batched mesh per colour ---------------------------------------- */
/* 把当前批（g_bV / g_bI）做成一个 Mesh 对象；调用者自己挂到 MeshFilter 上。
 * 预置预览（ghost）和可视化层共用这一份，别写两套顶点/索引搬运。 */
P build_mesh(void) {
  P mesh, av, ai;
  if (g_bNI == 0 || g_bNV == 0) return 0;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return 0;
  mesh = x_object_new(g_meshCls);
  if (!mesh) return 0;
  ((mesh_ctor_t)RVA(R_MESH_CTOR))(mesh, 0);
  av = x_array_new(g_vec3Cls, (unsigned)g_bNV);
  ai = x_array_new(g_i32Cls, (unsigned)g_bNI);
  if (!av || !ai) return 0;
  {
    /* 长度必须和请求的完全一致：万一 il2cpp 给的数组比要的小（元素类型不对），
     * memcpy 就会越界写花隔壁的托管对象（12:39 那次 SpareAreaList 野值）。 */
    int vlen = *(int*)((char*)av + 0xC);
    int ilen = *(int*)((char*)ai + 0xC);
    if (vlen != g_bNV || ilen != g_bNI) {
      elog("!!! mesh: ARRAY LEN MISMATCH vec3 %d/%d i32 %d/%d - skip (would overflow)",
           vlen, g_bNV, ilen, g_bNI);
      return 0;
    }
  }
  memcpy((char*)av + 0x10, g_bV, (size_t)g_bNV * 12);
  memcpy((char*)ai + 0x10, g_bI, (size_t)g_bNI * 4);
  ((mesh_arr_t)RVA(R_MESH_VERTS))(mesh, av, 0);
  ((mesh_arr_t)RVA(R_MESH_TRIS))(mesh, ai, 0);
  ((mesh_1_t)RVA(R_MESH_BOUNDS))(mesh, 0);
  return mesh;
}
static int flush_mesh_to(const char* name, int slot, int items, P* list, int* count, int cap) {
  P go, mf, mr, mesh, mat;
  if (g_bNI == 0) return 1;
  /* 材质必须先活着：以前是先把 GO/网格建好、最后才拿材质，材质死了就直接
   * 挂空材质 —— Unity 渲染成洋红 #FF00FF，看起来像"这条线自己变了颜色"。 */
  mat = mat_for(slot);
  if (!mat_alive(mat)) {
    if (!g_matDeadLog) {
      elog("vis: material slot=%d dead (shader unloaded) - rebuild", slot);
      g_matDeadLog = 1;
    }
    mat_drop(slot);
    g_matReady = 0;   /* 连原型都可能死了：让 mat_setup 重来（它自己有 5 秒冷却） */
    mat = mat_for(slot);
    if (!mat_alive(mat)) {
      elog("vis: slot=%d has no usable material - skip mesh '%s' (no magenta)", slot, name);
      return 0;
    }
  }
  if (!g_meshCls || !g_mfType || !g_mrType || !g_vec3Cls || !g_i32Cls || !x_array_new) {
    if (!g_visNoMesh) {
      elog("vis: mesh classes missing (mesh=%p mf=%p mr=%p vec3=%p i32=%p arr=%p)",
           g_meshCls, g_mfType, g_mrType, g_vec3Cls, g_i32Cls, (void*)x_array_new);
      g_visNoMesh = 1;
    }
    return 0;
  }
  mesh = build_mesh();
  if (!mesh) return 0;
  go = new_go(name);
  if (!go) return 0;
  ((set_layer_t)RVA(R_SETLAYER))(go, 0, 0);
  mf = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mfType, 0);
  mr = ((addcomp_t)RVA(R_ADDCOMP))(go, g_mrType, 0);
  if (!mf || !mr) { elog("vis: MeshFilter/MeshRenderer add failed"); return 0; }
  ((mf_setmesh_t)RVA(R_MF_SETMESH))(mf, mesh, 0);
  ((set_shmat_t)RVA(R_REND_SETSM))(mr, mat, 0);
  ((set_int1_t)RVA(R_REND_SHADOW))(mr, 0, 0);
  if (*count < cap) { list[(*count)++] = go; root_put(go); }
  if (!g_visQuiet)
    elog("vis: mesh '%s' slot=%d items=%d verts=%d tris=%d", name, slot, items, g_bNV, g_bNI / 3);
  return 1;
}

/* 可视化 5 层用的批（对象汇入 g_visObj，Ctrl+V 统一显隐） */
static int vis_flush_mesh(const char* name, int slot, int items) {
  return flush_mesh_to(name, slot, items, g_visObj, &g_visObjN, 80);
}
int vis_flush_tunnel_belt(int slot, int items) {
  return vis_flush_mesh("vis_rf035_belt", slot, items);   /* Ctrl+V 总开关：汇入 g_visObj 一起显隐 */
}

/* 边方向箭头也按批上限分块。记录最后建成的那个箭头对象，供 edge_dir_sync 显隐。 */
static void vis_flush_arrow(const char* name, int slot, int items, P* pgo, int* before) {
  if (items <= 0) return;
  if (vis_flush_mesh(name, slot, items) && g_visObjN > *before) {
    *pgo = g_visObj[g_visObjN - 1];
    *before = g_visObjN;
  }
}

static void draw_vf(int kind, int slot, int wire, float sx, float sy, float sz) {
  int i, c = 0;
  V3 h;
  h.x = sx; h.y = sy; h.z = sz;
  bs_reset();
  for (i = 0; i < g_vfN; i++) {
    if (g_vf[i].kind != kind) continue;
    if (wire) bs_wbox(g_vf[i].p, h, 0.05f);
    else bs_solid(g_vf[i].p, h);
    c++;
  }
  if (c) vis_flush_mesh("vis_layer", slot, c);
}

/* 同一类里再按 aux 分颜色（蹲守点 BL/GR） */
static void draw_vf_aux(int kind, int aux, int slot, float sx, float sy, float sz) {
  int i, c = 0;
  V3 h;
  h.x = sx; h.y = sy; h.z = sz;
  bs_reset();
  for (i = 0; i < g_vfN; i++) {
    if (g_vf[i].kind != kind || g_vf[i].aux != aux) continue;
    bs_solid(g_vf[i].p, h);
    c++;
  }
  if (c) vis_flush_mesh("vis_layer", slot, c);
}

void area_watch(void) {
  P l, items;
  int n, cap, i, bad = -1, pSum;
  unsigned sig = 2166136261u;
  P badv = 0;
  static int on = -1;
  if (on < 0) on = cfg_bool("area_watch", 1) ? 1 : 0;
  if (!on) return;                         /* 不想让插件碰这张表就设 area_watch:false */
  if (!g_areaCls || !g_inited) return;
  g_areaTicks++;
  l = static_obj(g_areaCls, "SpareAreaList");
  if (!l) {
    if (g_areaWatchN != -1) { g_areaWatchN = -1; elog("areas: list=null"); }
    return;
  }
  items = list_items(l);
  n = list_n(l);
  cap = items ? *(int*)((char*)items + 0xC) : -1;
  if (!items || n < 0 || cap < 0 || n > cap) {
    elog("!!! areas: BAD SIZE n=%d cap=%d list=%p items=%p", n, cap, l, items);
    return;
  }
  for (i = 0; i < cap && i < 512; i++) {
    P o = *(P*)((char*)items + 0x10 + i * 4);
    sig = (sig ^ (unsigned)o) * 16777619u;
    if (bad < 0 && !obj_klass_ok(o)) { bad = i; badv = o; }
  }
  if (bad >= 0) {
    int k;
    P kk = 0;
    if (g_areaBad == 0) g_areaBad = 1; else return;
    safe_rd((const void*)items, &kk, 4);
    elog("!!! areas CORRUPT idx=%d val=%08x n=%d cap=%d list=%p items=%p age=%d",
         bad, (unsigned)badv, n, cap, l, items, g_sceneAge);
    elog("!!! array type = '%s' (klass=%p cls=%d)", type_name(kk), (void*)kk, looks_like_class(kk));
    for (k = 0; k < n && k < 8; k++) {
      P v = *(P*)((char*)items + 0x10 + k * 4);
      P kv = 0;
      int rd = safe_rd((const void*)v, &kv, 4);
      elog("!!!   slot[%d] val=%08x klass=%08x readable=%d cls=%d type='%s'",
           k, (unsigned)v, (unsigned)kv, rd, looks_like_class(kv),
           looks_like_class(kv) ? type_name(kv) : "?");
    }
    for (k = 1; k <= 12 && k <= g_ringN; k++) {
      int r = (g_ringN - k) % LOG_RING;
      elog("!!! areas ring[-%d] %s", k, g_ring[r < 0 ? r + LOG_RING : r]);
    }
    return;
  }
  /* 每个守卫区自己的 posList（List<Bot_NanoGuardPos>）也一起体检：
   * GetPos 就是先从 posList 取点、空了再从 SpareAreaList 摘自己。 */
  pSum = 0;
  for (i = 0; i < n && i < 64; i++) {
    P a = *(P*)((char*)items + 0x10 + i * 4);
    P pl, pit;
    int pn, pcap, j;
    if (!a) continue;
    pl = *(P*)((char*)a + 0x10);          /* Bot_NanoGuardArea.posList */
    if (!pl) continue;
    pit = list_items(pl);
    pn = list_n(pl);
    pcap = pit ? *(int*)((char*)pit + 0xC) : -1;
    if (pn > 0) pSum += pn;
    if (!pit || pn < 0 || pcap < 0 || pn > pcap) {
      elog("!!! posList BAD area[%d]=%p pl=%p n=%d cap=%d age=%d", i, a, pl, pn, pcap, g_sceneAge);
      continue;
    }
    for (j = 0; j < pcap && j < 32; j++) {
      P o = *(P*)((char*)pit + 0x10 + j * 4);
      if (!obj_klass_ok(o)) {
        elog("!!! posList CORRUPT area[%d]=%p idx=%d val=%08x n=%d cap=%d age=%d",
             i, a, j, (unsigned)o, pn, pcap, g_sceneAge);
        probe_arr("poslist-array", pit);
        break;
      }
    }
  }
  if (n != g_areaWatchN || sig != g_areaSig || pSum != g_areaWatchP) {
    g_areaWatchN = n; g_areaSig = sig; g_areaWatchP = pSum;
    /* 2026-12-02 21:10：pSum = 所有守卫区 posList 里还剩几个守卫点。
     * 这个数掉到 0、n 也掉到 0，就是「守卫点被分光、区自动退出 SpareAreaList」，
     * 之后 GetRandomArea() 返回 null，SetAreaTarget(null) 把人机目标清空 ->
     * 人机没有任何目的地，只能站桩。 */
    elog("areas: n=%d cap=%d posLeft=%d sig=%08x age=%d", n, cap, pSum, sig, g_sceneAge);
  }
}

static int vf_add(V3 p, int kind, int aux, const char* name) {
  VF* f;
  if (g_vfN >= VIS_MAXF) return -1;
  f = &g_vf[g_vfN];
  f->p = p;
  f->kind = kind;
  f->aux = aux;
  f->nyaw = 0;                       /* 默认未知：读得到 zoomPos 的再填 */
  strncpy(f->name, name, sizeof(f->name) - 1);
  f->name[sizeof(f->name) - 1] = 0;
  return g_vfN++;
}
static unsigned pm_hash(P k) { return ((unsigned)(UINT_PTR)k >> 4) & 8191u; }
static void pm_reset(void) { memset(&g_pm, 0, sizeof(g_pm)); }
static void pm_put(P k, int v) {
  unsigned h = pm_hash(k);
  while (g_pm.k[h]) { if (g_pm.k[h] == k) return; h = (h + 1) & 8191u; }
  g_pm.k[h] = k; g_pm.v[h] = v;
}
static int pm_get(P k) {
  unsigned h = pm_hash(k);
  while (g_pm.k[h]) { if (g_pm.k[h] == k) return g_pm.v[h]; h = (h + 1) & 8191u; }
  return -1;
}
void read_nav(void) {
  P pg, arr;
  int n, i;
  g_linkRoutes = 0;
  if (!g_visNodes) return;
  pg = navfix_point_graph();
  if (!pg) { miss("pointgraph"); return; }
  if (!mem_ok(pg, 0xF0)) { miss("badgraph"); return; }
  n = *(int*)((char*)pg + 0xEC);
  arr = *(P*)((char*)pg + 0xE8);
  if (!arr || n <= 0) { miss("nodes0"); return; }
  if (n > VIS_MAXN) n = VIS_MAXN;
  if (!mem_ok(arr, 0x10 + (size_t)n * 4)) { miss("badnodes"); return; }
  g_navBadNode = g_navBadConn = 0;
  pm_reset();
  memset(g_vn, 0, sizeof(VN) * (size_t)(n > 0 ? n : 1));
  memset(g_vnLink, 0, (size_t)n);
  for (i = 0; i < n; i++) {
    P nd = *(P*)((char*)arr + 0x10 + i * 4);
    unsigned fl;
    if (!nd) continue;
    if (!mem_ok(nd, 0x28)) { g_navBadNode++; continue; }
    fl = *(unsigned*)((char*)nd + 0x0C);
    g_vn[i].p.x = *(int*)((char*)nd + 0x14) * 0.001f;
    g_vn[i].p.y = *(int*)((char*)nd + 0x18) * 0.001f;
    g_vn[i].p.z = *(int*)((char*)nd + 0x1C) * 0.001f;
    g_vn[i].tag = (int)((fl >> 19) & 0x1F);
    g_vn[i].walk = (int)(fl & 1u);
    g_vn[i].pen = *(unsigned*)((char*)nd + 0x10);
    pm_put(nd, i);
  }
  g_vnN = n;
  for (i = 0; i < n && g_veN < VIS_MAXE; i++) {
    P nd = *(P*)((char*)arr + 0x10 + i * 4);
    P cons = 0;
    int cn, j;
    if (!nd) continue;
    cn = nav_conn_get(nd, &cons);     /* 不可信的连接表直接跳过（曾因此闪退） */
    if (cn <= 0) { if (cn < 0) g_navBadConn++; continue; }
    for (j = 0; j < cn && g_veN < VIS_MAXE; j++) {
      P other = *(P*)((char*)cons + 0x10 + j * 12);
      int oi = pm_get(other);
      int back;
      if (oi < 0) {
        /* 不在本点图里，但能读、类型也不同 = 连到了别的图（面网三角形）。
         * 只要有一条这样的连接，这个点就算「已接面网」。 */
        if (other && mem_ok(other, 0x28) && *(P*)other != *(P*)nd) g_vnLink[i] = 1;
        continue;
      }
      if (oi == i) continue;
      /* 每条无向边只记一次（索引小的当 a），方向在这里就判掉：
       *   back = 对方也连回来 → 双向；否则只有 i->oi 一条。
       * 旧代码只记 oi > i，单向边 b->a（大索引指向小索引）会被整条漏掉，
       * 画面上看就是"这条路不存在"。 */
      back = nav_conn_has(other, nd);
      if (oi > i) {
        g_ve[g_veN].a = i;
        g_ve[g_veN].b = oi;
        g_ve[g_veN].dir = back ? 0 : 1;
        g_veN++;
      } else if (!back) {
        g_ve[g_veN].a = oi;
        g_ve[g_veN].b = i;
        g_ve[g_veN].dir = 2;      /* 真正方向是 b->a */
        g_veN++;
      }
    }
  }
  /* 连通块传播：一条路线只要有一端接了面网，整条都算已接（颜色统一） */
  {
    int k, r, ra, rb;
    for (k = 0; k < n; k++) g_vnPar[k] = k;
    for (k = 0; k < g_veN; k++) {
      ra = g_ve[k].a; rb = g_ve[k].b;
      while (g_vnPar[ra] != ra) { g_vnPar[ra] = g_vnPar[g_vnPar[ra]]; ra = g_vnPar[ra]; }
      while (g_vnPar[rb] != rb) { g_vnPar[rb] = g_vnPar[g_vnPar[rb]]; rb = g_vnPar[rb]; }
      if (ra != rb) g_vnPar[rb] = ra;
    }
    memset(g_vnRootLink, 0, (size_t)n);
    for (k = 0; k < n; k++) {
      if (!g_vnLink[k]) continue;
      r = k;
      while (g_vnPar[r] != r) { g_vnPar[r] = g_vnPar[g_vnPar[r]]; r = g_vnPar[r]; }
      g_vnRootLink[r] = 1;
    }
    for (r = 0; r < n; r++) if (g_vnRootLink[r]) g_linkRoutes++;
    for (k = 0; k < n; k++) {
      r = k;
      while (g_vnPar[r] != r) { g_vnPar[r] = g_vnPar[g_vnPar[r]]; r = g_vnPar[r]; }
      g_vnLink[k] = g_vnRootLink[r];
    }
  }
}

/* 这个守卫区是不是插件自己建的（g_mk 里有 MT_AREA 指向同一个组件）。
 * 空白图里只给自己建的区读入口 / 逃跑点，原生区仍然只画框。 */
static int area_is_ours(P comp) {
  int i;
  for (i = 0; i < g_n; i++)
    if (g_mk[i].type == MT_AREA && g_mk[i].comp == comp) return 1;
  return 0;
}

static void read_nano(int blank_map) {
  P l, items, arr = 0, aptr[VIS_MAXF];
  V3 apos[VIS_MAXF];
  int n, an = 0, i;
  g_nanoSeenN = 0;                 /* 每次读都重算：读不到 = 这一轮没有可信列表 */
  if ((!g_visNano && !g_visELine) || !g_areaCls) return;
  /* 2026-12-10：绿框不再只认 SpareAreaList。人机把最后一个守卫点领走后，
   * 区会退出 SpareAreaList；但 GameObject 还在，FindObjectsOfType 仍能拿到，
   * 绿框就不会跟着“点被领光”消失。SpareAreaList 留作类型没准备好时的兜底。 */
  if (g_areaType) {
    arr = ((find_objs_t)RVA(R_FINDOBJS))(g_areaType, 0, 0);
    if (arr) {
      n = *(int*)((char*)arr + 0x0C);
      if (n < 0) n = 0;
      if (n > 400) n = 400;
      if (n > 0 && !mem_ok((char*)arr + 0x10, (size_t)n * 4)) { miss("areas.bad"); return; }
      for (i = 0; i < n; i++) {
        P a = *(P*)((char*)arr + 0x10 + i * 4);
        V3 p;
        if (!obj_is(a, g_areaCls)) continue;
        if (!comp_pos(a, &p)) continue;
        apos[an] = p;
        aptr[an] = a;
        if (an < NANO_SEEN_MAX) g_nanoSeen[g_nanoSeenN++] = a;
        an++;
      }
    }
  }
  if (!arr || an == 0) {
    l = static_obj(g_areaCls, "SpareAreaList");
    if (!l) { miss("SpareAreaList"); return; }
    n = list_n(l);
    items = list_items(l);
    if (!items) { miss("SpareAreaList.items"); return; }
    if (n > 400) n = 400;
    if (n > 0 && !mem_ok((char*)items + 0x10, (size_t)n * 4)) { miss("SpareAreaList.bad"); return; }
    for (i = 0; i < n; i++) {
      P a = *(P*)((char*)items + 0x10 + i * 4);
      V3 p;
      if (!obj_is(a, g_areaCls)) continue;
      if (!comp_pos(a, &p)) continue;
      apos[an] = p;
      aptr[an] = a;
      if (an < NANO_SEEN_MAX) g_nanoSeen[g_nanoSeenN++] = a;
      an++;
    }
  }
  for (i = 0; i < an; i++) {
    P a = aptr[i];
    V3 p = apos[i];
    int j;
    int ours = area_is_ours(a);
    vf_add(p, K_NAREA, i, "守卫区");
    g_cArea++;
    /* 2026-12-11：空白图里原生区只补框；自己建的区还要读入口 / 逃跑点 ——
     * 空白图上摆的就是这些区，入口连线是判断“张望方向摆对没摆对”的唯一办法。 */
    if (blank_map && !ours) continue;
    if (!blank_map) {
      P pl = *(P*)((char*)a + 0x10);
      int pn = (pl && mem_ok(pl, 0x10)) ? list_n(pl) : 0;
      P pit = (pl && mem_ok(pl, 0x10)) ? list_items(pl) : 0;
      if (!pit) pn = 0;
      if (pn > 20) pn = 20;
      if (pn > 0 && !mem_ok((char*)pit + 0x10, (size_t)pn * 4)) { pn = 0; }
      for (j = 0; j < pn && j < 20; j++) {
        P gp = *(P*)((char*)pit + 0x10 + j * 4);
        V3 q;
        if (!obj_is(gp, g_posCls)) continue;
        if (!comp_pos(gp, &q)) continue;
        {
          /* 守卫点的「看哪儿」= zoomPos（Init 已把守卫区 entrancePos 并进来） */
          int vi = vf_add(q, K_NPOS, *(int*)((char*)gp + 0x1C), "守卫点");
          if (vi >= 0) g_vf[vi].nyaw = (unsigned char)read_zoom(gp, &q, g_vf[vi].yaw, DIR_MAXN);
        }
        g_cPos++;
      }
    }
    /* 入口：自己建的区在空白图里也要读，否则按了「3 加入口」画面上没有任何反馈；
     * 普通图照旧读全量。逃跑点同理。 */
    {
      P arr = *(P*)((char*)a + 0x0C);            /* entrancePos */
      int en = arr ? *(int*)((char*)arr + 0x0C) : 0;
      for (j = 0; j < en && j < 8 && g_eN < VIS_NBMAX; j++) {
        g_eA[g_eN] = p;
        g_eB[g_eN] = *(V3*)((char*)arr + 0x10 + j * 12);
        g_eN++;
      }
    }
    {
      P arr = *(P*)((char*)a + 0x1C);            /* escapePos */
      int en = arr ? *(int*)((char*)arr + 0x0C) : 0;
      for (j = 0; j < en && j < 8; j++) {
        V3 ep = *(V3*)((char*)arr + 0x10 + j * 12);
        if (g_escN < VIS_NBMAX) g_escP[g_escN++] = ep;   /* 逃跑点只画白方块，不拉线 */
      }
    }
    if (!blank_map) {
      P arr = *(P*)((char*)a + 0x14);            /* neighborAreas */
      int nn = arr ? *(int*)((char*)arr + 0x0C) : 0;
      for (j = 0; j < nn && j < 6 && g_nN < VIS_NBMAX; j++) {
        P nb = *(P*)((char*)arr + 0x10 + j * 4);
        int k;
        for (k = 0; k < an; k++) if (aptr[k] == nb) break;
        if (k < an) {
          g_nA[g_nN] = p;
          g_nB[g_nN] = apos[k];
          g_nN++;
        }
      }
    }
  }
}

static void read_crouch(void) {
  static const char* fld[2] = { "SpareList_BL", "SpareList_GR" };
  static const char* nm[2] = { "蹲守点BL", "蹲守点GR" };
  int k;
  if (!g_visCrouch || !g_crouchCls) return;
  for (k = 0; k < 2; k++) {
    P l = static_obj(g_crouchCls, fld[k]);
    int n = list_n(l), i;
    P items = l ? list_items(l) : 0;
    if (!l) { miss(k ? "SpareList_GR" : "SpareList_BL"); continue; }
    if (!items) continue;
    if (n > 600) n = 600;
    if (n > 0 && !mem_ok((char*)items + 0x10, (size_t)n * 4)) continue;
    for (i = 0; i < n; i++) {
      P c = *(P*)((char*)items + 0x10 + i * 4);
      V3 p;
      if (!obj_is(c, g_crouchCls)) continue;
      if (!comp_pos(c, &p)) continue;
      {
        /* 蹲守点：zoomPos 继承自 Bot_GuardPos，同一个字段 0x10（原生点实测都有 1 个）。
         * 名单只有 BL/GR 两张；team=2 的中立点仍在 SpareList_BL，可视化单独用 aux=2 标黄。 */
        int team = *(int*)((char*)c + 0x0C);
        int aux = (team == CROUCH_TEAM_NT) ? CROUCH_TEAM_NT : k;
        int vi = vf_add(p, K_CROUCH, aux, aux == CROUCH_TEAM_NT ? "蹲守点中立" : nm[k]);
        if (vi >= 0) g_vf[vi].nyaw = (unsigned char)read_zoom(c, &p, g_vf[vi].yaw, DIR_MAXN);
      }
      g_cCrouch++;
    }
  }
}

void read_spawns(void) {
  static const char* nm[6] = { "幽灵出生", "保卫者出生", "中立点", "补给箱", "红箱", "蓝箱" };
  static const int off[6] = { 0x10, 0x14, 0x18, 0x1C, 0x20, 0x24 };
  P mm = 0;
  int k;
  if (!g_visBorn && !g_visSupply && !g_visBox) return;
  if (g_mmInstField) x_field_static_get_value(g_mmInstField, &mm);
  if (!uobj_live(mm)) { miss("MapManager"); return; }
  for (k = 0; k < 6; k++) {
    P arr;
    int n, i;
    /* cfg: vis_born —— k 0..2 幽灵出生 / 保卫者出生 / 中立点；
     * cfg: vis_supply —— k 3 普通补给箱；
     * cfg: vis_box —— k 4..5 红箱 / 蓝箱（2026-12-01 拆出来单独开关，
     *   storm 的这两类点位是插件补的，想单独看关系时就关掉补给箱）。
     * 这些开关只管「读不读 + 画不画」（导出功能已删）。 */
    if (k <= 2) { if (!g_visBorn) continue; }
    else if (k == 3) { if (!g_visSupply) continue; }
    else { if (!g_visBox) continue; }
    arr = *(P*)((char*)mm + off[k]);
    if (!arr || !mem_ok(arr, 0x10)) { miss(nm[k]); continue; }
    n = *(int*)((char*)arr + 0x0C);
    if (n < 0) n = 0;
    if (n > 200) n = 200;
    if (n > 0 && !mem_ok((char*)arr + 0x10, (size_t)n * 16)) { miss(nm[k]); continue; }
    for (i = 0; i < n; i++) {
      V3 p = *(V3*)((char*)arr + 0x10 + i * 16);
      vf_add(p, K_SPAWN, k, nm[k]);
      g_cSpawn++;
    }
  }
}

static void read_jump(void) {
  P arr;
  int n, i;
  if (!g_visJump || !g_jumpType) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_jumpType, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n > 200) n = 200;
  for (i = 0; i < n; i++) {
    P c = *(P*)((char*)arr + 0x10 + i * 4);
    P links;
    V3 p;
    int ln, j;
    if (!c) continue;
    if (!comp_pos(c, &p)) continue;
    vf_add(p, K_JUMP, i, "跳跃链接");
    g_cJump++;
    links = *(P*)((char*)c + 0x24);
    ln = links ? *(int*)((char*)links + 0x0C) : 0;
    /* 2026-11-25：把原生跳链的参数打出来当基准（用户要求"参考其他跳链"）。
     * 每张图只打前 2 条，字段就是 Link 结构：endNode +0x14 / needSpeed +0x18 /
     * accuracy +0x1C / direction +0x20..+0x28。 */
    if (ln > 0 && g_nativeJumpLogged < 2 && links) {
      P en = *(P*)((char*)links + 0x14);
      float ns = *(float*)((char*)links + 0x18);
      float ac = *(float*)((char*)links + 0x1C);
      float dx = *(float*)((char*)links + 0x20);
      float dy = *(float*)((char*)links + 0x24);
      float dz = *(float*)((char*)links + 0x28);
      elog("jumpbase: native link at (%.2f %.2f %.2f) endNode=%p needSpeed=%.2f accuracy=%.2f dir=(%.2f %.2f %.2f)",
           p.x, p.y, p.z, (void*)en, ns, ac, dx, dy, dz);
      g_nativeJumpLogged++;
    }
    for (j = 0; j < ln && j < 8 && g_jN < 512; j++) {
      P endTr = *(P*)((char*)links + 0x10 + j * 28);
      V3 ep;
      if (!uobj_live(endTr)) continue;
      ((get_pos_t)RVA(R_GET_POS_INJ))(endTr, &ep, 0);
      /* 2026-12-06：端点带着参数一起存，悬停浮字要显示方向 / 速度限制 / 精度。
       * 字段和上面 jumpbase 日志一致：needSpeed +0x18 / accuracy +0x1C /
       * direction +0x20..+0x28（Link 结构 28 B，每条单独取）。 */
      g_jSpeed[g_jN] = *(float*)((char*)links + 0x18 + j * 28);
      g_jAcc[g_jN] = *(float*)((char*)links + 0x1C + j * 28);
      g_jDirV[g_jN].x = *(float*)((char*)links + 0x20 + j * 28);
      g_jDirV[g_jN].y = *(float*)((char*)links + 0x24 + j * 28);
      g_jDirV[g_jN].z = *(float*)((char*)links + 0x28 + j * 28);
      g_jA[g_jN] = p;
      g_jB[g_jN] = ep;
      g_jN++;
    }
  }
}

static void read_tags(void) {
  P arr;
  int n, i;
  if (!g_visTag || !g_tagType) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_tagType, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n > 200) n = 200;
  for (i = 0; i < n; i++) {
    P c = *(P*)((char*)arr + 0x10 + i * 4);
    P pts;
    int pn, j;
    unsigned tag;
    if (!c) continue;
    pts = *(P*)((char*)c + 0x20);
    tag = *(unsigned*)((char*)c + 0x24);
    pn = pts ? *(int*)((char*)pts + 0x0C) : 0;
    for (j = 0; j < pn && j < 64 && g_tpN < 512; j++) {
      g_tp[g_tpN] = *(V3*)((char*)pts + 0x10 + j * 12);
      if (j == 0) vf_add(g_tp[g_tpN], K_TAG, (int)tag, "标签区");
      g_tpN++;
    }
    g_cTag++;
  }
}

/* 方向箭头：在 a->b 这条线的 62% 处画一个「>」形（两条短线），
 * 世界坐标直接算，不用旋转 —— 网格只在可视化重建时做一次。 */
static void edge_arrow(V3 a, V3 b) {
  V3 d, tip, b1, b2, perp;
  float len, pl;
  d.x = b.x - a.x; d.y = b.y - a.y; d.z = b.z - a.z;
  len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
  if (len < 0.8f) return;                     /* 太短的边塞不下箭头 */
  d.x /= len; d.y /= len; d.z /= len;
  tip.x = a.x + d.x * len * 0.62f;
  tip.y = a.y + d.y * len * 0.62f;
  tip.z = a.z + d.z * len * 0.62f;
  /* 侧向 = d × up；边接近竖直时退化，随便给个 X 轴 */
  perp.x = d.z; perp.y = 0.0f; perp.z = -d.x;
  pl = sqrtf(perp.x * perp.x + perp.z * perp.z);
  if (pl < 0.2f) { perp.x = 1.0f; perp.y = 0.0f; perp.z = 0.0f; pl = 1.0f; }
  perp.x /= pl; perp.z /= pl;
  b1.x = tip.x - d.x * 0.30f + perp.x * 0.17f;
  b1.y = tip.y - d.y * 0.30f;
  b1.z = tip.z - d.z * 0.30f + perp.z * 0.17f;
  b2.x = tip.x - d.x * 0.30f - perp.x * 0.17f;
  b2.y = tip.y - d.y * 0.30f;
  b2.z = tip.z - d.z * 0.30f - perp.z * 0.17f;
  bs_line(tip, b1, 0.07f);
  bs_line(tip, b2, 0.07f);
}

/* ---- 人机路径 / 目标 / 行为：只显示准星选中那一只 ---------------------- */
static const char* bot_act_zh(const char* n) {
  if (!n) return "其他";
  if (!strcmp(n, "Saunter")) return "闲逛";
  if (!strcmp(n, "BA_WantInfected")) return "想被感染";
  if (!strcmp(n, "BA_PickUpUpgradeBox")) return "捡升级箱";
  if (!strcmp(n, "BA_BecomeHero")) return "变英雄";
  if (!strcmp(n, "GoCrouchPos")) return "蹲守";
  if (strstr(n, "Guard")) return "守点";
  if (strstr(n, "Escape")) return "逃跑";
  if (strstr(n, "Attack")) return "追敌";
  if (strstr(n, "Jump")) return "跳跃";
  if (strstr(n, "Box")) return "捡箱";
  return "其他";
}

/* 准星射线附近最近的一只人机；没有就返回 0。 */
static P botinfo_pick(void) {
  V3 ro, rd;
  P arr, best = 0;
  int n, i;
  float bd = 1.5f;
  if (!cam_xray(&ro, &rd)) return 0;
  {
    float rl = sqrtf(rd.x * rd.x + rd.y * rd.y + rd.z * rd.z);
    if (rl < 1e-5f) return 0;
    rd.x /= rl; rd.y /= rl; rd.z /= rl;
  }
  {
    P bt = bot_type_get();
    if (!bt) return 0;
    arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  }
  if (!arr) return 0;
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0 || n > 64) return 0;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4);
    V3 p;
    float vx, vy, vz, t, px, py, pz, d;
    if (!b || !uobj_live(b) || !comp_pos(b, &p)) continue;
    vx = p.x - ro.x; vy = p.y - ro.y; vz = p.z - ro.z;
    t = vx * rd.x + vy * rd.y + vz * rd.z;
    if (t < 0.2f) continue;
    px = vx - rd.x * t; py = vy - rd.y * t; pz = vz - rd.z * t;
    d = sqrtf(px * px + py * py + pz * pz);
    if (d < bd) { bd = d; best = b; }
  }
  return best;
}

static int botinfo_index(P arr, int n, P b) {
  int i;
  for (i = 0; i < n; i++) if (*(P*)((char*)arr + 0x10 + i * 4) == b) return i;
  return -1;
}

/* 读选中人机的路径、真正目标、正在跑的行为；文字全部用中文。 */
static void botinfo_read(void) {
  P b = g_botSel, path, sa, ei, ng, acts;
  V3 p, tgt, guard, crouch, esc, epos, pend, goal;
  int i, hasg = 0, hasc = 0, hase = 0, hasp = 0, en = 0, saOn = 0;
  int an = 0;
  const char* tgtname = "无";
  char beh[96];
  beh[0] = 0;
  memset(&tgt, 0, sizeof tgt); memset(&guard, 0, sizeof guard);
  memset(&crouch, 0, sizeof crouch); memset(&esc, 0, sizeof esc);
  memset(&epos, 0, sizeof epos); memset(&pend, 0, sizeof pend);
  goal = tgt;
  g_botPathN = 0;
  g_botHasGoal = 0;
  if (!b || !uobj_live(b)) return;
  if (!comp_pos(b, &p)) return;

  /* 路径点（Ctrl+B 和 F9 共用同一个读取器） */
  g_botPathN = bot_path_read(b, g_botPath, BOT_PATH_MAX);
  path = *(P*)((char*)b + 0x80);   /* 路径终点下面还要用 */

  /* 闲逛目标 */
  sa = pr_readable((char*)b + 0x64, 0x30) ? *(P*)((char*)b + 0x64) : 0;
  if (sa && pr_readable(sa, 0x30)) {
    saOn = *(unsigned char*)((char*)sa + 0x10) ? 1 : 0;
    tgt.x = *(float*)((char*)sa + 0x14);
    tgt.y = *(float*)((char*)sa + 0x18);
    tgt.z = *(float*)((char*)sa + 0x1C);
  }

  /* 敌人：和游戏一样用 Unity 的 != null（查 m_CachedPtr），死掉的幽灵不算 */
  ei = pr_readable((char*)b + 0x28, 0x10) ? *(P*)((char*)b + 0x28) : 0;
  if (ei && pr_readable(ei, 0x30) && uobj_live(*(P*)((char*)ei + 0x0C))) {
    en = 1;
    epos.x = *(float*)((char*)ei + 0x1C);
    epos.y = *(float*)((char*)ei + 0x20);
    epos.z = *(float*)((char*)ei + 0x24);
  }

  /* 守卫区 / 守卫点 / 逃跑 */
  ng = pr_readable((char*)b + 0xC4, 0x30) ? *(P*)((char*)b + 0xC4) : 0;
  if (ng && pr_readable(ng, 0x30)) {
    P garea = *(P*)((char*)ng + 0x10);
    P gpos  = *(P*)((char*)ng + 0x14);
    hase = *(unsigned char*)((char*)ng + 0x1C) ? 1 : 0;
    esc.x = *(float*)((char*)ng + 0x20);
    esc.y = *(float*)((char*)ng + 0x24);
    esc.z = *(float*)((char*)ng + 0x28);
    if (uobj_live(gpos) && pr_readable(gpos, 0x20) &&
        arr_v3(*(P*)((char*)gpos + 0x10), *(int*)((char*)gpos + 0x18), &guard) == 1)
      hasg = 1;
    if (!hasg && uobj_live(garea) && pr_readable(garea, 0x20) &&
        arr_v3(*(P*)((char*)garea + 0x0C), 0, &guard) == 1)
      hasg = 1;
  }

  /* 正在跑的行为（最多看 10 个动作） */
  acts = *(P*)((char*)b + 0x58);
  if (pr_readable(acts, 0x20)) {
    P items = *(P*)((char*)acts + 0x08);
    an = *(int*)((char*)acts + 0x0C);
    if (pr_readable(items, 0x20)) {
      int lim = an > 10 ? 10 : an, used = 0;
      for (i = 0; i < lim; i++) {
        P o = *(P*)((char*)items + 0x10 + i * 4);
        const char* nm;
        int fin;
        if (!pr_readable(o, 0x10)) continue;
        nm = type_name(*(P*)o);
        fin = *(unsigned char*)((char*)o + 0x0C) ? 1 : 0;
        if (!nm) nm = "?";
        if (!strncmp(nm, "BotAction.", 10)) nm += 10;
        if (!fin) {
          const char* zh = bot_act_zh(nm);
          if (used < 2) {
            if (used) strncat(beh, "、", sizeof beh - strlen(beh) - 1);
            strncat(beh, zh, sizeof beh - strlen(beh) - 1);
            used++;
          }
          if (!strcmp(nm, "GoCrouchPos")) {
            P ct = *(P*)((char*)o + 0x10);
            if (ct && pr_readable(ct, 0x20) &&
                arr_v3(*(P*)((char*)ct + 0x10), *(int*)((char*)ct + 0x14), &crouch) == 1)
              hasc = 1;
          }
        }
      }
    }
  }
  if (!beh[0]) strcpy(beh, "待机");

  /* 路径终点 */
  if (pr_readable(path, 0x40)) {
    P lst = *(P*)((char*)path + 0x2C);
    if (pr_readable(lst, 0x20) && *(int*)((char*)lst + 0x0C) > 0 &&
        arr_v3(*(P*)((char*)lst + 0x08), *(int*)((char*)lst + 0x0C) - 1, &pend) == 1)
      hasp = 1;
  }

  /* 真正想去哪：逃跑 > 蹲守 > 闲逛 > 守卫 > 敌人 > 路径终点 */
  if (hase)       { goal = esc;    tgtname = "逃跑点"; g_botHasGoal = 1; }
  else if (hasc)  { goal = crouch; tgtname = "蹲守点"; g_botHasGoal = 1; }
  else if (saOn)  { goal = tgt;    tgtname = "闲逛点"; g_botHasGoal = 1; }
  else if (hasg)  { goal = guard;  tgtname = "守卫区"; g_botHasGoal = 1; }
  else if (en)    { goal = epos;   tgtname = "敌人";   g_botHasGoal = 1; }
  else if (hasp)  { goal = pend;   tgtname = "路径终点"; g_botHasGoal = 1; }
  g_botGoal = goal;
  if (g_botHasGoal)
    snprintf(g_botLine, sizeof g_botLine, "人机：%s / 目标：%s (%.0f, %.0f, %.0f)",
             beh, tgtname, goal.x, goal.y, goal.z);
  else
    snprintf(g_botLine, sizeof g_botLine, "人机：%s / 目标：无", beh);
}

void botinfo_tick(void) {
  if (!g_visBot) {
    if (g_botLine[0]) { g_botLine[0] = 0; overlay_refresh(); g_visDirty = 1; }
    g_botSel = 0;
    g_botPathN = 0;
    g_botHasGoal = 0;
    g_brTrailN = 0;
    return;
  }
  if (!g_botSel || !uobj_live(g_botSel)) {
    if (g_botLine[0]) { g_botLine[0] = 0; overlay_refresh(); }
    g_botSel = 0;
    g_botPathN = 0;
    g_botHasGoal = 0;
    g_brTrailN = 0;
    return;
  }
  botinfo_read();
  overlay_refresh();
  g_visDirty = 1;
}

void botinfo_pin_next(void) {
  P arr, pick, next = 0;
  int n, i, idx;
  if (!g_visBot) { elog("botinfo: vis_bot=off"); return; }
  {
    P bt = bot_type_get();
    if (!bt) return;
    arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  }
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n <= 0 || n > 64) return;
  pick = botinfo_pick();
  if (pick && pick != g_botSel) {
    g_botSel = pick;
  } else {
    idx = g_botSel ? botinfo_index(arr, n, g_botSel) : -1;
    for (i = 1; i <= n; i++) {
      P b = *(P*)((char*)arr + 0x10 + ((idx + i) % n) * 4);
      if (b && uobj_live(b)) { next = b; break; }
    }
    g_botSel = next;
  }
  if (!g_botSel) { toast_bad("准星没对着人机：先把准星放到一只人机身上再按 Ctrl+B"); return; }
  g_brTrailN = 0;
  g_brLastSel = g_botSel;
  g_brLastSample = 0;
  botinfo_read();
  g_visDirty = 1;
  if (g_botRouteView) botroute_status();
  toast_ok("已选中人机：Ctrl+B 切下一只");
  elog("botinfo: selected bot=%p", (void*)g_botSel);
  overlay_refresh();
}

void botinfo_draw(void) {
  int i;
  if (!g_visBot || !g_botSel || !uobj_live(g_botSel)) return;
  if (g_botPathN >= 2) {
    bs_reset();
    for (i = 0; i + 1 < g_botPathN; i++) bs_line(g_botPath[i], g_botPath[i + 1], 0.08f);
    vis_flush_mesh("vis_botpath", 6, g_botPathN - 1);
  }
  if (g_botHasGoal) {
    V3 h;
    h.x = 0.28f; h.y = 0.28f; h.z = 0.28f;
    bs_reset();
    bs_solid(g_botGoal, h);
    vis_flush_mesh("vis_bottgt", 4, 1);
  }
}


/* ---- 人机路线查看（F9）：只画选中那只的路径 + 轨迹 ---------------------- */

/* 读一只人机当前的 A* vectorPath。返回点数，0 = 没有路径 / 读不到。
 * Ctrl+B 的路径和目标、F9 的选中路径都走这里。 */
static int bot_path_read(P b, V3* out, int cap) {
  P path, lst, items;
  int n, i;
  if (!b || !out || cap <= 0) return 0;
  path = *(P*)((char*)b + 0x80);
  if (!pr_readable(path, 0x40)) return 0;
  lst = *(P*)((char*)path + 0x2C);
  if (!pr_readable(lst, 0x20)) return 0;
  n = *(int*)((char*)lst + 0xC);
  if (n < 0) n = 0;
  if (n > cap) n = cap;
  items = *(P*)((char*)lst + 0x8);
  for (i = 0; i < n; i++) {
    if (arr_v3(items, i, &out[i]) != 1) break;
  }
  return i;
}

static int botroute_sel_index(void) {
  P bt, arr;
  int n;
  if (!g_botSel) return -1;
  bt = bot_type_get();
  if (!bt) return -1;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr || !pr_readable(arr, 0x10)) return -1;
  n = *(int*)((char*)arr + 0xC);
  if (n < 0 || n > 64) return -1;
  return botinfo_index(arr, n, g_botSel);
}

static void botroute_status(void) {
  char s[320];
  int idx;
  float len = 0.0f;
  int i;
  if (!g_botRouteView) {
    if (g_botRouteLine[0]) {
      g_botRouteLine[0] = 0;
      overlay_refresh();
    }
    return;
  }
  if (!g_botSel) {
    snprintf(s, sizeof s, "人机路线：F9 退出 | 左键点一只人机（只画选中的） | 滚轮切换 | 右键取消");
  } else {
    idx = botroute_sel_index();
    for (i = 0; i + 1 < g_botPathN; i++) {
      float dx = g_botPath[i+1].x - g_botPath[i].x;
      float dy = g_botPath[i+1].y - g_botPath[i].y;
      float dz = g_botPath[i+1].z - g_botPath[i].z;
      len += sqrtf(dx*dx + dy*dy + dz*dz);
    }
    if (g_botPathN >= 2) {
      snprintf(s, sizeof s,
               "人机路线：F9 退出 | 左键选 / 滚轮切 / 右键取消 | #%d %s | 路径 %d 点 / %.1f m",
               idx + 1, g_botLine, g_botPathN, len);
    } else {
      snprintf(s, sizeof s,
               "人机路线：F9 退出 | 左键选 / 滚轮切 / 右键取消 | #%d %s | 当前无路径",
               idx + 1, g_botLine);
    }
  }
  if (strcmp(g_botRouteLine, s) != 0) {
    snprintf(g_botRouteLine, sizeof g_botRouteLine, "%s", s);
    overlay_refresh();
  }
}

static void botroute_cycle(int dir) {
  P bt, arr, b = 0;
  int n, idx, k;
  if (!g_botRouteView) return;
  bt = bot_type_get();
  if (!bt) { toast_bad("当前没有人机"); return; }
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr || !pr_readable(arr, 0x10)) { toast_bad("当前没有人机"); return; }
  n = *(int*)((char*)arr + 0xC);
  if (n <= 0 || n > 64) { toast_bad("当前没有人机"); return; }
  idx = g_botSel ? botinfo_index(arr, n, g_botSel) : -1;
  if (idx < 0) idx = (dir > 0) ? -1 : 0;
  for (k = 0; k < n; k++) {
    idx = (idx + dir + n) % n;
    b = *(P*)((char*)arr + 0x10 + idx * 4);
    if (b && uobj_live(b)) break;
    b = 0;
  }
  if (!b) { toast_bad("没有活的人机"); return; }
  g_botSel = b;
  g_brTrailN = 0;
  g_brLastSel = b;
  g_brLastSample = 0;
  botinfo_read();
  botroute_status();
  g_visDirty = 1;
  elog("botroute: wheel select #%d", idx + 1);
}

int botroute_key(void) {
  if (ucf_user_mode()) return 0;
  if (!g_visBot) {
    toast_bad("控制台「可视化」里没开「人机寻路路线」");
    return 1;
  }
  if (!g_visOn) {
    toast_bad("Ctrl+V 可视化总开关关着");
    return 1;
  }
  if (!g_botRouteView) {
    pathtest_cancel();
    g_botRouteView = 1;
    g_brTrailN = 0;
    g_brLastSel = g_botSel;
    g_brLastSample = 0;
    toast_ok("人机路线：左键选人机（只画选中的），滚轮切换，右键取消，F9 退出");
    elog("botroute: ON");
  } else {
    botroute_cancel();
    toast_ok("人机路线：关闭");
  }
  g_visDirty = 1;
  botroute_tick();
  return 1;
}

void botroute_cancel(void) {
  if (!g_botRouteView) return;
  g_botRouteView = 0;
  g_brTrailN = 0;
  if (g_brHi) { navfix_hires_release(); g_brHi = 0; }
  g_botRouteLine[0] = 0;
  g_visDirty = 1;
  overlay_refresh();
  elog("botroute: OFF");
}

int botroute_click(int btn) {
  P pick;
  if (!g_botRouteView) return 0;
  if (btn == 2) {
    g_botSel = 0;
    g_brTrailN = 0;
    g_botPathN = 0;
    g_botHasGoal = 0;
    g_botLine[0] = 0;
    botroute_status();
    g_visDirty = 1;
    toast_ok("已取消选中");
    return 1;
  }
  if (btn != 1) return 0;
  pick = botinfo_pick();
  if (!pick) {
    toast_bad("准星没对着人机：把准星放到人机身上再左键");
    return 1;
  }
  if (pick != g_botSel) {
    g_botSel = pick;
    g_brTrailN = 0;
  }
  g_brLastSel = pick;
  g_brLastSample = 0;
  botinfo_read();
  botroute_status();
  g_visDirty = 1;
  toast_ok("已选中人机：滚轮切换，右键取消");
  elog("botroute: click select %p", (void*)pick);
  return 1;
}

int botroute_wheel(int delta) {
  if (ucf_user_mode()) return 0;
  if (!g_botRouteView) return 0;
  botroute_cycle(delta > 0 ? -1 : 1);
  return 1;
}

void botroute_hires_tick(void) {
  V3 p;
  DWORD now;
  if (!g_botRouteView || !g_botSel || !uobj_live(g_botSel)) return;
  now = GetTickCount();
  if (g_brLastSample && (DWORD)(now - g_brLastSample) < BR_TRAIL_HZ_MS) return;
  g_brLastSample = now;
  if (!comp_pos(g_botSel, &p)) return;
  if (g_brTrailN >= BR_TRAIL_MAX) {
    memmove(g_brTrail, g_brTrail + 1, sizeof(V3) * (BR_TRAIL_MAX - 1));
    memmove(g_brTrailT, g_brTrailT + 1, sizeof(DWORD) * (BR_TRAIL_MAX - 1));
    g_brTrailN = BR_TRAIL_MAX - 1;
  }
  g_brTrail[g_brTrailN] = p;
  g_brTrailT[g_brTrailN] = now;
  g_brTrailN++;
}

void botroute_tick(void) {
  if (g_botRouteView && (!g_visBot || !g_visOn)) botroute_cancel();
  if (!g_botRouteView) {
    if (g_brHi) { navfix_hires_release(); g_brHi = 0; }
    if (g_botRouteLine[0]) {
      g_botRouteLine[0] = 0;
      overlay_refresh();
    }
    return;
  }
  if (!g_brHi) { navfix_hires_acquire(); g_brHi = 1; }
  if (g_botSel && !uobj_live(g_botSel)) {
    g_botSel = 0;
    g_brTrailN = 0;
    g_botPathN = 0;
    g_botHasGoal = 0;
    g_botLine[0] = 0;
  }
  if (g_brLastSel != g_botSel) {
    g_brLastSel = g_botSel;
    g_brTrailN = 0;
    g_brLastSample = 0;
  }
  if (!g_botSel) {
    g_botPathN = 0;
    g_botHasGoal = 0;
    g_botLine[0] = 0;
  } else {
    botinfo_read();
  }
  botroute_status();
  {
    static int bt;
    if ((++bt & 1) == 0) g_visDirty = 1;   /* 选中路径 2 Hz 刷新 */
  }
}

static void botroute_draw(void) {
  V3 p;
  int j, c;
  DWORD now = GetTickCount();
  if (!g_botRouteView || !g_visBot || !g_visOn) return;
  /* 2026-12-06：没选中就什么都不画；选了才画那一只，不再遍历全场人机。 */
  if (!g_botSel || !uobj_live(g_botSel)) return;

  g_visQuiet = 1;
  if (g_botPathN >= 2) {
    bs_reset();
    for (j = 0; j + 1 < g_botPathN; j++) bs_line(g_botPath[j], g_botPath[j + 1], 0.10f);
    vis_flush_mesh("botroute_sel", 6, g_botPathN - 1);
  }
  if (g_botHasGoal) {
    V3 h;
    h.x = 0.28f; h.y = 0.28f; h.z = 0.28f;
    bs_reset();
    bs_solid(g_botGoal, h);
    vis_flush_mesh("botroute_goal", 4, 1);
  }
  /* 头顶竖线只给选中那只（白色），用来在画面里认出人。 */
  if (comp_pos(g_botSel, &p)) {
    V3 top = p;
    top.y += 1.2f;
    bs_reset();
    bs_line(p, top, 0.09f);
    vis_flush_mesh("botroute_h", 5, 1);
  }

  if (g_brTrailN >= 2) {
    /* 0~1.5 s 白，1.5~4 s 蓝，>4 s 灰。三段分开建，颜色不会互相盖住。 */
    c = 0; bs_reset();
    for (j = 0; j + 1 < g_brTrailN; j++) {
      if ((DWORD)(now - g_brTrailT[j]) < 1500u) { bs_line(g_brTrail[j], g_brTrail[j + 1], 0.07f); c++; }
    }
    if (c) vis_flush_mesh("botroute_tr0", 5, c);
    c = 0; bs_reset();
    for (j = 0; j + 1 < g_brTrailN; j++) {
      DWORD age = (DWORD)(now - g_brTrailT[j]);
      if (age >= 1500u && age < 4000u) { bs_line(g_brTrail[j], g_brTrail[j + 1], 0.07f); c++; }
    }
    if (c) vis_flush_mesh("botroute_tr1", 10, c);
    c = 0; bs_reset();
    for (j = 0; j + 1 < g_brTrailN; j++) {
      if ((DWORD)(now - g_brTrailT[j]) >= 4000u) { bs_line(g_brTrail[j], g_brTrail[j + 1], 0.06f); c++; }
    }
    if (c) vis_flush_mesh("botroute_tr2", 13, c);
  }
  g_visQuiet = 0;
}

void botroute_scene_reset(void) {
  g_botRouteView = 0;
  g_brTrailN = 0;
  g_brLastSel = 0;
  g_brLastSample = 0;
  g_botSel = 0;
  g_botPathN = 0;
  g_botHasGoal = 0;
  g_botLine[0] = 0;
  g_botRouteLine[0] = 0;
  if (g_brHi) { navfix_hires_release(); g_brHi = 0; }
}

/* ---- 全员状态标签：每只人机在干什么 ------------------------------------ */
static float botall_dist(V3 a, V3 b) {
  float x = a.x - b.x, y = a.y - b.y, z = a.z - b.z;
  return sqrtf(x * x + y * y + z * z);
}

/* 路径终点：Bot.path@0x80 -> vectorPath@0x2C。只关心最后一点。 */
static int botall_path_end(P b, V3* pend) {
  P path, lst;
  int n;
  path = *(P*)((char*)b + 0x80);
  if (!pr_readable(path, 0x40)) return 0;
  lst = *(P*)((char*)path + 0x2C);
  if (!pr_readable(lst, 0x20)) return 0;
  n = *(int*)((char*)lst + 0x0C);
  if (n <= 0 || n > 4096) return 0;
  return arr_v3(*(P*)((char*)lst + 0x08), n - 1, pend) == 1;
}

/* 真正想去哪：逃跑 > 蹲守 > 闲逛 > 守卫 > 敌人。返回 0 = 没有明确目标。 */
static int botall_goal(P b, V3* goal) {
  P sa, ei, ng, acts;
  V3 t;
  int i, an;

  ng = pr_readable((char*)b + 0xC4, 0x30) ? *(P*)((char*)b + 0xC4) : 0;
  if (ng && pr_readable(ng, 0x30)) {
    if (*(unsigned char*)((char*)ng + 0x1C)) {
      goal->x = *(float*)((char*)ng + 0x20);
      goal->y = *(float*)((char*)ng + 0x24);
      goal->z = *(float*)((char*)ng + 0x28);
      return 1;
    }
  }

  /* 蹲守点挂在 GoCrouchPos 动作上 */
  acts = *(P*)((char*)b + 0x58);
  if (pr_readable(acts, 0x20)) {
    P items = *(P*)((char*)acts + 0x08);
    an = *(int*)((char*)acts + 0x0C);
    if (pr_readable(items, 0x20)) {
      int lim = an > 10 ? 10 : an;
      for (i = 0; i < lim; i++) {
        P o = *(P*)((char*)items + 0x10 + i * 4);
        const char* nm;
        if (!pr_readable(o, 0x10)) continue;
        if (*(unsigned char*)((char*)o + 0x0C)) continue;   /* 已结束 */
        nm = type_name(*(P*)o);
        if (!nm || strcmp(nm, "GoCrouchPos")) continue;
        {
          P ct = *(P*)((char*)o + 0x10);
          if (ct && pr_readable(ct, 0x20) &&
              arr_v3(*(P*)((char*)ct + 0x10), *(int*)((char*)ct + 0x14), &t) == 1) {
            *goal = t;
            return 1;
          }
        }
      }
    }
  }

  sa = pr_readable((char*)b + 0x64, 0x30) ? *(P*)((char*)b + 0x64) : 0;
  if (sa && pr_readable(sa, 0x30) && *(unsigned char*)((char*)sa + 0x10)) {
    t.x = *(float*)((char*)sa + 0x14);
    t.y = *(float*)((char*)sa + 0x18);
    t.z = *(float*)((char*)sa + 0x1C);
    if (t.x != 0.0f || t.y != 0.0f || t.z != 0.0f) { *goal = t; return 1; }
  }

  if (ng && pr_readable(ng, 0x30)) {
    P gpos = *(P*)((char*)ng + 0x14);
    P garea = *(P*)((char*)ng + 0x10);
    if (uobj_live(gpos) && pr_readable(gpos, 0x20) &&
        arr_v3(*(P*)((char*)gpos + 0x10), *(int*)((char*)gpos + 0x18), &t) == 1) {
      *goal = t;
      return 1;
    }
    if (uobj_live(garea) && pr_readable(garea, 0x20) &&
        arr_v3(*(P*)((char*)garea + 0x0C), 0, &t) == 1) {
      *goal = t;
      return 1;
    }
  }

  ei = pr_readable((char*)b + 0x28, 0x10) ? *(P*)((char*)b + 0x28) : 0;
  if (ei && pr_readable(ei, 0x30) && uobj_live(*(P*)((char*)ei + 0x0C))) {
    t.x = *(float*)((char*)ei + 0x1C);
    t.y = *(float*)((char*)ei + 0x20);
    t.z = *(float*)((char*)ei + 0x24);
    *goal = t;
    return 1;
  }
  return 0;
}

/* 颜色按「这件事属于哪一类」分，不按好坏分：
 *   灰 = 待机、蓝 = 闲逛、绿 = 岗位（去区 / 找点 / 守点 / 蹲守）、
 *   黄 = 任务（追敌 / 捡箱 / 变英雄 / 想被感染 / 盯队友）、粉 = 逃跑，
 *   橙 = 顶墙、红 = 没路（这两个只在出问题时出现，压过上面的颜色）。 */
static const COL BA_GRAY   = { 0.70f, 0.70f, 0.70f, 1.0f };
static const COL BA_BLUE   = { 0.50f, 0.85f, 1.00f, 1.0f };
static const COL BA_GREEN  = { 0.30f, 1.00f, 0.40f, 1.0f };
static const COL BA_YELLOW = { 1.00f, 0.85f, 0.25f, 1.0f };
static const COL BA_PINK   = { 1.00f, 0.55f, 0.90f, 1.0f };
static const COL BA_ORANGE = { 1.00f, 0.45f, 0.00f, 1.0f };
static const COL BA_RED    = { 1.00f, 0.20f, 0.15f, 1.0f };

/* 守卫区指针 -> 菜单里那个区的字母 A/B/C。原生守卫区不在 g_mk 里，返回 0。 */
static int botall_area_letter(P areaComp) {
  char L[8];
  int i;
  if (!areaComp || !pr_readable(areaComp, 0x20)) return 0;
  for (i = 0; i < g_n; i++) {
    if (g_mk[i].type != MT_AREA || g_mk[i].comp != areaComp) continue;
    if (!area_letter(i, L, sizeof L)) return 0;
    return (unsigned char)L[0];
  }
  return 0;
}

static const char* botact_zh(int a) {
  switch (a) {
    case BOTACT_SAUNTER:   return "闲逛";
    case BOTACT_GOTO_AREA: return "去区";
    case BOTACT_GOTO_POS:  return "找点";
    case BOTACT_GUARD:     return "守点";
    case BOTACT_CROUCH:    return "蹲守";
    case BOTACT_DEST:      return "赶路";
    case BOTACT_CHASE:     return "追敌";
    case BOTACT_BOX:       return "捡箱";
    case BOTACT_INFECT:    return "想被感染";
    case BOTACT_WATCH:     return "盯队友";
    case BOTACT_ESCAPE:    return "逃跑";
    default:               return "待机";
  }
}

/* 字体没有中文字形时（g_cjk=0）退回英文，别把汉字全吞成空白 */
static const char* botact_en(int a) {
  switch (a) {
    case BOTACT_SAUNTER:   return "ROAM";
    case BOTACT_GOTO_AREA: return "TO AREA";
    case BOTACT_GOTO_POS:  return "TO POST";
    case BOTACT_GUARD:     return "GUARD";
    case BOTACT_CROUCH:    return "CROUCH";
    case BOTACT_DEST:      return "MOVE";
    case BOTACT_CHASE:     return "CHASE";
    case BOTACT_BOX:       return "BOX";
    case BOTACT_INFECT:    return "INFECT";
    case BOTACT_WATCH:     return "WATCH";
    case BOTACT_ESCAPE:    return "RUN";
    default:               return "IDLE";
  }
}

/* 动作表（Bot.actionList@0x58）不是「正在做什么」的清单。
 * Bot.Awake 就把 BA_BecomeHero / BA_PickUpUpgradeBox / BA_WantInfected / NanoGuard / Saunter
 * 一次性塞进去，Bot.UpdateAction 只在 isFinished 置位时才 RemoveAt。
 * 也就是说注册表常年在，isFinished=false 也不代表它在跑。
 * 能证明「真在跑」的只有每个动作自己的状态字段，而且都按 Unity 的 != null 口径判：
 *   BA_PickUpUpgradeBox.target@0x10        有盒子 = 正在去捡（DoAction 里 target==null 才去挑箱子）
 *   BA_WantInfected.goDie@0x10             1 = 正在往敌人身上送（Destination_Listener 里 priority=999 直奔敌人）
 *   BA_Nano_WatchOutTeammate.teammate@0x14 有队友 = 正在盯（ZoomDirection 只看这个字段）
 *   GoCrouchPos.target@0x10                有蹲守点 = 正在去蹲
 * BA_BecomeHero / MechanicHero 没有「进行中」字段，DoAction 一次性生效，不做标签。 */
static void botall_act_scan(P b, int* box, int* infect, int* watch, int* crouch) {
  P acts, items;
  int i, an;
  *box = *infect = *watch = *crouch = 0;
  acts = pr_readable((char*)b + 0x58, 0x20) ? *(P*)((char*)b + 0x58) : 0;
  if (!acts || !pr_readable(acts, 0x20)) return;
  items = *(P*)((char*)acts + 0x08);
  an = *(int*)((char*)acts + 0x0C);
  if (!pr_readable(items, 0x20)) return;
  if (an > 16) an = 16;
  for (i = 0; i < an; i++) {
    P o = *(P*)((char*)items + 0x10 + i * 4);
    const char* nm;
    if (!pr_readable(o, 0x20)) continue;
    nm = type_name(*(P*)o);
    if (!nm) continue;
    if (!strncmp(nm, "BotAction.", 10)) nm += 10;
    if (!strcmp(nm, "BA_PickUpUpgradeBox")) {
      if (uobj_live(*(P*)((char*)o + 0x10))) *box = 1;
    } else if (!strcmp(nm, "BA_WantInfected")) {
      if (*(unsigned char*)((char*)o + 0x10)) *infect = 1;
    } else if (!strcmp(nm, "BA_Nano_WatchOutTeammate")) {
      if (uobj_live(*(P*)((char*)o + 0x14))) *watch = 1;
    } else if (!strcmp(nm, "GoCrouchPos")) {
      if (uobj_live(*(P*)((char*)o + 0x10))) *crouch = 1;
    }
  }
}

/* 读一只人机「现在在干什么」。
 * 数据来源（都在 Bot 上，只读）：
 *   nanoGuard@0xC4  -> isArriveArea@0x0C / isArrivePos@0x0D / guardArea@0x10 / isEscaping@0x1C
 *   saunterAction@0x64 -> isSaunter@0x10 / isReach@0x21
 *   enemyInfo@0x28  -> enemy@0x0C
 *   actionList@0x58 -> 只有那几个动作自己的状态字段能说明它在跑（见 botall_act_scan）
 * 优先级：逃跑 > 想被感染 > 捡箱 > 蹲守 > 盯队友 > 追敌 > 守卫推进 > 闲逛 > 待机。
 * 守卫摆在闲逛前面：分到区的 Nano 人机走路都是去区 / 去点的路上。 */
static void botall_state(P b, const V3* pos, BOTALL* s) {
  P ng, sa, ei;
  V3 goal, pend;
  int escap = 0, chase = 0, saunter = 0, saReach = 0;
  int tBox = 0, tInfect = 0, tWatch = 0, tCrouch = 0;
  int arriveArea = 0, arrivePos = 0, hasGuard = 0, letter = 0;
  int act, needMove = 0, hasGoal, hasPath;

  memset(&goal, 0, sizeof goal);
  s->pos = *pos;

  ng = pr_readable((char*)b + 0xC4, 0x30) ? *(P*)((char*)b + 0xC4) : 0;
  if (ng && pr_readable(ng, 0x30)) {
    P garea = *(P*)((char*)ng + 0x10);
    P gpos  = *(P*)((char*)ng + 0x14);
    int areaLive = uobj_live(garea);
    int posLive  = uobj_live(gpos);
    escap = *(unsigned char*)((char*)ng + 0x1C) ? 1 : 0;
    /* 守卫区 / 守卫点被删掉或换图销毁后，指针还在但 m_CachedPtr 已清零。
     * 照 Unity 的 != null 口径判，死不当作「分到区了」。 */
    if (areaLive) {
      arriveArea = *(unsigned char*)((char*)ng + 0x0C) ? 1 : 0;
      letter = botall_area_letter(garea);
    }
    if (posLive) arrivePos = *(unsigned char*)((char*)ng + 0x0D) ? 1 : 0;
    if (areaLive || posLive) hasGuard = 1;
  }

  sa = pr_readable((char*)b + 0x64, 0x30) ? *(P*)((char*)b + 0x64) : 0;
  if (sa && pr_readable(sa, 0x30)) {
    saunter = *(unsigned char*)((char*)sa + 0x10) ? 1 : 0;
    saReach = *(unsigned char*)((char*)sa + 0x21) ? 1 : 0;
  }

  /* 敌人：游戏自己判的是 BotEnemyInfo.enemy != null（Unity 口径，查 m_CachedPtr）。
   * 上一回合的幽灵死了，托管对象还在、指针非空，只判「指针非空」会让全场一直显示追敌。 */
  ei = pr_readable((char*)b + 0x28, 0x10) ? *(P*)((char*)b + 0x28) : 0;
  if (ei && pr_readable(ei, 0x30) && uobj_live(*(P*)((char*)ei + 0x0C))) chase = 1;

  botall_act_scan(b, &tBox, &tInfect, &tWatch, &tCrouch);

  /* 优先级按「谁在指挥这具身体」排：逃跑和送人头会盖掉守点；
   * 捡箱、蹲守也压过守卫推进（人已经离开岗位去拿东西了）。
   * 盯队友不参与 needMove，站着看人不算卡住。 */
  if (escap)              act = BOTACT_ESCAPE;
  else if (tInfect)       act = BOTACT_INFECT;
  else if (tBox)          act = BOTACT_BOX;
  else if (tCrouch)       act = BOTACT_CROUCH;
  else if (tWatch)        act = BOTACT_WATCH;
  else if (chase)         act = BOTACT_CHASE;
  else if (hasGuard)      act = arrivePos ? BOTACT_GUARD
                                         : (arriveArea ? BOTACT_GOTO_POS : BOTACT_GOTO_AREA);
  else if (saunter)       act = BOTACT_SAUNTER;
  else                    act = BOTACT_IDLE;

  hasGoal = botall_goal(b, &goal);
  hasPath = botall_path_end(b, &pend);

  /* 还有没有「该走到却没走到」。追敌时站着打枪是正常姿势，不参与判卡住；
   * 已经站定的守卫点、已经到位的闲逛点同理。 */
  if (act != BOTACT_CHASE && act != BOTACT_WATCH && hasGoal && botall_dist(*pos, goal) > 1.5f) {
    if (act == BOTACT_SAUNTER)      needMove = saReach ? 0 : 1;
    else if (act == BOTACT_GUARD)   needMove = 0;
    else                            needMove = 1;
  }
  if (act == BOTACT_IDLE && needMove) act = BOTACT_DEST;

  s->act = act;
  s->letter = letter;
  s->hasGoal = hasGoal;
  s->hasPath = hasPath;
  s->needMove = needMove;
  s->goal = goal;
  s->trouble = BOTBAD_NONE;
}

/* 状态判错时的对账工具：把原始字段和存活位原样打出来。
 * 只在一局里拍一次（第 5 次采样），不长驻。 */
static void botall_probe_log(P b, const BOTALL* e) {
  P ng = pr_readable((char*)b + 0xC4, 0x30) ? *(P*)((char*)b + 0xC4) : 0;
  P sa = pr_readable((char*)b + 0x64, 0x30) ? *(P*)((char*)b + 0x64) : 0;
  P ei = pr_readable((char*)b + 0x28, 0x10) ? *(P*)((char*)b + 0x28) : 0;
  P area = 0, gpos = 0, enemy = 0;
  int aa = -1, ap = -1, esc = -1, saOn = -1, reach = -1;
  if (ng && pr_readable(ng, 0x30)) {
    area = *(P*)((char*)ng + 0x10);
    gpos = *(P*)((char*)ng + 0x14);
    aa   = *(unsigned char*)((char*)ng + 0x0C);
    ap   = *(unsigned char*)((char*)ng + 0x0D);
    esc  = *(unsigned char*)((char*)ng + 0x1C);
  }
  if (sa && pr_readable(sa, 0x30)) {
    saOn  = *(unsigned char*)((char*)sa + 0x10);
    reach = *(unsigned char*)((char*)sa + 0x21);
  }
  if (ei && pr_readable(ei, 0x30)) enemy = *(P*)((char*)ei + 0x0C);
  {
    int box = 0, inf = 0, wat = 0, cro = 0;
    botall_act_scan(b, &box, &inf, &wat, &cro);
    elog("botall probe acts: bot=%p box=%d infect=%d watch=%d crouch=%d", (void*)b, box, inf, wat, cro);
  }
  elog("botall probe: bot=%p pos=(%.1f,%.1f,%.1f) act=%s letter=%d | ng=%p arriveArea=%d arrivePos=%d "
       "esc=%d area=%p(areaLive=%d) gpos=%p(gposLive=%d) | saunter=%p isS=%d reach=%d | "
       "ei=%p enemy=%p(enemyLive=%d) | path=%d needMove=%d",
       (void*)b, e->pos.x, e->pos.y, e->pos.z, botact_zh(e->act), e->letter,
       (void*)ng, aa, ap, esc,
       (void*)area, uobj_live(area), (void*)gpos, uobj_live(gpos),
       (void*)sa, saOn, reach,
       (void*)ei, (void*)enemy, uobj_live(enemy),
       e->hasPath, e->needMove);
}

/* 第一行写行为，第二行只在出问题时写「顶墙 / 没路」。 */
static void botall_label_text(const BOTALL* e, char* out, int cap) {
  const char* nm = g_cjk ? botact_zh(e->act) : botact_en(e->act);
  if (e->letter && (e->act == BOTACT_GOTO_AREA || e->act == BOTACT_GOTO_POS ||
                    e->act == BOTACT_GUARD))
    snprintf(out, (size_t)cap, "%s%c", nm, (char)e->letter);
  else
    snprintf(out, (size_t)cap, "%s", nm);
  if (e->trouble == BOTBAD_NOPATH)
    strncat(out, g_cjk ? "\n没路" : "\nNO PATH", (size_t)cap - strlen(out) - 1);
  else if (e->trouble == BOTBAD_WALL)
    strncat(out, g_cjk ? "\n顶墙" : "\nBLOCKED", (size_t)cap - strlen(out) - 1);
}

static const COL* botall_color(const BOTALL* e) {
  if (e->trouble == BOTBAD_NOPATH) return &BA_RED;
  if (e->trouble == BOTBAD_WALL)   return &BA_ORANGE;
  switch (e->act) {
    case BOTACT_SAUNTER:   return &BA_BLUE;
    case BOTACT_GOTO_AREA:
    case BOTACT_GOTO_POS:
    case BOTACT_GUARD:
    case BOTACT_CROUCH:    return &BA_GREEN;
    case BOTACT_CHASE:
    case BOTACT_BOX:
    case BOTACT_INFECT:
    case BOTACT_WATCH:     return &BA_YELLOW;
    case BOTACT_ESCAPE:    return &BA_PINK;
    default:               return &BA_GRAY;
  }
}

static void botall_hide_labels(void) {
  int i;
  for (i = 0; i < BOTALL_MAX; i++)
    if (g_baTxtGo[i] && uobj_live(g_baTxtGo[i]))
      UCF_SET_ACTIVE(g_baTxtGo[i], 0, 0);
}

static int botall_label_ensure(int i) {
  P t, tr, go;
  if (i < 0 || i >= BOTALL_MAX) return 0;
  if (g_baTxt[i] && uobj_live(g_baTxt[i]) &&
      g_baTxtTr[i] && uobj_live(g_baTxtTr[i]) &&
      g_baTxtGo[i] && uobj_live(g_baTxtGo[i]))
    return 1;
  g_baTxt[i] = g_baTxtGo[i] = g_baTxtTr[i] = 0;
  if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) {
    overlay_refresh();
    if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) return 0;
  }
  /* 2026-12-04：字体/Text 类型在换图那一瞬可能是空的，mk_text_ui 里会崩（已加防护），
   * 这里也先挡一道，别每帧都白试。 */
  if (!g_textType || !g_guiFont || !uobj_live(g_guiFont)) return 0;
  /* 框按两行留高：第二行只在顶墙/没路时才有字，正常时上面那行居中 */
  t = mk_text_ui(g_hudCanvasTr, "UCF_BotTag", 0.0f, 0.0f, 0.5f, 0.0f,
                 0.0f, 0.0f, 160.0f, 46.0f, 18);
  if (!t) return 0;
  ((set_int1_t)RVA(R_TEXT_ALIGN))(t, 4, 0);       /* MiddleCenter */
  root_put(t);
  tr = comp_tr(t);
  go = ((get_go_t)RVA(R_GETGO))(t, 0);
  if (!tr || !go) return 0;
  /* 2026-12-10：和守卫区编号同一类问题，GameObject/Transform 也要钉住，
   * 否则退房后地址被复用，set_v2/SetActive 会崩。 */
  root_put(tr);
  root_put(go);
  g_baTxt[i] = t;
  g_baTxtTr[i] = tr;
  g_baTxtGo[i] = go;
  g_baTxtLast[i][0] = 0;
  g_baTxtCol[i] = 0;
  if (!g_baDbg) {
    g_baDbg = 1;
    elog("botall: label created t=%p tr=%p go=%p canvas=%p font=%p cjk=%d",
         (void*)t, (void*)tr, (void*)go, (void*)g_hudCanvasTr, (void*)g_guiFont, g_cjk);
  }
  return 1;
}

/* 字和颜色都没变就别再 SetText（每改一次都要新建一个 string，喂 GC） */
static void botall_label_set(int i, const BOTALL* e) {
  char s[48];
  const COL* c;
  if (!botall_label_ensure(i)) return;
  botall_label_text(e, s, sizeof s);
  c = botall_color(e);
  if (g_baTxtCol[i] == c && !strcmp(g_baTxtLast[i], s)) return;
  ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_baTxt[i], x_string_new(s), 0);
  ((set_col_t)RVA(R_GRAPHIC_COL))(g_baTxt[i], *c, 0);
  snprintf(g_baTxtLast[i], sizeof g_baTxtLast[i], "%s", s);
  g_baTxtCol[i] = c;
}

/* 30 Hz 把标签贴到人机头顶（WM_TIMER 调用；屏幕坐标 = 世界点投影） */
void botall_label_tick(void) {
  static DWORD last;
  DWORD now;
  P cam;
  int i;
  if (!g_visBotAll || !g_visOn || !g_baN) { botall_hide_labels(); return; }
  /* 2026-12-04 闪退：换图后 HUD 画布/字体还是上一张图的，等场景稳定几拍再建标签。 */
  if (g_sceneAge < 12) { botall_hide_labels(); return; }
  now = GetTickCount();
  if (now - last < 30) return;
  last = now;
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam || !uobj_live(cam)) {
    botall_hide_labels();      /* 取不到相机：先藏起来，别把标签堆在屏幕左下角 */
    return;
  }
  for (i = 0; i < g_baN; i++) {
    V3 hp, sp, pos;
    V2 ap;
    if (!g_ba[i].b || !uobj_live(g_ba[i].b) || !comp_pos(g_ba[i].b, &pos)) continue;
    if (!botall_label_ensure(i)) continue;
    hp = pos;
    hp.y += 2.15f;
    sp.x = sp.y = sp.z = 0.0f;
    ((w2s_inj_t)RVA(R_W2S_INJ))(cam, &hp, 2, &sp, 0);   /* eye = MonoOrStereoscopicEye.Mono */
    if (!g_baDbg2) {
      g_baDbg2 = 1;
      elog("botall: first project world=(%.1f,%.1f,%.1f) screen=(%.1f,%.1f,%.1f) cam=%p "
           "txt=%p tr=%p go=%p act=%d trouble=%d",
           pos.x, pos.y, pos.z, sp.x, sp.y, sp.z, (void*)cam,
           (void*)g_baTxt[i], (void*)g_baTxtTr[i], (void*)g_baTxtGo[i],
           g_ba[i].act, g_ba[i].trouble);
    }
    if (sp.z < 0.0f || !uobj_live(g_baTxtGo[i])) {
      UCF_SET_ACTIVE(g_baTxtGo[i], 0, 0);
      continue;
    }
    ap.x = sp.x;
    ap.y = sp.y + 10.0f;      /* 框高 46、轴心在底边：字心落在头顶上方约 33 px */
    ((set_v2_t)RVA(R_RT_APOS))(g_baTxtTr[i], ap, 0);
    UCF_SET_ACTIVE(g_baTxtGo[i], 1, 0);
  }
  for (i = g_baN; i < BOTALL_MAX; i++)
    if (g_baTxtGo[i] && uobj_live(g_baTxtGo[i]))
      UCF_SET_ACTIVE(g_baTxtGo[i], 0, 0);
}

/* 2 Hz 采样一次：先认行为，再判「该走却没走」。
 *   没路：needMove 且有目的地，但 A* 连续两次没给出路径（约 1 s）。
 *         游戏本来就每 0.25~0.5 s 重算一次路径，中途会短暂为空，所以要连判两次。
 *   顶墙：needMove 且路径非空，但离锚点 0.3 m 以内连续 4 次（约 2 s）。
 *         用「离锚点的累计位移」而不是逐帧速度：蹲走很慢，逐帧判会误报。
 * 没路优先于顶墙：A* 没路时人本来就不动，先让人看到根因。 */
void botall_tick(void) {
  BOTALL nw[BOTALL_MAX];
  P bt, arr;
  int n, i, tn = 0;
  DWORD now = GetTickCount();

  if (!g_visBotAll || !g_visOn) {
    if (g_baN || g_baHi) {
      botall_hide_labels();
      g_baN = 0;
      if (g_baHi) { navfix_hires_release(); g_baHi = 0; }
    }
    return;
  }

  bt = bot_type_get();
  arr = bt ? ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0) : 0;
  if (arr) {
    n = *(int*)((char*)arr + 0x0C);
    if (n < 0) n = 0;
    if (n > BOTALL_MAX) n = BOTALL_MAX;
    for (i = 0; i < n; i++) {
      P b = *(P*)((char*)arr + 0x10 + i * 4);
      BOTALL* old = 0;
      BOTALL* e = &nw[tn];
      V3 pos;
      int j;
      if (!b || !uobj_live(b) || !comp_pos(b, &pos)) continue;
      for (j = 0; j < g_baN; j++) if (g_ba[j].b == b) { old = &g_ba[j]; break; }

      botall_state(b, &pos, e);
      e->b = b;
      e->logAt = old ? old->logAt : 0;

      /* 不动 / 没路 两本账，needMove 归零就一起清零 */
      e->still = 0;
      e->noPath = 0;
      e->anchor = pos;
      if (e->needMove) {
        if (old && old->needMove && botall_dist(pos, old->anchor) <= 0.30f) {
          e->still = old->still + 1;
          e->anchor = old->anchor;
        } else {
          e->still = 1;
        }
        if (!e->hasPath) e->noPath = (old ? old->noPath : 0) + 1;
      }

      if (e->needMove) {
        if (e->noPath >= 2)               e->trouble = BOTBAD_NOPATH;
        else if (e->hasPath && e->still >= 4) e->trouble = BOTBAD_WALL;
      }

      /* 状态切换时补一行日志，离线也能查「哪只、在哪、想去哪」；同 10 s 只记一次 */
      if (e->trouble != BOTBAD_NONE && e->trouble != (old ? old->trouble : BOTBAD_NONE) &&
          (e->logAt == 0 || now - e->logAt > 10000)) {
        e->logAt = now;
        elog("botall: bot=%p %s act=%s pos=(%.1f,%.1f,%.1f) goal=(%.1f,%.1f,%.1f) "
             "d=%.1fm path=%d still=%d node/edge=%d/%d",
             (void*)b, e->trouble == BOTBAD_WALL ? "顶墙" : "没路", botact_zh(e->act),
             pos.x, pos.y, pos.z, e->goal.x, e->goal.y, e->goal.z,
             botall_dist(pos, e->goal), e->hasPath, e->still, g_nN, g_veN);
      }
      tn++;
    }
  }
  if (tn) memcpy(g_ba, nw, sizeof(BOTALL) * (size_t)tn);
  g_baN = tn;
  if (g_baN > 0 && !g_baHi) { navfix_hires_acquire(); g_baHi = 1; }
  else if (g_baN == 0 && g_baHi) { navfix_hires_release(); g_baHi = 0; }

  /* 第一次看到人机之后的第 5 次采样（约 2.5 s）打一份原始字段，方便核对 */
  if (!g_baDbg3 && g_baN > 0 && ++g_baSnap == 5) {
    for (i = 0; i < g_baN && i < 5; i++) botall_probe_log(g_ba[i].b, &g_ba[i]);
    g_baDbg3 = 1;
  }

  for (i = 0; i < g_baN; i++) botall_label_set(i, &g_ba[i]);
  for (i = g_baN; i < BOTALL_MAX; i++)
    if (g_baTxtGo[i] && uobj_live(g_baTxtGo[i]))
      UCF_SET_ACTIVE(g_baTxtGo[i], 0, 0);
  botall_label_tick();   /* 4 Hz 也贴一次，别等高精度定时器 */
}

static void botall_reset(void) {
  int i;
  g_baN = 0;
  g_baDbg3 = 0;
  g_baSnap = 0;
  if (g_baHi) { navfix_hires_release(); g_baHi = 0; }
  for (i = 0; i < BOTALL_MAX; i++) {
    root_drop(g_baTxt[i]);
    root_drop(g_baTxtGo[i]);
    root_drop(g_baTxtTr[i]);
  }
  memset(g_baTxt, 0, sizeof g_baTxt);
  memset(g_baTxtGo, 0, sizeof g_baTxtGo);
  memset(g_baTxtTr, 0, sizeof g_baTxtTr);
  memset(g_baTxtLast, 0, sizeof g_baTxtLast);
  memset(g_baTxtCol, 0, sizeof g_baTxtCol);
}

/* ---- 守卫区头顶编号 --------------------------------------------------------
 * 2026-12-03 用户要求：守卫区上方显示 A/B/C，后面跟区内守卫点个数。
 * 编号和菜单「归属区」共用 area_letter()（按 aid 升序 = 新建顺序，删区后顺延）。
 * 每张图最多 AREALBL_MAX 个标签；标签挂在 HUD 覆盖层 Canvas 上（和 F2 菜单同一张），
 * 30 ms 把区中心上方 2 m 的世界点投影成屏幕坐标，所以转镜头时会跟着走。
 * 只读我们自己的 g_mk，不碰游戏组件表；跟随可视化总开关和 vis_nano。 */
#define AREALBL_MAX 24
typedef struct {
  P   txt, go, tr;
  int cls;           /* -1 未设 / 0 空区（金色）/ 1 有守卫点（绿色） */
  char text[24];     /* 上一次写进去的字，变了才 SetText（避免每帧喂 GC） */
} AREALBL;
static AREALBL g_al[AREALBL_MAX];
static int g_alHi;   /* 是否已占用 10 ms 高精度定时器 */
static int g_alDbg;  /* 首次投影只打一行日志，别刷屏 */

static const COL AL_GOLD  = { 1.00f, 0.86f, 0.30f, 1.0f };
static const COL AL_GREEN = { 0.55f, 1.00f, 0.45f, 1.0f };

static int arealbl_ensure(int i) {
  P t, tr, go;
  if (i < 0 || i >= AREALBL_MAX) return 0;
  if (g_al[i].txt && uobj_live(g_al[i].txt) &&
      g_al[i].tr && uobj_live(g_al[i].tr) &&
      g_al[i].go && uobj_live(g_al[i].go)) return 1;
  g_al[i].txt = g_al[i].go = g_al[i].tr = 0;
  g_al[i].text[0] = 0;
  g_al[i].cls = -1;
  if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) {
    overlay_refresh();
    if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) return 0;
  }
  /* 和 UCF_BotTag 用同一套锚点/轴心（左下锚点、底边轴心）：那条路径在游戏里验证过，
   * 屏幕坐标 = anchoredPosition，别自己再换一套。 */
  t = mk_text_ui(g_hudCanvasTr, "UCF_AreaTag", 0.0f, 0.0f, 0.5f, 0.0f,
                 0.0f, 0.0f, 220.0f, 30.0f, 18);
  if (!t) return 0;
  ((set_int1_t)RVA(R_TEXT_ALIGN))(t, 4, 0);       /* MiddleCenter */
  root_put(t);
  tr = comp_tr(t);
  go = ((get_go_t)RVA(R_GETGO))(t, 0);
  if (!tr || !go) return 0;
  /* 2026-12-10 退房闪退：标签的 GameObject / Transform 也要钉住。
   * 只钉 Text 时，退房销毁标签后这两个裸指针会被 GC 回收并被别的对象复用，
   * uobj_live 误判“还活着”，arealbl_hide_from 对旧地址调 SetActive 就崩。
   * 钉住后地址不会被复用；原生对象真被销毁时 m_CachedPtr=0，验活会跳过。 */
  root_put(go);
  root_put(tr);
  g_al[i].txt = t;
  g_al[i].tr = tr;
  g_al[i].go = go;
  return 1;
}

static void arealbl_set(int i, const char* s, int cls) {
  const COL* c;
  if (!arealbl_ensure(i)) return;
  if (strcmp(g_al[i].text, s) != 0) {
    snprintf(g_al[i].text, sizeof g_al[i].text, "%s", s);
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_al[i].txt, x_string_new(g_al[i].text), 0);
  }
  if (g_al[i].cls != cls) {
    c = cls ? &AL_GREEN : &AL_GOLD;
    ((set_col_t)RVA(R_GRAPHIC_COL))(g_al[i].txt, *c, 0);
    g_al[i].cls = cls;
  }
}

static void arealbl_hide_from(int first) {
  int i;
  for (i = first; i < AREALBL_MAX; i++)
    /* 先看钉住的 Text：Text 死了，GameObject 一定也死了。
     * 只信 go 的话，go 的托管壳被回收复用后会误判成活对象。 */
    if (g_al[i].txt && uobj_live(g_al[i].txt) &&
        g_al[i].go && uobj_live(g_al[i].go))
      UCF_SET_ACTIVE(g_al[i].go, 0, 0);
}

void area_label_reset(void) {
  int i;
  arealbl_hide_from(0);
  for (i = 0; i < AREALBL_MAX; i++) {
    root_drop(g_al[i].txt);
    root_drop(g_al[i].go);
    root_drop(g_al[i].tr);
  }
  memset(g_al, 0, sizeof g_al);
  g_alDbg = 0;
  if (g_alHi) { navfix_hires_release(); g_alHi = 0; }
}

/* 30 Hz 贴标签；4 Hz 心跳也会调一次，高精度定时器没起来时最多慢半拍。 */
void area_label_tick(void) {
  static DWORD last;
  DWORD now;
  P cam;
  int aid, slot = 0, show;

  show = g_visOn && g_visNano && g_visAreaLabel && g_inited && g_n > 0;
  if (!show) {
    arealbl_hide_from(0);
    if (g_alHi) { navfix_hires_release(); g_alHi = 0; }
    return;
  }
  /* 2026-12-04 闪退：换图后 g_inited / g_n 立刻就有值，但 HUD 画布、字体、Text 类型
   * 还是上一张图的，这时建标签就是空指针写（ucf_mod+0xCFF0，mk_text_ui）。
   * 等场景稳定几拍再做。 */
  if (g_sceneAge < 12) { arealbl_hide_from(0); return; }
  now = GetTickCount();
  if (now - last < 30) return;
  last = now;
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam || !uobj_live(cam)) { arealbl_hide_from(0); return; }
  if (g_alDbg == 0) {
    int na = 0, k;
    for (k = 0; k < MAX_AID; k++)
      if (area_aid_live(k) && area_marker_of_aid(k) >= 0) na++;
    g_alDbg = 1;
    elog("arealabel: first tick vis=%d nano=%d alabel=%d inited=%d n=%d areas=%d canvas=%p font=%p",
         g_visOn, g_visNano, g_visAreaLabel, g_inited, g_n, na,
         (void*)g_hudCanvasTr, (void*)g_guiFont);
  }

  for (aid = 0; aid < MAX_AID && slot < AREALBL_MAX; aid++) {
    int ai, np;
    char L[8], s[24];
    V3 hp, sp;
    V2 ap;
    if (!area_aid_live(aid)) continue;
    ai = area_marker_of_aid(aid);
    if (ai < 0) continue;
    if (!area_letter(ai, L, sizeof L)) {
      if (g_alDbg <= 1) {
        g_alDbg = 5;
        elog("arealabel: letter failed aid=%d ai=%d type=%d live=%d n=%d", 
             aid, ai, g_mk[ai].type, area_aid_live(aid), g_n);
      }
      continue;
    }
    np = area_guard_count(ai);
    snprintf(s, sizeof s, "%s · %d点", L, np);
    arealbl_set(slot, s, np > 0 ? 1 : 0);
    if (!g_al[slot].go) {
      if (g_alDbg <= 1) {
        g_alDbg = 3;
        elog("arealabel: ensure failed aid=%d ai=%d letter=%s canvas=%p font=%p texttype=%p",
             aid, ai, L, (void*)g_hudCanvasTr, (void*)g_guiFont, (void*)g_textType);
      }
      continue;
    }
    hp = g_mk[ai].p;
    hp.y += 2.0f;
    sp.x = sp.y = sp.z = 0.0f;
    /* eye 必须是 MonoOrStereoscopicEye.Mono = 2（见 ucf.h 的 W2S 注释）。
     * 以前抄了旧 botall 代码里的 0（LeftEye），在单目相机上拿不到有效屏幕点，
     * 标签建出来了却一直走 sp.z <= 0.1 的隐藏分支 —— 用户看到的就是「空的」。 */
    ((w2s_inj_t)RVA(R_W2S_INJ))(cam, &hp, 2, &sp, 0);
    if (g_alDbg <= 1) {
      g_alDbg = 2;
      elog("arealabel: first project aid=%d world=(%.1f,%.1f,%.1f) screen=(%.1f,%.1f,%.1f) "
           "txt=%p go=%p canvas=%p vis=%d/%d/%d",
           aid, hp.x, hp.y, hp.z, sp.x, sp.y, sp.z,
           (void*)g_al[slot].txt, (void*)g_al[slot].go, (void*)g_hudCanvasTr,
           g_visOn, g_visNano, g_visAreaLabel);
    }
    if (sp.z < 0.0f) {
      UCF_SET_ACTIVE(g_al[slot].go, 0, 0);
    } else {
      ap.x = sp.x;
      ap.y = sp.y + 10.0f;
      ((set_v2_t)RVA(R_RT_APOS))(g_al[slot].tr, ap, 0);
      UCF_SET_ACTIVE(g_al[slot].go, 1, 0);
    }
    slot++;
  }
  arealbl_hide_from(slot);
  if (slot > 0 && !g_alHi) { navfix_hires_acquire(); g_alHi = 1; }
  else if (slot == 0 && g_alHi) { navfix_hires_release(); g_alHi = 0; }
}

/* --- build / show ------------------------------------------------------- */
static void vis_draw(void) {
  int i, g;
  /* create every layer material before the big vertex/index arrays exist, so a
   * GC during those allocations cannot invalidate a material we still need */
  for (i = 1; i <= 16; i++) if (!g_matSlot[i]) mat_for(i);
  if (g_visNodes) {
    for (g = 0; g < 4; g++) {
      int c = 0, slot;
      const char* name = (g == 3) ? "vis_nodes_link" : (g == 0 ? "vis_nodes" : (g == 1 ? "vis_nodes_tag" : "vis_nodes_blk"));
      slot = (g == 3) ? 16 : (g == 0 ? 5 : (g == 1 ? 7 : 1));
      bs_reset();
      for (i = 0; i < g_vnN; i++) {
        V3 h;
        int grp;
        if (!g_vn[i].walk) grp = 2;
        else if (g_vn[i].tag) grp = 1;
        else grp = g_vnLink[i] ? 3 : 0;   /* 3 = 已接面网的路线 */
        if (!g_vn[i].walk && g_nedBlank && g_packName[0]) continue;  /* 空白底图：原生点不画，屏幕才是真空白 */
        if (grp != g) continue;
        /* 一批最多放得下 833 个方块（20000 顶点上限）；满了先落一块网格再继续，
         * 不能把后面的点（walk 新点正好排在数组末尾）静默丢掉。 */
        if (!bs_room_for(24, 72)) {
          if (c) vis_flush_mesh(name, slot, c);
          bs_reset();
          c = 0;
        }
        h.x = 0.14f; h.y = 0.14f; h.z = 0.14f;
        bs_solid(g_vn[i].p, h);
        c++;
      }
      if (c) vis_flush_mesh(name, slot, c);
    }
    {
      int c1 = 0, c2 = 0;
      /* 线：一条占 8 顶点 / 24 索引，一批最多 2500 条。满了就落一块，
       * 接着画下一批；g_veN=4906 的图以前只画出前 2500 条。 */
      bs_reset();
      for (i = 0; i < g_veN; i++) {
        if (!(g_vnLink[g_ve[i].a] && g_vnLink[g_ve[i].b])) continue;
        if (!bs_room_for(8, 24)) {
          if (c1) vis_flush_mesh("vis_edges_link", 16, c1);
          bs_reset();
          c1 = 0;
        }
        bs_line(g_vn[g_ve[i].a].p, g_vn[g_ve[i].b].p, 0.05f);
        c1++;
      }
      if (c1) vis_flush_mesh("vis_edges_link", 16, c1);
      bs_reset();
      for (i = 0; i < g_veN; i++) {
        if (g_vnLink[g_ve[i].a] && g_vnLink[g_ve[i].b]) continue;
        if (!bs_room_for(8, 24)) {
          if (c2) vis_flush_mesh("vis_edges", 10, c2);
          bs_reset();
          c2 = 0;
        }
        bs_line(g_vn[g_ve[i].a].p, g_vn[g_ve[i].b].p, 0.05f);
        c2++;
      }
      if (c2) vis_flush_mesh("vis_edges", 10, c2);
    }
    /* 单向边箭头（橙，slot 7）：常显，不再只在 F2 菜单打开时显示。
     * 双向边另画一层青色（slot 6），用一对反向箭头表示。
     * 一个箭头 = 两条线 = 最多 16 顶点 / 48 索引；双向的一对 = 32 顶点 / 96 索引。
     * 同样分块，不然 4906 条边只有前 1250(单向)/625(双向) 条有箭头。 */
    g_edgeArrowGo = 0;
    {
      int c = 0, before = g_visObjN;
      bs_reset();
      for (i = 0; i < g_veN; i++) {
        V3 a, b;
        if (!g_ve[i].dir) continue;
        a = g_vn[g_ve[i].a].p;
        b = g_vn[g_ve[i].b].p;
        if (g_ve[i].dir == 2) { V3 t = a; a = b; b = t; }   /* dir=2：真正方向是 b->a */
        if (!bs_room_for(16, 48)) {
          vis_flush_arrow("vis_edge_dir", 7, c, &g_edgeArrowGo, &before);
          bs_reset();
          c = 0;
        }
        edge_arrow(a, b);
        c++;
      }
      vis_flush_arrow("vis_edge_dir", 7, c, &g_edgeArrowGo, &before);
    }
    g_edgeBiArrowGo = 0;
    {
      int c = 0, before = g_visObjN;
      bs_reset();
      for (i = 0; i < g_veN; i++) {
        V3 a, b;
        if (g_ve[i].dir) continue;                 /* 只画双向边 */
        a = g_vn[g_ve[i].a].p;
        b = g_vn[g_ve[i].b].p;
        if (!bs_room_for(32, 96)) {
          vis_flush_arrow("vis_edge_bi", 6, c, &g_edgeBiArrowGo, &before);
          bs_reset();
          c = 0;
        }
        edge_arrow(a, b);
        edge_arrow(b, a);                          /* 两个相反箭头 = 双向 */
        c++;
      }
      vis_flush_arrow("vis_edge_bi", 6, c, &g_edgeBiArrowGo, &before);
    }
    g_edgeArrowOn = -1;
    g_edgeBiArrowOn = -1;
  }
  if (g_visNmlink) {
    int nc;
    nav_nodelink_vis_refresh();       /* 原生 + 插件补的 NodeLink 都在这里扫 */
    nc = nav_nodelink_vis_count();
    if (nc > 0) {
      bs_reset();
      for (i = 0; i < nc; i++) {
        V3 a, b;
        if (nav_nodelink_vis_get(i, &a, &b)) bs_line(a, b, 0.07f);
      }
      vis_flush_mesh("vis_nmlink", 8, nc);
    }
  }
  if (g_visJump) {
    if (g_jN) {
      bs_reset();
      for (i = 0; i < g_jN; i++) {
        bs_line(g_jA[i], g_jB[i], 0.10f);
        edge_arrow(g_jA[i], g_jB[i]);   /* 线中间一个「>」= 这条跳链的起跳方向 */
      }
      vis_flush_mesh("vis_jump", 4, g_jN);
      /* 2026-12-06 用户要求：跳跃点的起点、终点都要有显示，而且要分得清。
       *   起点 = 实心大块 + 一根竖杆（像旗杆，站着就能认出来）；
       *   落点 = 空心线框（从四周都看得见，和实心块一眼区分）。
       * 以前两端都是同尺寸实心块，落点常被当成普通路点。 */
      bs_reset();
      for (i = 0; i < g_jN; i++) {
        V3 h, post, top;
        h.x = 0.24f; h.y = 0.24f; h.z = 0.24f;
        bs_solid(g_jA[i], h);
        post.x = 0.05f; post.y = 0.28f; post.z = 0.05f;
        top = g_jA[i];
        top.y += 0.72f;
        bs_solid(top, post);
        h.x = 0.34f; h.y = 0.34f; h.z = 0.34f;
        bs_wbox(g_jB[i], h, 0.05f);
      }
      vis_flush_mesh("vis_jump_pt", 4, g_jN * 3);
    }
    /* 包里写了 jump add、但现场还没建成组件（端点在路点外 / 太短被体检挡下）：
     * 两头画灰色空心框，让人看见「数据里有、游戏里还没这条跳链」，悬停也能看原因。
     * 这一段不受 g_jN 限制：一条都没建成时更要画出来。 */
    {
      int c = 0;
      bs_reset();
      for (i = 0; i < g_nedN; i++) {
        NAVED* e = &g_ned[i];
        V3 h;
        int k, live = 0;
        if (e->kind != JADD) continue;
        for (k = 0; k < g_jN; k++)
          if (wpi_d3(&e->a, &g_jA[k]) <= 0.30f && wpi_d3(&e->b, &g_jB[k]) <= 0.30f) { live = 1; break; }
        if (live) continue;
        h.x = 0.30f; h.y = 0.30f; h.z = 0.30f;
        bs_wbox(e->a, h, 0.04f);
        bs_wbox(e->b, h, 0.04f);
        c += 2;
      }
      if (c) vis_flush_mesh("vis_jump_pending", 13, c);
    }
  }
  if (g_visBot) {
    if (g_botRouteView) botroute_draw();
    else botinfo_draw();
  }
  if (g_visTag && g_tpN) {
    bs_reset();
    for (i = 0; i < g_tpN; i++) {
      V3 h;
      h.x = 0.45f; h.y = 0.45f; h.z = 0.45f;
      bs_wbox(g_tp[i], h, 0.06f);
    }
    vis_flush_mesh("vis_tags", 7, g_tpN);
  }
  if (g_visCrouch) {
    draw_vf_aux(K_CROUCH, 0, 1,  0.18f, 0.24f, 0.18f);   /* 潜伏者 BL：红 */
    draw_vf_aux(K_CROUCH, 1, 11, 0.18f, 0.24f, 0.18f);   /* 保卫者 GR：蓝 */
    draw_vf_aux(K_CROUCH, 2, 14, 0.18f, 0.24f, 0.18f);   /* 中立 Neutral：黄（仍在 SpareList_BL） */
  }
  if (g_visNano) {
    /* 绿框画 read_nano 枚举到的区（FindObjectsOfType，含已满、已退出
     * SpareAreaList 的区）。新建但还没挂守卫点的区枚举不到，由 pend_area_tick()
     * 单独用金色线框画 —— 它不受 VIS_SCENE_WAIT 的推迟影响。 */
    draw_vf(K_NAREA, 2, 1, 2.4f, 1.7f, 2.4f);
    draw_vf(K_NPOS, 6, 0, 0.16f, 0.26f, 0.16f);
    if (g_nN) {
      bs_reset();
      for (i = 0; i < g_nN; i++) bs_line(g_nA[i], g_nB[i], 0.06f);
      vis_flush_mesh("vis_nb", 7, g_nN);
    }
  }
  /* 粉色入口连线独立开关：先关守卫区/守卫点也能只留线看 */
  if (g_visELine && g_eN) {
    bs_reset();
    for (i = 0; i < g_eN; i++) bs_line(g_eA[i], g_eB[i], 0.05f);
    vis_flush_mesh("vis_entr", 9, g_eN);
  }
  if (g_visEscape && g_escN) {
    bs_reset();
    for (i = 0; i < g_escN; i++) {
      V3 h;
      h.x = 0.16f; h.y = 0.16f; h.z = 0.16f;
      bs_solid(g_escP[i], h);
    }
    vis_flush_mesh("vis_esc_pt", 3, g_escN);
  }
  if (g_visBorn || g_visSupply || g_visBox) {
    int k;
    for (k = 0; k < 6; k++) {
      int c = 0, slot = 13;
      if (k <= 2) { if (!g_visBorn) continue; }
      else if (k == 3) { if (!g_visSupply) continue; }
      else { if (!g_visBox) continue; }
      if (k == 0) slot = 11;
      else if (k == 1) slot = 12;
      else if (k == 2) slot = 13;
      else if (k == 3) slot = 14;
      else if (k == 4) slot = 9;
      else if (k == 5) slot = 6;
      bs_reset();
      for (i = 0; i < g_vfN; i++) {
        V3 h;
        if (g_vf[i].kind != K_SPAWN || g_vf[i].aux != k) continue;
        h.x = 0.30f; h.y = 0.90f; h.z = 0.30f;
        bs_solid(g_vf[i].p, h);
        c++;
      }
      if (c) vis_flush_mesh("vis_spawn", slot, c);
    }
  }
}

/* ==================== 路点 / 跳跃点悬停信息（Ctrl+V） ====================
 * 2026-12-06 用户要求：
 *   1) 跳跃点的起点、落点都要在画面里显示（vis_draw 里已经分开画）；
 *   2) Ctrl+V 开着时，准星（鼠标）移到点位上就直接显示指标，不用先打开 F2 菜单；
 *   3) 指标全中文：方向 / 速度限制 / 精度 / 跳距 / 高差 / 跳法 / 跳蹲；
 *      普通路点显示这个点有没有设下蹲，跳跃点显示有没有设跳蹲。
 * 数据来源：包里的 jump add（needSpeed / accuracy / direction / 蹲三列）优先，
 * 现场 Bot_JumpLink 兜底（原生跳链没有蹲列，显示「未知」）。
 * 拾取按准星射线到点的垂直距离，和 F2 菜单选点用同一套容差（0.5 m + 2%，上限 3 m）；
 * 跳跃端点分数乘 0.9：同一处既有节点又有跳链时，显示跳链的信息（更全）。
 * 频率：拾取 + 换字 10 Hz，贴位置 30 Hz（10 ms 定时器，函数自己节流）。
 * ======================================================================= */
#define WPI_MAXTXT 960

static P    g_wpTxt, g_wpGo, g_wpTr;
static char g_wpLast[WPI_MAXTXT];
static int  g_wpShown;           /* 浮字现在是不是显示着 */
static int  g_wpHi;              /* 是否占着 10 ms 高精度定时器 */
static DWORD g_wpPickAt;
static int  g_wpHit;             /* 0 = 准星没压在点上 */
static V3   g_wpPos;             /* 命中的世界坐标 */
static int  g_wpIdx;             /* 点图下标（-1 = 不是点图节点） */
static int  g_wpEdit;            /* jump add 下标（-1 = 不是包里的跳链） */
static int  g_wpLive;            /* 现场跳链下标（-1 = 不是现场组件） */
static int  g_wpEnd;             /* 1 = 命中的是跳链落点 */
static const COL COL_WPI_NODE = { 0.86f, 0.93f, 1.00f, 1.0f };  /* 普通点：淡蓝 */
static const COL COL_WPI_JUMP = { 1.00f, 0.90f, 0.36f, 1.0f };  /* 跳跃点：亮黄 */

static float wpi_d3(const V3* a, const V3* b) {
  float dx = a->x - b->x, dy = a->y - b->y, dz = a->z - b->z;
  return sqrtf(dx * dx + dy * dy + dz * dz);
}

/* 准星射线到点的「分数」：0 = 正中，1 = 刚好在容差边上，<0 = 不在容差里。
 * 用比例而不是绝对距离，远处的小方块才和近处一样好瞄。 */
static float wpi_ray_score(const V3* o, const V3* d, const V3* p) {
  float vx = p->x - o->x, vy = p->y - o->y, vz = p->z - o->z;
  float t = vx * d->x + vy * d->y + vz * d->z;
  float px, py, pz, perp, tol;
  if (t < 0.30f || t > 90.0f) return -1.0f;
  px = vx - d->x * t; py = vy - d->y * t; pz = vz - d->z * t;
  perp = sqrtf(px * px + py * py + pz * pz);
  tol = 0.50f + 0.02f * t;
  if (tol > 3.0f) tol = 3.0f;
  if (perp > tol) return -1.0f;
  return perp / tol;
}

/* 现场有没有这条跳链组件（按两端坐标 0.30 m 匹配，OnLatePostScan 吸附前也是原坐标） */
static int wpi_jump_built(const V3* a, const V3* b) {
  int i;
  for (i = 0; i < g_jN; i++)
    if (wpi_d3(a, &g_jA[i]) <= 0.30f && wpi_d3(b, &g_jB[i]) <= 0.30f) return 1;
  return 0;
}

/* 这个坐标上的路点有没有设下蹲（node add 第 5 列 = 1） */
static int wpi_crouch_at(const V3* p) {
  int i;
  for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    if (e->kind != NADD || !e->crouch) continue;
    if (wpi_d3(p, &e->a) <= 0.40f) return 1;
  }
  return 0;
}

/* 现场跳链的 direction 向量 -> 0 沿 A->B / 1 正上 / 2 前上。
 * 包里的 jump add 直接有 jdir 列，这里只给原生跳链用。 */
static int wpi_dir_kind(const V3* a, const V3* b, const V3* dv) {
  float ax = b->x - a->x, ay = b->y - a->y, az = b->z - a->z;
  float al = sqrtf(ax * ax + ay * ay + az * az);
  float dl = sqrtf(dv->x * dv->x + dv->y * dv->y + dv->z * dv->z);
  float h, dot = 0.0f;
  if (al < 1e-4f || dl < 1e-4f) return 0;
  dot = (ax * dv->x + ay * dv->y + az * dv->z) / (al * dl);
  if (dot > 0.999f) return 0;
  h = sqrtf(dv->x * dv->x + dv->z * dv->z);
  if (h < 0.05f) return 1;
  return 2;
}

/* 一条跳链 + 命中端的完整展示数据 */
typedef struct {
  int   isJump, isEnd, built, fromEdit;
  V3    a, b;
  float ns, acc;
  int   dir;
  int   haveCt;
  float ct0, ct1;
  int   ctb;
  int   idx;
  int   crouch;
  int   conns;
  int   linked;
} WPI;

static void wpi_fill(WPI* w) {
  P g = navfix_point_graph();
  int idx = g_wpIdx;
  memset(w, 0, sizeof *w);
  w->idx = -1;
  w->a = g_wpPos;
  w->b = g_wpPos;
  w->isEnd = g_wpEnd;
  if (g_wpEdit >= 0) {
    NAVED* e = &g_ned[g_wpEdit];
    w->isJump = 1;
    w->fromEdit = 1;
    w->a = e->a;
    w->b = e->b;
    w->ns = (e->jspeed >= 0.0f) ? e->jspeed : 0.0f;
    w->acc = (e->jacc >= 0.0f) ? e->jacc : 0.5f;
    w->dir = e->jdir;
    w->haveCt = (e->jctb >= 0);
    w->ct0 = e->jct0;
    w->ct1 = e->jct1;
    w->ctb = e->jctb;
    w->built = wpi_jump_built(&e->a, &e->b);
  } else if (g_wpLive >= 0) {
    w->isJump = 1;
    w->a = g_jA[g_wpLive];
    w->b = g_jB[g_wpLive];
    w->ns = g_jSpeed[g_wpLive];
    w->acc = g_jAcc[g_wpLive];
    w->dir = wpi_dir_kind(&w->a, &w->b, &g_jDirV[g_wpLive]);
    w->built = 1;
  }
  /* 跳跃端点也按坐标找一遍点图节点：下蹲标记 / 连边数 / 接面网都挂在节点上 */
  if (idx < 0 && g && w->isJump) idx = nav_find(g, &g_wpPos, 0.55f);
  w->idx = idx;
  if (idx >= 0 && g) {
    P nd = nav_node(g, idx);
    P cons = 0;
    int cn = nd ? nav_conn_get(nd, &cons) : 0;
    w->conns = (cn > 0) ? cn : 0;
    w->linked = (idx < g_vnN) ? (int)g_vnLink[idx] : 0;
  }
  w->crouch = wpi_crouch_at(&g_wpPos);
}

/* 组成浮字（全中文）。字数刻意压到 11 行以内：WPI_TXT_H / 19 ≈ 12 行。 */
static void wpi_text(char* s, int cap, const WPI* w) {
  if (!w->isJump) {
    snprintf(s, cap,
             "普通路点  #%d\n"
             "坐标  %.2f  %.2f  %.2f\n"
             "下蹲  %s\n"
             "连边  %d 条\n"
             "接面网  %s",
             w->idx, w->a.x, w->a.y, w->a.z,
             w->crouch ? "是（录制时蹲着走）" : "否",
             w->conns, w->linked ? "是" : "否");
    return;
  }
  {
    float hx = w->b.x - w->a.x, hz = w->b.z - w->a.z;
    float h = sqrtf(hx * hx + hz * hz);
    float l3 = wpi_d3(&w->a, &w->b);
    float dy = w->b.y - w->a.y;
    float yaw = YAW_NONE;
    char dir[96];
    char accTxt[48];
    char ctTxt[96];
    const char* kind;
    const char* nsTxt;
    if (w->dir == 1) {
      snprintf(dir, sizeof dir, "正上方");
    } else if (w->dir == 2) {
      snprintf(dir, sizeof dir, "前上方");
    } else {
      V3 d;
      d.x = hx; d.y = 0.0f; d.z = hz;
      yaw = yaw_of_dir(&d);
      if (yaw <= YAW_NONE + 1.0f) snprintf(dir, sizeof dir, "竖直（水平没位移）");
      else snprintf(dir, sizeof dir, "%s %.0f°（沿起终点连线）", yaw_zh(yaw), yaw);
    }
    nsTxt = (w->ns <= 0.005f) ? "不用助跑" : "要助跑";
    if (w->acc <= 0.001f) snprintf(accTxt, sizeof accTxt, "0.00（不限方向）");
    else if (w->acc >= 0.999f) snprintf(accTxt, sizeof accTxt, "1.00（必须正对落点）");
    else snprintf(accTxt, sizeof accTxt, "%.2f（不能背对落点）", w->acc);
    if (!w->haveCt) snprintf(ctTxt, sizeof ctTxt, "未知（这条跳链没有蹲信息）");
    else if (w->ctb) snprintf(ctTxt, sizeof ctTxt, "是（起跳时已经蹲着）");
    else if (w->ct0 >= 0.0f) {
      if (w->ct1 >= 0.0f) snprintf(ctTxt, sizeof ctTxt, "是（空中 %.2f~%.2f s 蹲）", w->ct0, w->ct1);
      else snprintf(ctTxt, sizeof ctTxt, "是（空中 %.2f s 起蹲，蹲到落地）", w->ct0);
    } else snprintf(ctTxt, sizeof ctTxt, "否");
    if (h < 0.5f) kind = "原地小跳";
    else if (dy > 0.5f) kind = "跳上高台";
    else if (dy < -0.5f) kind = "跳下";
    else kind = "跨缺口";
    if (!w->isEnd) {
      snprintf(s, cap,
               "跳跃点 · 起点%s\n"
               "坐标  %.2f  %.2f  %.2f\n"
               "方向  %s\n"
               "速度限制  %.2f m/s（%s）\n"
               "精度  %s\n"
               "跳距  %.2f m（水平 %.2f m）\n"
               "高差  %+.2f m\n"
               "跳法  %s\n"
               "跳蹲  %s\n"
               "下蹲  %s",
               w->built ? "" : "（未建成）",
               w->a.x, w->a.y, w->a.z, dir, w->ns, nsTxt, accTxt,
               l3, h, dy, kind, ctTxt, w->crouch ? "是" : "否");
    } else {
      snprintf(s, cap,
               "跳跃点 · 落点%s\n"
               "坐标  %.2f  %.2f  %.2f\n"
               "起点  %.2f  %.2f  %.2f\n"
               "方向  %s\n"
               "速度限制  %.2f m/s（%s）\n"
               "精度  %s\n"
               "跳距  %.2f m（水平 %.2f m）\n"
               "高差  %+.2f m\n"
               "跳法  %s\n"
               "跳蹲  %s\n"
               "下蹲  %s",
               w->built ? "" : "（未建成）",
               w->b.x, w->b.y, w->b.z, w->a.x, w->a.y, w->a.z,
               dir, w->ns, nsTxt, accTxt, l3, h, dy, kind, ctTxt,
               w->crouch ? "是" : "否");
    }
  }
}

/* 准星拾取：先包里的 jump add，再现场跳链，最后点图节点。
 * 命中不了就 g_wpHit = 0（浮字藏起来）。 */
static void wpi_pick(void) {
  V3 o, d;
  float bestJ = -1.0f, bestN = -1.0f;
  int i, jEdit = -1, jLive = -1, jEnd = 0, nIdx = -1;
  V3 posJ, posN;
  P g;
  g_wpHit = 0;
  g_wpIdx = -1; g_wpEdit = -1; g_wpLive = -1; g_wpEnd = 0;
  if (!cam_xray(&o, &d)) return;
  memset(&posJ, 0, sizeof posJ);
  memset(&posN, 0, sizeof posN);
  /* 1) 包里的 jump add：参数和蹲信息最全（只认画出来的层，没画的层不抢拾取） */
  if (g_visJump) for (i = 0; i < g_nedN; i++) {
    NAVED* e = &g_ned[i];
    float sa, sb;
    if (e->kind != JADD) continue;
    sa = wpi_ray_score(&o, &d, &e->a);
    sb = wpi_ray_score(&o, &d, &e->b);
    if (sa >= 0.0f && (bestJ < 0.0f || sa * 0.9f < bestJ)) {
      bestJ = sa * 0.9f; jEdit = i; jLive = -1; jEnd = 0; posJ = e->a;
    }
    if (sb >= 0.0f && (bestJ < 0.0f || sb * 0.9f < bestJ)) {
      bestJ = sb * 0.9f; jEdit = i; jLive = -1; jEnd = 1; posJ = e->b;
    }
  }
  /* 2) 现场跳链（原生跳链 / 还没写进包里的） */
  if (g_visJump) for (i = 0; i < g_jN; i++) {
    float sa = wpi_ray_score(&o, &d, &g_jA[i]);
    float sb = wpi_ray_score(&o, &d, &g_jB[i]);
    if (sa >= 0.0f && (bestJ < 0.0f || sa * 0.9f < bestJ)) {
      bestJ = sa * 0.9f; jEdit = -1; jLive = i; jEnd = 0; posJ = g_jA[i];
    }
    if (sb >= 0.0f && (bestJ < 0.0f || sb * 0.9f < bestJ)) {
      bestJ = sb * 0.9f; jEdit = -1; jLive = i; jEnd = 1; posJ = g_jB[i];
    }
  }
  /* 3) 点图节点（只认可走点：和 F2 菜单选点同一口径） */
  g = navfix_point_graph();
  if (g && g_visNodes) {
    int n = nav_count(g);
    if (n > 6000) n = 6000;
    for (i = 0; i < n; i++) {
      P nd = nav_node(g, i);
      V3 q;
      float sc;
      if (!nd || !nav_walk(nd)) continue;
      nav_pos(nd, &q);
      sc = wpi_ray_score(&o, &d, &q);
      if (sc < 0.0f) continue;
      if (nIdx < 0 || sc < bestN) { bestN = sc; nIdx = i; posN = q; }
    }
  }
  if (bestJ >= 0.0f && (bestN < 0.0f || bestJ <= bestN)) {
    g_wpHit = 1; g_wpEdit = jEdit; g_wpLive = jLive; g_wpEnd = jEnd;
    g_wpPos = posJ; g_wpIdx = -1;
  } else if (bestN >= 0.0f) {
    g_wpHit = 1; g_wpIdx = nIdx; g_wpPos = posN;
    g_wpEnd = 0;
  }
}

static int wpi_ensure(void) {
  if (g_wpTxt && uobj_live(g_wpTxt) &&
      g_wpTr && uobj_live(g_wpTr) &&
      g_wpGo && uobj_live(g_wpGo)) return 1;
  root_drop(g_wpTxt); root_drop(g_wpGo); root_drop(g_wpTr);
  g_wpTxt = g_wpGo = g_wpTr = 0;
  if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) {
    overlay_refresh();
    if (!g_hudCanvasTr || !uobj_live(g_hudCanvasTr)) return 0;
  }
  if (!g_textType || !g_guiFont || !uobj_live(g_guiFont)) return 0;
  g_wpTxt = mk_text_ui(g_hudCanvasTr, "UCF_WpTip", 0.0f, 0.0f, 0.0f, 0.0f,
                       0.0f, 0.0f, WPI_TXT_W, WPI_TXT_H, 15);
  if (!g_wpTxt) return 0;
  root_put(g_wpTxt);
  ((set_int1_t)RVA(R_TEXT_ALIGN))(g_wpTxt, 0, 0);        /* UpperLeft */
  ((set_col_t)RVA(R_GRAPHIC_COL))(g_wpTxt, COL_WPI_NODE, 0);
  g_wpTr = comp_tr(g_wpTxt);
  g_wpGo = ((get_go_t)RVA(R_GETGO))(g_wpTxt, 0);
  if (!g_wpTr || !g_wpGo) { g_wpTxt = g_wpGo = g_wpTr = 0; return 0; }
  root_put(g_wpTr);
  root_put(g_wpGo);
  UCF_SET_ACTIVE(g_wpGo, 0, 0);
  g_wpLast[0] = 0;
  return 1;
}

static void wpi_hide(void) {
  if (!g_wpShown) return;
  if (g_wpGo && uobj_live(g_wpGo)) UCF_SET_ACTIVE(g_wpGo, 0, 0);
  g_wpShown = 0;
}

/* 浮字跟着世界点走：投影到屏幕，默认出现在点的右上；越界翻到左边 / 往下。 */
static void wpi_place(void) {
  P cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  V3 sp;
  V2 ap;
  float x, y;
  int sw, sh;
  if (!cam || !uobj_live(cam)) { wpi_hide(); return; }
  sp.x = sp.y = sp.z = 0.0f;
  ((w2s_inj_t)RVA(R_W2S_INJ))(cam, &g_wpPos, 2, &sp, 0);   /* eye = Mono */
  if (sp.z < 0.0f) { wpi_hide(); return; }                 /* 点在相机背后 */
  sw = ((screen_dim_t)RVA(R_SCREEN_W))(0);
  sh = ((screen_dim_t)RVA(R_SCREEN_H))(0);
  if (sw <= 0 || sh <= 0) { wpi_hide(); return; }
  x = sp.x + 28.0f;
  y = sp.y + 16.0f;
  if (x + WPI_TXT_W > (float)sw) x = sp.x - WPI_TXT_W - 28.0f;
  if (x < 8.0f) x = 8.0f;
  if (y + WPI_TXT_H > (float)sh) y = (float)sh - WPI_TXT_H - 8.0f;
  if (y < 8.0f) y = 8.0f;
  ap.x = x; ap.y = y;
  if (!g_wpTr || !uobj_live(g_wpTr)) { wpi_hide(); return; }
  ((set_v2_t)RVA(R_RT_APOS))(g_wpTr, ap, 0);
  if (!g_wpShown) {
    UCF_SET_ACTIVE(g_wpGo, 1, 0);
    g_wpShown = 1;
  }
}

void wpinfo_reset(void) {
  root_drop(g_wpTxt); root_drop(g_wpGo); root_drop(g_wpTr);
  g_wpTxt = g_wpGo = g_wpTr = 0;
  g_wpLast[0] = 0;
  g_wpShown = 0;
  g_wpHit = 0;
}

void wpinfo_tick(void) {
  WPI w;
  char body[WPI_MAXTXT];
  DWORD now = GetTickCount();
  if (!g_visOn || !g_inited || ucf_user_mode()) {
    wpi_hide();
    if (g_wpHi) { navfix_hires_release(); g_wpHi = 0; }
    return;
  }
  /* 换图 / 加载中：组件表还是上一张图的，等场景稳定（和可视化同一道闸） */
  if (g_sceneAge < VIS_SCENE_WAIT) { wpi_hide(); return; }
  if (!g_wpHi) { navfix_hires_acquire(); g_wpHi = 1; }
  if (now - g_wpPickAt >= 100) {        /* 10 Hz：拾取 + 换字 */
    g_wpPickAt = now;
    wpi_pick();
    if (g_wpHit) {
      wpi_fill(&w);
      wpi_text(body, sizeof body, &w);
      if (wpi_ensure()) {
        if (strcmp(g_wpLast, body) != 0) {
          strncpy(g_wpLast, body, sizeof g_wpLast - 1);
          g_wpLast[sizeof g_wpLast - 1] = 0;
          ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_wpTxt, x_string_new(g_wpLast), 0);
        }
        ((set_col_t)RVA(R_GRAPHIC_COL))(g_wpTxt, w.isJump ? COL_WPI_JUMP : COL_WPI_NODE, 0);
      }
    }
  }
  if (!g_wpHit) { wpi_hide(); return; }
  if (!wpi_ensure()) { wpi_hide(); return; }
  wpi_place();                          /* 30 Hz：跟着点走 */
}

static void pend_draw_set(int k, const V3* pos, int n, int slot, unsigned sig) {
  V3 hh;
  int i;
  if (g_pendGo[k] && !uobj_live(g_pendGo[k])) { g_pendGo[k] = 0; g_pendMf[k] = g_pendMr[k] = 0; }
  if (g_pendMesh[k] && !uobj_live(g_pendMesh[k])) g_pendMesh[k] = 0;
  if (n <= 0) {
    if (g_pendShownA[k] && g_pendGo[k] && uobj_live(g_pendGo[k]))
      UCF_SET_ACTIVE(g_pendGo[k], 0, 0);
    g_pendShownA[k] = 0;
    return;
  }
  if (!g_pendMesh[k] || sig != g_pendSig[k]) {
    if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_array_new) return;
    if (g_pendMesh[k] && uobj_live(g_pendMesh[k])) { ((destroy_t)RVA(R_DESTROY))(g_pendMesh[k], 0); }
    g_pendMesh[k] = 0;
    hh.x = 2.4f; hh.y = 1.7f; hh.z = 2.4f;      /* 和 K_NAREA 绿框同尺寸（半尺寸） */
    bs_reset();
    for (i = 0; i < n; i++) bs_wbox(pos[i], hh, 0.05f);
    g_pendMesh[k] = build_mesh();
    g_pendSig[k] = sig;
    if (g_pendMesh[k]) root_put(g_pendMesh[k]);
    elog("area: 守卫区线框 %d 个（%s）", n, k ? "已挂点、可视化还没重建：先画绿框"
                                              : "待激活：金色线框");
  }
  if (!g_pendMesh[k]) return;
  if (!g_pendGo[k]) {
    P mat = mat_for(slot);                     /* 0=金(14) 1=绿(2) */
    if (!mat_alive(mat)) return;
    g_pendGo[k] = new_go(k ? "UCF_AreaLive" : "UCF_AreaPending");
    if (!g_pendGo[k]) return;
    ((set_layer_t)RVA(R_SETLAYER))(g_pendGo[k], 0, 0);
    g_pendMf[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_pendGo[k], g_mfType, 0);
    g_pendMr[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_pendGo[k], g_mrType, 0);
    if (!g_pendMf[k] || !g_pendMr[k]) {
      ((destroy_t)RVA(R_DESTROY))(g_pendGo[k], 0);
      g_pendGo[k] = g_pendMf[k] = g_pendMr[k] = 0;
      return;
    }
    ((set_shmat_t)RVA(R_REND_SETSM))(g_pendMr[k], mat, 0);
    ((set_int1_t)RVA(R_REND_SHADOW))(g_pendMr[k], 0, 0);
    root_put(g_pendGo[k]);
  }
  if (g_pendMf[k]) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_pendMf[k], g_pendMesh[k], 0);
  UCF_SET_ACTIVE(g_pendGo[k], 1, 0);
  g_pendShownA[k] = 1;
}

void pend_area_tick(void) {
  V3 posP[PEND_MAXA], posL[PEND_MAXA];
  int i, j, np = 0, nl = 0, seen, live;
  unsigned hp = 2166136261u, hl = 2166136261u;
  if (!g_visOn || !g_visNano) {
    pend_draw_set(0, 0, 0, 14, 0);
    pend_draw_set(1, 0, 0, 2, 0);
    return;
  }
  for (i = 0; i < g_n; i++) {
    V3 q = g_mk[i].p;
    int aid = g_mk[i].aid;
    if (g_mk[i].type != MT_AREA) continue;
    seen = 0;
    for (j = 0; j < g_nanoSeenN; j++) if (g_nanoSeen[j] == g_mk[i].comp) { seen = 1; break; }
    if (seen) continue;                        /* 可视化层已经在画这个区的绿框 */
    live = (aid >= 0 && aid < MAX_AID && g_areaLive[aid]) ? 1 : 0;
    if (live) {
      if (nl < PEND_MAXA) posL[nl++] = q;
      hl = (hl ^ (unsigned)(int)(q.x * 10.0f)) * 16777619u;
      hl = (hl ^ (unsigned)(int)(q.y * 10.0f)) * 16777619u;
      hl = (hl ^ (unsigned)(int)(q.z * 10.0f)) * 16777619u;
    } else {
      if (np < PEND_MAXA) posP[np++] = q;
      hp = (hp ^ (unsigned)(int)(q.x * 10.0f)) * 16777619u;
      hp = (hp ^ (unsigned)(int)(q.y * 10.0f)) * 16777619u;
      hp = (hp ^ (unsigned)(int)(q.z * 10.0f)) * 16777619u;
    }
  }
  pend_draw_set(0, posP, np, 14, hp);
  pend_draw_set(1, posL, nl, 2, hl);
}

void vis_show(int on) {
  int i;
  for (i = 0; i < g_visObjN; i++) if (g_visObj[i]) UCF_SET_ACTIVE(g_visObj[i], (unsigned char)on, 0);
}

/* 单向/双向边箭头跟随“路点 / 连线”图层显示，不再依赖 F2 菜单。
 * 关掉图层或关掉可视化时一起隐藏；状态没变就不碰 SetActive（每 tick 都会调）。 */
void edge_dir_sync(void) {
  int want = (g_visOn && g_visNodes) ? 1 : 0;
  if (g_edgeArrowGo && uobj_live(g_edgeArrowGo) && want != g_edgeArrowOn) {
    UCF_SET_ACTIVE(g_edgeArrowGo, (unsigned char)want, 0);
    g_edgeArrowOn = want;
  }
  if (g_edgeBiArrowGo && uobj_live(g_edgeBiArrowGo) && want != g_edgeBiArrowOn) {
    UCF_SET_ACTIVE(g_edgeBiArrowGo, (unsigned char)want, 0);
    g_edgeBiArrowOn = want;
  }
}

static void vis_clear(void) {
  int i;
  for (i = 0; i < g_visObjN; i++) if (g_visObj[i]) ((destroy_t)RVA(R_DESTROY))(g_visObj[i], 0);
  g_visObjN = 0;
  g_edgeArrowGo = 0;
  g_edgeBiArrowGo = 0;
  g_edgeArrowOn = -1;
  g_edgeBiArrowOn = -1;
  g_vnN = g_veN = g_vfN = 0;
  g_linkRoutes = 0;
  g_nN = g_eN = g_jN = g_tpN = 0;
  g_escN = 0;
}

/* ---- 梯子可视化 ---------------------------------------------------------
 * 线框 + 节点 + 竖直边 + 接地点边。颜色：普通青色，选中金色。
 * 不画原生 ClimbArea；它有自己的 tag，第一版只读不碰。 */
static void draw_climb_vis(void) {
  int i;
  if (!g_visClimb || !g_climbN) return;
  for (i = 0; i < CLIMB_MAX; i++) {
    CLIMB* c = &g_climb[i];
    V3 p, right, fwd, q[8];
    float rad = 0.01745329252f;
    float s, co;
    int k;
    static const int eg[12][2] = {
      {0,1},{1,2},{2,3},{3,0},{4,5},{5,6},{6,7},{7,4},{0,4},{1,5},{2,6},{3,7}
    };
    if (!c->refGo) continue;
    s = sinf(c->yaw * rad); co = cosf(c->yaw * rad);
    right.x = co; right.y = 0.0f; right.z = s;
    fwd.x = s; fwd.y = 0.0f; fwd.z = -co;
    p = c->p;
    /* 顺序和 bs_wbox 一致：0-3 底面，4-7 顶面 */
    q[0] = p; q[0].x += right.x * (c->w * -0.5f) + fwd.x * (c->d * -0.5f);
    q[0].y += right.y * (c->w * -0.5f) + fwd.y * (c->d * -0.5f);
    q[0].z += right.z * (c->w * -0.5f) + fwd.z * (c->d * -0.5f);
    q[1] = q[0]; q[1].x += right.x * c->w; q[1].y += right.y * c->w; q[1].z += right.z * c->w;
    q[2] = q[1]; q[2].y += c->h;
    q[3] = q[0]; q[3].y += c->h;
    q[4] = q[0]; q[4].x += fwd.x * c->d; q[4].y += fwd.y * c->d; q[4].z += fwd.z * c->d;
    q[5] = q[4]; q[5].x += right.x * c->w; q[5].y += right.y * c->w; q[5].z += right.z * c->w;
    q[6] = q[5]; q[6].y += c->h;
    q[7] = q[4]; q[7].y += c->h;
    bs_reset();
    for (k = 0; k < 12; k++) bs_line(q[eg[k][0]], q[eg[k][1]], 0.04f);
    for (k = 0; k < c->nodeN; k++) {
      V3 h = { 0.12f, 0.12f, 0.12f };
      bs_wbox(c->nodePos[k], h, 0.025f);
      if (k + 1 < c->nodeN) bs_line(c->nodePos[k], c->nodePos[k + 1], 0.04f);
    }
    if (c->anchorBot >= 0) bs_line(c->p, c->anchorBotP, 0.03f);
    if (c->anchorTop >= 0) bs_line(c->nodePos[c->nodeN ? c->nodeN - 1 : 0], c->anchorTopP, 0.03f);
    vis_flush_mesh((i == g_climbSel) ? "vis_climb_sel" : "vis_climb",
                   (i == g_climbSel) ? 14 : 6, 1);
  }
}

void vis_rebuild(void) {
  if (ucf_user_mode()) return;
  vis_clear();
  g_cArea = g_cPos = g_cCrouch = g_cSpawn = g_cJump = g_cTag = 0;
  g_miss[0] = 0;
  read_nav();
  {
    int blank = nav_blank_canvas();
    if (blank) {
      /* 空白地图：只留用户自己加的点（read_nav 已画）。原版的可走面 / 蹲点 / 出生点 /
       * 跳链 / 标签区一律不画 —— grow 期间它们不该出现在画面上。
       * 守卫区例外：下面 read_nano(blank) 给原生区只补框；自己建的区（g_mk 的 MT_AREA）
       * 连入口 / 逃跑点一起读，否则空白图上摆入口没有任何视觉反馈（2026-12-11）。 */
      miss("grow blank");
    }
    /* 2026-12-10：守卫区框不再依赖 SpareAreaList / grow。
     * 2026-12-11：空白图里原生区只补框，自己建的区连入口 / 逃跑点一起读；普通图读全量。 */
    if (g_visNano || g_visELine || g_visEscape) read_nano(blank);
    else miss("vis_nano/vis_eline/vis_escape=off");
    if (!blank) {
      if (g_visCrouch) read_crouch(); else miss("vis_crouch=off");
      if (g_visBorn || g_visSupply || g_visBox) read_spawns();
      else miss("vis_born/supply=off");
      /* 跳点 / 标签区走 FindObjectsOfType，不碰静态名单，各有一个自己的开关。 */
      if (g_visJump) read_jump(); else miss("vis_jump=off");
      if (g_visTag)  read_tags(); else miss("vis_tag=off");
    }
  }
  draw_climb_vis();
  rf035_belt_draw_vis();   /* R28：死亡隧道加速带（只在隧道且 Ctrl+V 开时由 vis_rebuild 调） */
  vis_draw();
  vis_show(1);
  edge_dir_sync();          /* 刚重建的对象默认是 show 的，按菜单状态立刻纠正 */
  /* 2026-11-26：删掉 `guard=%d`。guard（旧 Bot_GuardArea）随旧守卫一起删了，计数器
   * 早没了、格式串漏改，结果从这里往后所有参数整体错位：spawn/jump/tag 打的是别的数，
   * badtr 打垃圾、missing 把野指针交给 %s。日志是排查的唯一入口，错位比没日志更坑。 */
  elog("vis: nodes=%d edges=%d features=%d (area=%d pos=%d crouch=%d spawn=%d jump=%d tag=%d esc=%d) linked_routes=%d badnode=%d badconn=%d badtr=%d missing=[%s]",
       g_vnN, g_veN, g_vfN, g_cArea, g_cPos, g_cCrouch, g_cSpawn, g_cJump, g_cTag, g_escN, g_linkRoutes,
       g_navBadNode, g_navBadConn, g_badTr, g_miss);
  {
    int i, s0 = 0, s1 = 0, s2 = 0;
    for (i = 0; i < g_vfN; i++) {
      if (g_vf[i].kind != K_SPAWN) continue;
      if (g_vf[i].aux <= 2) s0++;
      else if (g_vf[i].aux == 3) s1++;
      else s2++;
    }
    elog("vis: spawn groups = 出生点%d 普通补给箱%d 红蓝补给箱%d", s0, s1, s2);
  }
  overlay_refresh();
}

/* the scene changed: the old overlay objects were destroyed with the level */
void vis_scene_reset(void) {
  area_label_reset();
  botroute_scene_reset();
  wpinfo_reset();          /* 悬停浮字的 Text 随旧场景销毁，指针清零后下一 tick 重建 */
  g_visObjN = 0;
  g_edgeArrowGo = 0;
  g_edgeBiArrowGo = 0;
  g_edgeArrowOn = -1;
  g_edgeBiArrowOn = -1;
  g_vnN = g_veN = g_vfN = 0;
  g_linkRoutes = 0;
  g_nN = g_eN = g_jN = g_tpN = 0;
  g_miss[0] = 0;
  botall_reset();
  g_sceneAge = 0;          /* 新图：组件表要等稳定才读 */
  g_badTr = 0;
  g_visDirty = g_visOn;
  /* 守卫区线框对象随旧图一起销毁：指针作废，下一 tick 重新建 */
  {
    int pi;
    for (pi = 0; pi < 2; pi++) {
      g_pendGo[pi] = g_pendMesh[pi] = g_pendMf[pi] = g_pendMr[pi] = 0;
      g_pendSig[pi] = 0;
      g_pendShownA[pi] = 0;
    }
  }
  g_nanoSeenN = 0;
  /* 可走面的 Mesh 对象随旧场景一起被销毁：指针作废，下一帧重建 */
  g_nmObjN = 0;
  g_nmDirty = 1;
  wg_scene_off();
  /* 材质同样是"上一张图"的东西：旧图的 shader 会被游戏卸载，留着就是洋红。
   * 换图一律丢掉，下一帧按新场景重新 Shader.Find + 上色（2026-11-20 修）。 */
  mat_reset("scene change");
}

void vis_toggle(void) {
  g_visOn = !g_visOn;
  if (g_visOn) { g_visDirty = 0; vis_rebuild(); }
  else { botroute_cancel(); vis_show(0); }
  /* 2026-11-26：标记球跟着总开关一起显隐（以前它们脱离 Ctrl+V，关掉可视化还漂在场景里） */
  mk_vis_apply();
  elog("vis %s (features=%d)", g_visOn ? "ON" : "OFF", g_vfN);
  overlay_refresh();
}

/* 路点 / 连线：只对本次进程生效（配置开关在控制台「可视化」页） */
void vis_toggle_nodes(void) {
  g_visNodes = !g_visNodes;
  if (g_visOn) { g_visDirty = 0; vis_rebuild(); }
  elog("vis nodes=%d", g_visNodes);
  overlay_refresh();
}

static unsigned long long fnv_u32(unsigned long long h, unsigned int v) {
  int i;
  for (i = 0; i < 4; i++) {
    h ^= (unsigned char)((v >> (i * 8)) & 0xFFu);
    h *= 1099511628211ULL;
  }
  return h;
}

static int qcm(float v) {
  char b[32];
  sprintf(b, "%.2f", v);
  return (int)floorf((float)atof(b) * 100.0f + 0.5f);
}

unsigned long long pt_hash(const V3* p, unsigned int seed) {
  unsigned long long h = 14695981039346656037ULL;
  h = fnv_u32(h, seed);
  h = fnv_u32(h, (unsigned int)qcm(p->x));
  h = fnv_u32(h, (unsigned int)qcm(p->y));
  h = fnv_u32(h, (unsigned int)qcm(p->z));
  return h;
}

static P mapmanager_instance(void) {
  P mm = 0;
  if (g_mmInstField) x_field_static_get_value(g_mmInstField, &mm);
  return mm;
}

/* the minimap Texture2D usually carries the map's asset name */
void map_name_from_minimap(char* out, int cap) {
  P mm = mapmanager_instance();
  P tex;
  char* nm;
  int i, j = 0;
  out[0] = 0;
  if (!mm) return;
  tex = *(P*)((char*)mm + 0x3C);
  if (!tex) return;
  nm = ((get_name_t)RVA(R_OBJ_GETNAME))(tex, 0);
  if (!nm) return;
  for (i = 0; nm[i] && j < cap - 1; i++) {
    char c = nm[i];
    if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
        c == '_' || c == '-') out[j++] = c;
    else if (j && out[j - 1] != '_') out[j++] = '_';
  }
  out[j] = 0;
}

/* ---- A* 可走面：NavMeshGraph 三角网（人机真正在上面跑的那张网）----------
 * 区别是这里直接进几何批（bs_*）画在屏幕上：
 *   * 只画三角形的边，不填面 —— 填面要吃材质透明度，游戏里那套 shader 不透明，
 *     一填就把整张地图盖住；线框从任何角度看都清爽。
 *   * 顶点是 Int3（1/1000 m，世界坐标）。多 tile 时索引高 12 位才是 tile 号，
 *     低 12 位是 tile 内的顶点号。
 *   * 抬高 5 cm，避免和地面/地形网格打架（z-fighting）。
 * draw=0 时只统计不建面（旧 HUD 用过；现在仅保留给内部统计）。 */
static void nm_walk(int draw) {
  int i, tri = 0;
  g_nmWireTri = 0;
  g_nmWireVert = 0;
  /* 2026-12-14：改成画内存里的面（底座 + 已合入的补块），不再读 A* tile。
   * 挖面是删几何，删完当场就少一块；A* 里还是旧的，所以要重进图才真生效。
   * bit1 = 还没进 A* 的补块，交给 ed_ghost 的待生效层画青色，这里跳过。 */
  if (!g_nmVerts || !g_nmTris || g_nmTN <= 0) return;
  g_nmWireVert = g_nmVN;
  g_nmWireTri = g_nmTN;
  if (!draw) return;
  bs_reset();
  for (i = 0; i < g_nmTN; i++) {
    V3 a, b, c;
    unsigned ia = g_nmTris[i * 3], ib = g_nmTris[i * 3 + 1], ic = g_nmTris[i * 3 + 2];
    if (g_nmTriFlag && (g_nmTriFlag[i] & 2)) continue;
    if (ia >= (unsigned)g_nmVN || ib >= (unsigned)g_nmVN || ic >= (unsigned)g_nmVN) continue;
    a.x = g_nmVerts[ia * 3]; a.y = g_nmVerts[ia * 3 + 1] + 0.05f; a.z = g_nmVerts[ia * 3 + 2];
    b.x = g_nmVerts[ib * 3]; b.y = g_nmVerts[ib * 3 + 1] + 0.05f; b.z = g_nmVerts[ib * 3 + 2];
    c.x = g_nmVerts[ic * 3]; c.y = g_nmVerts[ic * 3 + 1] + 0.05f; c.z = g_nmVerts[ic * 3 + 2];
    bs_line(a, b, 0.035f); bs_line(b, c, 0.035f); bs_line(c, a, 0.035f);
    tri++;
    /* 一条线 = 8 顶点 / 12 索引；批上限 20000 顶点、70000 索引。
     * 到 16000/56000 就落一次，一张图分成两三块网格，不会静默丢三角形。 */
    if (g_bNV > 16000 || g_bNI > 56000) {
      flush_mesh_to("vis_navmesh", 15, tri, g_nmObj, &g_nmObjN, 16);
      tri = 0;
      bs_reset();
    }
  }
  if (g_bNI) flush_mesh_to("vis_navmesh", 15, tri, g_nmObj, &g_nmObjN, 16);
  elog("vis: navmesh wire tris=%d verts=%d meshes=%d（内存面）", g_nmWireTri, g_nmWireVert, g_nmObjN);
}

/* ---- 可走面开关（独立于 Ctrl+V 总开关）--------------------------------
 * cfg navmesh_show 决定进图默认开不开；Ctrl+Shift+6 随时开关，立即重建。
 * 没有 NavMeshGraph 的图（运输船 / 生化酒店 / 暴风）什么都不画，日志里会写
 * 「无（这张图没有 NavMeshGraph）」。 */
static void nm_clear(void) {
  int i;
  for (i = 0; i < g_nmObjN; i++) {
    if (g_nmObj[i] && uobj_live(g_nmObj[i])) ((destroy_t)RVA(R_DESTROY))(g_nmObj[i], 0);
    g_nmObj[i] = 0;
  }
  g_nmObjN = 0;
}

static void nm_build(void) {
  extern P navfix_navmesh_graph(void);
  int i;
  nm_clear();
  g_nmWireTri = g_nmWireVert = 0;
  if (!g_nmShow) return;
  if (!navfix_navmesh_graph()) return;
  for (i = 1; i <= 16; i++) if (!g_matSlot[i]) mat_for(i);
  nm_walk(1);
}

/* 主线程 tick：开关/换图之后按需重建一次 */
void nm_tick(void) {
  extern P navfix_navmesh_graph(void);
  if (!g_nmShow) {
    if (g_nmObjN) nm_clear();
    g_nmDirty = 0;
    return;
  }
  /* 2026-12-14：大厅 / 房间列表里没有本地玩家，上一张图的可走面线框还挂在世界坐标上，
   * 会直接画到大厅 UI 上（用户报）。没有玩家就收起，进图出生后再画。
   * editor_player_feet 返回 1 = 真读到玩家；2 = 退回相机，不能当“在图里”。 */
  {
    V3 feet;
    if (editor_player_feet(&feet) != 1) {
      if (g_nmObjN) nm_clear();
      g_nmWireTri = g_nmWireVert = 0;
      return;
    }
  }
  if (!navfix_navmesh_graph()) {
    if (g_nmObjN) nm_clear();
    g_nmWireTri = g_nmWireVert = 0;
    return;
  }
  /* 网格已经建好、但材质后来死了（换图资源卸载/被 GC）：整块重建一次，
   * 否则屏幕上就是一片洋红三角网。 */
  if (g_nmObjN && !mat_alive(g_matSlot[15])) {
    elog("navmesh: material dead - rebuild");
    nm_clear();
    mat_drop(15);
    g_matReady = 0;   /* 旧原型/旧 shader 可能一起没了，重新 mat_setup */
    g_nmDirty = 1;
  }
  if (g_nmObjN && !g_nmDirty) return;
  g_nmDirty = 0;
  nm_build();
}

void nm_toggle(void) {
  g_nmShow = !g_nmShow;
  g_nmDirty = 1;
  nm_tick();
  elog("navmesh %s (%d tris / %d verts)", g_nmShow ? "ON" : "OFF", g_nmWireTri, g_nmWireVert);
  overlay_refresh();
}

static void nm_log_tile(const char* tag, P g) {
  P tiles, t0 = 0, tr = 0, vr = 0;
  int nt = 0;
  if (!g) { elog("nm: %s (no graph)", tag); return; }
  tiles = *(P*)((char*)g + 0xD0);
  nt = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  if (nt > 0) t0 = *(P*)((char*)tiles + 0x10);
  if (t0) {
    tr = *(P*)((char*)t0 + 0x8);
    vr = *(P*)((char*)t0 + 0xC);
  }
  elog("nm: %s tiles=%d t0=%p tris=%p(%d) verts=%p(%d)", tag, nt, t0,
       tr, tr ? *(int*)((char*)tr + 0xC) : -1, vr, vr ? *(int*)((char*)vr + 0xC) : -1);
}

/* 最后的显示兜底：直接把三角形塞进 tiles[0] 这张 NavmeshTile 里。
 * 只保证"看得见"；A* 的 nodes/bbTree 留空，可能不能用来寻路。 */
static int nm_force_tile(P g, P vertsArr, P trisArr) {
  P tileCls, tiles, t, arr;
  if (!g || !vertsArr || !trisArr) return 0;
  tileCls = find_cls("Pathfinding", "NavmeshTile");
  if (!tileCls) { elog("nm: NavmeshTile class missing"); return 0; }
  tiles = *(P*)((char*)g + 0xD0);
  if (!tiles || *(int*)((char*)tiles + 0xC) < 1) {
    arr = x_array_new(tileCls, 1);
    if (!arr) { elog("nm: tile array alloc fail"); return 0; }
    *(P*)((char*)g + 0xD0) = arr;
    *(int*)((char*)g + 0xC8) = 1;   /* tileXCount */
    *(int*)((char*)g + 0xCC) = 1;   /* tileZCount */
    tiles = arr;
  }
  t = *(P*)((char*)tiles + 0x10);
  if (!t) {
    t = x_object_new(tileCls);
    if (!t) { elog("nm: tile alloc fail"); return 0; }
    *(P*)((char*)tiles + 0x10) = t;
  }
  *(P*)((char*)t + 0x8) = trisArr;
  *(P*)((char*)t + 0xC) = vertsArr;
  *(int*)((char*)t + 0x14) = 0;     /* x */
  *(int*)((char*)t + 0x18) = 0;     /* z */
  *(int*)((char*)t + 0x1C) = 1;     /* w */
  *(int*)((char*)t + 0x20) = 1;     /* d */
  *(P*)((char*)t + 0x30) = g;       /* graph */
  {
    /* nodes 置空数组：A* 遍历 tile.nodes 时不会撞 null（这张图只用来显示） */
    P nodeCls = find_cls("Pathfinding", "TriangleMeshNode");
    if (nodeCls) {
      P na = x_array_new(nodeCls, 0);
      if (na) *(P*)((char*)t + 0x24) = na;
    }
  }
  elog("nm: force tile ok tris=%d verts=%d", *(int*)((char*)trisArr + 0xC), *(int*)((char*)vertsArr + 0xC));
  return 1;
}

static int nm_tile_tris(P g) {
  P tiles;
  int n, i, tt = 0;
  if (!g) return 0;
  tiles = *(P*)((char*)g + 0xD0);
  n = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  for (i = 0; i < n && i < 4096; i++) {
    P tl = *(P*)((char*)tiles + 0x10 + i * 4);
    P tr = tl ? *(P*)((char*)tl + 0x8) : 0;
    tt += tr ? *(int*)((char*)tr + 0xC) : 0;
  }
  return tt;
}

static P nm_int3_array(const float* v, int nv) {
  P a;
  int i, *p;
  if (!g_int3Cls) g_int3Cls = find_cls("Pathfinding", "Int3");
  if (!g_int3Cls) { elog("nm: Int3 class missing"); return 0; }
  a = x_array_new(g_int3Cls, (unsigned)nv);
  if (!a || *(int*)((char*)a + 0xC) != nv) { elog("nm: Int3 array bad"); return 0; }
  p = (int*)((char*)a + 0x10);
  for (i = 0; i < nv * 3; i++) p[i] = (int)lroundf(v[i] * 1000.0f);
  return a;
}

/* 2026-12-13：解析挪到 ed_nmrect.c（nmbin_read），这里只负责把合并后的数组建成 Mesh。
 * 进图流程：nmbin_read -> nmrect_apply（焊补块）-> nm_build_mesh -> 挂图 -> Scan。 */
static P nm_build_mesh(const float* verts, int nv, const unsigned* tris, int nt) {
  P mesh, av, ai;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_object_new || !x_array_new) {
    elog("nm: mesh classes missing");
    return 0;
  }
  if (!verts || !tris || nv <= 0 || nt <= 0) return 0;
  mesh = x_object_new(g_meshCls);
  if (!mesh) { elog("nm: mesh alloc fail"); return 0; }
  ((mesh_ctor_t)RVA(R_MESH_CTOR))(mesh, 0);
  av = x_array_new(g_vec3Cls, (unsigned)nv);
  ai = x_array_new(g_i32Cls, (unsigned)nt * 3);
  if (!av || !ai) { elog("nm: array alloc fail"); return 0; }
  /* 长度必须完全一致：元素类型不对时 il2cpp 可能给更小的数组，memcpy 会越界写坏堆 */
  if (*(int*)((char*)av + 0xC) != nv || *(int*)((char*)ai + 0xC) != nt * 3) {
    elog("nm: array len mismatch");
    return 0;
  }
  memcpy((char*)av + 0x10, verts, (size_t)nv * 12);
  memcpy((char*)ai + 0x10, tris, (size_t)nt * 12);
  ((mesh_arr_t)RVA(R_MESH_VERTS))(mesh, av, 0);
  ((mesh_arr_t)RVA(R_MESH_TRIS))(mesh, ai, 0);
  ((mesh_1_t)RVA(R_MESH_BOUNDS))(mesh, 0);
  {
    /* 回执：Unity 自己说这个 Mesh 有几个顶点/几个索引。set 没生效这里就是 0。 */
    int vc = ((int(*)(P, void*))RVA(R_MESH_VCOUNT))(mesh, 0);
    P ta = ((P(*)(P, void*))RVA(R_MESH_GTRI))(mesh, 0);
    int tn = ta ? *(int*)((char*)ta + 0xC) : -1;
    elog("nm: mesh check vc=%d tris=%d (wrote %d/%d)", vc, tn, nv, nt * 3);
  }
  return mesh;
}

/* 2026-12-13：当场生效。补块落了 / 删了 / 挪了，不想重进图：
 * 重新读底座 bin -> 合并当前补块 -> 换掉 A* 面图 tile(0,0) -> 重新登记节点 -> 重绑人机。
 * 不新建 NavMeshGraph，也不摘图；ReplaceTile 是 A* 官方的整块替换入口。 */
int nmrect_live_apply(void) {
  char dir[200], path[MAX_PATH];
  if (!cfg_bool("nm_live", 0)) return 0;   /* 2026-12-13 起默认关：当场换 tile 会连带别的补块，等重扫版 */
  float* v = 0;
  unsigned* t = 0;
  unsigned char* fl = 0;
  int nv = 0, nt = 0, ok;
  P g = navfix_navmesh_graph();
  P av, ai;
  if (!g || !navfix_our_navmesh_ready()) {
    elog("navedit: live apply 跳过（面网不是自建的 / 还没就绪）");
    return 0;
  }
  if (g_nmReplaceBroken) {
    elog("navedit: live apply 跳过（上一块 ReplaceTile 已失败，重进图后才再试）");
    return 0;
  }
  if (g_nmTileSpace) {
    elog("navedit: live apply 跳过（tile 顶点不是世界坐标，换上去会整张歪）");
    return 0;
  }
  if (*(int*)((char*)g + 0xC8) != 1 || *(int*)((char*)g + 0xCC) != 1) {
    elog("navedit: live apply 跳过（面图不是单 tile：%d×%d）",
         *(int*)((char*)g + 0xC8), *(int*)((char*)g + 0xCC));
    return 0;
  }
  if (!nav_map_dir(dir, sizeof dir)) return 0;
  snprintf(path, sizeof path, "%s\\%s\\navmesh.bin", g_packRoot, dir);
  if (GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES) {
    if (!nmbin_read(path, &v, &t, &nv, &nt)) {
      elog("navedit: live apply 读 bin 失败 %s", path);
      return 0;
    }
  } else {
    /* 空白图：没有底座文件，单靠补块建面 */
    if (nmrect_ensure(dir) <= 0) {
      elog("navedit: live apply 没有 bin 也没有补块，跳过");
      return 0;
    }
    elog("navedit: live apply 没有 navmesh.bin，按补块建");
  }
  {
    int nn = 0, merged;
    nn = nmrect_ensure(dir);   /* 读盘后再统计，合并失败才不会被当成「本来就没块」 */
    merged = nmrect_apply(dir, &v, &t, &nv, &nt, &fl);
    if (nn > 0 && !merged) {
      elog("navedit: live apply 合并失败（顶点超限/内存），保留旧面网");
      free(v); free(t);
      return 0;
    }
    if (merged) elog("navedit: live apply 合并补块 nv=%d nt=%d", nv, nt);
    if (!fl && nv > 0) {
      fl = (unsigned char*)malloc((size_t)nt);
      if (fl) memset(fl, 1, (size_t)nt);
    }
  }
  if (nv <= 0 || nt <= 0 || nv > 4095) {
    elog("navedit: live apply 数组不合法 nv=%d nt=%d", nv, nt);
    free(v); free(t);
    return 0;
  }
  av = nm_int3_array(v, nv);
  ai = x_array_new(g_i32Cls, (unsigned)nt * 3);
  if (!av || !ai || *(int*)((char*)ai + 0xC) != nt * 3) {
    elog("navedit: live apply 数组建不出来");
    free(v); free(t);
    return 0;
  }
  memcpy((char*)ai + 0x10, t, (size_t)nt * 12);
  {
    /* 2026-12-13：ReplaceTile 内部会 InitializeNode，必须在 A* 的图更新上下文里；
     * 裸调会抛「not safe to initialize any nodes」，之后 tile 半坏、再调空引用。
     * 拿 PathProcessor 的锁再换（和 nm_init_navmesh_nodes 登记节点同一套）。 */
    P pp = nav_pp();
    int lockId = pp ? ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0) : 0;
    int rep = navfix_replace_tile(g, av, ai);
    if (pp) ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
    if (!rep) {
      g_nmReplaceBroken = 1;
      elog("navedit: live apply ReplaceTile 失败（旧面网没动；重进图才能再改）");
      free(v); free(t);
      return 0;
    }
  }
  if (g_nmVerts) free(g_nmVerts);
  if (g_nmTris) free(g_nmTris);
  if (g_nmTriFlag) free(g_nmTriFlag);
  g_nmVerts = v;
  g_nmTris = t;
  g_nmTriFlag = fl;
  g_nmVN = nv;
  g_nmTN = nt;
  ok = nm_init_navmesh_nodes(g) > 0;
  if (ok) { bot_rebind_after_apply(); nmrect_pending_clear(); }  /* 已经进面网了，待生效层收起来 */
  else elog("navedit: live apply 节点登记失败，面网 tile 已换但人机可能不认");
  g_nmDirty = 1;
  g_visDirty = 1;
  elog("navedit: live apply %s nv=%d nt=%d", ok ? "ok" : "partial", nv, nt);
  return ok ? 1 : 0;
}

/* 2026-12-02：把面网的 TriangleMeshNode 逐个登记进 A* 的 PathHandler。
 * 运行时 Scan 只建节点，不像 PointGraph.AddNode 那样自动 InitializeNode；
 * 不登记的话，人机起点落在面网上时拿不到路径（p=0）。
 * 必须在 PathProcessor.Lock(true) 里做，和 AddNode 一样。 */
static int nm_init_navmesh_nodes(P graph) {
  P a = navfix_astar();
  P pp = nav_pp();
  P cls, m, tiles;
  int ntile, i, j, total = 0, lockId;
  if (!a || !pp || !graph) return 0;
  cls = *(P*)a;
  m = (x_class_get_method_from_name && cls)
        ? x_class_get_method_from_name(cls, "InitializeNode", 1) : 0;
  if (!m || !x_runtime_invoke) { elog("nm: InitializeNode 没找到"); return -1; }
  tiles = *(P*)((char*)graph + 0xD0);
  ntile = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  if (ntile <= 0) return -1;
  lockId = ((int (*)(P, int, void*))RVA(R_PP_LOCK))(pp, 1, 0);
  /* 2026-12-02 19:59 回滚：给面网节点重编号（4096+）改坏了 A* 内部状态，
   * 人机从「部分能动」变成「完全不动」。恢复 Scan 原始的 0~4931 编号。 */
  for (i = 0; i < ntile && i < 4096; i++) {
    P t = *(P*)((char*)tiles + 0x10 + i * 4);
    P nodes = t ? *(P*)((char*)t + 0x24) : 0;
    int nn = nodes ? *(int*)((char*)nodes + 0xC) : 0;
    for (j = 0; j < nn; j++) {
      P nd = *(P*)((char*)nodes + 0x10 + j * 4);
      void* args[1];
      void* exc = 0;
      if (!nd) continue;
      args[0] = nd;
      x_runtime_invoke(m, a, args, &exc);
      if (exc) {
        elog("nm: InitializeNode 在第 %d 块第 %d 个节点抛异常", i, j);
        ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
        return -1;
      }
      total++;
    }
  }
  ((void (*)(P, int, void*))RVA(R_PP_UNLOCK))(pp, lockId, 0);
  elog("nm: 面网节点初始化 %d 个（PathHandler）", total);
  return total;
}

/* 可走面文件：图文件夹里统一叫 navmesh.bin（和 ucf_paths.NAVMESH 同一个约定），
 * 早期离线烘的是 navmesh_auto.bin，仍然认，老包不用改名。 */
static int nm_find_in_dir(const char* dir, char* path, size_t cap) {
  static const char* const names[2] = { "navmesh.bin", "navmesh_auto.bin" };
  int i;
  for (i = 0; i < 2; i++) {
    snprintf(path, cap, "%s\\%s\\%s", g_packRoot, dir, names[i]);
    if (GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES) return 1;
  }
  return 0;
}

void nm_load_tick(void) {
  static P lastAstar, graph;
  static int stage, wait;
  static char done[200];
  P a = navfix_astar();
  char dir[200], path[MAX_PATH];
  unsigned long long nt0 = ucf_perf_us(), na = 0, nb = 0;
  if (a != lastAstar) { lastAstar = a; done[0] = 0; stage = 0; graph = 0; wait = 0; g_nmReplaceBroken = 0; g_nmTileSpace = 0; navfix_navmesh_reset(); }
  /* stage>=2：本图处理结束、失败或确认无面网。换图时上面的 a!=lastAstar 会重置为0。
   * 2026-12-26：此前这里每拍仍继续走目录解析，现在直接返回。 */
  if (stage >= 2) return;
  if (!a || !g_packRoot[0]) return;
  /* 2026-12-04 闪退（Player-prev.log：nm_load_tick -> GameAssembly -> UnityPlayer）：
   * 换图瞬间 AstarPath.active 还是上一张图的指针（AstarPath.OnDestroy 刚打印过
   * "Destroying Graphs"），这时建 Mesh / 挂 NavMeshGraph 会在 Unity 内部崩。
   * 先确认场景起身并且 AstarPath 还活着。 */
  if (g_sceneAge < 6) return;
  if (!uobj_live(a)) return;
  /* 2026-12-13：目录解析收进 nav_map_dir（ed_nmrect.c），和 navedit / markers 共用一套：
   * 编辑中 = <图>\edit；成品档 = <图>\<g_navSub>（final），没发过可走面就退回 edit。 */
  if (!nav_map_dir(dir, sizeof dir)) return;
  if (stage == 1) {
    /* 面图已扫出节点；等 PathProcessor 就绪后逐个 InitializeNode。
     * 不登记的话，人机起点落在面网上会拿不到路径（p=0）。 */
    if (!graph || !navfix_our_navmesh_ready()) { stage = 2; return; }
    if (!nav_pp()) {
      if (++wait > 600) {
        elog("nm: PathProcessor 一直没就绪，面图不参与寻路");
        navfix_detach_graph(graph);
        stage = 2;
      }
      return;
    }
    if (ucf_perf_enabled()) ucf_perf_log("nm.init_nodes.begin");
    na = ucf_perf_us();
    { int ninited = nm_init_navmesh_nodes(graph);
    nb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("nm.init_nodes ms=%.3f count=%d", (double)(nb - na) / 1000.0, ninited);
    if (ninited > 0) {
      elog("nm: 可走面寻路节点已初始化");
      bot_rebind_after_apply();
    } else {
      elog("nm: 面网节点初始化失败，摘回只显示");
      navfix_detach_graph(graph);
    }
    }
    stage = 2;
    return;
  }
  if (stage == 0) {
    int nv = 0, nt = 0;
    P mesh;
    float* v = 0;
    unsigned* t = 0;
    unsigned char* fl = 0;
    int haveBin;
    if (!strcmp(dir, done)) return;
    if (ucf_perf_enabled()) ucf_perf_log("nm.build.begin dir=%s", dir);
    /* 2026-12-13：先把 navedit 读进内存。空白图没有 bin 时，补块数是唯一依据；
     * 不读盘的话 g_nrN 永远是 0，退出房间再进就看不到之前画的块。 */
    na = ucf_perf_us();
    nmrect_ensure(dir);
    nb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("nm.rect_load ms=%.3f", (double)(nb - na) / 1000.0);
    haveBin = nm_find_in_dir(dir, path, sizeof path);
    if (!haveBin) {
      /* 2026-12-13：空白地图草稿会把 edit\navmesh.bin 收进 _archive。没有底座时，
       * 只要有补块就从 0 顶点建面；一块都没有就继续等（用户可能马上画第一块）。 */
      int nn = nmrect_count();
      if (nn <= 0) {
        if (ucf_user_mode()) {
          /* 只读成品档的沙漠灰205/死亡隧道035没有可走面，本轮场景不会凭空出现文件。
           * 普通用户不再每拍查文件；开发者/编辑中仍每拍重试，现场烘焙后能自动接上。 */
          stage = 2;
          elog("nm: user mode: no surface for %s; skip repeated probes this scene", dir);
        }
        return;
      }
      elog("nm: %s 没有 navmesh.bin，用 %d 块补块从零建面", dir, nn);
      path[0] = 0;
    } else {
      elog("nm: loading %s", path);
    }
    snprintf(done, sizeof done, "%s", dir);
    if (haveBin) {
      int rd;
      na = ucf_perf_us();
      rd = nmbin_read(path, &v, &t, &nv, &nt);
      nb = ucf_perf_us();
      if (ucf_perf_enabled()) ucf_perf_log("nm.read_bin ms=%.3f ok=%d nv=%d nt=%d", (double)(nb - na) / 1000.0, rd, nv, nt);
      if (!rd) { elog("nm: mesh build failed"); stage = 2; return; }
    }
    /* 2026-12-13：补块在这里焊进顶点表（add）。挖面已经是删几何，不再有 cut 记录。 */
    { int nmerged;
      na = ucf_perf_us();
      nmerged = nmrect_apply(dir, &v, &t, &nv, &nt, &fl);
      nb = ucf_perf_us();
      if (ucf_perf_enabled()) ucf_perf_log("nm.rect_apply ms=%.3f merged=%d nv=%d nt=%d", (double)(nb - na) / 1000.0, nmerged, nv, nt);
      if (nmerged) elog("nm: 补块已合入 nv=%d nt=%d", nv, nt);
    }
    if (!fl && nv > 0) {   /* 没有补块：整张都是底座 */
      fl = (unsigned char*)malloc((size_t)nt);
      if (fl) memset(fl, 1, (size_t)nt);
    }
    if (nv <= 0 || nt <= 0) {
      elog("nm: 没有几何（底座 %d 顶点 / 补块 %d），等下一次", nv, nt);
      free(v); free(t);
      return;
    }
    if (g_nmVerts) free(g_nmVerts);
    if (g_nmTris) free(g_nmTris);
    if (g_nmTriFlag) free(g_nmTriFlag);
    g_nmVerts = v;
    g_nmTris = t;
    g_nmTriFlag = fl;
    g_nmVN = nv;
    g_nmTN = nt;
    na = ucf_perf_us();
    mesh = nm_build_mesh(v, nv, t, nt);
    nb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("nm.build_mesh ms=%.3f ok=%d nv=%d nt=%d", (double)(nb - na) / 1000.0, mesh != 0, nv, nt);
    if (!mesh) { elog("nm: mesh build failed"); stage = 2; return; }
    elog("nm: mesh ok nv=%d nt=%d", nv, nt);
    {
      extern float g_nmBBox[6];
      int k;
      for (k = 0; k < 3; k++) { g_nmBBox[k] = 1e9f; g_nmBBox[k + 3] = -1e9f; }
      for (k = 0; k < g_nmVN; k++) {
        float x = g_nmVerts[k*3], y = g_nmVerts[k*3+1], z = g_nmVerts[k*3+2];
        if (x < g_nmBBox[0]) g_nmBBox[0] = x;
        if (y < g_nmBBox[1]) g_nmBBox[1] = y;
        if (z < g_nmBBox[2]) g_nmBBox[2] = z;
        if (x > g_nmBBox[3]) g_nmBBox[3] = x;
        if (y > g_nmBBox[4]) g_nmBBox[4] = y;
        if (z > g_nmBBox[5]) g_nmBBox[5] = z;
      }
      elog("nm: bbox %.0f..%.0f x %.0f..%.0f y %.0f..%.0f",
           g_nmBBox[0], g_nmBBox[3], g_nmBBox[2], g_nmBBox[5], g_nmBBox[1], g_nmBBox[4]);
    }
    na = ucf_perf_us();
    graph = navfix_add_navmesh_graph(mesh);
    nb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("nm.add_graph ms=%.3f ok=%d", (double)(nb - na) / 1000.0, graph != 0);
    g_nmReplaceBroken = 0;   /* 新图：ReplaceTile 可以再试 */
    if (!graph) { elog("nm: graph create failed"); stage = 2; return; }
    /* 2026-12-02：开关开着就让 A* 自己扫这张面图。扫出节点 = 真能寻路；
     * 扫不出来再退回只显示（点图不受影响）。 */
    { int nmscanned = 0;
      if (cfg_bool("nm_path", 1)) {
        if (ucf_perf_enabled()) ucf_perf_log("nm.scan.begin");
        na = ucf_perf_us();
        nmscanned = navfix_scan_navmesh(graph);
        nb = ucf_perf_us();
        if (ucf_perf_enabled()) ucf_perf_log("nm.scan ms=%.3f ok=%d", (double)(nb - na) / 1000.0, nmscanned);
      }
    if (nmscanned) {
      /* 2026-12-13：核一下 tile 里的第一个顶点是不是世界坐标。
       * ReplaceTile 按 tile space 解释顶点，不是世界坐标的话当场生效会整张歪。 */
      {
        P tiles = *(P*)((char*)graph + 0xD0);
        P t0 = tiles ? *(P*)((char*)tiles + 0x10) : 0;
        P vr = t0 ? *(P*)((char*)t0 + 0xC) : 0;
        int vn = vr ? *(int*)((char*)vr + 0xC) : 0;
        if (vn > 0 && g_nmVerts) {
          int* iv = (int*)((char*)vr + 0x10);
          float dx = (float)iv[0] * 0.001f - g_nmVerts[0];
          float dz = (float)iv[2] * 0.001f - g_nmVerts[2];
          elog("nm: tile0 v0=(%.2f %.2f %.2f) world=(%.2f %.2f %.2f) d=%.2f/%.2f",
               (float)iv[0] * 0.001f, (float)iv[1] * 0.001f, (float)iv[2] * 0.001f,
               g_nmVerts[0], g_nmVerts[1], g_nmVerts[2], dx, dz);
          if (fabsf(dx) > 0.05f || fabsf(dz) > 0.05f) {
            g_nmTileSpace = 1;
            elog("nm: tile 顶点不是世界坐标，当场生效停用（重进图不受影响）");
          }
        }
      }
      elog("nm: 可走面已接入寻路 tiles=%d tris=%d",
           graph ? *(int*)((char*)graph + 0xC8) : -1, nm_tile_tris(graph));
      stage = 1;   /* 等 PathProcessor 就绪后初始化节点 */
      return;
    } else {
      P av = nm_int3_array(g_nmVerts, g_nmVN);
      P ai = x_array_new(g_i32Cls, (unsigned)g_nmTN * 3);
      if (av && ai && *(int*)((char*)ai + 0xC) == g_nmTN * 3) {
        memcpy((char*)ai + 0x10, g_nmTris, (size_t)g_nmTN * 12);
        na = ucf_perf_us();
        nm_force_tile(graph, av, ai);
        nb = ucf_perf_us();
        if (ucf_perf_enabled()) ucf_perf_log("nm.force_tile ms=%.3f", (double)(nb - na) / 1000.0);
        nm_log_tile("after force", graph);
        /* 显示用面图已就绪：tiles/tris 打出来，进图看日志就知道面图有没有装上 */
        elog("nm: 显示用面图已就绪 tiles=%d tris=%d（只显示，寻路走点图）",
             graph ? *(int*)((char*)graph + 0xC8) : -1, nm_tile_tris(graph));
      } else {
        elog("nm: arrays bad (av=%p ai=%p)", av, ai);
      }
    }
    }
    if (ucf_perf_enabled()) {
      nb = ucf_perf_us();
      ucf_perf_log("nm.build.done total_ms=%.3f stage=%d", (double)(nb - nt0) / 1000.0, stage);
    }
    stage = 2;
    return;
  }
}
