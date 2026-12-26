// navfix.c - A* navmesh / point graph plumbing for the hidden map.
// 2026-11-15: exit gate + main-thread il2cpp.
// 2026-12-05: removed runtime auto waypoint / crouch / ghost guard area generation.
#include <windows.h>
#include <stdio.h>
#include <string.h>
#include <stdarg.h>
#include <math.h>
#include "cfg.h"
#include "ucf_api.h"



/* shared quit gate: set from WndProc / DllMain, polled by every worker thread */
volatile LONG g_appQuit = 0;

static HMODULE g_ga;
static char g_log[MAX_PATH];

static void nlog(const char* fmt, ...) {
  FILE* f = fopen(g_log, "a");
  if (!f) return;
  SYSTEMTIME st; GetLocalTime(&st);
  fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d [nav] ", st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
  va_list ap; va_start(ap, fmt); vfprintf(f, fmt, ap); va_end(ap);
  fprintf(f, "\n"); fclose(f);
}


#define RVA(x) ((void*)((char*)g_ga + (unsigned)(x)))

typedef unsigned char (*raycast_t)(V3, V3, void*, float, int, void*);
typedef void (*ctor_str_t)(P, P, void*);
typedef P    (*get_tr_t)(P, void*);
typedef void (*set_pos_t)(P, V3, void*);
typedef void (*set_parent_t)(P, P, unsigned char, void*);
typedef void (*set_active_t)(P, unsigned char, void*);
typedef void (*scan_t)(P, void*);
typedef P    (*addcomp_t)(P, P, void*);

static P g_astarCls;

/* UnityEngine.Object.m_CachedPtr; 0 means the native object was destroyed. */
static int n_live(P o) { return o && *(P*)((char*)o + 0x8) != 0; }
static void wfield(P o, int off, P v) {
  if (i_wbarrier) i_wbarrier(o, (char*)o + off, v);
  *(P*)((char*)o + off) = v;
}

/* Keep bots frozen while the graph is being rebuilt: bots that update against an
 * empty graph throw NRE every frame (the 1000+ Bot.Update lines in Player.log). */
static P astar_active(void) {
  if (!g_astarCls) return 0;
  static P f = 0;
  if (!f) f = i_class_get_field_from_name(g_astarCls, "active");
  if (!f) return 0;
  P v = 0;
  i_field_static_get_value(f, &v);
  return n_live(v) ? v : 0;
}

/* editor.c 用：拿 AstarPath.active（grow 模式要它的 pathProcessor 来阻塞寻路） */
P navfix_astar(void) { return astar_active(); }

static P point_graph(P astar) {
  if (!n_live(astar)) return 0;
  P data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  P graphs = *(P*)((char*)data + 0x20);
  if (!graphs) return 0;
  int n = *(int*)((char*)graphs + 0xC);
  P pg = 0;
  for (int i = 0; i < n; i++) {
    P g = *(P*)((char*)graphs + 0x10 + i*4);
    if (!g) continue;
    P k = *(P*)g;
    const char* cn = k ? i_class_get_name(k) : 0;
    if (cn && strcmp(cn, "PointGraph") == 0) pg = g;
  }
  return pg;
}

/* ---- 2026-11-27：给「纯面图」现场补一张 PointGraph ---------------------------
 * 胜利广场 / 死亡擂台 的场景 A* 里只有 NavMeshGraph，连 PointGraph 对象都没有：
 * 插件没有 AddNode 的地方，控制台也就没法给它们画点。
 * 这里手工造一张 0 节点的 PointGraph 挂进 AstarData.graphs，再让这张图自己 Scan 一次。
 * 为什么不走 AstarData.AddGraph(Type)：A* 4.x 里它先按 serialized 的 graphTypes 找类型，
 * 纯面图那一项是空的，大概率直接返回 null（而且 string/Type 两个 overload 同名同参数个数，
 * 用 class_get_method_from_name 取不准）。手工挂数组不用赌这些。
 * 造失败只记日志 + 返回 0，调用方按「没有点图」的老路走；一张图只试一次（换图 navfix_pg_reset）。 */
static P g_pgCls;
static P g_pgNavCls;
static int g_pgTried;
static int g_pgDead;

void navfix_pg_reset(void) { g_pgTried = 0; }

static P pg_class_from_assemblies(void) {
  int na = 0, i;
  P arr = i_domain_get_assemblies ? i_domain_get_assemblies(i_domain_get(), &na) : 0;
  if (!arr) return 0;
  for (i = 0; i < na; i++) {
    P asm_ = *(P*)((char*)arr + 0x10 + i*4);
    P img = (asm_ && i_assembly_get_image) ? i_assembly_get_image(asm_) : 0;
    P c;
    if (!img) continue;
    c = i_class_from_name(img, "", "PointGraph");
    if (!c) c = i_class_from_name(img, "Pathfinding", "PointGraph");
    if (c) return c;
  }
  return 0;
}

P navfix_add_point_graph(void) {
  P astar, data, old, elem, neu, pg, nm, scanM;
  int n;
  void* excp = 0;
  astar = astar_active();
  if (!n_live(astar)) return 0;
  pg = point_graph(astar);
  if (pg) return pg;                       /* 本来就有：不重复造 */
  if (g_pgDead || g_pgTried) return 0;
  data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  g_pgTried = 1;
  if (!g_pgCls) g_pgCls = pg_class_from_assemblies();
  if (!g_pgCls) { g_pgDead = 1; nlog("pointgraph: class PointGraph not found"); return 0; }
  old = *(P*)((char*)data + 0x20);
  n = old ? *(int*)((char*)old + 0xC) : 0;
  if (n < 0 || n > 15) { g_pgDead = 1; nlog("pointgraph: bad graph count %d", n); return 0; }
  /* 数组元素类型必须是 NavGraph：从现有数组的 klass 取；一个图都没有时退到 PointGraph 的父类 */
  elem = (old && n > 0 && i_class_get_element_class)
         ? i_class_get_element_class(*(P*)old) : 0;
  if (!elem) elem = i_class_get_parent(g_pgCls);
  if (!elem || !i_array_new || !g_pgCls) {
    g_pgDead = 1; nlog("pointgraph: element class missing");
    return 0;
  }
  neu = i_array_new(elem, (unsigned)(n + 1));
  pg = i_object_new(g_pgCls);
  if (!neu || !pg) { g_pgDead = 1; nlog("pointgraph: alloc failed"); return 0; }
  if (n > 0) memcpy((char*)neu + 0x10, (char*)old + 0x10, (size_t)n * 4);
  wfield(pg, 0x08, astar);                        /* NavGraph.active */
  nm = i_string_new("UCF PointGraph");
  if (nm) wfield(pg, 0x2C, nm);                   /* NavGraph.name */
  *(unsigned*)((char*)pg + 0x28) = (unsigned)n;   /* graphIndex */
  *(float*)((char*)pg + 0xC0) = 2.1f;             /* PointGraph.maxDistance（运输船同款） */
  *(unsigned char*)((char*)pg + 0xD0) = 0;        /* raycast */
  *(P*)((char*)pg + 0xE8) = 0;                    /* nodes */
  *(int*)((char*)pg + 0xEC) = 0;                  /* nodeCount */
  *(P*)((char*)neu + 0x10 + n*4) = pg;
  wfield(data, 0x20, neu);                        /* AstarData.graphs = 新数组 */
  /* 让这张空图自己 Scan 一次（NavGraph.Scan()，0 参）：nodes / lookupTree 建起来，
   * 之后 PointGraph.AddNode 才有地方落。失败不影响「图已挂上」这个事实，只记一笔。 */
  if (!g_pgNavCls) g_pgNavCls = i_class_get_parent(g_pgCls);
  scanM = i_class_get_method_from_name(g_pgCls, "Scan", 0);
  if (!scanM && g_pgNavCls) scanM = i_class_get_method_from_name(g_pgNavCls, "Scan", 0);
  if (scanM && i_runtime_invoke) {
    i_runtime_invoke(scanM, pg, 0, &excp);
    if (excp) nlog("pointgraph: Scan() threw (graph still added)");
  } else {
    nlog("pointgraph: Scan() not found (graph added, unscanned)");
  }
  nlog("pointgraph: created -> graphs %d -> %d, nodes %d",
       n, n + 1, *(int*)((char*)pg + 0xEC));
  return pg;
}


/* ---- 2026-11-28：离线烘焙的可走面 -> 运行时 NavMeshGraph --------------------
 * 文件 UCFN v2：'UCFN' + u32 ver + u32 jsonLen + u32 nv + u32 nt
 *               + json(nv+nt 等) + verts(f32x3) + tris(u32x3)
 * 做法：建 UnityEngine.Mesh（set_vertices / set_triangles）
 *       -> 建 Pathfinding.NavMeshGraph（sourceMesh 指过去、scale=1）
 *       -> 挂进 AstarData.graphs -> Scan()
 * 任何一步失败只记日志，不动已有的图；一张图只试一次（换场景 navfix_nm_reset）。
 */
static P g_nmGraphCls;
float g_nmBBox[6];     /* 调用方（editor.c）填：网格包围盒 minX,minY,minZ,maxX,maxY,maxZ */
static P g_navGraph;  /* 我们自己造的面图：navfix_scan_navmesh 成功才挂进 AstarData.graphs */
static P g_navGraphH;  /* GC 句柄：C 静态变量不算 GC 根，不钉住的话图/数组会被回收（12:20 那次闪退） */
void navfix_navmesh_reset(void) {
  if (g_navGraphH && i_gchandle_free) i_gchandle_free(g_navGraphH);
  g_navGraphH = 0;
  g_navGraph = 0;
}

static P nm_class_any(const char* ns, const char* name) {
  int n = 0, i;
  P arr = (i_domain_get_assemblies && i_domain_get) ? i_domain_get_assemblies(i_domain_get(), &n) : 0;
  if (!arr) return 0;
  for (i = 0; i < n; i++) {
    P a = *(P*)((char*)arr + 0x10 + i * 4);
    P img, c;
    if (!a) continue;
    img = i_assembly_get_image ? i_assembly_get_image(a) : 0;
    if (!img) continue;
    c = i_class_from_name(img, ns, name);
    if (c) return c;
    c = i_class_from_name(img, "", name);
    if (c) return c;
  }
  return 0;
}





/* ---- 2026-11-28 v2：把已经建好的 Mesh 挂成 NavMeshGraph（不做 Mesh、不扫图）----
 * 拆开是因为第一版在 navfix_load_navmesh 里一口气做完全部事，进游戏直接闪退，
 * 日志里只看到进了 GameAssembly 就没了。拆成"建 Mesh -> 挂图 -> 扫图"三步，
 * 每步之间打日志，崩了能一眼看出停在哪一步。 */
static void nm_log_exc(const char* tag, void* exc);

/* 找 0 参构造函数：先按名字找，找不到就遍历方法表（dump 里没列 ctor） */
static P nm_find_ctor(P cls) {
  P m = i_class_get_method_from_name ? i_class_get_method_from_name(cls, ".ctor", 0) : 0;
  void* it = 0;
  if (m) return m;
  if (!i_class_get_methods || !i_method_get_name) return 0;
  while ((m = i_class_get_methods(cls, &it)) != 0) {
    const char* n = i_method_get_name(m);
    if (n && !strcmp(n, ".ctor")) {
      if (!i_method_get_param_count || i_method_get_param_count(m) == 0) return m;
    }
  }
  return 0;
}

P navfix_add_navmesh_graph(P mesh) {
  P astar, data, old, elem, neu, g, nm;
  int n, i;
  if (!mesh) return 0;
  astar = astar_active();
  if (!n_live(astar)) { nlog("nm: no AstarPath.active"); return 0; }
  data = *(P*)((char*)astar + 0x10);
  if (!data) { nlog("nm: AstarData null"); return 0; }
  old = *(P*)((char*)data + 0x20);
  n = old ? *(int*)((char*)old + 0xC) : 0;
  if (n < 0 || n > 15) { nlog("nm: bad graph count %d", n); return 0; }
  for (i = 0; i < n; i++) {
    P gg = *(P*)((char*)old + 0x10 + i * 4);
    const char* cn = gg ? i_class_get_name(*(P*)gg) : 0;
    if (cn && strstr(cn, "NavMeshGraph")) { nlog("nm: already has NavMeshGraph, skip"); return 0; }
  }
  if (!g_nmGraphCls) g_nmGraphCls = nm_class_any("Pathfinding", "NavMeshGraph");
  if (!g_nmGraphCls) { nlog("nm: NavMeshGraph class missing"); return 0; }
  elem = (old && n > 0 && i_class_get_element_class) ? i_class_get_element_class(*(P*)old) : 0;
  if (!elem && i_class_get_parent) elem = i_class_get_parent(g_nmGraphCls);
  if (!elem) { nlog("nm: element class missing"); return 0; }
  neu = i_array_new(elem, (unsigned)(n + 1));
  g = i_object_new(g_nmGraphCls);
  if (!neu || !g) { nlog("nm: graph alloc fail"); return 0; }
  {
    /* NavmeshBase 的 ctor 会建 navmeshUpdateData / nodeRecyclingHashBuffer；
     * 不跑 ctor 的话 ReplaceTile 里会 NRE（2026-11-28 实测）。 */
    P ctor = nm_find_ctor(g_nmGraphCls);
    if (ctor && i_runtime_invoke) {
      void* e = 0;
      i_runtime_invoke(ctor, g, 0, &e);
      if (e) nm_log_exc("ctor", e);
      nlog("nm: graph ctor %s", e ? "threw" : "ok");
    } else {
      nlog("nm: graph ctor not found");
    }
  }
  if (n > 0) memcpy((char*)neu + 0x10, (char*)old + 0x10, (size_t)n * 4);
  wfield(g, 0x08, astar);
  *(unsigned char*)((char*)g + 0x24) = 1;          /* open */
  *(unsigned*)((char*)g + 0x28) = (unsigned)n;     /* graphIndex */
  nm = i_string_new("UCF NavMesh (baked)");
  if (nm) wfield(g, 0x2C, nm);
  wfield(g, 0xF8, mesh);                            /* sourceMesh */
  *(float*)((char*)g + 0xFC) = 0.0f;
  *(float*)((char*)g + 0x100) = 0.0f;
  *(float*)((char*)g + 0x104) = 0.0f;
  *(float*)((char*)g + 0x108) = 0.0f;
  *(float*)((char*)g + 0x10C) = 0.0f;
  *(float*)((char*)g + 0x110) = 0.0f;
  *(float*)((char*)g + 0x114) = 1.0f;              /* scale */
  *(unsigned char*)((char*)g + 0x118) = 1;         /* recalculateNormals：运行时 Mesh 没有法线，让 A* 自己算 */
  /* 2026-11-28：把面图的包围盒写进 forcedBoundsSize。不写的话 Scan 按 0 边界裁三角形，
   * 结果就是 tiles=1 但里面 0 个三角形（实测）。 */
  if (g_nmBBox[3] > g_nmBBox[0] && g_nmBBox[5] > g_nmBBox[2]) {
    float sx = g_nmBBox[3] - g_nmBBox[0] + 2.0f;
    float sy = g_nmBBox[4] - g_nmBBox[1] + 4.0f;
    float sz = g_nmBBox[5] - g_nmBBox[2] + 2.0f;
    *(float*)((char*)g + 0xB8) = sx;
    *(float*)((char*)g + 0xBC) = sy;
    *(float*)((char*)g + 0xC0) = sz;
    nlog("nm: forcedBoundsSize=%.1f x %.1f x %.1f", sx, sy, sz);
  }
  /* 2026-11-28：这个函数只负责建图，不挂 AstarData.graphs。
   * 挂着但不完整（没有节点/邻接）会让 A* 的最近节点查询踩空。
   * 2026-12-02 起改由 navfix_scan_navmesh 挂进去并 Scan，扫出节点才算数。 */
  g_navGraph = g;
  if (i_gchandle_new) g_navGraphH = (P)i_gchandle_new(g, 0);   /* 句柄是 uint32，这里按 P 存 */
  nlog("nm: graph created (pending attach/scan) cls=%s src=%p mesh=%p gc=%p",
       i_class_get_name(*(P*)g), *(P*)((char*)g + 0xF8), mesh, g_navGraphH);
  return g;
}

/* 把托管异常打成一行：类名 + ToString()（只留 ASCII，够看原因） */
static void nm_log_exc(const char* tag, void* exc) {
  P cls, m, s;
  void* e2 = 0;
  if (!exc) return;
  cls = *(P*)exc;
  nlog("nm: %s threw %s", tag, cls ? i_class_get_name(cls) : "?");
  if (!cls || !i_class_get_method_from_name || !i_runtime_invoke) return;
  m = i_class_get_method_from_name(cls, "ToString", 0);
  if (!m && i_class_get_parent) m = i_class_get_method_from_name(i_class_get_parent(cls), "ToString", 0);
  if (!m) return;
  s = i_runtime_invoke(m, exc, 0, &e2);
  if (s && !e2) {
    int len = *(int*)((char*)s + 8);
    const unsigned short* ch = (const unsigned short*)((char*)s + 12);
    char buf[220];
    int i, n = len < 200 ? len : 200;
    for (i = 0; i < n; i++) {
      unsigned short c = ch[i];
      buf[i] = (c >= 32 && c < 127) ? (char)c : '?';
    }
    buf[i] = 0;
    nlog("nm: %s msg: %s", tag, buf);
  }
}

/* 兜底：不走 Mesh，直接把顶点/三角形塞进第一块 tile（ReplaceTile(x,z,Int3[],int[])）。
 * editor.c 负责把 float 顶点转成 Int3[]（毫米），这里只负责调用。 */
/* 2026-11-28：用 A* 自己的 Scan 重建连接（距离 <= maxDist 且射线不被挡才连）。
 * 等于让游戏物理判断"这条边能不能过去"，把贴着墙/栏杆的死边自动剔掉。 */
int navfix_pg_rescan(P pg, float maxDist) {
  P m;
  void* exc = 0;
  if (!pg) return 0;
  *(float*)((char*)pg + 0xC0) = maxDist;    /* PointGraph.maxDistance */
  *(unsigned char*)((char*)pg + 0xD0) = 1;  /* raycast：连接要做线检测 */
  m = i_class_get_method_from_name(*(P*)pg, "Scan", 0);
  if (!m && i_class_get_parent)
    m = i_class_get_method_from_name(i_class_get_parent(*(P*)pg), "Scan", 0);
  if (!m || !i_runtime_invoke) { nlog("rescan: Scan not found"); return 0; }
  i_runtime_invoke(m, pg, 0, &exc);
  if (exc) { nlog("rescan: Scan threw"); return 0; }
  nlog("rescan: ok maxDist=%.1f", maxDist);
  return 1;
}


/* 把我们的图挂进 AstarData.graphs（Scan 前必须先挂上，否则 NavGraph.Scan 会抛） */
int navfix_attach_graph(P g) {
  P astar, data, old, elem, neu;
  int n;
  if (!g) return 0;
  astar = astar_active();
  if (!n_live(astar)) return 0;
  data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  old = *(P*)((char*)data + 0x20);
  n = old ? *(int*)((char*)old + 0xC) : 0;
  elem = (old && n > 0) ? i_class_get_element_class(*(P*)old) : i_class_get_parent(*(P*)g);
  /* AstarData.graphs 的元素类型是 NavGraph，不是 NavmeshBase；
   * 空图列表时从 NavMeshGraph 往上退一层会退成 NavmeshBase，类型不对。 */
  if (!old || n <= 0) {
    P navCls = nm_class_any("Pathfinding", "NavGraph");
    if (navCls) elem = navCls;
  }
  if (!elem) return 0;
  neu = i_array_new(elem, (unsigned)(n + 1));
  if (!neu) return 0;
  if (n > 0) memcpy((char*)neu + 0x10, (char*)old + 0x10, (size_t)n * 4);
  *(P*)((char*)neu + 0x10 + n * 4) = g;
  *(unsigned*)((char*)g + 0x28) = (unsigned)n;
  wfield(data, 0x20, neu);
  nlog("nm: 面图已挂进 AstarData.graphs（%d -> %d 张）", n, n + 1);
  return 1;
}

/* 把我们的图从 AstarData.graphs 里摘掉（Scan 出空 tile 时回退用） */
int navfix_detach_graph(P g) {
  P astar, data, old, neu;
  int n, i, k = 0;
  if (!g) return 0;
  astar = astar_active();
  if (!n_live(astar)) return 0;
  data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  old = *(P*)((char*)data + 0x20);
  n = old ? *(int*)((char*)old + 0xC) : 0;
  if (n <= 0) return 0;
  neu = i_array_new(i_class_get_element_class(*(P*)old), (unsigned)n);
  if (!neu) return 0;
  for (i = 0; i < n; i++) {
    P gg = *(P*)((char*)old + 0x10 + i * 4);
    if (gg != g) *(P*)((char*)neu + 0x10 + (k++) * 4) = gg;
  }
  if (k == n) return 0;
  /* 数组长度要改：按 k 重开一个 */
  {
    P neu2 = i_array_new(i_class_get_element_class(*(P*)old), (unsigned)k);
    if (!neu2) return 0;
    for (i = 0; i < k; i++) *(P*)((char*)neu2 + 0x10 + i * 4) = *(P*)((char*)neu + 0x10 + i * 4);
    wfield(data, 0x20, neu2);
  }
  nlog("nm: 已把面图摘出 AstarData.graphs（剩 %d 张）", k);
  return 1;
}

int navfix_replace_tile(P g, P vertsArr, P trisArr) {
  P m;
  int x = 0, z = 0;
  void* args[4];
  void* exc = 0;
  if (!g || !vertsArr || !trisArr) return 0;
  m = i_class_get_method_from_name(*(P*)g, "ReplaceTile", 4);
  if (!m && i_class_get_parent)
    m = i_class_get_method_from_name(i_class_get_parent(*(P*)g), "ReplaceTile", 4);
  if (!m || !i_runtime_invoke) { nlog("nm: ReplaceTile not found"); return 0; }
  args[0] = &x; args[1] = &z; args[2] = vertsArr; args[3] = trisArr;
  i_runtime_invoke(m, g, args, &exc);
  if (exc) { nm_log_exc("ReplaceTile", exc); return 0; }
  nlog("nm: ReplaceTile ok");
  return 1;
}

int navfix_attach_graph(P g);
int navfix_detach_graph(P g);

/* 沿类继承链找方法：NavMeshGraph 的 Scan 在 NavGraph 上，隔了两层。 */
static P nm_method_up(P cls, const char* name, int argc) {
  int depth = 0;
  while (cls && depth++ < 8) {
    P m = i_class_get_method_from_name ? i_class_get_method_from_name(cls, name, argc) : 0;
    if (m) return m;
    cls = i_class_get_parent ? i_class_get_parent(cls) : 0;
  }
  return 0;
}

/* 数 tile 里的 TriangleMeshNode 总数：0 = Scan 没建出节点，不能寻路。 */
static int nm_tile_node_count(P g) {
  P tiles = *(P*)((char*)g + 0xD0);
  int n = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  int i, total = 0;
  for (i = 0; i < n && i < 4096; i++) {
    P t = *(P*)((char*)tiles + 0x10 + i * 4);
    P nodes = t ? *(P*)((char*)t + 0x24) : 0;
    total += nodes ? *(int*)((char*)nodes + 0xC) : 0;
  }
  return total;
}

/* 2026-12-02：把面图真正接进 A* 寻路。
 * 顺序：挂进 AstarData.graphs -> NavGraph.Scan()（A* 自己按 sourceMesh 生成
 * tiles / TriangleMeshNode / 邻接 / bbTree）-> 检查节点数。
 * 任何一步失败都摘回 AstarData.graphs 外，调用方继续走只显示的兜底。 */
int navfix_scan_navmesh(P g) {
  P m;
  void* exc = 0;
  int ntile, nnodes;
  if (!g) return 0;
  if (!navfix_attach_graph(g)) { nlog("nm: attach failed"); return 0; }
  m = nm_method_up(*(P*)g, "Scan", 0);
  if (!m || !i_runtime_invoke) {
    nlog("nm: Scan not found");
    navfix_detach_graph(g);
    return 0;
  }
  nlog("nm: Scan start (sourceMesh=%p)", *(P*)((char*)g + 0xF8));
  i_runtime_invoke(m, g, 0, &exc);
  if (exc) {
    nm_log_exc("Scan", exc);
    navfix_detach_graph(g);
    return 0;
  }
  {
    P tiles = *(P*)((char*)g + 0xD0);
    ntile = tiles ? *(int*)((char*)tiles + 0xC) : 0;
    /* 诊断：tile 里到底有没有 tris/verts；0 的话说明 Scan 没把网格铺进 tile。 */
    if (ntile > 0) {
      P t0 = *(P*)((char*)tiles + 0x10);
      P tr = t0 ? *(P*)((char*)t0 + 0x8) : 0;
      P vr = t0 ? *(P*)((char*)t0 + 0xC) : 0;
      P nd = t0 ? *(P*)((char*)t0 + 0x24) : 0;
      nlog("nm: Scan tile0 tris=%d verts=%d nodes=%d",
           tr ? *(int*)((char*)tr + 0xC) : -1,
           vr ? *(int*)((char*)vr + 0xC) : -1,
           nd ? *(int*)((char*)nd + 0xC) : -1);
    }
  }
  nnodes = nm_tile_node_count(g);
  nlog("nm: Scan ok tiles=%d tileX=%d tileZ=%d nodes=%d src=%p",
       ntile, *(int*)((char*)g + 0xC8), *(int*)((char*)g + 0xCC),
       nnodes, *(P*)((char*)g + 0xF8));
  if (ntile <= 0 || nnodes <= 0) {
    nlog("nm: Scan 结果为空，摘回只显示");
    navfix_detach_graph(g);
    return 0;
  }
  return 1;
}

/* 2026-12-02：点图 <-> 面网跨图连接。
 * 面网扫完后，把每个点图连通块里离面网最近的那个点接到最近的面网节点上。
 * 用 A* 自己的 GraphNode.AddConnection，双向；和新寂静村 NodeLink 的做法一致。 */
int navfix_our_navmesh_ready(void) {
  return g_navGraph && nm_tile_node_count(g_navGraph) > 0;
}

P navfix_nearest_navmesh_node(const V3* p, float maxDist, float* outDist) {
  P tiles, best = 0;
  int ntile, i, j;
  float bestD;
  if (!g_navGraph || !p) return 0;
  tiles = *(P*)((char*)g_navGraph + 0xD0);
  ntile = tiles ? *(int*)((char*)tiles + 0xC) : 0;
  bestD = maxDist * maxDist;
  for (i = 0; i < ntile && i < 4096; i++) {
    P t = *(P*)((char*)tiles + 0x10 + i * 4);
    P nodes = t ? *(P*)((char*)t + 0x24) : 0;
    int nn = nodes ? *(int*)((char*)nodes + 0xC) : 0;
    for (j = 0; j < nn; j++) {
      P nd = *(P*)((char*)nodes + 0x10 + j * 4);
      float dx, dy, dz, d;
      if (!nd) continue;
      if (!(*(unsigned*)((char*)nd + 0x0C) & 1u)) continue;
      dx = (float)*(int*)((char*)nd + 0x14) * 0.001f - p->x;
      dy = (float)*(int*)((char*)nd + 0x18) * 0.001f - p->y;
      dz = (float)*(int*)((char*)nd + 0x1C) * 0.001f - p->z;
      d = dx * dx + dy * dy + dz * dz;
      if (d < bestD) { bestD = d; best = nd; }
    }
  }
  if (best && outDist) *outDist = sqrtf(bestD);
  return best;
}

int navfix_connect_nodes(P a, P b, unsigned cost) {
  P m;
  void* exc = 0;
  void* args[3];
  int shape = 0;
  if (!a || !b || a == b || !i_runtime_invoke) return 0;
  m = nm_method_up(*(P*)a, "AddConnection", 2);
  if (m) {
    args[0] = b;
    args[1] = &cost;
    i_runtime_invoke(m, a, args, &exc);
    if (exc) { nm_log_exc("AddConnection", exc); return 0; }
    return 1;
  }
  m = nm_method_up(*(P*)a, "AddConnection", 3);
  if (!m) { nlog("nmlink: AddConnection not found"); return 0; }
  args[0] = b;
  args[1] = &cost;
  args[2] = &shape;
  i_runtime_invoke(m, a, args, &exc);
  if (exc) { nm_log_exc("AddConnection3", exc); return 0; }
  return 1;
}

/* 2026-11-27：纯面图补完点图以后，把这张图的可走面（NavMeshGraph）从 A* 里摘掉。
 * 不摘的话人机取「脚下最近节点」永远落在三角网上（A* 多图共存时不会跨图连边），
 * 画的点等于没画。用 A* 官方的 AstarData.RemoveGraph 路线，失败只记日志。
 * 只在「本图的 PointGraph 是我们现场补的」时候调用，正常图永远不碰。 */
int navfix_drop_navmesh(void) {
  P astar = astar_active();
  P data, graphs, cls, m, g = 0;
  int n, i;
  void* args[1];
  void* exc = 0;
  if (!n_live(astar)) return 0;
  data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  graphs = *(P*)((char*)data + 0x20);
  n = graphs ? *(int*)((char*)graphs + 0xC) : 0;
  for (i = 0; i < n; i++) {
    P gg = *(P*)((char*)graphs + 0x10 + i * 4);
    const char* cn = gg ? i_class_get_name(*(P*)gg) : 0;
    if (cn && strstr(cn, "NavMesh")) { g = gg; break; }
  }
  if (!g) return 0;                       /* 没可走面：没什么可摘的 */
  cls = *(P*)data;                        /* AstarData 的运行时类 */
  m = i_class_get_method_from_name ? i_class_get_method_from_name(cls, "RemoveGraph", 1) : 0;
  if (!m || !i_runtime_invoke) { nlog("navmesh: RemoveGraph 没找到，可走面保留"); return 0; }
  args[0] = g;
  i_runtime_invoke(m, data, args, &exc);
  if (exc) { nlog("navmesh: RemoveGraph threw，可走面保留"); return 0; }
  nlog("navmesh: 已摘掉 NavMeshGraph（纯面图改成走补出来的点图）");
  return 1;
}

/* 诊断：把 AstarPath 里每一张图都打出来（类型名 + 关键字段），
 * 用来确认“真实的路点图”到底是哪一张、是不是 PointGraph。 */
void navfix_diag_graphs(void) {
  P a = astar_active();
  if (!a) { nlog("diag: no AstarPath.active"); return; }
  P data = *(P*)((char*)a + 0x10);
  if (!data) { nlog("diag: AstarPath.data null"); return; }
  P graphs = *(P*)((char*)data + 0x20);
  int n = graphs ? *(int*)((char*)graphs + 0xC) : -1;
  nlog("diag: graphs=%d", n);
  for (int i = 0; i < n && i < 10; i++) {
    P g = *(P*)((char*)graphs + 0x10 + i * 4);
    if (!g) { nlog("diag:  [%d] null", i); continue; }
    P k = *(P*)g;
    const char* cn = k ? i_class_get_name(k) : 0;
    nlog("diag:  [%d] %-22s +E8=%p +EC=%-7d +C0=%-7d +D0=%d",
         i, cn ? cn : "?",
         *(P*)((char*)g + 0xE8), *(int*)((char*)g + 0xEC),
         *(int*)((char*)g + 0xC0), *(unsigned char*)((char*)g + 0xD0));
    if (cn && strstr(cn, "NavMesh")) {
      P tiles = *(P*)((char*)g + 0xD0);
      int ntile = tiles ? *(int*)((char*)tiles + 0xC) : 0;
      int nv = 0, ntr = 0;
      if (ntile > 0) {
        P t0 = *(P*)((char*)tiles + 0x10);
        if (t0) {
          P tr = *(P*)((char*)t0 + 0x8), vr = *(P*)((char*)t0 + 0xC);
          ntr = tr ? *(int*)((char*)tr + 0xC) : 0;
          nv = vr ? *(int*)((char*)vr + 0xC) : 0;
        }
      }
      nlog("diag:      tileX=%d tileZ=%d tiles=%d  tile0: verts=%d tris=%d",
           *(int*)((char*)g + 0xC8), *(int*)((char*)g + 0xCC), ntile, nv, ntr);
    }
  }
}

/* ---- NavMeshGraph（A* 烘焙出来的可走面）-------------------------------
 * 偏移来自 dump.cs：NavmeshBase{tileXCount 0xC8, tileZCount 0xCC, tiles 0xD0}
 *                   NavmeshTile{tris 0x8, verts 0xC, nodes 0x24}
 *                   TriangleMeshNode{v0 0x24, v1 0x28, v2 0x2C}
 * Int3 = 3 个 int32，单位 1/1000 m。写出的二进制：
 *   "UCFNM1\0" | int32 nv | int32 nt | int32 verts[nv*3] | int32 tris[nt*3]
 */
static P find_navmesh_graph(P astar) {
  P data, graphs, g = 0;
  int n, i;
  if (!astar) return 0;
  data = *(P*)((char*)astar + 0x10);
  if (!data) return 0;
  graphs = *(P*)((char*)data + 0x20);
  if (!graphs) return 0;
  n = *(int*)((char*)graphs + 0xC);
  for (i = 0; i < n; i++) {
    P gg = *(P*)((char*)graphs + 0x10 + i * 4);
    P k;
    const char* cn;
    if (!gg) continue;
    k = *(P*)gg;
    cn = k ? i_class_get_name(k) : 0;
    if (cn && strstr(cn, "NavMesh")) g = gg;
  }
  return g;
}

/* 导出逻辑移到 editor.c（那里有 Transform / 矩阵的调用约定） */

static P addcomp_cls(P go, P cls) {
  P type, comp;
  if (!go || !cls || !i_class_get_type || !i_type_get_object) return 0;
  type = i_type_get_object(i_class_get_type(cls));
  if (!type) return 0;
  comp = ((addcomp_t)RVA(0x331A90))(go, type, 0);
  return comp;
}

/* ---- 2026-12-01 多人生化模式补齐（storm / level9）----------------------
 * 为什么做：storm 场景（level9.unity）里挂的控制器是 Mode_Nano4，普通终结者的
 *   基类。属性抽取、每 5 回合决斗、红蓝箱这些逻辑全写在子类
 *   Mode_Nano4_Terminator 里，基类不执行，所以 storm 上这几套机制等于没有。
 * 做什么：进图后检查单例。单例还是 Mode_Nano4 时，在同一个 GameObject 上补挂
 *   一个 Terminator 组件，把基类字段整段复制过去，再从 Resources 加载模式资源
 *   和属性资源，最后激活组件让 Awake 覆盖单例，并禁用旧组件。
 * 注意：属性 HUD（HUD_Nano4T_Attribute）storm 场景里没有，NewRoundReset 会抛
 *   一次空引用；属性值和决斗标记在那之前已经写入，逻辑仍然生效。
 * 不做：红蓝箱点位、逃跑点，这些要改地图数据，另算。
 * 失败保护：资源加载失败就直接返回，不激活组件，旧控制器保持原样。
 */
typedef P (*n4_go_t)(P, void*);
typedef void (*n4_active_t)(P, unsigned char, void*);
typedef void (*n4_en_t)(P, unsigned char, void*);
typedef P (*n4_res_t)(P, void*);

static P n4_res_load(const char* path) {
  if (!i_string_new) return 0;
  return ((n4_res_t)RVA(0x3E55D0))(i_string_new(path), 0);   /* Resources.Load */
}

static void nano4t_patch(void) {
  static int tried;
  P cls4, clst, sf, inst, klass, go, nc, asset, realAsset, attrAsset;
  if (tried) return;
  tried = 1;
  /* TypeInfo 是 Il2CppClass* 全局变量；static_fields 在 Il2CppClass + 0x5C */
  cls4 = *(P*)RVA(0xE2CC94);    /* Mode_Nano4_TypeInfo */
  clst = *(P*)RVA(0xE2CCB4);    /* Mode_Nano4_Terminator_TypeInfo */
  if (!cls4 || !clst) { nlog("nano4t: TypeInfo missing"); return; }
  sf = *(P*)((char*)cls4 + 0x5C);
  if (!sf) { nlog("nano4t: static_fields missing"); return; }
  inst = *(P*)sf;               /* Mode_Nano4.instance3 */
  if (!inst) { nlog("nano4t: no Mode_Nano4 instance"); return; }
  klass = *(P*)inst;
  if (klass == clst) { nlog("nano4t: already Terminator, skip"); return; }
  if (klass != cls4) { nlog("nano4t: unknown mode class %p, skip", klass); return; }

  /* 先把资源加载完，失败就不动场景，避免把控制器改成半残状态 */
  asset     = n4_res_load("Data/ModeAsset/Nano");
  realAsset = n4_res_load("Data/ModeAsset/Nano4_Terminator");
  attrAsset = n4_res_load("Data/ModeAsset/Nano4T_AttributeAsset");
  if (!asset || !realAsset || !attrAsset) {
    nlog("nano4t: asset load failed asset=%p real=%p attr=%p", asset, realAsset, attrAsset);
    return;
  }

  go = ((n4_go_t)RVA(0x32CEB0))(inst, 0);   /* Component.get_gameObject */
  if (!go) { nlog("nano4t: gameObject missing"); return; }

  ((n4_active_t)RVA(0x331CF0))(go, 0, 0);   /* 先关 GameObject：AddComponent 不触发 Awake */
  nc = addcomp_cls(go, clst);
  if (!nc) { ((n4_active_t)RVA(0x331CF0))(go, 1, 0); nlog("nano4t: AddComponent failed"); return; }

  /* 基类字段整段搬：ModeBase 从 0x0C 开始，到 Mode_Nano4.isVariant@0xC8 结束。
   * 新组件拿到同一套 UI 引用，Awake 里的 transform.Find 还能再兜一次。 */
  memcpy((char*)nc + 0x0C, (char*)inst + 0x0C, 0xC0);
  *(P*)((char*)nc + 0x74) = asset;          /* ModeBase_Nano.asset */
  *(P*)((char*)nc + 0xCC) = realAsset;      /* Terminator.realAsset */
  *(P*)((char*)nc + 0xD8) = attrAsset;      /* Terminator.attributeAsset */

  ((n4_active_t)RVA(0x331CF0))(go, 1, 0);   /* 激活 -> Awake -> 覆盖 instance3 */
  ((n4_en_t)RVA(0x3253E0))(inst, 0, 0);     /* 旧 Mode_Nano4 停 Update */

  nlog("nano4t: patched go=%p new=%p asset=%p real=%p attr=%p",
       go, nc, asset, realAsset, attrAsset);
}

/* ---- main-thread scene tick (all il2cpp calls happen here) -------------- */
static P g_lastAstar;

static void nav_tick(void) {
  P a;
  unsigned long long t0, t1, t2, t3;
  if (InterlockedCompareExchange(&g_appQuit, 0, 0)) return;
  t0 = ucf_perf_us();
  a = astar_active();
  if (a && a != g_lastAstar) {
    g_lastAstar = a;
    nlog("scene astar=%p (notify editor)", a);
    if (!ucf_user_mode()) { void editor_gc_probe(void); editor_gc_probe(); }   /* gc_probe 调试开关 */
    { void editor_on_scene(void*); editor_on_scene((void*)a); }
    { void rf035_on_scene(void*); rf035_on_scene((void*)a); }   /* RF035：换图清点光源状态，下一次 tick 按材质认图重建 */
    { void nano4t_patch(void); nano4t_patch(); }   /* 2026-12-01 多人生化：补 Terminator 控制器 */
    if (!ucf_user_mode()) navfix_diag_graphs();
  }
  t1 = ucf_perf_us();
  { void editor_tick(void); editor_tick(); }
  t2 = ucf_perf_us();
  { void rf035_tick(void); rf035_tick(); }   /* RF035：在本图主线程创建/清理 68 点光源，其他地图只做一次材质扫描 */
  t3 = ucf_perf_us();
  if (!ucf_user_mode()) { void navfix_hires_kick(void); navfix_hires_kick(); }   /* 采样定时器没起来就再补一次 */
  if (ucf_perf_enabled())
    ucf_perf_log("tick.parts scene=%.3f editor=%.3f rf=%.3f total=%.3f astar=%p",
                 (double)(t1 - t0) / 1000.0, (double)(t2 - t1) / 1000.0,
                 (double)(t3 - t2) / 1000.0, (double)(t3 - t0) / 1000.0, a);
}

static WNDPROC g_oldProc;
static HWND g_hwnd;
static unsigned long long g_perfTickN, g_perfLastEnter;

HWND navfix_hwnd(void) { return g_hwnd; }

/* 录制 / 轨迹采集用的采样定时器（WM_TIMER 0xF3C1）。
 *
 * 采样入口只有两个：nav_tick() 的 4 Hz WM_UCF_TICK（editor_tick 里调
 * rec_tick/trace_tick）和这个 WM_TIMER。以前只有 UCF_FREECAM=1 才 SetTimer，
 * 所以控制台选 10/20/30/60 Hz 全都退化成 4 Hz（2026-11-24 的 trace 实测 4.0 Hz）。
 * 现在按需启停：rec/trace 开始时 +1 引用，最后一个停了 -1；车测自由视角共用。
 *
 * 周期用 10 ms（USER_TIMER_MINIMUM，再小 Windows 也只按 10 ms 给）而不是 1/hz：
 * WM_TIMER 只负责「给机会」，具体按 hz 取样本由 editor.c 的 QPC 闸门（g_trNextT）
 * 决定。机会给得比样本密，闸门才能把样本落在正确时刻；反过来（周期 ≥ 样本间隔）
 * 会变成「定时器多快就采多快」，档位就没意义了。
 *
 * WM_TIMER 只在游戏主循环泵消息时才会派发，所以实际上限 = 游戏帧率：
 * 60 fps 的机器 60 Hz 档能跑满，30 fps 的机器顶到 ~30 Hz（日志会喊没跑满）。 */
#define UCF_HI_TIMER_ID  0xF3C1
#define UCF_HI_PERIOD_MS 10

static int g_hiRefs;        /* rec/trace 正在用这个定时器的数量 */
static int g_hiTimer;       /* 定时器当前是否已启动 */
static int g_hiFreecam;     /* UCF_FREECAM=1：车测要求常驻 */
static volatile LONG g_hiTicks;   /* 0xF3C1 真的到过多少次：设了定时器 ≠ 它会来 */
static int g_hiRes;         /* timeBeginPeriod(1) 是否已生效 */

/* editor.c 用它算「这次采集到底有几个样本是定时器给的」 */
long navfix_hires_ticks(void) { return g_hiTicks; }

/* winmm 的 timeBeginPeriod(1)：把系统定时器精度提到 1 ms。不调的话默认 15.6 ms
 * 量子，SetTimer(10 ms) 实际 ~15.6 ms 一跳，60 Hz 档会一帧采一次、一帧漏一次。
 * 动态取地址：不用给 build.ps1 加 -lwinmm，DLL 的依赖面不变。 */
static void hi_timer_res(int on) {
  static HMODULE mm;
  UINT (WINAPI *fn)(UINT);
  if (on == g_hiRes) return;
  if (!mm) { mm = GetModuleHandleA("winmm.dll"); if (!mm) mm = LoadLibraryA("winmm.dll"); }
  if (!mm) return;
  fn = (UINT (WINAPI*)(UINT))GetProcAddress(mm, on ? "timeBeginPeriod" : "timeEndPeriod");
  if (!fn) return;
  fn(1);
  g_hiRes = on;
}

static void hi_timer_sync(void) {
  int want = (g_hiRefs > 0) || g_hiFreecam;
  if (!g_hwnd) return;              /* 窗口还没钩上：nav_tick 每 250 ms 会再试一次 */
  if (want && !g_hiTimer) {
    hi_timer_res(1);
    if (SetTimer(g_hwnd, UCF_HI_TIMER_ID, UCF_HI_PERIOD_MS, 0)) {
      g_hiTimer = 1;
      nlog("hires: on id=0x%X period=%dms timer_res=%d refs=%d freecam=%d",
           UCF_HI_TIMER_ID, UCF_HI_PERIOD_MS, g_hiRes, g_hiRefs, g_hiFreecam);
    } else {
      nlog("hires: SetTimer FAILED err=%lu (refs=%d freecam=%d) - 采样只能回落到 4 Hz",
           GetLastError(), g_hiRefs, g_hiFreecam);
    }
  } else if (!want && g_hiTimer) {
    KillTimer(g_hwnd, UCF_HI_TIMER_ID);
    g_hiTimer = 0;
    hi_timer_res(0);
    nlog("hires: off (ticks=%ld)", g_hiTicks);
  }
}

void navfix_hires_acquire(void) { g_hiRefs++; hi_timer_sync(); }
void navfix_hires_release(void) { if (g_hiRefs > 0) g_hiRefs--; hi_timer_sync(); }

/* 4 Hz 心跳顺带自愈：有的时序里 acquire() 比窗口钩子先到（g_hwnd 还是 0），
 * 那时 hi_timer_sync() 只能空转；这里每 250 ms 补一次，别让一次错过的时序
 * 变成整场 4 Hz。 */
void navfix_hires_kick(void) { if (!g_hiTimer) hi_timer_sync(); }

#define WM_UCF_TICK   (WM_APP + 0x50)
#define WM_UCF_SCENE  (WM_APP + 0x52)
#define WM_UCF_KEY    (WM_APP + 0x53)
#define WM_UCF_INJECT (WM_APP + 0x54)

static LRESULT CALLBACK NavProc(HWND h, UINT msg, WPARAM w, LPARAM l) {
  if (msg == WM_CLOSE || msg == WM_QUERYENDSESSION || msg == WM_ENDSESSION) {
    if (InterlockedExchange(&g_appQuit, 1) == 0) nlog("quit: msg=0x%X", msg);
    if (!g_oldProc) return DefWindowProcA(h, msg, w, l);
    return CallWindowProcA(g_oldProc, h, msg, w, l);
  }
  if (msg == WM_DESTROY || msg == WM_NCDESTROY) {
    WNDPROC old = g_oldProc;
    if (InterlockedExchange(&g_appQuit, 1) == 0) nlog("quit: destroy msg=0x%X", msg);
    { void editor_on_quit(void); editor_on_quit(); }
    if (old) {
      SetWindowLongPtrA(h, GWLP_WNDPROC, (LONG_PTR)old);
      g_oldProc = 0;
      nlog("quit: wndproc restored");
      return CallWindowProcA(old, h, msg, w, l);
    }
    return 0;
  }
  if (InterlockedCompareExchange(&g_appQuit, 0, 0)) return 0;

  if (msg == WM_UCF_TICK) {
    static int warmed;
    unsigned long long pt0 = ucf_perf_us(), pt1;
    g_perfTickN++;
    if (ucf_perf_enabled())
      ucf_perf_log("hb.enter n=%llu gap_ms=%.3f", g_perfTickN,
                   g_perfLastEnter ? (double)(pt0 - g_perfLastEnter) / 1000.0 : -1.0);
    g_perfLastEnter = pt0;
    if (!warmed) { void editor_ensure_init(void); editor_ensure_init(); warmed = 1; }
    nav_tick();
    if (!ucf_user_mode()) { void autotest_tick(void); autotest_tick(); }   /* 只在 UCF_AUTOTEST 设了时动作 */
    pt1 = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("hb.exit n=%llu dur_ms=%.3f", g_perfTickN, (double)(pt1 - pt0) / 1000.0);
    return 0;
  }
  if (msg == WM_UCF_INJECT) {
    void plugin_tick(void);
    unsigned long long pt0 = ucf_perf_us(), pt1;
    plugin_tick();
    pt1 = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("msg.inject dur_ms=%.3f", (double)(pt1 - pt0) / 1000.0);
    return 0;
  }
  if (msg == WM_UCF_SCENE) {
    void editor_on_scene(void*);
    unsigned long long pt0 = ucf_perf_us(), pt1;
    editor_on_scene((void*)w);
    pt1 = ucf_perf_us();
    if (ucf_perf_enabled())
      ucf_perf_log("msg.scene dur_ms=%.3f", (double)(pt1 - pt0) / 1000.0);
    return 0;
  }
  if (msg == WM_UCF_KEY) {
    if (ucf_user_mode()) return 0;
    void editor_on_key_any(unsigned, int);
    editor_on_key_any((unsigned)w, (int)l);
    return 0;
  }
  if (msg == WM_TIMER && w == UCF_HI_TIMER_ID) {
    void editor_freecam_tick(void);
    void editor_rec_tick(void);
    void editor_spawn_tick(void);
    void botall_label_tick(void);
    InterlockedIncrement(&g_hiTicks);   /* 诊断：这个定时器到底有没有在派发 */
    if (!ucf_user_mode()) {
      editor_freecam_tick();
      editor_rec_tick();          /* rec/trace 在这里按各自 hz 取样本（QPC 闸门） */
    }
    /* 出生点：进房间时 MapManager 一就绪就写数组（≈15 ms 一跳）。
     * 等 4 Hz 的 editor_tick 或 navfix 的场景通知都太晚 —— 人机第一次出生已经过去了。 */
    editor_spawn_tick();
    if (!ucf_user_mode()) {
      botall_label_tick();        /* 人机头顶标签跟着位置走（函数内部节流到 ~30 Hz） */
      { void botroute_hires_tick(void); botroute_hires_tick(); }  /* 人机路线轨迹 10 Hz 采样 */
      { void area_label_tick(void); area_label_tick(); }  /* 守卫区头顶编号（同样节流 ~30 Hz） */
      { void wpinfo_tick(void); wpinfo_tick(); }          /* 路点/跳跃点悬停信息：10 Hz 拾取、30 Hz 贴位置 */
    }
    return 0;
  }
  if ((msg == WM_CHAR || msg == WM_SYSCHAR) && !ucf_user_mode()) {
    int editor_menu_is_open(void);
    if (editor_menu_is_open()) return 0;   /* 菜单模态：不再把字符送进游戏聊天框 */
  }
  if (msg == WM_KEYDOWN && !ucf_user_mode()) {
    int ext = (l & 0x1000000) ? 1 : 0;
    int editor_menu_key(unsigned, int);
    int editor_menu_is_open(void);
    /* 菜单键 / F2 / 长按 T 先在插件里处理；返回 1 表示已消费，不再传游戏。 */
    if (editor_menu_key((unsigned)w, ext)) return 0;
    if (w == VK_DELETE) {
      void editor_delete_nearest(void);
      editor_delete_nearest();
    } else if (w == VK_F8) {
      /* 现场寻路测试：禁用时返回 0，F8 照旧交给游戏 */
      int pathtest_key(void);
      if (pathtest_key()) return 0;
    } else if (w == VK_F9) {
      /* 人机路线查看：F9 开关，左键选人机 / 滚轮切 / 右键取消 */
      int botroute_key(void);
      if (botroute_key()) return 0;
    } else if (w == 'R') {
      /* 寻路测试已点好 A/B 时，R = 按当前图重算；没进测试模式就留给游戏。
       * Shift+R = 同一条 A→B 的自检：算完先强制一次 GC 再 Release（2026-12-12 闪退回归）。 */
      int pathtest_recheck_key(void);
      int pathtest_gcstress_key(void);
      if (GetAsyncKeyState(VK_SHIFT) & 0x8000) {
        if (pathtest_gcstress_key()) return 0;
      } else if (pathtest_recheck_key()) {
        return 0;
      }
    } else if (w == VK_F7) {
      void editor_freecam_toggle(void);
      editor_freecam_toggle();
    } else if (GetAsyncKeyState(VK_CONTROL) & 0x8000) {
      /* 菜单开着时 W/A/S/D 要留给游戏走路，所以「只按 Ctrl」的编辑器热键在菜单里不触发。
       * 但 Ctrl+Shift+字母 是编辑器专用组合（选 A 点 / 连边 / 落地…），菜单开着也必须能用：
       * 否则选 A 只剩「建立路径」第 1 步那一条路，而它一进主菜单就被清掉，
       * 跳跃点（要 A -> B 两个点）在菜单里根本建不出来（2026-11-20 用户现场）。 */
      int shift = (GetAsyncKeyState(VK_SHIFT) & 0x8000) ? 1 : 0;
      /* Ctrl+S = 唯一保存键（2026-11-25 用户要求）。菜单把 S 留给游戏走路，
       * 所以 editor_menu_key 不会消费它；这里不管菜单开没开都要放行，
       * 否则「开着菜单想保存」就按不出来。 */
      if (w == 'S' && !shift) {
        void editor_save_all(void);
        editor_save_all();
      } else if (!editor_menu_is_open() || shift) {
        void editor_on_key_mod(unsigned, int);
        editor_on_key_mod((unsigned)w, shift);
      }
    }
  }
  if ((msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN) && !ucf_user_mode()) {
    int editor_menu_is_open(void);
    int editor_on_mouse(int, int, int);
    int open = editor_menu_is_open();
    int hit = editor_on_mouse(msg == WM_LBUTTONDOWN ? 1 : 2, (int)(short)LOWORD(l), (int)(short)HIWORD(l));
    /* 菜单 / 寻路测试点选时吞掉，避免开火或右键瞄准被游戏接走 */
    if (open || hit) return 0;
  }
  if (msg == WM_MOUSEWHEEL && !ucf_user_mode()) {
    int editor_menu_is_open(void);
    if (editor_menu_is_open()) {
      void editor_menu_wheel(int);
      editor_menu_wheel((int)GET_WHEEL_DELTA_WPARAM(w));
      return 0;   /* 避免菜单开着时滚轮切枪 */
    }
    {
      int botroute_wheel(int);
      if (botroute_wheel((int)GET_WHEEL_DELTA_WPARAM(w))) return 0;
    }
  }
  if (!g_oldProc) return DefWindowProcA(h, msg, w, l);
  return CallWindowProcA(g_oldProc, h, msg, w, l);
}

typedef struct { DWORD pid; HWND hwnd; } FindCtx;
static BOOL CALLBACK EnumProc(HWND h, LPARAM lp) {
  FindCtx* c = (FindCtx*)lp;
  DWORD pid = 0;
  GetWindowThreadProcessId(h, &pid);
  if (pid != c->pid) return TRUE;
  if (!IsWindowVisible(h)) return TRUE;
  if (GetWindowTextLengthA(h) == 0) return TRUE;
  RECT r; GetClientRect(h, &r);
  if (r.right - r.left < 200) return TRUE;
  c->hwnd = h;
  return FALSE;
}

static HWND find_window(void) {
  FindCtx c; c.pid = GetCurrentProcessId(); c.hwnd = 0;
  EnumWindows(EnumProc, (LPARAM)&c);
  return c.hwnd;
}

static DWORD WINAPI nav_worker(LPVOID x) {
  for (int i = 0; i < 600 && !g_ga; i++) { g_ga = GetModuleHandleA("GameAssembly.dll"); if (!g_ga) Sleep(200); }
  if (!g_ga) { nlog("GameAssembly not found"); return 0; }
  ucf_il2cpp_load(g_ga);   /* 统一绑定表（2026-12-02） */
  if (!i_domain_get || !i_class_from_name) { nlog("il2cpp exports missing"); return 0; }
  for (int i = 0; i < 600; i++) { if (i_domain_get()) break; Sleep(200); }
  if (!i_domain_get()) { nlog("domain not ready"); return 0; }
  if (i_thread_attach) i_thread_attach(i_domain_get());

  int n = 0; P arr = i_domain_get_assemblies(i_domain_get(), &n);
  for (int i = 0; i < n && !g_astarCls; i++) {
    P asm_ = *(P*)((char*)arr + 0x10 + i*4);
    P img = i_assembly_get_image(asm_);
    if (!img) continue;
    g_astarCls = i_class_from_name(img, "", "AstarPath");
  }
  nlog("ready: AstarPath=%p", g_astarCls);
  if (!g_astarCls) return 0;

  for (int i = 0; i < 200 && !g_hwnd; i++) { g_hwnd = find_window(); if (!g_hwnd) Sleep(300); }
  if (!g_hwnd) { nlog("game window not found"); return 0; }
  g_oldProc = (WNDPROC)SetWindowLongPtrA(g_hwnd, GWLP_WNDPROC, (LONG_PTR)NavProc);
  nlog("window hooked %p old=%p", g_hwnd, g_oldProc);
  {  /* 车测自由视角也共用这个采样定时器（10 ms）；录制/轨迹采集开启时由 navfix_hires_acquire() 启动 */
    char v[8];
    g_hiFreecam = (GetEnvironmentVariableA("UCF_FREECAM", v, sizeof v) > 0 && v[0] == '1');
    if (g_hiFreecam) nlog("freecam: hires timer requested");
    hi_timer_sync();
  }
  for (;;) {
    if (InterlockedCompareExchange(&g_appQuit, 0, 0)) { nlog("quit: nav worker stop"); break; }
    if (g_hwnd) PostMessageA(g_hwnd, WM_UCF_TICK, 0, 0);
    Sleep(250);
  }
  return 0;
}

/* ---- exports used by the in-game visual editor (editor.c) -------------- */
P navfix_point_graph(void) { return point_graph(astar_active()); }

/* 给 editor.c 用：A* 的第 [0] 张图 NavMeshGraph（真正的人机可走面） */
P navfix_navmesh_graph(void) { return g_navGraph ? g_navGraph : find_navmesh_graph(astar_active()); }

void navfix_start(const char* modDir) {
  ucf_log_file(g_log, sizeof g_log, modDir, "ucf_mod.log");
  CreateThread(0, 0, nav_worker, 0, 0, 0);
}
