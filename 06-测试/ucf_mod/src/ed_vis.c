/* ed_vis.c - 可视化层 A-E、批量网格、A* 可走面线框、玩家坐标记录、数据读取器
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

static int g_nN;

static int g_eN;

static int g_jN;

static V3 g_tp[512];

static int g_tpN;


static P g_visObj[80];

static P g_edgeArrowGo;      /* 单向边箭头层：只在 F2 菜单打开时显示 */

static int g_edgeArrowOn = -1;

static V3   g_pmP[PM_MAX];        /* 文件里的全部记录：只当日志 / 给补蹲守点用，不画 */

static V3   g_pmSesP[PM_MAX];     /* 本次（当前场景）记下的点：唯一会画出来的东西 */

static int  g_pmSesN;

static unsigned g_pmMtime;

static int  g_pmLoaded;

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
/* 解析出来的原始数据留一份：Mesh 那条路失败时用 ReplaceTile 直接兜底 */
static float* g_nmVerts;

static unsigned* g_nmTris;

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
static void read_nano(void);
static void read_crouch(void);
static void read_jump(void);
static void read_tags(void);
static void edge_arrow(V3 a, V3 b);
static void vis_draw(void);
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
static P nm_make_mesh(const char* path, int* nvOut, int* ntOut);
static int nm_init_navmesh_nodes(P graph);


void bs_reset(void) { g_bNV = 0; g_bNI = 0; }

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
  elog("vis: mesh '%s' slot=%d items=%d verts=%d tris=%d", name, slot, items, g_bNV, g_bNI / 3);
  return 1;
}

/* 可视化 5 层用的批（对象汇入 g_visObj，Ctrl+V 统一显隐） */
static int vis_flush_mesh(const char* name, int slot, int items) {
  return flush_mesh_to(name, slot, items, g_visObj, &g_visObjN, 80);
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
      if (oi < 0 || oi == i) continue;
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
}

static void read_nano(void) {
  P l, items, aptr[VIS_MAXF];
  V3 apos[VIS_MAXF];
  int n, an = 0, i;
  g_nanoSeenN = 0;                 /* 每次读都重算：读不到 = 这一轮没有可信列表 */
  if ((!g_visNano && !g_visELine) || !g_areaCls) return;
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
  for (i = 0; i < an; i++) {
    P a = aptr[i];
    V3 p = apos[i];
    int j;
    vf_add(p, K_NAREA, i, "守卫区");
    g_cArea++;
    {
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
      for (j = 0; j < en && j < 8 && g_eN < VIS_NBMAX; j++) {
        g_eA[g_eN] = p;
        g_eB[g_eN] = *(V3*)((char*)arr + 0x10 + j * 12);
        g_eN++;
      }
    }
    {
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
    {
      P arr = *(P*)((char*)a + 0x18);            /* escapeAreas */
      int nn = arr ? *(int*)((char*)arr + 0x0C) : 0;
      for (j = 0; j < nn && j < 4 && g_eN < VIS_NBMAX; j++) {
        P nb = *(P*)((char*)arr + 0x10 + j * 4);
        int k;
        for (k = 0; k < an; k++) if (aptr[k] == nb) break;
        if (k < an) {
          g_eA[g_eN] = p;
          g_eB[g_eN] = apos[k];
          g_eN++;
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
        /* 蹲守点：zoomPos 继承自 Bot_GuardPos，同一个字段 0x10（原生点实测都有 1 个） */
        int vi = vf_add(p, K_CROUCH, k, nm[k]);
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

/* ---- 玩家坐标记录：读文件 / 记一条 -------------------------------------- */
/* 文件格式（控制台负责删除，这里只追加）：
 *   # ucf player marks
 *   1 -55.919 -16.590 1.235  2026-11-20 21:30:11
 * 返回 1 = 内容变了（要重画），0 = 没变。 */
int pm_load(int force) {
  WIN32_FILE_ATTRIBUTE_DATA fa;
  unsigned mtime = 0;
  FILE* f;
  char line[256];
  int n = 0;
  if (!g_pmPath[0]) return 0;
  if (GetFileAttributesExA(g_pmPath, GetFileExInfoStandard, &fa))
    mtime = fa.ftLastWriteTime.dwLowDateTime ^ (unsigned)fa.ftLastWriteTime.dwHighDateTime;
  if (!force && g_pmLoaded && mtime == g_pmMtime) return 0;
  g_pmMtime = mtime;
  g_pmLoaded = 1;
  f = fopen(g_pmPath, "r");
  if (!f) { g_pmN = 0; return 1; }
  while (fgets(line, sizeof line, f) && n < PM_MAX) {
    int idx;
    float x, y, z;
    if (line[0] == '#') continue;
    if (sscanf(line, "%d %f %f %f", &idx, &x, &y, &z) == 4) {
      g_pmP[n].x = x; g_pmP[n].y = y; g_pmP[n].z = z;
      n++;
    }
  }
  fclose(f);
  g_pmN = n;
  return 1;
}

/* 控制台「记录当前位置」：相机向下打射线取脚下地面点（和路点同一套口径），
 * 追加一行到文件，不覆盖；序号取现有最大值 +1，删中间也不会重号。 */
int pm_mark(void) {
  P cam, go, tr;
  V3 pos, dir;
  char hitbuf[128];
  FILE* f;
  int idx = 0;
  char line[256];
  SYSTEMTIME st;
  if (!g_pmPath[0]) { elog("pmark: no path (g_dir not ready)"); return 0; }
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam) { elog("pmark: no main camera"); return 0; }
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr) { elog("pmark: no camera transform"); return 0; }
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &pos, 0);
  dir.x = 0.0f; dir.y = -1.0f; dir.z = 0.0f;
  if (!((raycast_t)RVA(R_RAYCAST))(pos, dir, hitbuf, 120.0f, 1, 0)) {
    elog("pmark: no ground below camera (%.2f %.2f %.2f)", pos.x, pos.y, pos.z);
    return 0;
  }
  f = fopen(g_pmPath, "r");
  if (f) {
    while (fgets(line, sizeof line, f)) {
      int k;
      if (line[0] == '#') continue;
      if (sscanf(line, "%d", &k) == 1 && k > idx) idx = k;
    }
    fclose(f);
  }
  f = fopen(g_pmPath, "a");
  if (!f) { elog("pmark: append open failed: %s", g_pmPath); return 0; }
  GetLocalTime(&st);
  fprintf(f, "%d %.3f %.3f %.3f %04d-%02d-%02d %02d:%02d:%02d\n",
          idx + 1, ((V3*)hitbuf)->x, ((V3*)hitbuf)->y, ((V3*)hitbuf)->z,
          st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
  fclose(f);
  elog("pmark: #%d (%.3f %.3f %.3f) -> %s",
       idx + 1, ((V3*)hitbuf)->x, ((V3*)hitbuf)->y, ((V3*)hitbuf)->z, g_pmPath);
  pm_load(1);
  /* 只在本次画：新点进会话表，换图即清；文件照旧留一份日志（控制台读写它） */
  if (g_pmSesN < PM_MAX) g_pmSesP[g_pmSesN++] = *(V3*)hitbuf;
  elog("pmark: session #%d, drawn in this scene only (file keeps the log)", g_pmSesN);
  g_visDirty = 1;          /* 下一帧重画，新点立刻出现在游戏里 */
  return 1;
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

/* --- build / show ------------------------------------------------------- */
static void vis_draw(void) {
  int i, g;
  /* create every layer material before the big vertex/index arrays exist, so a
   * GC during those allocations cannot invalidate a material we still need */
  for (i = 1; i <= 15; i++) if (!g_matSlot[i]) mat_for(i);
  if (g_visNodes) {
    for (g = 0; g < 3; g++) {
      int c = 0;
      bs_reset();
      for (i = 0; i < g_vnN; i++) {
        V3 h;
        int grp = !g_vn[i].walk ? 2 : (g_vn[i].tag ? 1 : 0);
        if (!g_vn[i].walk && g_nedBlank && g_packName[0]) continue;  /* 空白底图：原生点不画，屏幕才是真空白 */
        if (grp != g) continue;
        h.x = 0.14f; h.y = 0.14f; h.z = 0.14f;
        bs_solid(g_vn[i].p, h);
        c++;
      }
      if (c) vis_flush_mesh(g == 0 ? "vis_nodes" : (g == 1 ? "vis_nodes_tag" : "vis_nodes_blk"),
                            g == 0 ? 5 : (g == 1 ? 7 : 1), c);
    }
    bs_reset();
    for (i = 0; i < g_veN; i++) bs_line(g_vn[g_ve[i].a].p, g_vn[g_ve[i].b].p, 0.05f);
    vis_flush_mesh("vis_edges", 10, g_veN);
    /* 单向边箭头（橙，slot 7）：双向边不画，所以一千多条边的图也不会糊。
     * 这一层默认关着，只在 F2 菜单打开时由 edge_dir_sync() 打开。 */
    g_edgeArrowGo = 0;
    {
      int c = 0;
      bs_reset();
      for (i = 0; i < g_veN; i++) {
        V3 a, b;
        if (!g_ve[i].dir) continue;
        a = g_vn[g_ve[i].a].p;
        b = g_vn[g_ve[i].b].p;
        if (g_ve[i].dir == 2) { V3 t = a; a = b; b = t; }   /* dir=2：真正方向是 b->a */
        edge_arrow(a, b);
        c++;
      }
      if (c) {
        int before = g_visObjN;
        if (vis_flush_mesh("vis_edge_dir", 7, c) && g_visObjN > before)
          g_edgeArrowGo = g_visObj[g_visObjN - 1];
      }
    }
    g_edgeArrowOn = -1;
  }
  if (g_visJump && g_jN) {
    bs_reset();
    for (i = 0; i < g_jN; i++) bs_line(g_jA[i], g_jB[i], 0.10f);
    vis_flush_mesh("vis_jump", 4, g_jN);
    /* 端点也画成小方块：跳链是「起点路点 + 落点路点」一对，只画线容易被当成普通连线 */
    bs_reset();
    for (i = 0; i < g_jN; i++) {
      V3 h;
      h.x = 0.20f; h.y = 0.20f; h.z = 0.20f;
      bs_solid(g_jA[i], h);
      bs_solid(g_jB[i], h);
    }
    vis_flush_mesh("vis_jump_pt", 4, g_jN * 2);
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
  if (g_visCrouch) draw_vf(K_CROUCH, 1, 0, 0.18f, 0.24f, 0.18f);
  if (g_visNano) {
    /* 绿框只画 SpareAreaList 里的区（read_nano）。新建但还没挂守卫点的区不在这里，
     * 由 pend_area_tick() 单独用金色线框画 —— 它不受 VIS_SCENE_WAIT 的推迟影响。 */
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
  /* 玩家坐标记录：只画本次记下的金色方块。
   * 2026-11-21 用户要求：历史记录只留在 player_marks.txt 当日志，不进场景；
   * 也不再连折线（那条金线会被当成跳点）。 */
  if (g_visPm && g_pmSesN) {
    bs_reset();
    for (i = 0; i < g_pmSesN; i++) {
      V3 h;
      h.x = 0.22f; h.y = 0.22f; h.z = 0.22f;
      bs_solid(g_pmSesP[i], h);
    }
    vis_flush_mesh("vis_pmarks", 14, g_pmSesN);
  }
}

static void pend_draw_set(int k, const V3* pos, int n, int slot, unsigned sig) {
  V3 hh;
  int i;
  if (g_pendGo[k] && !uobj_live(g_pendGo[k])) { g_pendGo[k] = 0; g_pendMf[k] = g_pendMr[k] = 0; }
  if (g_pendMesh[k] && !uobj_live(g_pendMesh[k])) g_pendMesh[k] = 0;
  if (n <= 0) {
    if (g_pendShownA[k] && g_pendGo[k] && uobj_live(g_pendGo[k]))
      ((set_active_t)RVA(R_SETACTIVE))(g_pendGo[k], 0, 0);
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
  ((set_active_t)RVA(R_SETACTIVE))(g_pendGo[k], 1, 0);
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
  for (i = 0; i < g_visObjN; i++) if (g_visObj[i]) ((set_active_t)RVA(R_SETACTIVE))(g_visObj[i], (unsigned char)on, 0);
}

/* 单向边箭头只在 F2 菜单打开时显示：关菜单就藏起来，正常游玩画面干净。
 * 状态没变就不碰 SetActive（每 tick 都会调）。 */
void edge_dir_sync(void) {
  int want = g_wpMenuOpen ? 1 : 0;
  if (!g_edgeArrowGo || !uobj_live(g_edgeArrowGo)) { g_edgeArrowOn = -1; return; }
  if (want == g_edgeArrowOn) return;
  ((set_active_t)RVA(R_SETACTIVE))(g_edgeArrowGo, (unsigned char)want, 0);
  g_edgeArrowOn = want;
}

static void vis_clear(void) {
  int i;
  for (i = 0; i < g_visObjN; i++) if (g_visObj[i]) ((destroy_t)RVA(R_DESTROY))(g_visObj[i], 0);
  g_visObjN = 0;
  g_edgeArrowGo = 0;
  g_edgeArrowOn = -1;
  g_vnN = g_veN = g_vfN = 0;
  g_nN = g_eN = g_jN = g_tpN = 0;
  g_pmN = 0;
}

void vis_rebuild(void) {
  vis_clear();
  g_cArea = g_cPos = g_cCrouch = g_cSpawn = g_cJump = g_cTag = 0;
  g_miss[0] = 0;
  read_nav();
  if (g_visNano || g_visELine) read_nano();
  else miss("vis_nano/vis_eline=off");
  if (g_visCrouch) read_crouch(); else miss("vis_crouch=off");
  if (g_visBorn || g_visSupply || g_visBox) read_spawns();
  else miss("vis_born/supply=off");
  /* 跳点 / 标签区走 FindObjectsOfType，不碰静态名单，各有一个自己的开关。 */
  if (g_visJump) read_jump(); else miss("vis_jump=off");
  if (g_visTag)  read_tags(); else miss("vis_tag=off");
  if (g_visPm)   pm_load(1);  else g_pmN = 0;   /* 玩家坐标记录：读文件 */
  vis_draw();
  vis_show(1);
  edge_dir_sync();          /* 刚重建的对象默认是 show 的，按菜单状态立刻纠正 */
  /* 2026-11-26：删掉 `guard=%d`。guard（旧 Bot_GuardArea）随旧守卫一起删了，计数器
   * 早没了、格式串漏改，结果从这里往后所有参数整体错位：spawn/jump/tag 打的是别的数，
   * badtr 打垃圾、missing 把野指针交给 %s。日志是排查的唯一入口，错位比没日志更坑。 */
  elog("vis: nodes=%d edges=%d features=%d (area=%d pos=%d crouch=%d spawn=%d jump=%d tag=%d) badnode=%d badconn=%d badtr=%d missing=[%s]",
       g_vnN, g_veN, g_vfN, g_cArea, g_cPos, g_cCrouch, g_cSpawn, g_cJump, g_cTag,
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
  g_visObjN = 0;
  g_pmSesN = 0;            /* 本次记的方块只活在这一张图：换图即清（文件里的日志不动） */
  g_edgeArrowGo = 0;
  g_edgeArrowOn = -1;
  g_vnN = g_veN = g_vfN = 0;
  g_nN = g_eN = g_jN = g_tpN = 0;
  g_miss[0] = 0;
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
  /* 跟随采样：换图就停（加载那几秒玩家位置是假的；数据要写进新图自己的文件） */
  gf_scene_off();
  /* 材质同样是"上一张图"的东西：旧图的 shader 会被游戏卸载，留着就是洋红。
   * 换图一律丢掉，下一帧按新场景重新 Shader.Find + 上色（2026-11-20 修）。 */
  mat_reset("scene change");
}

void vis_toggle(void) {
  g_visOn = !g_visOn;
  if (g_visOn) { g_visDirty = 0; vis_rebuild(); }
  else vis_show(0);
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
  extern P navfix_navmesh_graph(void);
  P g, tiles;
  int ntile, i, j, tri = 0;
  g_nmWireTri = 0;
  g_nmWireVert = 0;
  g = navfix_navmesh_graph();
  if (!g) return;
  tiles = *(P*)((char*)g + 0xD0);
  ntile = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  if (ntile <= 0 || ntile > 4096) return;
  if (draw) bs_reset();
  for (i = 0; i < ntile; i++) {
    P tl = *(P*)((char*)tiles + 0x10 + i * 4);
    P tr, vr;
    int tv, tt, multi = ntile > 1;
    int* vi;
    int* ti;
    if (!tl) continue;
    tr = *(P*)((char*)tl + 0x8);
    vr = *(P*)((char*)tl + 0xC);
    tv = vr ? *(int*)((char*)vr + 0xC) : 0;
    tt = tr ? *(int*)((char*)tr + 0xC) : 0;
    if (tv <= 0 || tv > 200000 || tt <= 0 || tt > 200000) continue;
    g_nmWireVert += tv;
    g_nmWireTri += tt / 3;
    if (!draw) continue;
    vi = (int*)((char*)vr + 0x10);
    ti = (int*)((char*)tr + 0x10);
    for (j = 0; j + 2 < tt; j += 3) {
      V3 a, b, c;
      int ia = ti[j], ib = ti[j + 1], ic = ti[j + 2];
      if (multi) { ia &= 0xFFF; ib &= 0xFFF; ic &= 0xFFF; }
      if (ia < 0 || ib < 0 || ic < 0 || ia >= tv || ib >= tv || ic >= tv) continue;
      a.x = vi[ia * 3] * 0.001f; a.y = vi[ia * 3 + 1] * 0.001f + 0.05f; a.z = vi[ia * 3 + 2] * 0.001f;
      b.x = vi[ib * 3] * 0.001f; b.y = vi[ib * 3 + 1] * 0.001f + 0.05f; b.z = vi[ib * 3 + 2] * 0.001f;
      c.x = vi[ic * 3] * 0.001f; c.y = vi[ic * 3 + 1] * 0.001f + 0.05f; c.z = vi[ic * 3 + 2] * 0.001f;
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
  }
  if (draw && g_bNI) flush_mesh_to("vis_navmesh", 15, tri, g_nmObj, &g_nmObjN, 16);
  if (draw) elog("vis: navmesh wire tris=%d verts=%d meshes=%d", g_nmWireTri, g_nmWireVert, g_nmObjN);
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
  for (i = 1; i <= 15; i++) if (!g_matSlot[i]) mat_for(i);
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

/* 玩家坐标记录点：导出给 navfix，用来在记录位置直接造蹲守点
 * （用户站在箱子顶/路口记一条，人机就会把那里当目标走过去）。 */
int editor_pm_count(void) {
  return g_pmN;
}

int editor_pm_get(int idx, float* x, float* y, float* z) {
  if (idx < 0 || idx >= g_pmN) return 0;
  if (x) *x = g_pmP[idx].x;
  if (y) *y = g_pmP[idx].y;
  if (z) *z = g_pmP[idx].z;
  return 1;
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

static P nm_make_mesh(const char* path, int* nvOut, int* ntOut) {
  FILE* f;
  long sz;
  unsigned char* buf;
  unsigned ver, jl, nv, nt;
  P mesh, av, ai;
  if (!g_meshCls || !g_vec3Cls || !g_i32Cls || !x_object_new || !x_array_new) {
    elog("nm: mesh classes missing");
    return 0;
  }
  f = fopen(path, "rb");
  if (!f) { elog("nm: open fail %s", path); return 0; }
  fseek(f, 0, SEEK_END); sz = ftell(f); fseek(f, 0, SEEK_SET);
  if (sz < 32 || sz > 64L * 1024 * 1024) { fclose(f); elog("nm: bad size %ld", sz); return 0; }
  buf = (unsigned char*)malloc((size_t)sz);
  if (!buf) { fclose(f); return 0; }
  if (fread(buf, 1, (size_t)sz, f) != (size_t)sz) { fclose(f); free(buf); elog("nm: read fail"); return 0; }
  fclose(f);
  if (memcmp(buf, "UCFN", 4) != 0) { free(buf); elog("nm: bad magic"); return 0; }
  ver = *(unsigned*)(buf + 4);
  jl  = *(unsigned*)(buf + 8);
  nv  = *(unsigned*)(buf + 12);
  nt  = *(unsigned*)(buf + 16);
  if (ver != 2 || jl > 4096 || !nv || !nt || nv > 2000000 || nt > 4000000) {
    free(buf); elog("nm: bad header ver=%u nv=%u nt=%u", ver, nv, nt); return 0;
  }
  if ((long)(20 + jl) + (long)nv * 12 + (long)nt * 12 > sz) { free(buf); elog("nm: truncated"); return 0; }
  {
    float* verts = (float*)(buf + 20 + jl);
    unsigned* tris = (unsigned*)(buf + 20 + jl + (long)nv * 12);
    mesh = x_object_new(g_meshCls);
    if (!mesh) { free(buf); elog("nm: mesh alloc fail"); return 0; }
    ((mesh_ctor_t)RVA(R_MESH_CTOR))(mesh, 0);
    av = x_array_new(g_vec3Cls, nv);
    ai = x_array_new(g_i32Cls, (unsigned)nt * 3);
    if (!av || !ai) { free(buf); elog("nm: array alloc fail"); return 0; }
    /* 长度必须完全一致：元素类型不对时 il2cpp 可能给更小的数组，memcpy 会越界写坏堆 */
    if (*(int*)((char*)av + 0xC) != (int)nv || *(int*)((char*)ai + 0xC) != (int)nt * 3) {
      free(buf); elog("nm: array len mismatch"); return 0;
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
      elog("nm: mesh check vc=%d tris=%d (wrote %d/%d)", vc, tn, (int)nv, (int)nt * 3);
    }
    if (g_nmVerts) free(g_nmVerts);
    if (g_nmTris) free(g_nmTris);
    g_nmVerts = (float*)malloc((size_t)nv * 12);
    g_nmTris = (unsigned*)malloc((size_t)nt * 12);
    if (g_nmVerts) memcpy(g_nmVerts, verts, (size_t)nv * 12);
    if (g_nmTris) memcpy(g_nmTris, tris, (size_t)nt * 12);
    g_nmVN = (int)nv;
    g_nmTN = (int)nt;
    *nvOut = (int)nv;
    *ntOut = (int)nt;
  }
  free(buf);
  return mesh;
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

void nm_load_tick(void) {
  static P lastAstar, graph;
  static int stage, wait;
  static char done[160];
  P a = navfix_astar();
  char dir[160], path[MAX_PATH];
  if (a != lastAstar) { lastAstar = a; done[0] = 0; stage = 0; graph = 0; wait = 0; navfix_navmesh_reset(); }
  if (!a || !g_packRoot[0]) return;
  if (g_mapDirName[0]) snprintf(dir, sizeof dir, "%s", g_mapDirName);
  else if (g_packName[0]) snprintf(dir, sizeof dir, "%s", g_packName);
  else return;
  /* 成品档：dir 只有图名（<图>），可走面在 <图>\edit\ 里 —— 和 markers 同一套。
   * 编辑中档 g_packName 本身就带 \edit，这里不要重复加。 */
  if (g_navSearch) {
    size_t dl = strlen(dir);
    if (dl < 5 || _stricmp(dir + dl - 5, "\\edit") != 0)
      snprintf(dir + dl, sizeof(dir) - dl, "\\edit");
  }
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
    if (nm_init_navmesh_nodes(graph) > 0) {
      elog("nm: 可走面寻路节点已初始化");
      bot_rebind_after_apply();
    } else {
      elog("nm: 面网节点初始化失败，摘回只显示");
      navfix_detach_graph(graph);
    }
    stage = 2;
    return;
  }
  if (stage == 0) {
    int nv = 0, nt = 0;
    P mesh;
    if (!strcmp(dir, done)) return;
    /* 图文件夹里的可走面统一叫 navmesh.bin（和 ucf_paths.NAVMESH 同一个约定）；
     * 早期离线烘的是 navmesh_auto.bin，仍然认，老包不用改名。 */
    snprintf(path, sizeof path, "%s\\%s\\navmesh.bin", g_packRoot, dir);
    if (GetFileAttributesA(path) == INVALID_FILE_ATTRIBUTES) {
      snprintf(path, sizeof path, "%s\\%s\\navmesh_auto.bin", g_packRoot, dir);
      if (GetFileAttributesA(path) == INVALID_FILE_ATTRIBUTES) return;
    }
    snprintf(done, sizeof done, "%s", dir);
    elog("nm: loading %s", path);
    mesh = nm_make_mesh(path, &nv, &nt);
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
    graph = navfix_add_navmesh_graph(mesh);
    if (!graph) { elog("nm: graph create failed"); stage = 2; return; }
    /* 2026-12-02：开关开着就让 A* 自己扫这张面图。扫出节点 = 真能寻路；
     * 扫不出来再退回只显示（点图不受影响）。 */
    if (cfg_bool("nm_path", 1) && navfix_scan_navmesh(graph)) {
      elog("nm: 可走面已接入寻路 tiles=%d tris=%d",
           graph ? *(int*)((char*)graph + 0xC8) : -1, nm_tile_tris(graph));
      stage = 1;   /* 等 PathProcessor 就绪后初始化节点 */
      return;
    } else {
      P av = nm_int3_array(g_nmVerts, g_nmVN);
      P ai = x_array_new(g_i32Cls, (unsigned)g_nmTN * 3);
      if (av && ai && *(int*)((char*)ai + 0xC) == g_nmTN * 3) {
        memcpy((char*)ai + 0x10, g_nmTris, (size_t)g_nmTN * 12);
        nm_force_tile(graph, av, ai);
        nm_log_tile("after force", graph);
        /* 显示用面图已就绪：tiles/tris 打出来，进图看日志就知道面图有没有装上 */
        elog("nm: 显示用面图已就绪 tiles=%d tris=%d（只显示，寻路走点图）",
             graph ? *(int*)((char*)graph + 0xC8) : -1, nm_tile_tris(graph));
      } else {
        elog("nm: arrays bad (av=%p ai=%p)", av, ai);
      }
    }
    stage = 2;
    return;
  }
}
