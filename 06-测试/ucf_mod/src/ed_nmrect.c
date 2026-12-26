/* ed_nmrect.c - 可走面补块：navedit.txt 解析/落盘、矩形贴地、焊进可走面、
 * 挖洞记录、合并进 navmesh.bin。2026-12-13。
 *
 * 两层数据：
 *   navmesh.bin   烘焙底座，插件只读；只有「合并」动作会写它。
 *   navedit.txt   人工编辑：add 矩形补块（带高度表）。Ctrl+S 写。
 *   挖面          2026-12-14 起直接删 navmesh.bin 里的三角形，不再写记录。
 *
 * 进图顺序：nmbin_read() -> nmrect_apply() 焊补块 -> 建 Mesh -> Scan。
 * 挖面（2026-12-14 起）直接删三角形并写回 bin，不再有删除区记录。
 * A* 只按「同一对顶点索引」认共享边，所以补块必须焊到已有顶点；落在边中间的，
 * 把那条边所在的三角形劈开（T 型接点），否则坐标再准也走不过去。
 */
#include "ucf.h"
#include <stdlib.h>
#include <string.h>
#include <math.h>

#ifndef NMR_MAX
#define NMR_MAX   500            /* 补块 / 挖洞各 500 条；上限在 ucf.h 里登记 */
#endif
#ifndef NMR_NMAX
#define NMR_NMAX   32            /* 每轴顶点上限 32 -> 31 格；起伏地形靠它自动加密 */
#endif
#define NMR_WELD   0.02f         /* 焊接容差（米） */
#define NMR_VMAX   4095          /* A* 顶点索引 12 位 */
#define NMR_FIT_TOL   0.30f      /* 格心与地面差超过这个数算「贴不上」 */
#define NMR_FIT_WORST 0.60f      /* 单格最差超过这个数，整块拒绝 */

typedef struct {
  int id;
  V3 a;                          /* 起点角（贴地后的世界坐标） */
  float yaw;                     /* 0=北(+Z) 90=东(+X)，和 markers 一致 */
  float w, d;                    /* 沿 u / v 的长度 */
  float cell;                    /* 画的时候的格距，只作记录；实际按 w/nx 均分 */
  int nx, nz;
  int gotN;
  unsigned char got[NMR_NMAX];
  unsigned char pend;            /* 2026-12-13：本会话改过、面网里还没有 → 画「待生效」层 */
  float h[NMR_NMAX * NMR_NMAX];
} NMRECT;

typedef struct {
  float* v;
  unsigned* t;
  unsigned char* o;              /* 三角形来源：0 = 底座，1 = 补块，2 = 还没生效的补块 */
  int nv, nt, capV, capT;
} NMRBUF;

static NMRECT g_nr[NMR_MAX];
static int g_nrN;
static int g_nrVer;              /* 补块改一次 +1：ed_ghost 用它决定要不要重画待生效层 */
static int g_loaded;
static int g_dirty;
static char g_nrDir[200];
static float g_cell = 1.25f;
static int g_snap = 2;           /* 0 关 1 0.15 2 0.35 3 0.8 */
static int g_statV, g_statIso, g_statEdge;
static int g_mode;               /* 0 关 1 等第一角 2 拉框中 3 移动中 */
static V3 g_a;
static float g_yaw;
static int g_drag;
static int g_moveId;
static V3 g_grab, g_moveA0;
static int g_mergeArm;
static float g_exV[NMR_VMAX * 3];/* 本会话已经落的补块顶点，给下一次吸附用 */
static int g_exN;
static int g_over;               /* 合并时顶到 4095，补块整批不装 */

static int nr_commit(void);
static int nr_hit_rect(int* idOut);
static float nr_height_at(const NMRECT* r, float fu, float fv);
static int nr_find(int id);

/* ---- 小工具 ---------------------------------------------------------- */
static V3 nv3(float x, float y, float z) { V3 r; r.x = x; r.y = y; r.z = z; return r; }
static V3 vadd(V3 a, V3 b) { return nv3(a.x + b.x, a.y + b.y, a.z + b.z); }
static V3 vsub(V3 a, V3 b) { return nv3(a.x - b.x, a.y - b.y, a.z - b.z); }
static V3 vmul(V3 a, float s) { return nv3(a.x * s, a.y * s, a.z * s); }
static float vdot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static float vlen2(V3 a) { return vdot(a, a); }
static float clampf(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }

/* yaw 方向：u = 宽方向，v = 右转 90°。0 = 北(+Z)，90 = 东(+X)。 */
static void nr_basis(float yaw, V3* u, V3* v) {
  float r = yaw * 0.0174532925f;
  u->x = sinf(r); u->y = 0.0f; u->z = cosf(r);
  v->x = cosf(r); v->y = 0.0f; v->z = -sinf(r);
}

/* 给 ed_ghost.c 的预览用：同一套 yaw 约定，别在两边各写一遍 */
void nmrect_basis(float yaw, V3* u, V3* v) { nr_basis(yaw, u, v); }

static float nr_snap_r(void) {
  switch (g_snap) {
    case 1: return 0.15f;
    case 2: return 0.35f;
    case 3: return 0.80f;
    default: return 0.0f;
  }
}

static void nr_stamp(char* out, size_t cap) {
  SYSTEMTIME st;
  GetLocalTime(&st);
  snprintf(out, cap, "%04d%02d%02d-%02d%02d%02d",
           st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
}


/* 2026-12-15：备份统一进 <图>\edit\_backup\<leaf>（leaf = edit / bake）。
 * 打包只带 edit\ 和 final\，以 _ 开头的目录不进安装包。 */
static int nr_backup_root(const char* dir, char* out, size_t cap, const char* leaf) {
  char map[160];
  const char* p;
  const char* sl;
  int n;
  if (!dir || !dir[0] || !leaf || !out || cap < 16) return 0;
  p = strstr(dir, "\\edit");
  if (p && p > dir) {
    n = (int)(p - dir);
  } else {
    sl = strchr(dir, '\\');
    n = sl ? (int)(sl - dir) : (int)strlen(dir);
  }
  if (n <= 0) return 0;
  if (n >= (int)sizeof map) n = (int)sizeof map - 1;
  memcpy(map, dir, (size_t)n);
  map[n] = 0;
  snprintf(out, cap, "%s\\%s\\edit\\_backup\\%s", g_packRoot, map, leaf);
  return 1;
}

/* 2026-12-13：每按一次 Ctrl+S，上一版会被复制成 navedit.txt.bak-<时间>。
 * 备份只留最新的 5 份（2026-12-15 用户定 5 份），多的当场删掉。
 * 文件名里的时间戳是 YYYYMMDD-HHMMSS，按名字排序就是时间顺序。 */
#define NR_BAK_KEEP 5
static void nr_prune_baks(const char* file) {
  char pat[MAX_PATH];
  WIN32_FIND_DATAA fd;
  HANDLE h;
  static char names[128][MAX_PATH];
  int n = 0, i, j;
  snprintf(pat, sizeof pat, "%s.bak-*", file);
  h = FindFirstFileA(pat, &fd);
  if (h == INVALID_HANDLE_VALUE) return;
  do {
    if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
    if (n >= 128) continue;
    snprintf(names[n], MAX_PATH, "%s", fd.cFileName);
    n++;
  } while (FindNextFileA(h, &fd));
  FindClose(h);
  if (n <= NR_BAK_KEEP) return;
  for (i = 0; i < n; i++)
    for (j = i + 1; j < n; j++)
      if (strcmp(names[i], names[j]) > 0) {
        char t[MAX_PATH];
        strcpy(t, names[i]);
        strcpy(names[i], names[j]);
        strcpy(names[j], t);
      }
  for (i = 0; i < n - NR_BAK_KEEP; i++) {
    char dir[MAX_PATH], full[MAX_PATH], *sl;
    snprintf(dir, sizeof dir, "%s", file);
    sl = strrchr(dir, '\\');
    if (sl) *sl = 0;
    snprintf(full, sizeof full, "%s\\%s", dir, names[i]);
    DeleteFileA(full);
  }
  elog("navedit: 备份 %d 份，只留最新 %d 份", n, NR_BAK_KEEP);
}

static int nr_cells(float len) {
  int n = (int)(len / g_cell + 0.999f);
  if (n < 1) n = 1;
  if (n > NMR_NMAX - 1) n = NMR_NMAX - 1;
  return n;
}

/* ---- 可走面目录 ------------------------------------------------------
 * 编辑中：g_packName（本身带 \edit\output）。
 * 成品档：<图>\<g_navSub>（控制台传 final）；这张图没发过可走面就退回 <图>\edit\output。
 * 返回 0 = 认不出这张图。
 *
 * 2026-12-26：成品档的图名从当前路线路径 g_nedPath 反推，不再等 g_mapDirName。
 * g_mapDirName 要到 nav_edit_tick 真正安装路线时才写；飓风危城的零节点路线又要
 * 先等面网节点就绪。面网加载若拿不到图名会一直停在门口，两边互等只能超时，
 * 超时安装后接面网与抬点已经错过。g_nedPath 由 nav_zero_grow_ready 在第一次
 * 找到本图成品时写定，editor_on_scene 换图时清空，所以它既能先于安装使用，
 * 也不会把上一张图的 final 目录带进新场景。 */
static int nm_route_map_folder(char* map, size_t cap) {
  const char* p = g_nedPath;
  const char* root = g_packRoot;
  const char* s;
  const char* e;
  size_t rl, len;
  if (!map || cap < 2 || !p || !p[0] || !root || !root[0]) return 0;
  rl = strlen(root);
  while (rl > 0 && (root[rl - 1] == '\\' || root[rl - 1] == '/')) rl--;
  if (rl == 0 || strncmp(p, root, rl) != 0) return 0;
  if (p[rl] != '\\' && p[rl] != '/') return 0;
  s = p + rl + 1;
  e = s;
  while (*e && *e != '\\' && *e != '/') e++;
  len = (size_t)(e - s);
  if (len == 0 || len >= cap) return 0;
  memcpy(map, s, len);
  map[len] = 0;
  return 1;
}

int nav_map_dir(char* out, size_t cap) {
  char p[MAX_PATH];
  if (!out || cap < 8) return 0;
  out[0] = 0;
  if (!g_packRoot[0]) return 0;
  if (g_navSearch) {
    const char* sub = g_navSub[0] ? g_navSub : "final";
    char map[160];
    if (!nm_route_map_folder(map, sizeof map)) return 0;
    snprintf(out, cap, "%s\\%s", map, sub);
    snprintf(p, sizeof p, "%s\\%s\\navmesh.bin", g_packRoot, out);
    if (GetFileAttributesA(p) != INVALID_FILE_ATTRIBUTES) return 1;
    snprintf(p, sizeof p, "%s\\%s\\navmesh_auto.bin", g_packRoot, out);
    if (GetFileAttributesA(p) != INVALID_FILE_ATTRIBUTES) return 1;
    snprintf(out, cap, "%s\\edit\\output", map);
    return 1;
  }
  if (!g_packName[0]) return 0;
  snprintf(out, cap, "%s", g_packName);
  return 1;
}

static int nr_path(char* out, size_t cap) {
  if (!g_nrDir[0] && !nav_map_dir(g_nrDir, sizeof g_nrDir)) return 0;
  snprintf(out, cap, "%s\\%s\\navedit.txt", g_packRoot, g_nrDir);
  return 1;
}

/* ---- 解析 / 落盘 ----------------------------------------------------- */
static int nr_rect_ok(const NMRECT* r) {
  if (r->nx < 1 || r->nx > NMR_NMAX - 1) return 0;
  if (r->nz < 1 || r->nz > NMR_NMAX - 1) return 0;
  if (!(r->w > 0.2f && r->w < 64.0f) || !(r->d > 0.2f && r->d < 64.0f)) return 0;
  return r->gotN == r->nz + 1;
}

static int nr_parse_add(const char* p) {
  int id, nx, nz;
  float ax, ay, az, yaw, w, d, cell;
  NMRECT* r;
  if (g_nrN >= NMR_MAX) { elog("navedit: 补块超过 %d 块，后面的丢掉", NMR_MAX); return -1; }
  if (sscanf(p, "%d %f %f %f %f %f %f %f %d %d",
             &id, &ax, &ay, &az, &yaw, &w, &d, &cell, &nx, &nz) != 10) {
    elog("navedit: add 行少了列：%s", p);
    return -1;
  }
  if (nx < 1 || nx > NMR_NMAX - 1 || nz < 1 || nz > NMR_NMAX - 1) {
    elog("navedit: 补块 %d 格数越界 %d×%d", id, nx, nz);
    return -1;
  }
  r = &g_nr[g_nrN];
  memset(r, 0, sizeof *r);
  r->id = id;
  r->a = nv3(ax, ay, az);
  r->yaw = yaw;
  r->w = w; r->d = d; r->cell = cell; r->nx = nx; r->nz = nz;
  return g_nrN++;
}

static int nr_parse_h(const char* p) {
  int id, row, i, n, ri = -1;
  float vals[NMR_NMAX];
  char* q;
  if (sscanf(p, "%d %d", &id, &row) != 2) return -1;
  for (i = 0; i < g_nrN; i++) if (g_nr[i].id == id) { ri = i; break; }
  if (ri < 0) { elog("navedit: h 行找不到补块 %d", id); return -1; }
  if (row < 0 || row > g_nr[ri].nz) { elog("navedit: 补块 %d 行号 %d 越界", id, row); return -1; }
  /* 跳过 id、row 两个整数，再把高度逐个读出来（多空格 / Tab 都不怕） */
  q = (char*)p;
  {
    int k;
    for (k = 0; k < 2; k++) {
      char* end = 0;
      while (*q == ' ' || *q == '\t') q++;
      if (!*q) return -1;
      strtod(q, &end);
      if (end == q) return -1;
      q = end;
    }
  }
  n = 0;
  while (*q && n < g_nr[ri].nx + 1) {
    char* end = 0;
    while (*q == ' ' || *q == '\t') q++;
    if (!*q || *q == '\r' || *q == '\n') break;
    vals[n] = (float)strtod(q, &end);
    if (end == q) break;
    q = end;
    n++;
  }
  if (n != g_nr[ri].nx + 1) {
    elog("navedit: 补块 %d 第 %d 行只有 %d 个高度（要 %d）", id, row, n, g_nr[ri].nx + 1);
    return -1;
  }
  for (i = 0; i < n; i++) g_nr[ri].h[row * (g_nr[ri].nx + 1) + i] = vals[i];
  if (!g_nr[ri].got[row]) { g_nr[ri].got[row] = 1; g_nr[ri].gotN++; }
  return 0;
}

static int nr_parse(const char* path) {
  FILE* f;
  char line[4096];
  int cur = -1, i, w;
  f = fopen(path, "r");
  if (!f) return 0;
  while (fgets(line, sizeof line, f)) {
    char* p = line;
    while (*p == ' ' || *p == '\t') p++;
    if (!*p || *p == '#' || *p == '\r' || *p == '\n') continue;
    if (!strncmp(p, "add ", 4)) cur = nr_parse_add(p + 4);
    else if (!strncmp(p, "h ", 2)) { if (cur >= 0) nr_parse_h(p + 2); }
    else if (!strncmp(p, "cut ", 4))
      elog("navedit: 这行 cut 是旧格式，已经废弃；先跑迁移脚本把删除区烘进 bin：%s", p);
    else elog("navedit: 认不出的行：%s", p);
  }
  fclose(f);
  w = 0;
  for (i = 0; i < g_nrN; i++) {
    if (nr_rect_ok(&g_nr[i])) g_nr[w++] = g_nr[i];
    else elog("navedit: 补块 %d 高度表不全，丢掉", g_nr[i].id);
  }
  g_nrN = w;
  return 1;
}

static void nr_ensure(const char* dir) {
  if (dir && dir[0] && strcmp(dir, g_nrDir) != 0) {
    snprintf(g_nrDir, sizeof g_nrDir, "%s", dir);
    g_loaded = 0;
    g_mode = 0;
    g_drag = 0;
    g_exN = 0;
  }
  if (!g_loaded) {
    char path[MAX_PATH];
    g_nrN = 0;
    g_loaded = 1;
    if (!g_nrDir[0]) nav_map_dir(g_nrDir, sizeof g_nrDir);
    if (!g_nrDir[0]) return;
    snprintf(path, sizeof path, "%s\\%s\\navedit.txt", g_packRoot, g_nrDir);
    nr_parse(path);
    elog("navedit: %s -> 补块 %d", g_nrDir, g_nrN);
  }
}

static int nr_write_empty(void) {
  char path[MAX_PATH];
  FILE* f;
  if (!nr_path(path, sizeof path)) return 0;
  f = fopen(path, "w");
  if (!f) return 0;
  fprintf(f, "# ucf navedit v1  add=0\n");
  fclose(f);
  return 1;
}

int nmrect_save(void) {
  char path[MAX_PATH], bak[MAX_PATH], stamp[32];
  char bdir[200], bakbase[MAX_PATH];
  if (g_navSearch) { elog("navedit: 成品档只读，拒绝保存"); return 0; }
  FILE* f;
  int i, j;
  if (!nr_path(path, sizeof path)) return 0;
  bakbase[0] = 0;
  if (g_packName[0] && nr_backup_root(g_packName, bdir, sizeof bdir, "edit")) {
    ucf_mkdir_p(bdir);
    snprintf(bakbase, sizeof bakbase, "%s\\navedit.txt", bdir);
  }
  if (GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES) {
    nr_stamp(stamp, sizeof stamp);
    if (bakbase[0]) {
      snprintf(bak, sizeof bak, "%s.bak-%s", bakbase, stamp);
      CopyFileA(path, bak, FALSE);
    }
  }
  f = fopen(path, "w");
  if (!f) { elog("navedit: 写不进 %s", path); toast_bad("写不进 navedit.txt"); return 0; }
  fprintf(f, "# ucf navedit v1  add=%d\n", g_nrN);
  fprintf(f, "# add <id> <ax> <ay> <az> <yaw> <w> <d> <cell> <nx> <nz>\n");
  fprintf(f, "# h <id> <row> <h0 ... hnx>     高度表，米，行优先（row 0 在 A 边）\n");
  for (i = 0; i < g_nrN; i++) {
    const NMRECT* r = &g_nr[i];
    fprintf(f, "add %d %.3f %.3f %.3f %.1f %.3f %.3f %.2f %d %d\n",
            r->id, r->a.x, r->a.y, r->a.z, r->yaw, r->w, r->d, r->cell, r->nx, r->nz);
    for (j = 0; j <= r->nz; j++) {
      int k;
      fprintf(f, "h %d %d", r->id, j);
      for (k = 0; k <= r->nx; k++) fprintf(f, " %.3f", r->h[j * (r->nx + 1) + k]);
      fprintf(f, "\n");
    }
  }
  fclose(f);
  if (bakbase[0]) nr_prune_baks(bakbase);
  g_dirty = 0;
  elog("navedit: saved %d rect -> %s", g_nrN, path);
  return 1;
}

/* ---- 撤销 / 重做（2026-12-13；2026-12-14 挖面改成删几何）--------------
 * 补块和挖面各记一条，步号沿用 g_edStep，和点图 / 标记 / 梯子一起排先后。
 * ADD/DEL 存整块；CHG 存改前改后；CUTGEO 存「挖之前整张面的快照」+ 圆心，
 * 撤销把快照放回去，重做按圆心再挖一次。 */
#define NRU_MAX 32
#define NRU_ADD 1
#define NRU_DEL 2
#define NRU_CHG 3
#define NRU_CUTGEO 4
typedef struct {
  int step;
  int kind;
  NMRECT r;
  NMRECT r2;
  V3 cutP;
  float cutR;
  float cutDy;
  float* sv;                     /* 挖面前的面（撤销还原用） */
  unsigned* st;
  unsigned char* sf;
  int snv, snt;
} NRU;
static NRU g_nru[NRU_MAX];
static int g_nruN;
static NRU g_nruR[NRU_MAX];
static int g_nruRN;

static void nr_cut_note_free(NRU* e) {
  if (!e) return;
  if (e->sv) free(e->sv);
  if (e->st) free(e->st);
  if (e->sf) free(e->sf);
  e->sv = 0; e->st = 0; e->sf = 0; e->snv = e->snt = 0;
}
static void nr_redo_clear(void) {
  int i;
  for (i = 0; i < g_nruRN; i++) nr_cut_note_free(&g_nruR[i]);
  g_nruRN = 0;
}
static void nr_undo_trim(void) {
  if (g_nruN < NRU_MAX) return;
  nr_cut_note_free(&g_nru[0]);
  memmove(&g_nru[0], &g_nru[1], sizeof(NRU) * (NRU_MAX - 1));
  g_nruN--;
}

static void nr_push_rect(int kind, const NMRECT* before, const NMRECT* after) {
  NRU* e;
  g_nrVer++;
  nr_undo_trim();
  e = &g_nru[g_nruN++];
  memset(e, 0, sizeof *e);
  e->step = g_edStep;
  e->kind = kind;
  if (before) e->r = *before;
  if (after) e->r2 = *after;
  nr_redo_clear();
}

static void nr_after_undo(void) {
  g_dirty = 1;
  g_visDirty = 1;
  nmrect_live_apply();
}

int nmrect_undo_step(void) { return g_nruN > 0 ? g_nru[g_nruN - 1].step : -1; }
int nmrect_redo_step(void) { return g_nruRN > 0 ? g_nru[g_nruRN - 1].step : -1; }

void nmrect_undo_reset(void) {
  int i;
  for (i = 0; i < g_nruN; i++) nr_cut_note_free(&g_nru[i]);
  for (i = 0; i < g_nruRN; i++) nr_cut_note_free(&g_nruR[i]);
  g_nruN = 0;
  g_nruRN = 0;
}

int nmrect_undo(void) {
  NRU* e;
  int i;
  if (g_nruN <= 0) return 0;
  g_nrVer++;                 /* 撤销也算改了块：待生效层要重画 */
  e = &g_nru[g_nruN - 1];
  switch (e->kind) {
    case NRU_ADD:
      i = nr_find(e->r.id);
      if (i >= 0) {
        memmove(&g_nr[i], &g_nr[i + 1], sizeof(NMRECT) * (size_t)(g_nrN - i - 1));
        g_nrN--;
      }
      break;
    case NRU_DEL:
      if (g_nrN < NMR_MAX) { g_nr[g_nrN] = e->r; g_nr[g_nrN].pend = 1; g_nrN++; }
      break;
    case NRU_CHG:
      i = nr_find(e->r.id);
      if (i >= 0) { g_nr[i] = e->r; g_nr[i].pend = 1; }
      break;
    case NRU_CUTGEO:
      nmrect_mesh_take(e->sv, e->st, e->sf, e->snv, e->snt);
      e->sv = 0; e->st = 0; e->sf = 0; e->snv = e->snt = 0;
      nmrect_write_base_bin();
      break;
    default: break;
  }
  g_nruR[g_nruRN++] = *e;
  g_nruN--;
  elog("navedit: undo kind=%d id=%d", e->kind, e->r.id);
  nr_after_undo();
  return 1;
}

int nmrect_redo(void) {
  NRU* e;
  int i;
  if (g_nruRN <= 0) return 0;
  g_nrVer++;
  e = &g_nruR[g_nruRN - 1];
  switch (e->kind) {
    case NRU_ADD:
      if (g_nrN < NMR_MAX) { g_nr[g_nrN] = e->r; g_nr[g_nrN].pend = 1; g_nrN++; }
      break;
    case NRU_DEL:
      i = nr_find(e->r.id);
      if (i >= 0) {
        memmove(&g_nr[i], &g_nr[i + 1], sizeof(NMRECT) * (size_t)(g_nrN - i - 1));
        g_nrN--;
      }
      break;
    case NRU_CHG:
      i = nr_find(e->r2.id);
      if (i >= 0) { g_nr[i] = e->r2; g_nr[i].pend = 1; }
      break;
    case NRU_CUTGEO: {
      int nb = 0, nk = 0;
      nmrect_cut_mesh(&e->cutP, e->cutR, e->cutDy, &nb, &nk);
      nmrect_write_base_bin();
      break;
    }
    default: break;
  }
  nr_undo_trim();
  g_nru[g_nruN++] = *e;
  g_nruRN--;
  elog("navedit: redo kind=%d id=%d", e->kind, e->r.id);
  nr_after_undo();
  return 1;
}

/* ---- 挖面：直接删三角形（2026-12-14）----------------------------------
 * 删除只有一种：从面里删几何。没有「删除区」记录，也没有运行时禁节点。
 * 只删来源是底座的三角形（flag bit0=1）；补块不动，补块要删走「删除补块」。
 * 删完立刻写回 navmesh.bin（写前备份到 bake\），A* 仍要重进图才认。 */

static int nr_cut_in(const V3* p, float r, float dy, float x, float y, float z) {
  float dx = x - p->x, dz = z - p->z;
  return dx * dx + dz * dz <= r * r && fabsf(y - p->y) <= dy;
}

static void nr_tri_center(int i, float* x, float* y, float* z) {
  unsigned a = g_nmTris[i * 3], b = g_nmTris[i * 3 + 1], c = g_nmTris[i * 3 + 2];
  *x = (g_nmVerts[a * 3] + g_nmVerts[b * 3] + g_nmVerts[c * 3]) / 3.0f;
  *y = (g_nmVerts[a * 3 + 1] + g_nmVerts[b * 3 + 1] + g_nmVerts[c * 3 + 1]) / 3.0f;
  *z = (g_nmVerts[a * 3 + 2] + g_nmVerts[b * 3 + 2] + g_nmVerts[c * 3 + 2]) / 3.0f;
}

/* 这块会挖掉几个底座三角形 / 压到几个补块三角形（先数后挖，挖不到就说清楚） */
int nmrect_cut_probe(const V3* p, float r, float dy, int* base, int* block) {
  int i, nb = 0, nk = 0;
  if (base) *base = 0;
  if (block) *block = 0;
  if (!p || !g_nmVerts || !g_nmTris) return 0;
  for (i = 0; i < g_nmTN; i++) {
    float x, y, z;
    nr_tri_center(i, &x, &y, &z);
    if (!nr_cut_in(p, r, dy, x, y, z)) continue;
    if (g_nmTriFlag && (g_nmTriFlag[i] & 1)) nb++;
    else nk++;
  }
  if (base) *base = nb;
  if (block) *block = nk;
  return nb + nk;
}

/* 准星没压在面上时，锚到 2.5 m 内最近的底座三角形中心 */
int nmrect_cut_anchor(const V3* from, V3* out) {
  int i, best = -1;
  float bd = 2.5f * 2.5f;
  if (!from || !out || !g_nmVerts || !g_nmTris) return 0;
  for (i = 0; i < g_nmTN; i++) {
    float x, y, z, dx, dy, dz, d;
    if (g_nmTriFlag && !(g_nmTriFlag[i] & 1)) continue;
    nr_tri_center(i, &x, &y, &z);
    dx = x - from->x;
    dy = y - from->y;
    dz = z - from->z;
    d = dx * dx + dy * dy + dz * dz;
    if (d < bd) { bd = d; out->x = x; out->y = y; out->z = z; best = i; }
  }
  return best >= 0;
}

/* 真删：从内存面里去掉匹配的底座三角形，顶点重新压实。返回 1 = 删掉了东西 */
int nmrect_cut_mesh(const V3* p, float r, float dy, int* outBase, int* outBlock) {
  int i, k, nb = 0, nk = 0, w = 0, nv2 = 0;
  int* remap;
  float* nv;
  unsigned* nt;
  unsigned char* nf;
  if (!p || !g_nmVerts || !g_nmTris || g_nmTN <= 0 || g_nmVN <= 0) return 0;
  nmrect_cut_probe(p, r, dy, &nb, &nk);
  if (outBase) *outBase = nb;
  if (outBlock) *outBlock = nk;
  if (nb <= 0) return 0;
  remap = (int*)malloc((size_t)g_nmVN * sizeof(int));
  nv = (float*)malloc((size_t)g_nmVN * 12);
  nt = (unsigned*)malloc((size_t)g_nmTN * 12);
  nf = (unsigned char*)malloc((size_t)g_nmTN);
  if (!remap || !nv || !nt || !nf) { free(remap); free(nv); free(nt); free(nf); return 0; }
  for (i = 0; i < g_nmVN; i++) remap[i] = -1;
  for (i = 0; i < g_nmTN; i++) {
    float x, y, z;
    nr_tri_center(i, &x, &y, &z);
    if (nr_cut_in(p, r, dy, x, y, z) && g_nmTriFlag && (g_nmTriFlag[i] & 1)) continue;
    for (k = 0; k < 3; k++) {
      unsigned vi = g_nmTris[i * 3 + k];
      if (vi >= (unsigned)g_nmVN) { free(remap); free(nv); free(nt); free(nf); return 0; }
      if (remap[vi] < 0) {
        remap[vi] = nv2;
        nv[nv2 * 3] = g_nmVerts[vi * 3];
        nv[nv2 * 3 + 1] = g_nmVerts[vi * 3 + 1];
        nv[nv2 * 3 + 2] = g_nmVerts[vi * 3 + 2];
        nv2++;
      }
      nt[w * 3 + k] = (unsigned)remap[vi];
    }
    nf[w] = g_nmTriFlag ? g_nmTriFlag[i] : 1;
    w++;
  }
  free(remap);
  if (w <= 0 || nv2 <= 0) { free(nv); free(nt); free(nf); return 0; }
  if (g_nmVerts) free(g_nmVerts);
  if (g_nmTris) free(g_nmTris);
  if (g_nmTriFlag) free(g_nmTriFlag);
  g_nmVerts = nv;
  g_nmTris = nt;
  g_nmTriFlag = nf;
  g_nmVN = nv2;
  g_nmTN = w;
  g_nmDirty = 1;
  return 1;
}

/* 把内存里的底座（flag bit0=1）写成 navmesh.bin；补块不进 bin。
 * 写前把旧 bin 备份到 bake\navmesh.bak-cut-<时间>.bin。 */
int nmrect_write_base_bin(void) {
  char dir[200], path[MAX_PATH], bake[MAX_PATH], bak[MAX_PATH], stamp[32];
  int i, k, w = 0, nv2 = 0;
  int* remap;
  float* v;
  unsigned* t;
  if (!g_nmVerts || !g_nmTris || g_nmTN <= 0) return 0;
  if (!nav_map_dir(dir, sizeof dir)) return 0;
  remap = (int*)malloc((size_t)g_nmVN * sizeof(int));
  v = (float*)malloc((size_t)g_nmVN * 12);
  t = (unsigned*)malloc((size_t)g_nmTN * 12);
  if (!remap || !v || !t) { free(remap); free(v); free(t); return 0; }
  for (i = 0; i < g_nmVN; i++) remap[i] = -1;
  for (i = 0; i < g_nmTN; i++) {
    if (g_nmTriFlag && !(g_nmTriFlag[i] & 1)) continue;   /* 补块不进 bin */
    for (k = 0; k < 3; k++) {
      unsigned vi = g_nmTris[i * 3 + k];
      if (vi >= (unsigned)g_nmVN) { free(remap); free(v); free(t); return 0; }
      if (remap[vi] < 0) {
        remap[vi] = nv2;
        v[nv2 * 3] = g_nmVerts[vi * 3];
        v[nv2 * 3 + 1] = g_nmVerts[vi * 3 + 1];
        v[nv2 * 3 + 2] = g_nmVerts[vi * 3 + 2];
        nv2++;
      }
      t[w * 3 + k] = (unsigned)remap[vi];
    }
    w++;
  }
  free(remap);
  if (w <= 0 || nv2 <= 0) { free(v); free(t); return 0; }
  snprintf(path, sizeof path, "%s\\%s\\navmesh.bin", g_packRoot, dir);
  bake[0] = 0;
  if (nr_backup_root(dir, bake, sizeof bake, "bake")) ucf_mkdir_p(bake);
  nr_stamp(stamp, sizeof stamp);
  if (bake[0]) {
    snprintf(bak, sizeof bak, "%s\\navmesh.bak-cut-%s.bin", bake, stamp);
    if (GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES) CopyFileA(path, bak, FALSE);
  }
  if (!nmbin_write(path, v, nv2, t, w, 0, 0)) {
    free(v); free(t);
    elog("navedit: 挖面后写 bin 失败 %s", path);
    return 0;
  }
  free(v); free(t);
  elog("navedit: 挖面写 bin -> %s（%d 顶点 / %d 三角，补块不在 bin 里）", path, nv2, w);
  return 1;
}

/* 挖面前压一条撤销记录：整张面快照 + 圆心 */
void nmrect_cut_push_undo(const V3* p, float r, float dy) {
  NRU* e;
  nr_undo_trim();
  nr_redo_clear();
  e = &g_nru[g_nruN++];
  memset(e, 0, sizeof *e);
  e->step = g_edStep;
  e->kind = NRU_CUTGEO;
  if (p) e->cutP = *p;
  e->cutR = r;
  e->cutDy = dy;
  e->snv = g_nmVN;
  e->snt = g_nmTN;
  if (g_nmVN > 0 && g_nmVerts) {
    e->sv = (float*)malloc((size_t)g_nmVN * 12);
    if (e->sv) memcpy(e->sv, g_nmVerts, (size_t)g_nmVN * 12);
  }
  if (g_nmTN > 0 && g_nmTris) {
    e->st = (unsigned*)malloc((size_t)g_nmTN * 12);
    if (e->st) memcpy(e->st, g_nmTris, (size_t)g_nmTN * 12);
    e->sf = (unsigned char*)malloc((size_t)g_nmTN);
    if (e->sf && g_nmTriFlag) memcpy(e->sf, g_nmTriFlag, (size_t)g_nmTN);
  }
  elog("navedit: cut push undo step=%d nv=%d nt=%d", e->step, e->snv, e->snt);
}

/* 撤销挖面：把快照放回内存（所有权接管），调用方随后写 bin */
void nmrect_mesh_take(float* v, unsigned* t, unsigned char* f, int nv, int nt) {
  if (g_nmVerts) free(g_nmVerts);
  if (g_nmTris) free(g_nmTris);
  if (g_nmTriFlag) free(g_nmTriFlag);
  g_nmVerts = v;
  g_nmTris = t;
  g_nmTriFlag = f;
  g_nmVN = nv;
  g_nmTN = nt;
  g_nmDirty = 1;
  g_visDirty = 1;
}

/* ---- 可走面 bin 读写 -------------------------------------------------- */
int nmbin_read(const char* path, float** pv, unsigned** pt, int* pnv, int* pnt) {
  FILE* f;
  long sz;
  unsigned char* buf;
  unsigned ver, jl, nv, nt;
  if (!path || !pv || !pt || !pnv || !pnt) return 0;
  *pv = 0; *pt = 0; *pnv = 0; *pnt = 0;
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
  jl = *(unsigned*)(buf + 8);
  nv = *(unsigned*)(buf + 12);
  nt = *(unsigned*)(buf + 16);
  if (ver != 2 || jl > 4096 || !nv || !nt || nv > 2000000 || nt > 4000000) {
    free(buf); elog("nm: bad header ver=%u nv=%u nt=%u", ver, nv, nt); return 0;
  }
  if ((long)(20 + jl) + (long)nv * 12 + (long)nt * 12 > sz) {
    free(buf); elog("nm: truncated"); return 0;
  }
  *pv = (float*)malloc((size_t)nv * 12);
  *pt = (unsigned*)malloc((size_t)nt * 12);
  if (!*pv || !*pt) { free(*pv); free(*pt); *pv = 0; *pt = 0; free(buf); return 0; }
  memcpy(*pv, buf + 20 + jl, (size_t)nv * 12);
  memcpy(*pt, buf + 20 + jl + (size_t)nv * 12, (size_t)nt * 12);
  *pnv = (int)nv;
  *pnt = (int)nt;
  free(buf);
  return 1;
}

int nmbin_write(const char* path, const float* v, int nv, const unsigned* t, int nt,
                int addN, int cutN) {
  char tmp[MAX_PATH];
  char js[256];
  int jl;
  FILE* f;
  if (!path || !v || !t || nv <= 0 || nt <= 0) return 0;
  jl = snprintf(js, sizeof js,
                "{\"source\":\"navedit-merge\",\"add\":%d,\"cut\":%d,\"verts\":%d,\"tris\":%d}",
                addN, cutN, nv, nt);
  snprintf(tmp, sizeof tmp, "%s.tmp", path);
  f = fopen(tmp, "wb");
  if (!f) { elog("nm: 写不进 %s", tmp); return 0; }
  fwrite("UCFN", 1, 4, f);
  { unsigned h[4]; h[0] = 2; h[1] = (unsigned)jl; h[2] = (unsigned)nv; h[3] = (unsigned)nt;
    fwrite(h, 4, 4, f); }
  fwrite(js, 1, (size_t)jl, f);
  fwrite(v, 12, (size_t)nv, f);
  fwrite(t, 12, (size_t)nt, f);
  if (fclose(f) != 0) { elog("nm: flush 失败 %s", tmp); return 0; }
  if (!MoveFileExA(tmp, path, MOVEFILE_REPLACE_EXISTING)) {
    elog("nm: 替换 %s 失败 err=%lu", path, (unsigned long)GetLastError());
    DeleteFileA(tmp);
    return 0;
  }
  return 1;
}

/* ---- 合并缓冲 -------------------------------------------------------- */
static void rb_init(NMRBUF* rb, const float* v, const unsigned* t, int nv, int nt) {
  memset(rb, 0, sizeof *rb);
  if (nv < 0) nv = 0;
  if (nt < 0) nt = 0;
  rb->capV = (nv ? nv : 64) + 64; rb->capT = (nt ? nt : 64) + 64;
  rb->v = (float*)malloc((size_t)rb->capV * 12);
  rb->t = (unsigned*)malloc((size_t)rb->capT * 12);
  rb->o = (unsigned char*)malloc((size_t)rb->capT);
  if (!rb->v || !rb->t || !rb->o) { rb->nv = rb->nt = 0; return; }
  if (v && nv > 0) memcpy(rb->v, v, (size_t)nv * 12);
  if (t && nt > 0) { memcpy(rb->t, t, (size_t)nt * 12); memset(rb->o, 0, (size_t)nt); }
  rb->nv = nv; rb->nt = nt;
}

static void rb_free(NMRBUF* rb) {
  free(rb->v); free(rb->t); free(rb->o);
  rb->v = 0; rb->t = 0; rb->o = 0; rb->nv = rb->nt = rb->capV = rb->capT = 0;
}

static void rb_grow_v(NMRBUF* rb, int cap) {
  float* p = (float*)malloc((size_t)cap * 12);
  if (!p) { g_over = 1; return; }
  if (rb->nv) memcpy(p, rb->v, (size_t)rb->nv * 12);
  free(rb->v);
  rb->v = p;
  rb->capV = cap;
}

static int rb_addv(NMRBUF* rb, float x, float y, float z) {
  if (rb->nv >= NMR_VMAX) { g_over = 1; return -1; }
  if (rb->nv >= rb->capV) {
    rb_grow_v(rb, rb->capV + 256);
    if (g_over) return -1;
  }
  rb->v[rb->nv * 3] = x;
  rb->v[rb->nv * 3 + 1] = y;
  rb->v[rb->nv * 3 + 2] = z;
  return rb->nv++;
}

static int rb_weld(NMRBUF* rb, float x, float y, float z) {
  int i;
  for (i = 0; i < rb->nv; i++) {
    float dx = rb->v[i * 3] - x, dy = rb->v[i * 3 + 1] - y, dz = rb->v[i * 3 + 2] - z;
    if (dx * dx + dy * dy + dz * dz <= NMR_WELD * NMR_WELD) return i;
  }
  return rb_addv(rb, x, y, z);
}

static void rb_addt(NMRBUF* rb, int a, int b, int c, unsigned char org) {
  float ux, uy, uz, vx, vy, vz;
  if (a == b || b == c || a == c) return;
  ux = rb->v[b * 3] - rb->v[a * 3];
  uy = rb->v[b * 3 + 1] - rb->v[a * 3 + 1];
  uz = rb->v[b * 3 + 2] - rb->v[a * 3 + 2];
  vx = rb->v[c * 3] - rb->v[a * 3];
  vy = rb->v[c * 3 + 1] - rb->v[a * 3 + 1];
  vz = rb->v[c * 3 + 2] - rb->v[a * 3 + 2];
  if (fabsf(uy * vx - ux * vy) + fabsf(uz * vx - ux * vz) + fabsf(uy * vz - uz * vy) < 1e-7f)
    return;
  if (rb->nt >= rb->capT) {
    int cap = rb->capT + 1024;
    unsigned* t = (unsigned*)malloc((size_t)cap * 12);
    unsigned char* o = (unsigned char*)malloc((size_t)cap);
    if (!t || !o) { free(t); free(o); g_over = 1; return; }
    if (rb->nt) {
      memcpy(t, rb->t, (size_t)rb->nt * 12);
      memcpy(o, rb->o, (size_t)rb->nt);
    }
    free(rb->t);
    free(rb->o);
    rb->t = t;
    rb->o = o;
    rb->capT = cap;
  }
  rb->t[rb->nt * 3] = (unsigned)a;
  rb->t[rb->nt * 3 + 1] = (unsigned)b;
  rb->t[rb->nt * 3 + 2] = (unsigned)c;
  rb->o[rb->nt] = org;
  rb->nt++;
}

/* 点是不是已经在某个格子里被底座面覆盖（避免叠两层节点） */
static int nr_covered(const NMRBUF* rb, int baseNT, float x, float y, float z) {
  int i;
  for (i = 0; i < baseNT; i++) {
    int ia = (int)rb->t[i * 3], ib = (int)rb->t[i * 3 + 1], ic = (int)rb->t[i * 3 + 2];
    float ax = rb->v[ia * 3], az = rb->v[ia * 3 + 2];
    float bx = rb->v[ib * 3], bz = rb->v[ib * 3 + 2];
    float cx = rb->v[ic * 3], cz = rb->v[ic * 3 + 2];
    float d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
    float l1, l2, l3, py;
    if (fabsf(d) < 1e-6f) continue;
    l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / d;
    l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / d;
    l3 = 1.0f - l1 - l2;
    if (l1 < 0.001f || l2 < 0.001f || l3 < 0.001f) continue;
    py = l1 * rb->v[ia * 3 + 1] + l2 * rb->v[ib * 3 + 1] + l3 * rb->v[ic * 3 + 1];
    if (fabsf(py - y) <= 0.35f) return 1;
  }
  return 0;
}

static void nr_add_rect(NMRBUF* rb, const NMRECT* r, int baseNT, int* vidx) {
  V3 u, v;
  float cw, cd;
  int i, j, n1 = r->nx + 1;
  nr_basis(r->yaw, &u, &v);
  cw = r->w / (float)r->nx;
  cd = r->d / (float)r->nz;
  for (j = 0; j <= r->nz; j++) {
    for (i = 0; i <= r->nx; i++) {
      V3 p;
      float base = r->h[j * n1 + i];
      p = vadd(r->a, vadd(vmul(u, (float)i * cw), vmul(v, (float)j * cd)));
      p.y = base;
      vidx[j * n1 + i] = rb_weld(rb, p.x, p.y, p.z);
    }
  }
  for (j = 0; j < r->nz; j++) {
    for (i = 0; i < r->nx; i++) {
      int i00 = vidx[j * n1 + i], i10 = vidx[j * n1 + i + 1];
      int i01 = vidx[(j + 1) * n1 + i], i11 = vidx[(j + 1) * n1 + i + 1];
      V3 c;
      float d1, d2;
      if (i00 < 0 || i10 < 0 || i01 < 0 || i11 < 0) continue;
      c.x = (rb->v[i00 * 3] + rb->v[i10 * 3] + rb->v[i01 * 3] + rb->v[i11 * 3]) * 0.25f;
      c.z = (rb->v[i00 * 3 + 2] + rb->v[i10 * 3 + 2] + rb->v[i01 * 3 + 2] + rb->v[i11 * 3 + 2]) * 0.25f;
      c.y = (rb->v[i00 * 3 + 1] + rb->v[i10 * 3 + 1] + rb->v[i01 * 3 + 1] + rb->v[i11 * 3 + 1]) * 0.25f;
      if (nr_covered(rb, rb->nt, c.x, c.y, c.z)) continue;
      d1 = 0.0f; d2 = 0.0f;
      { V3 p00, p11, p10, p01;
        p00 = nv3(rb->v[i00*3], rb->v[i00*3+1], rb->v[i00*3+2]);
        p11 = nv3(rb->v[i11*3], rb->v[i11*3+1], rb->v[i11*3+2]);
        p10 = nv3(rb->v[i10*3], rb->v[i10*3+1], rb->v[i10*3+2]);
        p01 = nv3(rb->v[i01*3], rb->v[i01*3+1], rb->v[i01*3+2]);
        d1 = vlen2(vsub(p00, p11)); d2 = vlen2(vsub(p10, p01));
      }
      {
        unsigned char org = r->pend ? 2 : 1;   /* 2 = 还没生效的补块 */
        if (d1 <= d2) {
          rb_addt(rb, i00, i01, i11, org);
          rb_addt(rb, i00, i11, i10, org);
        } else {
          rb_addt(rb, i00, i01, i10, org);
          rb_addt(rb, i10, i01, i11, org);
        }
      }
    }
  }
}

/* 点在不在线段上（不含端点），返回参数 t */
static int nr_on_seg(const float* p, const float* a, const float* b, float tol, float* tOut) {
  float dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
  float len2 = dx * dx + dy * dy + dz * dz;
  float t, cx, cy, cz, d2;
  if (len2 < 1e-8f) return 0;
  t = ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy + (p[2] - a[2]) * dz) / len2;
  if (t <= 0.002f || t >= 0.998f) return 0;
  cx = a[0] + dx * t; cy = a[1] + dy * t; cz = a[2] + dz * t;
  d2 = (p[0] - cx) * (p[0] - cx) + (p[1] - cy) * (p[1] - cy) + (p[2] - cz) * (p[2] - cz);
  if (d2 > tol * tol) return 0;
  if (tOut) *tOut = t;
  return 1;
}

static void nr_edge_pts(const NMRBUF* rb, int ia, int ib, int* bd, int* n) {
  int i, k, hn = 0;
  int hits[64];
  float ts[64];
  for (i = 0; i < rb->nv; i++) {
    float t;
    if (i == ia || i == ib) continue;
    if (!nr_on_seg(&rb->v[i * 3], &rb->v[ia * 3], &rb->v[ib * 3], 0.025f, &t)) continue;
    if (hn >= 64) break;
    for (k = hn; k > 0 && ts[k - 1] > t; k--) { ts[k] = ts[k - 1]; hits[k] = hits[k - 1]; }
    ts[k] = t; hits[k] = i; hn++;
  }
  for (k = 0; k < hn; k++) bd[(*n)++] = hits[k];
}

/* 把一条边上有别的顶点的三角形按边界扇形重切，保证共享边索引成对 */
static void nr_split_tri(NMRBUF* out, const NMRBUF* in, int tri) {
  int a = (int)in->t[tri * 3], b = (int)in->t[tri * 3 + 1], c = (int)in->t[tri * 3 + 2];
  int bd[3 + 3 * 64];
  int n = 0, i, ct;
  unsigned char org = in->o[tri];
  bd[n++] = a;
  nr_edge_pts(in, a, b, bd, &n);
  bd[n++] = b;
  nr_edge_pts(in, b, c, bd, &n);
  bd[n++] = c;
  nr_edge_pts(in, c, a, bd, &n);
  if (n == 3) { rb_addt(out, a, b, c, org); return; }
  /* 有别的顶点压在这条边上：插一个重心，按边界边一分为多。
   * 不用「从某个角扇开」—— 边上的点会让扇出的三角形退化成零面积，
   * 那条子边就没有三角形认领，邻面照样连不上。 */
  ct = rb_addv(out,
               (in->v[a * 3] + in->v[b * 3] + in->v[c * 3]) / 3.0f,
               (in->v[a * 3 + 1] + in->v[b * 3 + 1] + in->v[c * 3 + 1]) / 3.0f,
               (in->v[a * 3 + 2] + in->v[b * 3 + 2] + in->v[c * 3 + 2]) / 3.0f);
  if (ct < 0) return;
  for (i = 0; i + 1 < n; i++) rb_addt(out, ct, bd[i], bd[i + 1], org);
}

static void nr_tsplit(NMRBUF* rb) {
  NMRBUF out;
  int i;
  memset(&out, 0, sizeof out);
  /* 顶点要单独拷一份：劈三角形时会给重心追加顶点，realloc 可能把 in->v 挪走，
   * 和 out.v 共用同一块就会读到野指针。预留 nv + nt 个位置，中途不再 realloc。 */
  out.capV = rb->nv + rb->nt + 64;
  out.v = (float*)malloc((size_t)out.capV * 12);
  out.nv = rb->nv;
  out.capT = rb->nt + 64;
  out.t = (unsigned*)malloc((size_t)out.capT * 12);
  out.o = (unsigned char*)malloc((size_t)out.capT);
  if (!out.v || !out.t || !out.o) { free(out.v); free(out.t); free(out.o); return; }
  memcpy(out.v, rb->v, (size_t)rb->nv * 12);
  for (i = 0; i < rb->nt; i++) nr_split_tri(&out, rb, i);
  free(rb->v); free(rb->t); free(rb->o);
  rb->v = out.v; rb->t = out.t; rb->o = out.o;
  rb->nv = out.nv; rb->nt = out.nt; rb->capV = out.capV; rb->capT = out.capT;
}

static int nr_shared_edges(const NMRBUF* rb, int baseNT) {
  int i, j, e, f, shared = 0;
  for (i = baseNT; i < rb->nt; i++) {
    for (e = 0; e < 3; e++) {
      int a = (int)rb->t[i * 3 + e], b = (int)rb->t[i * 3 + (e + 1) % 3];
      for (j = 0; j < baseNT; j++) {
        for (f = 0; f < 3; f++) {
          int c = (int)rb->t[j * 3 + f], d = (int)rb->t[j * 3 + (f + 1) % 3];
          if (c == b && d == a) { shared++; goto next_edge; }
        }
      }
    next_edge:;
    }
  }
  return shared;
}

#define NR_EHASH 16384u
static int nr_find_root(int* p, int x) {
  while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
  return x;
}
static void nr_union(int* p, int a, int b) {
  a = nr_find_root(p, a); b = nr_find_root(p, b);
  if (a != b) p[a] = b;
}

/* 按「同一条边（同一对顶点索引）」把三角形并成连通分量。
 * A* 只认共享边；只共用一个顶点不算接上，所以孤立统计必须走这里。 */
static void nr_mark_components(const NMRBUF* rb, int* used) {
  int* p;
  int* eh_tri;
  int* eh_key;
  unsigned char* good;
  int i, e;
  p = (int*)malloc((size_t)rb->nt * sizeof(int));
  eh_tri = (int*)malloc((size_t)NR_EHASH * sizeof(int));
  eh_key = (int*)malloc((size_t)NR_EHASH * sizeof(int));
  good = (unsigned char*)calloc((size_t)rb->nt, 1);
  if (!p || !eh_tri || !eh_key || !good) {
    free(p); free(eh_tri); free(eh_key); free(good);
    return;
  }
  for (i = 0; i < rb->nt; i++) {
    p[i] = i;
    eh_tri[i] = -1;
  }
  for (i = 0; i < (int)NR_EHASH; i++) eh_tri[i] = -1;
  for (i = 0; i < rb->nt; i++) {
    for (e = 0; e < 3; e++) {
      int a = (int)rb->t[i * 3 + e];
      int b = (int)rb->t[i * 3 + (e + 1) % 3];
      int lo = a < b ? a : b, hi = a < b ? b : a;
      unsigned key = ((unsigned)lo << 16) | (unsigned)hi;
      unsigned slot = (key * 2654435761u) & (NR_EHASH - 1u);
      unsigned guard = 0;
      for (;;) {
        if (eh_tri[slot] < 0) { eh_tri[slot] = i; eh_key[slot] = (int)key; break; }
        if ((unsigned)eh_key[slot] == key) { nr_union(p, i, eh_tri[slot]); break; }
        slot = (slot + 1) & (NR_EHASH - 1u);
        if (++guard > NR_EHASH) break;
      }
    }
  }
  for (i = 0; i < rb->nt; i++) if (rb->o[i] == 0) good[nr_find_root(p, i)] = 1;
  for (i = 0; i < rb->nt; i++) {
    if (!good[nr_find_root(p, i)]) continue;
    used[(int)rb->t[i * 3]] = 1;
    used[(int)rb->t[i * 3 + 1]] = 1;
    used[(int)rb->t[i * 3 + 2]] = 1;
  }
  free(p); free(eh_tri); free(eh_key); free(good);
}

static int nr_merge_all(NMRBUF* rb, int baseNT) {
  int* vidx;
  int ri, v;
  int* used;
  if (!g_nrN) return 0;
  vidx = (int*)malloc((size_t)NMR_MAX * NMR_NMAX * NMR_NMAX * sizeof(int));
  if (!vidx) return 0;
  memset(vidx, 0xFF, (size_t)NMR_MAX * NMR_NMAX * NMR_NMAX * sizeof(int));
  g_over = 0;
  for (ri = 0; ri < g_nrN; ri++) nr_add_rect(rb, &g_nr[ri], baseNT, vidx + ri * NMR_NMAX * NMR_NMAX);
  nr_tsplit(rb);
  g_statV = rb->nv;
  g_statEdge = nr_shared_edges(rb, baseNT);
  used = (int*)calloc((size_t)rb->nv, sizeof(int));
  g_statIso = 0;
  if (used) {
    /* 2026-12-13：改成按共享边做连通分量。以前按顶点传，一条边差 5 cm
     * 只碰到一个角也会算「接上」，日志出现「共享边 0 / 孤立 0」的矛盾。 */
    nr_mark_components(rb, used);
    for (ri = 0; ri < g_nrN; ri++) {
      int conn = 0;
      int base = ri * NMR_NMAX * NMR_NMAX;
      for (v = 0; v < NMR_NMAX * NMR_NMAX; v++) {
        if (vidx[base + v] < 0) continue;
        if (used[vidx[base + v]]) { conn = 1; break; }
      }
      if (!conn) g_statIso++;
    }
    free(used);
  }
  free(vidx);
  elog("navedit: 合并 %d 块 -> 顶点 %d / 三角 %d；共享边 %d；孤立 %d",
       g_nrN, rb->nv, rb->nt, g_statEdge, g_statIso);
  return 1;
}

int nmrect_apply(const char* dir, float** pv, unsigned** pt, int* pnv, int* pnt,
                 unsigned char** pflag) {
  NMRBUF rb;
  int baseNT = *pnt;
  if (pflag) *pflag = 0;
  nr_ensure(dir);
  g_statV = 0; g_statEdge = 0; g_statIso = 0;
  if (!g_nrN) return 0;
  /* 2026-12-13：允许没有底座（空白地图草稿把 navmesh.bin 收走了）：
   * 从 0 顶点开始，只靠 navedit 的补块建面。 */
  if (*pv && *pt && *pnv > 0 && *pnt > 0) rb_init(&rb, *pv, *pt, *pnv, *pnt);
  else rb_init(&rb, 0, 0, 0, 0);
  if (!rb.v || !rb.t || !rb.o) { rb_free(&rb); return 0; }
  if (!nr_merge_all(&rb, baseNT)) { rb_free(&rb); return 0; }
  if (g_over || rb.nv > NMR_VMAX) {
    elog("navedit: 合并顶到顶点上限 %d（%d），补块不装（只保留底座）", NMR_VMAX, rb.nv);
    g_statV = 0; g_statEdge = 0; g_statIso = g_nrN;
    rb_free(&rb);
    return 0;
  }
  if (pflag) {
    unsigned char* f = (unsigned char*)malloc((size_t)rb.nt);
    if (f) {
      int i;
      for (i = 0; i < rb.nt; i++)
        f[i] = (unsigned char)((rb.o[i] == 0 ? 1 : 0) | (rb.o[i] == 2 ? 2 : 0));
      *pflag = f;
    }
  }
  free(*pv); free(*pt);
  *pv = rb.v; *pt = rb.t; *pnv = rb.nv; *pnt = rb.nt;
  rb.v = 0; rb.t = 0;
  rb_free(&rb);
  return 1;
}

/* ---- 采样 / 落块 ----------------------------------------------------- */
/* 2026-12-13：采样返工。
 *  - 用 ground_below_n 看命中面法线：朝上的才是地面 / 坡面，墙和天花板单独计；
 *  - 窗口从「参考高度 + 1.8 m」向下 8 m，打空再用 a.y 补打一次；
 *  - 不再用 1.5 m 绝对容差，改成检查相邻格点落差（> 2.5 m 判太陡）；
 *  - 每个坏点带坐标返回，预览会画红叉，日志也会留一行。 */
typedef struct {
  int miss;        /* 射线打空 */
  int wall;        /* 打到墙 / 天花板（法线不朝上） */
  int bad;         /* miss + wall */
  float maxStep;   /* 相邻格点最大落差 */
  int stepI, stepJ;
  int cells;
  int covered;     /* 这一格已经被已有可走面盖住 */
  int fitBad;      /* 格心与地面差 > NMR_FIT_TOL 的格数 */
  int fitMiss;     /* 格心打不到地面的格数 */
  float maxFit;    /* 格心最大偏差（米） */
} NRSAMP;

static float nr_hint_y(float x, float z, float fb) {
  int i;
  if (!g_nmVerts || !g_nmTris) return fb;
  for (i = 0; i < g_nmTN; i++) {
    int ia = (int)g_nmTris[i * 3], ib = (int)g_nmTris[i * 3 + 1], ic = (int)g_nmTris[i * 3 + 2];
    float ax = g_nmVerts[ia * 3], az = g_nmVerts[ia * 3 + 2];
    float bx = g_nmVerts[ib * 3], bz = g_nmVerts[ib * 3 + 2];
    float cx = g_nmVerts[ic * 3], cz = g_nmVerts[ic * 3 + 2];
    float d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
    float l1, l2, l3;
    if (fabsf(d) < 1e-6f) continue;
    l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / d;
    l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / d;
    l3 = 1.0f - l1 - l2;
    if (l1 < 0.001f || l2 < 0.001f || l3 < 0.001f) continue;
    return l1 * g_nmVerts[ia * 3 + 1] + l2 * g_nmVerts[ib * 3 + 1] + l3 * g_nmVerts[ic * 3 + 1];
  }
  return fb;
}

/* 点 (x,z) 是不是已经在可走面上（底座 + 本会话已落的补块） */
static int nr_covered_mem(float x, float y, float z) {
  int i;
  if (g_nmVerts && g_nmTris) {
    for (i = 0; i < g_nmTN; i++) {
      int ia = (int)g_nmTris[i * 3], ib = (int)g_nmTris[i * 3 + 1], ic = (int)g_nmTris[i * 3 + 2];
      float ax = g_nmVerts[ia * 3], az = g_nmVerts[ia * 3 + 2];
      float bx = g_nmVerts[ib * 3], bz = g_nmVerts[ib * 3 + 2];
      float cx = g_nmVerts[ic * 3], cz = g_nmVerts[ic * 3 + 2];
      float d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
      float l1, l2, l3, py;
      if (fabsf(d) < 1e-6f) continue;
      l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / d;
      l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / d;
      l3 = 1.0f - l1 - l2;
      if (l1 < 0.001f || l2 < 0.001f || l3 < 0.001f) continue;
      py = l1 * g_nmVerts[ia * 3 + 1] + l2 * g_nmVerts[ib * 3 + 1] + l3 * g_nmVerts[ic * 3 + 1];
      if (fabsf(py - y) <= 0.35f) return 1;
    }
  }
  for (i = 0; i < g_nrN; i++) {
    const NMRECT* r = &g_nr[i];
    V3 u, v, rel;
    float du, dv;
    nr_basis(r->yaw, &u, &v);
    rel = nv3(x - r->a.x, 0.0f, z - r->a.z);
    du = vdot(rel, u); dv = vdot(rel, v);
    if (du < 0.0f || du > r->w || dv < 0.0f || dv > r->d) continue;
    if (fabsf(nr_height_at(r, du / r->w, dv / r->d) - y) <= 0.35f) return 1;
  }
  return 0;
}

static int nr_sample(const V3* a, float yaw, float w, float d, int nx, int nz,
                     float* hs, NRSAMP* st, V3* badPts, int badCap) {
  V3 u, v;
  float cw = w / (float)nx, cd = d / (float)nz;
  int i, j;
  unsigned char okv[NMR_NMAX * NMR_NMAX];
  memset(st, 0, sizeof *st);
  memset(okv, 0, sizeof okv);
  nr_basis(yaw, &u, &v);
  for (j = 0; j <= nz; j++) {
    for (i = 0; i <= nx; i++) {
      V3 p = vadd(*a, vadd(vmul(u, (float)i * cw), vmul(v, (float)j * cd)));
      V3 s, g;
      float hint = nr_hint_y(p.x, p.z, a->y);
      float ny = 1.0f;
      int got = 0;
      s.x = p.x; s.y = hint; s.z = p.z;
      if (ground_below_n(s, 1.8f, 8.0f, &g, &ny)) got = 1;
      else if (fabsf(hint - a->y) > 0.05f) {
        s.y = a->y;
        if (ground_below_n(s, 1.8f, 8.0f, &g, &ny)) got = 1;
      }
      st->cells++;
      if (!got) {
        st->miss++;
        hs[j * (nx + 1) + i] = hint;
        if (st->bad < badCap && badPts) badPts[st->bad] = s;
        st->bad++;
      } else if (ny < 0.2f) {
        st->wall++;
        hs[j * (nx + 1) + i] = g.y;
        if (st->bad < badCap && badPts) badPts[st->bad] = g;
        st->bad++;
      } else {
        hs[j * (nx + 1) + i] = g.y;
        okv[j * (nx + 1) + i] = 1;
      }
    }
  }
  /* 相邻格点落差：补块可以跟着台阶折，但不能一格跨几米 */
  for (j = 0; j <= nz; j++) {
    for (i = 0; i <= nx; i++) {
      if (!okv[j * (nx + 1) + i]) continue;
      if (i < nx && okv[j * (nx + 1) + i + 1]) {
        float diff = fabsf(hs[j * (nx + 1) + i + 1] - hs[j * (nx + 1) + i]);
        if (diff > st->maxStep) { st->maxStep = diff; st->stepI = i; st->stepJ = j; }
      }
      if (j < nz && okv[(j + 1) * (nx + 1) + i]) {
        float diff = fabsf(hs[(j + 1) * (nx + 1) + i] - hs[j * (nx + 1) + i]);
        if (diff > st->maxStep) { st->maxStep = diff; st->stepI = i; st->stepJ = j; }
      }
    }
  }
  return st->bad;
}

/* 2026-12-13：贴地质量检查。格点都在地上不代表格子中间也贴地：
 * 每格中心打一条向下的射线，和补块在这点的高度比。差 > tol 就是「贴不上」。
 * 预览 10 Hz、落块一次，每格一根，开销可接受。 */
static void nr_fit_cells(const V3* a, float yaw, float w, float d, int nx, int nz,
                         const float* hs, float tol, NRSAMP* st, V3* badPts, int cap) {
  V3 u, v;
  float cw = w / (float)nx, cd = d / (float)nz;
  int i, j, n = 0;
  st->fitBad = 0;
  st->fitMiss = 0;
  st->maxFit = 0.0f;
  nr_basis(yaw, &u, &v);
  for (j = 0; j < nz; j++) {
    for (i = 0; i < nx; i++) {
      V3 c = vadd(*a, vadd(vmul(u, ((float)i + 0.5f) * cw), vmul(v, ((float)j + 0.5f) * cd)));
      float py = (hs[j * (nx + 1) + i] + hs[j * (nx + 1) + i + 1] +
                  hs[(j + 1) * (nx + 1) + i] + hs[(j + 1) * (nx + 1) + i + 1]) * 0.25f;
      V3 g;
      float ny = 1.0f, e;
      c.y = py;
      if (!ground_below_n(c, 1.8f, 8.0f, &g, &ny) || ny < 0.2f) {
        st->fitMiss++;
        if (badPts && n < cap) badPts[n++] = c;
        continue;
      }
      e = fabsf(g.y - py);
      if (e > st->maxFit) st->maxFit = e;
      if (e > tol) {
        st->fitBad++;
        if (badPts && n < cap) badPts[n++] = g;
      }
    }
  }
}

static void nr_sample_msg(const NRSAMP* st, char* out, int cap) {
  out[0] = 0;
  if (st->miss && st->wall)
    snprintf(out, (size_t)cap, "%d 个点悬空、%d 个点打到墙/天花板", st->miss, st->wall);
  else if (st->miss)
    snprintf(out, (size_t)cap, "%d 个点悬空（平台外 / 洞里），没打到地面", st->miss);
  else if (st->wall)
    snprintf(out, (size_t)cap, "%d 个点打到墙/天花板（法线不朝上）", st->wall);
  else if (st->maxStep > 2.5f)
    snprintf(out, (size_t)cap, "第 %d,%d 格相邻落差 %.1f m，太陡", st->stepI, st->stepJ, st->maxStep);
}

/* 已有面盖住的格子数 */
static int nr_covered_cells(const V3* a, float yaw, float w, float d, int nx, int nz, const float* hs) {
  V3 u, v;
  float cw = w / (float)nx, cd = d / (float)nz;
  int i, j, n = 0;
  nr_basis(yaw, &u, &v);
  for (j = 0; j < nz; j++) {
    for (i = 0; i < nx; i++) {
      V3 c = vadd(*a, vadd(vmul(u, ((float)i + 0.5f) * cw), vmul(v, ((float)j + 0.5f) * cd)));
      float y = (hs[j * (nx + 1) + i] + hs[j * (nx + 1) + i + 1] +
                 hs[(j + 1) * (nx + 1) + i] + hs[(j + 1) * (nx + 1) + i + 1]) * 0.25f;
      if (nr_covered_mem(c.x, y, c.z)) n++;
    }
  }
  return n;
}

/* 预览用的采样缓存：几何没变就不重复打射线 */
static NRSAMP g_pvSt;
static V3 g_pvPts[64];
static int g_pvN;
static char g_pvMsg[160];
static unsigned g_pvSig;
static DWORD g_pvMs;

static unsigned nr_sig_geom(const V3* a, float yaw, float w, float d, int nx, int nz) {
  unsigned h = 2166136261u;
  int k;
  float vals[6];
  vals[0] = a->x; vals[1] = a->z; vals[2] = yaw; vals[3] = w; vals[4] = d;
  for (k = 0; k < 5; k++) {
    int q = (int)(vals[k] * 32.0f + (vals[k] < 0 ? -0.5f : 0.5f));
    h = (h ^ (unsigned)q) * 16777619u;
  }
  h = (h ^ (unsigned)nx) * 16777619u;
  h = (h ^ (unsigned)nz) * 16777619u;
  return h;
}

static void nr_preview_check(const V3* a, float yaw, float w, float d, int nx, int nz) {
  unsigned sig = nr_sig_geom(a, yaw, w, d, nx, nz);
  DWORD now = GetTickCount();
  float hs[NMR_NMAX * NMR_NMAX];
  if (sig == g_pvSig) return;
  if (g_pvMs && now - g_pvMs < 120) return;   /* 10 Hz 左右，别每帧打几十根射线 */
  g_pvSig = sig;
  g_pvMs = now;
  g_pvN = 0;
  nr_sample(a, yaw, w, d, nx, nz, hs, &g_pvSt, g_pvPts, 64);
  if (g_pvSt.bad < 64) g_pvN = g_pvSt.bad; else g_pvN = 64;
  g_pvSt.fitBad = 0; g_pvSt.fitMiss = 0; g_pvSt.maxFit = 0.0f;
  if (!g_pvSt.bad) {
    int cap = 64 - g_pvN, n;
    nr_fit_cells(a, yaw, w, d, nx, nz, hs, NMR_FIT_TOL, &g_pvSt, g_pvPts + g_pvN, cap);
    n = g_pvSt.fitBad + g_pvSt.fitMiss;
    if (n > cap) n = cap;
    g_pvN += n;
  }
  g_pvSt.covered = nr_covered_cells(a, yaw, w, d, nx, nz, hs);
  if (g_pvSt.bad || g_pvSt.maxStep > 2.5f)
    nr_sample_msg(&g_pvSt, g_pvMsg, sizeof g_pvMsg);
  else if (g_pvSt.fitMiss)
    snprintf(g_pvMsg, sizeof g_pvMsg, "有 %d 格中心没打到地面，贴不上（落块会拒绝）", g_pvSt.fitMiss);
  else if (g_pvSt.fitBad)
    snprintf(g_pvMsg, sizeof g_pvMsg, "起伏 %.2f m · %d 格贴不上（落块会自动加密）", g_pvSt.maxFit, g_pvSt.fitBad);
  else if (g_pvSt.covered > 0 && g_pvSt.covered >= nx * nz)
    snprintf(g_pvMsg, sizeof g_pvMsg, "这块已经全在可走面上（合并时会跳过）");
  else if (g_pvSt.covered > 0)
    snprintf(g_pvMsg, sizeof g_pvMsg, "有 %d 格已在可走面上，合并时跳过", g_pvSt.covered);
  else
    snprintf(g_pvMsg, sizeof g_pvMsg, "贴地正常");
}

int nmrect_preview_bad(V3* pts, int maxPts) {
  int n = g_pvN, i;
  if (pts && maxPts > 0) for (i = 0; i < n && i < maxPts; i++) pts[i] = g_pvPts[i];
  return n;
}

void nmrect_preview_text(char* out, int cap) {
  if (out && cap > 0) snprintf(out, (size_t)cap, "%s", g_pvMsg);
}

static float nr_height_at(const NMRECT* r, float fu, float fv) {
  float x = clampf(fu, 0.0f, 1.0f) * (float)r->nx;
  float z = clampf(fv, 0.0f, 1.0f) * (float)r->nz;
  int i = (int)x, j = (int)z;
  float tx = x - (float)i, tz = z - (float)j;
  int n1 = r->nx + 1;
  float h00, h10, h01, h11;
  if (i >= r->nx) i = r->nx - 1;
  if (j >= r->nz) j = r->nz - 1;
  h00 = r->h[j * n1 + i]; h10 = r->h[j * n1 + i + 1];
  h01 = r->h[(j + 1) * n1 + i]; h11 = r->h[(j + 1) * n1 + i + 1];
  return (h00 * (1 - tx) + h10 * tx) * (1 - tz) + (h01 * (1 - tx) + h11 * tx) * tz;
}

static void nr_add_extra(const NMRECT* r) {
  V3 u, v;
  float cw = r->w / (float)r->nx, cd = r->d / (float)r->nz;
  int i, j, k;
  nr_basis(r->yaw, &u, &v);
  for (j = 0; j <= r->nz; j++) {
    for (i = 0; i <= r->nx; i++) {
      V3 p = vadd(r->a, vadd(vmul(u, (float)i * cw), vmul(v, (float)j * cd)));
      int dup = 0;
      p.y = r->h[j * (r->nx + 1) + i];
      for (k = 0; k < g_exN; k++) {
        float dx = g_exV[k * 3] - p.x, dy = g_exV[k * 3 + 1] - p.y, dz = g_exV[k * 3 + 2] - p.z;
        if (dx * dx + dy * dy + dz * dz <= NMR_WELD * NMR_WELD) { dup = 1; break; }
      }
      if (!dup && g_exN < NMR_VMAX) {
        g_exV[g_exN * 3] = p.x; g_exV[g_exN * 3 + 1] = p.y; g_exV[g_exN * 3 + 2] = p.z;
        g_exN++;
      }
    }
  }
}

int nmrect_state(void) { return g_mode; }
int nmrect_count(void) { return g_nrN; }
/* 2026-12-13：把 navedit 读进内存。空白地图草稿没有 navmesh.bin 时，
 * nm_load_tick 靠这个数决定建不建面；不先读盘，重进图永远是 0 块。 */
int nmrect_ensure(const char* dir) {
  nr_ensure(dir);
  return g_nrN;
}
int nmrect_dirty(void) { return g_dirty; }
void nmrect_cancel(void) { g_mode = 0; g_drag = 0; g_moveId = -1; g_mergeArm = 0; g_pvMsg[0] = 0; }

int nmrect_aim(V3* p) {
  V3 hit;
  if (!cam_point(&hit)) return 0;
  if (p) *p = hit;
  return 1;
}

static int nr_snap(V3* p) {
  float r = nr_snap_r();
  float best, bx = 0, by = 0, bz = 0;
  int i, found = 0;
  if (r <= 0) return 0;
  best = r * r;
  if (g_nmVerts) {
    for (i = 0; i < g_nmVN; i++) {
      float dx = g_nmVerts[i * 3] - p->x, dy = g_nmVerts[i * 3 + 1] - p->y, dz = g_nmVerts[i * 3 + 2] - p->z;
      float d2 = dx * dx + dy * dy + dz * dz;
      if (d2 < best) { best = d2; bx = g_nmVerts[i * 3]; by = g_nmVerts[i * 3 + 1]; bz = g_nmVerts[i * 3 + 2]; found = 1; }
    }
  }
  for (i = 0; i < g_exN; i++) {
    float dx = g_exV[i * 3] - p->x, dy = g_exV[i * 3 + 1] - p->y, dz = g_exV[i * 3 + 2] - p->z;
    float d2 = dx * dx + dy * dy + dz * dz;
    if (d2 < best) { best = d2; bx = g_exV[i * 3]; by = g_exV[i * 3 + 1]; bz = g_exV[i * 3 + 2]; found = 1; }
  }
  if (found) { p->x = bx; p->y = by; p->z = bz; return 1; }
  if (g_nmVerts && g_nmTris) {
    for (i = 0; i < g_nmTN; i++) {
      int e;
      for (e = 0; e < 3; e++) {
        int ia = (int)g_nmTris[i * 3 + e], ib = (int)g_nmTris[i * 3 + (e + 1) % 3];
        float ax = g_nmVerts[ia * 3], ay = g_nmVerts[ia * 3 + 1], az = g_nmVerts[ia * 3 + 2];
        float dx = g_nmVerts[ib * 3] - ax, dy = g_nmVerts[ib * 3 + 1] - ay, dz = g_nmVerts[ib * 3 + 2] - az;
        float len2 = dx * dx + dy * dy + dz * dz;
        float t, cx, cy, cz, d2;
        if (len2 < 1e-8f) continue;
        t = ((p->x - ax) * dx + (p->y - ay) * dy + (p->z - az) * dz) / len2;
        if (t < 0.0f) t = 0.0f;
        if (t > 1.0f) t = 1.0f;
        cx = ax + dx * t; cy = ay + dy * t; cz = az + dz * t;
        d2 = (p->x - cx) * (p->x - cx) + (p->y - cy) * (p->y - cy) + (p->z - cz) * (p->z - cz);
        if (d2 < best) { best = d2; bx = cx; by = cy; bz = cz; found = 1; }
      }
    }
  }
  if (found) { p->x = bx; p->y = by; p->z = bz; }
  return found;
}

/* 2026-12-13：朝向不再跟相机 15° 硬切。优先级：
 *   1) 6 m 内已有补块 -> 用它的轴（平行）；
 *   2) 2.5 m 内有面网边 -> 用那条边的方向；
 *   3) 都没有 -> 世界轴 0/90 里离相机近的那个。
 * g_yawOff 是用户按 ←/→ 手动转的增量。 */
static int g_yawSrc;      /* 0 世界轴 1 补块 2 面网边 */
static int g_alignId;
static float g_yawBase, g_yawOff;

static float nr_ang(float d) { while (d > 180.0f) d -= 360.0f; while (d < -180.0f) d += 360.0f; return d; }

static float nr_axis_pick(float baseYaw, float camYaw) {
  float a = baseYaw, b = baseYaw + 90.0f;
  return (fabsf(nr_ang(a - camYaw)) <= fabsf(nr_ang(b - camYaw))) ? a : b;
}

static float nr_pick_yaw(const V3* a, float camYaw) {
  int i, k;
  float best = 0.0f, bestDist = 1e9f;
  if (camYaw < -900.0f) camYaw = 0.0f;
  g_yawSrc = 0; g_alignId = 0;

  /* 1) 邻近补块 */
  for (i = 0; i < g_nrN; i++) {
    const NMRECT* r = &g_nr[i];
    V3 u, v, c;
    float dx, dz, dist;
    nr_basis(r->yaw, &u, &v);
    c = vadd(r->a, vadd(vmul(u, r->w * 0.5f), vmul(v, r->d * 0.5f)));
    dx = c.x - a->x; dz = c.z - a->z;
    dist = sqrtf(dx * dx + dz * dz);
    if (dist > 6.0f) continue;
    if (fabsf(r->a.y - a->y) > 2.0f) continue;
    if (dist < bestDist) {
      best = nr_axis_pick(r->yaw, camYaw);
      bestDist = dist;
      g_yawSrc = 1;
      g_alignId = r->id;
    }
  }
  if (g_yawSrc == 1) return best;

  /* 2) 面网边 */
  if (g_nmVerts && g_nmTris) {
    bestDist = 1e9f;
    for (i = 0; i < g_nmTN; i++) {
      for (k = 0; k < 3; k++) {
        int ia = (int)g_nmTris[i * 3 + k], ib = (int)g_nmTris[i * 3 + (k + 1) % 3];
        float ax = g_nmVerts[ia * 3], az = g_nmVerts[ia * 3 + 2];
        float bx = g_nmVerts[ib * 3], bz = g_nmVerts[ib * 3 + 2];
        float dx = bx - ax, dz = bz - az;
        float L2 = dx * dx + dz * dz;
        float t, px, pz, dist, ey;
        if (L2 < 0.04f) continue;
        t = ((a->x - ax) * dx + (a->z - az) * dz) / L2;
        if (t < 0.0f) t = 0.0f;
        if (t > 1.0f) t = 1.0f;
        px = ax + dx * t; pz = az + dz * t;
        dist = sqrtf((a->x - px) * (a->x - px) + (a->z - pz) * (a->z - pz));
        if (dist > 2.5f) continue;
        if (fabsf(g_nmVerts[ia * 3 + 1] - a->y) > 1.5f) continue;
        if (fabsf(g_nmVerts[ib * 3 + 1] - a->y) > 1.5f) continue;
        if (dist < bestDist) {
          ey = atan2f(dx, dz) * 57.2957795f;
          best = nr_axis_pick(ey, camYaw);
          bestDist = dist;
          g_yawSrc = 2;
        }
      }
    }
    if (g_yawSrc == 2) return best;
  }

  /* 3) 世界轴 */
  best = (fabsf(nr_ang(0.0f - camYaw)) <= fabsf(nr_ang(90.0f - camYaw))) ? 0.0f : 90.0f;
  g_yawSrc = 0;
  return best;
}

/* 整边磁吸：把矩形四条边里最靠近的一条，平移到参考边（底座 / 已有补块）上。
 * 只平移，不转向、不缩放；候选要求平行（8° 内）、投影有重叠、距离 0.4 m 内。 */
static void nr_magnet_rect(V3* a, float yaw, float w, float d) {
  V3 u, v, bestDelta = { 0, 0, 0 };
  float bestLen = 0.4f;
  int e, i, k, found = 0;
  nr_basis(yaw, &u, &v);
  for (e = 0; e < 4; e++) {
    V3 mid, dir;
    float len;
    if (e == 0) { mid = vadd(*a, vmul(u, w * 0.5f)); dir = u; len = w; }
    else if (e == 1) { mid = vadd(*a, vadd(vmul(u, w), vmul(v, d * 0.5f))); dir = v; len = d; }
    else if (e == 2) { mid = vadd(*a, vadd(vmul(u, w * 0.5f), vmul(v, d))); dir = u; len = w; }
    else { mid = vadd(*a, vmul(v, d * 0.5f)); dir = v; len = d; }
    (void)len;
    /* 底座边 */
    if (g_nmVerts && g_nmTris) {
      for (i = 0; i < g_nmTN; i++) {
        for (k = 0; k < 3; k++) {
          int ia = (int)g_nmTris[i * 3 + k], ib = (int)g_nmTris[i * 3 + (k + 1) % 3];
          V3 pa = nv3(g_nmVerts[ia * 3], g_nmVerts[ia * 3 + 1], g_nmVerts[ia * 3 + 2]);
          V3 pb = nv3(g_nmVerts[ib * 3], g_nmVerts[ib * 3 + 1], g_nmVerts[ib * 3 + 2]);
          V3 rd = vsub(pb, pa);
          float L = sqrtf(vlen2(rd));
          float dux, duz, rux, ruz, t, dist2;
          V3 proj, delta;
          if (L < 0.25f) continue;
          rux = rd.x / L; ruz = rd.z / L;
          dux = dir.x; duz = dir.z;
          if (fabsf(dux * rux + duz * ruz) < 0.99f) continue;     /* 8° 内 */
          t = ((mid.x - pa.x) * rux + (mid.z - pa.z) * ruz);
          if (t < -0.5f || t > L + 0.5f) continue;
          proj = nv3(pa.x + rux * t, pa.y + (pb.y - pa.y) * (t / L), pa.z + ruz * t);
          delta = vsub(proj, mid);
          delta.y = 0.0f;   /* 只平移平面位置，高度交给贴地采样 */
          dist2 = sqrtf(vlen2(delta));
          if (dist2 < bestLen) { bestLen = dist2; bestDelta = delta; found = 1; }
        }
      }
    }
    /* 已有补块的边 */
    for (i = 0; i < g_nrN; i++) {
      const NMRECT* r = &g_nr[i];
      V3 ru, rv, c[4];
      int q;
      nr_basis(r->yaw, &ru, &rv);
      c[0] = r->a;
      c[1] = vadd(r->a, vmul(ru, r->w));
      c[2] = vadd(r->a, vadd(vmul(ru, r->w), vmul(rv, r->d)));
      c[3] = vadd(r->a, vmul(rv, r->d));
      for (q = 0; q < 4; q++) {
        V3 pa = c[q], pb = c[(q + 1) % 4];
        V3 rd = vsub(pb, pa);
        float L = sqrtf(vlen2(rd));
        float dux, duz, rux, ruz, t, dist2;
        V3 proj, delta;
        if (L < 0.25f) continue;
        rux = rd.x / L; ruz = rd.z / L;
        dux = dir.x; duz = dir.z;
        if (fabsf(dux * rux + duz * ruz) < 0.99f) continue;
        t = ((mid.x - pa.x) * rux + (mid.z - pa.z) * ruz);
        if (t < -0.5f || t > L + 0.5f) continue;
        proj = nv3(pa.x + rux * t, pa.y + (pb.y - pa.y) * (t / L), pa.z + ruz * t);
        delta = vsub(proj, mid);
          delta.y = 0.0f;   /* 只平移平面位置，高度交给贴地采样 */
        dist2 = sqrtf(vlen2(delta));
        if (dist2 < bestLen) { bestLen = dist2; bestDelta = delta; found = 1; }
      }
    }
  }
  if (found) *a = vadd(*a, bestDelta);
}

void nmrect_rotate(int dir) {
  int shift = (GetAsyncKeyState(VK_SHIFT) & 0x8000) ? 1 : 15;
  g_yawOff += (float)(dir > 0 ? shift : -shift);
  g_yaw = g_yawBase + g_yawOff;
  toast_ok("补块朝向 %.0f°", g_yaw);
}

void nmrect_align_text(char* out, int cap) {
  if (!out || cap <= 0) return;
  if (g_yawSrc == 1) snprintf(out, (size_t)cap, "补块 #%d", g_alignId);
  else if (g_yawSrc == 2) snprintf(out, (size_t)cap, "面网边");
  else snprintf(out, (size_t)cap, "世界轴");
}

static void nr_fit(const V3* c, float yaw, const V3* hit,
                   V3* aOut, V3* bOut, float* wOut, float* dOut) {
  V3 u, v, rel, base;
  float du, dv;
  nr_basis(yaw, &u, &v);
  rel = vsub(*hit, *c);
  du = vdot(rel, u);
  dv = vdot(rel, v);
  base = *c;
  if (du < 0.0f) base = vadd(base, vmul(u, du));
  if (dv < 0.0f) base = vadd(base, vmul(v, dv));
  *wOut = fabsf(du);
  *dOut = fabsf(dv);
  if (*wOut < 0.5f) *wOut = 0.5f;
  if (*dOut < 0.5f) *dOut = 0.5f;
  *aOut = base;
  *bOut = vadd(base, vadd(vmul(u, *wOut), vmul(v, *dOut)));
}

int nmrect_preview_rect(V3* a, V3* b, float* yaw, float* w, float* d, int* nx, int* nz) {
  V3 hit, u, v;
  if (g_mode == 2) {
    if (!cam_point_strict(&hit)) return 0;
    nr_snap(&hit);
    nr_fit(&g_a, g_yaw, &hit, a, b, w, d);
    nr_magnet_rect(a, g_yaw, *w, *d);
    nr_basis(g_yaw, &u, &v);
    *b = vadd(*a, vadd(vmul(u, *w), vmul(v, *d)));
    *yaw = g_yaw;
    *nx = nr_cells(*w);
    *nz = nr_cells(*d);
    nr_preview_check(a, *yaw, *w, *d, *nx, *nz);
    return 1;
  }
  if (g_mode == 3) {
    const NMRECT* r = 0;
    int i;
    for (i = 0; i < g_nrN; i++) if (g_nr[i].id == g_moveId) { r = &g_nr[i]; break; }
    if (!r) return 0;
    if (!cam_point_strict(&hit)) return 0;
    nr_snap(&hit);
    *a = vadd(g_moveA0, vsub(hit, g_grab));
    nr_magnet_rect(a, r->yaw, r->w, r->d);
    nr_basis(r->yaw, &u, &v);
    *b = vadd(*a, vadd(vmul(u, r->w), vmul(v, r->d)));
    *yaw = r->yaw; *w = r->w; *d = r->d; *nx = r->nx; *nz = r->nz;
    nr_preview_check(a, *yaw, *w, *d, *nx, *nz);
    return 1;
  }
  return 0;
}

static int nr_set_a(void) {
  V3 p;
  float camYaw;
  if (!cam_point_strict(&p)) { toast_bad("准星没打到地面（别对着天空或空洞）"); return 0; }
  nr_snap(&p);
  g_a = p;
  camYaw = cam_dir_yaw();
  g_yawBase = nr_pick_yaw(&p, camYaw);
  g_yawOff = 0.0f;
  g_yaw = g_yawBase;
  { char al[40]; nmrect_align_text(al, sizeof al); toast_ok("朝向对齐：%s", al); }
  return 1;
}

static int nr_commit(void) {
  V3 a, b, badPts[8];
  float yaw = 0, w = 0, d = 0;
  int nx = 0, nz = 0, id = 0, i, cov, live, refined = 0;
  float hs[NMR_NMAX * NMR_NMAX];
  NRSAMP st;
  char msg[160];
  NMRECT* r;
  /* 2026-12-13：画之前先读盘。以前第一块常常在文件还没读进内存时就提交，
   * 随后 nmrect_apply 的 nr_ensure 读盘把刚画的这块冲掉（13:58 那次的 5x24 块）。 */
  nr_ensure(g_nrDir);
  if (!nmrect_preview_rect(&a, &b, &yaw, &w, &d, &nx, &nz)) {
    toast_bad("准星没打到地面：把准星放到要补的地面上");
    return 0;
  }
  if (w < 0.5f || d < 0.5f) { toast_bad("太小：至少 0.5 × 0.5 m"); return 0; }
  if (g_nrN >= NMR_MAX) { toast_bad("补块已满 %d 块", NMR_MAX); return 0; }
  /* 2026-12-13：地形适配。先按预览格距采样；格心贴不上就自动加密，
   * 加到 31 格还贴不上就拒绝，不落一块悬空/穿模的补块。 */
  for (i = 0; i < 4; i++) {
    nr_sample(&a, yaw, w, d, nx, nz, hs, &st, badPts, 8);
    if (st.bad) break;
    nr_fit_cells(&a, yaw, w, d, nx, nz, hs, NMR_FIT_TOL, &st, 0, 0);
    if (!st.fitBad && !st.fitMiss && st.maxStep <= 2.5f) break;
    if (nx >= NMR_NMAX - 1 && nz >= NMR_NMAX - 1) break;
    nx += nx / 2 + 1; if (nx > NMR_NMAX - 1) nx = NMR_NMAX - 1;
    nz += nz / 2 + 1; if (nz > NMR_NMAX - 1) nz = NMR_NMAX - 1;
    refined = 1;
  }
  nr_sample_msg(&st, msg, sizeof msg);
  if (st.bad || st.maxStep > 2.5f) {
    for (i = 0; i < st.bad && i < 5; i++)
      elog("navedit: bad point %.2f %.2f (hint y %.2f)", badPts[i].x, badPts[i].z, badPts[i].y);
    toast_bad("%s", msg);
    return 0;
  }
  if (st.fitMiss) {
    elog("navedit: fit reject miss=%d grid=%dx%d", st.fitMiss, nx, nz);
    toast_bad("%d 格下面没打到地面（空洞/平台外），贴不上；分成小块画", st.fitMiss);
    return 0;
  }
  if (st.maxFit > NMR_FIT_WORST || st.fitBad * 8 > nx * nz) {
    elog("navedit: fit reject max=%.2f bad=%d grid=%dx%d", st.maxFit, st.fitBad, nx, nz);
    toast_bad("这块地形起伏太大：最差 %.2f m、%d 格贴不上；把格子调小或分成小块画", st.maxFit, st.fitBad);
    return 0;
  }
  if (refined) elog("navedit: 地形起伏，格距自动加密到 %d x %d 格", nx, nz);
  cov = nr_covered_cells(&a, yaw, w, d, nx, nz, hs);
  if (cov >= nx * nz) {
    toast_bad("这块已经全在可走面上（%d 格全盖住），不用补；要改形状先挪开或挖掉", cov);
    elog("navedit: refuse add: all %d cells covered", cov);
    return 0;
  }
  for (i = 0; i < g_nrN; i++) if (g_nr[i].id > id) id = g_nr[i].id;
  {
    NMRECT tmp;
    memset(&tmp, 0, sizeof tmp);
    tmp.id = id + 1;
    tmp.a = a; tmp.yaw = yaw; tmp.w = w; tmp.d = d;
    tmp.cell = g_cell; tmp.nx = nx; tmp.nz = nz;
    memcpy(tmp.h, hs, sizeof(float) * (size_t)(nx + 1) * (size_t)(nz + 1));
    ed_step();
    nr_push_rect(NRU_ADD, 0, &tmp);
    g_nr[g_nrN++] = tmp;
    r = &g_nr[g_nrN - 1];
    r->pend = 1;               /* 这一块面网里还没有：画「待生效」层 */
  }
  g_dirty = 1;
  g_visDirty = 1;
  nr_add_extra(r);
  live = nmrect_live_apply();
  toast_ok("补块 #%d 已加：%.1f×%.1f m · %d 顶点%s%s%s",
           r->id, w, d, (nx + 1) * (nz + 1),
           refined ? " · 已自动加密" : "",
           cov ? " · 跳过已覆盖格" : "", live ? " · 已直接生效" : " · 重进图才生效（现在只画出来）");
  elog("navedit: add #%d (%.2f %.2f %.2f) yaw=%.1f (src=%d) %.2f×%.2f %dx%d cov=%d live=%d",
       r->id, a.x, a.y, a.z, yaw, g_yawSrc, w, d, nx, nz, cov, live);
  return 1;
}

static int nr_hit_rect(int* idOut) {
  V3 hit;
  int i, best = -1;
  float bestDy = 1.0f;
  if (!cam_point_strict(&hit)) return 0;
  for (i = 0; i < g_nrN; i++) {
    const NMRECT* r = &g_nr[i];
    V3 u, v, rel;
    float du, dv, hy, dy;
    nr_basis(r->yaw, &u, &v);
    rel = vsub(hit, r->a);
    du = vdot(rel, u); dv = vdot(rel, v);
    if (du < -0.2f || du > r->w + 0.2f) continue;
    if (dv < -0.2f || dv > r->d + 0.2f) continue;
    hy = nr_height_at(r, du / (r->w > 0.01f ? r->w : 1.0f), dv / (r->d > 0.01f ? r->d : 1.0f));
    dy = fabsf(hit.y - hy);
    if (dy <= bestDy) { bestDy = dy; best = i; }
  }
  if (best < 0) return 0;
  if (idOut) *idOut = g_nr[best].id;
  return 1;
}

static int nr_find(int id) {
  int i;
  for (i = 0; i < g_nrN; i++) if (g_nr[i].id == id) return i;
  return -1;
}

static void nr_delete(void) {
  int id, i;
  if (!nr_hit_rect(&id)) { toast_bad("准星没对着补块"); return; }
  i = nr_find(id);
  if (i < 0) return;
  ed_step();
  nr_push_rect(NRU_DEL, &g_nr[i], 0);
  memmove(&g_nr[i], &g_nr[i + 1], sizeof(NMRECT) * (size_t)(g_nrN - i - 1));
  g_nrN--;
  g_dirty = 1;
  g_visDirty = 1;
  {
    int live = nmrect_live_apply();
    toast_ok("补块 #%d 已删%s", id, live ? " · 已生效" : " · 重进图生效");
  }
  elog("navedit: del #%d", id);
}

static void nr_reground(void) {
  int id, i;
  float hs[NMR_NMAX * NMR_NMAX];
  NRSAMP st;
  char msg[160];
  NMRECT* r;
  if (!nr_hit_rect(&id)) { toast_bad("准星没对着补块"); return; }
  i = nr_find(id);
  if (i < 0) return;
  r = &g_nr[i];
  nr_sample(&r->a, r->yaw, r->w, r->d, r->nx, r->nz, hs, &st, 0, 0);
  nr_sample_msg(&st, msg, sizeof msg);
  if (st.bad || st.maxStep > 2.5f) { toast_bad("%s", msg); return; }
  {
    NMRECT neu = *r;
    memcpy(neu.h, hs, sizeof(float) * (size_t)(r->nx + 1) * (size_t)(r->nz + 1));
    ed_step();
    nr_push_rect(NRU_CHG, r, &neu);
    *r = neu;
    r->pend = 1;
  }
  g_dirty = 1;
  g_visDirty = 1;
  toast_ok("补块 #%d 已重新贴地%s", id, nmrect_live_apply() ? " · 已生效" : " · 重进图才生效");
}

static void nr_move_menu(void) {
  if (g_mode == 3) {
    int i = nr_find(g_moveId);
    V3 a, b;
    float yaw, w, d;
    int nx, nz, live;
    float hs[NMR_NMAX * NMR_NMAX];
    NRSAMP st;
    char msg[160];
    NMRECT* r;
    if (i < 0) { nmrect_cancel(); return; }
    r = &g_nr[i];
    if (!nmrect_preview_rect(&a, &b, &yaw, &w, &d, &nx, &nz)) { toast_bad("准星没打到地面"); return; }
    nr_sample(&a, r->yaw, r->w, r->d, r->nx, r->nz, hs, &st, 0, 0);
    nr_sample_msg(&st, msg, sizeof msg);
    if (st.bad || st.maxStep > 2.5f) { toast_bad("%s", msg); return; }
    {
      NMRECT neu = *r;
      neu.a = a;
      memcpy(neu.h, hs, sizeof(float) * (size_t)(r->nx + 1) * (size_t)(r->nz + 1));
      ed_step();
      nr_push_rect(NRU_CHG, r, &neu);
      *r = neu;
      r->pend = 1;
    }
    g_dirty = 1;
    g_visDirty = 1;
    nmrect_cancel();
    live = nmrect_live_apply();
    toast_ok("补块 #%d 已移动%s", r->id, live ? " · 已生效" : " · 重进图才生效");
    return;
  }
  {
    int id;
    V3 hit;
    if (!nr_hit_rect(&id)) { toast_bad("准星没对着补块"); return; }
    if (!cam_point(&hit)) return;
    g_moveId = id;
    g_grab = hit;
    { int i = nr_find(id); if (i >= 0) g_moveA0 = g_nr[i].a; else return; }
    g_mode = 3;
    toast_ok("已选中补块 #%d：移动到新位置再按 5（Esc 取消）", id);
  }
}

static int nr_merge_confirm(void) {
  if (!g_mergeArm) {
    g_mergeArm = 1;
    toast_bad("再按一次 5：把补块和挖洞合进 navmesh.bin（会先备份）");
    return 0;
  }
  g_mergeArm = 0;
  return 1;
}

static int nr_merge_to_bin(void) {
  char dir[200], path[MAX_PATH], bake[MAX_PATH], bak[MAX_PATH], arc[MAX_PATH], stamp[32];
  char nvpath[MAX_PATH];
  float* v = 0;
  unsigned* t = 0;
  int nv = 0, nt = 0, i, baseNT;
  NMRBUF rb;
  int addN, outV, outT;
  if (!g_nrN) { toast_bad("没有补块，不用合并"); return 0; }
  if (!nav_map_dir(dir, sizeof dir)) { toast_bad("认不出这张图"); return 0; }
  snprintf(path, sizeof path, "%s\\%s\\navmesh.bin", g_packRoot, dir);
  if (!nmbin_read(path, &v, &t, &nv, &nt)) { toast_bad("读不到 navmesh.bin"); return 0; }
  baseNT = nt;
  rb_init(&rb, v, t, nv, nt);
  free(v); free(t);
  if (!rb.v || !rb.t || !rb.o) { rb_free(&rb); toast_bad("内存不够"); return 0; }
  addN = g_nrN;
  if (g_nrN) nr_merge_all(&rb, baseNT);
  if (g_over) { rb_free(&rb); toast_bad("补块太多，顶点超过 %d，没合并", NMR_VMAX); return 0; }
  /* 顶点重排：只留还被三角形引用的 */
  {
    int* map = (int*)malloc((size_t)rb.nv * sizeof(int));
    int w = 0;
    if (map) {
      for (i = 0; i < rb.nv; i++) map[i] = -1;
      for (i = 0; i < rb.nt * 3; i++) {
        int idx = (int)rb.t[i];
        if (map[idx] < 0) {
          map[idx] = w;
          rb.v[w * 3] = rb.v[idx * 3];
          rb.v[w * 3 + 1] = rb.v[idx * 3 + 1];
          rb.v[w * 3 + 2] = rb.v[idx * 3 + 2];
          w++;
        }
        rb.t[i] = (unsigned)map[idx];
      }
      rb.nv = w;
      free(map);
    }
  }
  outV = rb.nv; outT = rb.nt;
  bake[0] = 0;
  if (nr_backup_root(dir, bake, sizeof bake, "bake")) ucf_mkdir_p(bake);
  nr_stamp(stamp, sizeof stamp);
  if (bake[0]) {
    snprintf(bak, sizeof bak, "%s\\navmesh.bak-%s.bin", bake, stamp);
    CopyFileA(path, bak, FALSE);
  }
  nr_path(nvpath, sizeof nvpath);
  arc[0] = 0;
  if (GetFileAttributesA(nvpath) != INVALID_FILE_ATTRIBUTES) {
    if (!bake[0]) { rb_free(&rb); toast_bad("认不出备份目录，没合并"); return 0; }
    snprintf(arc, sizeof arc, "%s\\navedit-merged-%s.txt", bake, stamp);
    if (!CopyFileA(nvpath, arc, FALSE)) {
      rb_free(&rb);
      toast_bad("归档 navedit.txt 失败，没合并（原文件都没动）");
      return 0;
    }
  }
  /* 先清空文本、再写 bin：bin 写失败就把归档贴回去，
   * 否则下次进图会拿旧文本在已合并的 bin 上再叠一遍。 */
  if (!nr_write_empty()) {
    if (arc[0]) CopyFileA(arc, nvpath, FALSE);
    rb_free(&rb);
    toast_bad("清空 navedit.txt 失败，没合并");
    return 0;
  }
  if (!nmbin_write(path, rb.v, rb.nv, rb.t, rb.nt, addN, 0)) {
    if (arc[0]) CopyFileA(arc, nvpath, FALSE);
    else DeleteFileA(nvpath);
    rb_free(&rb);
    toast_bad("写 navmesh.bin 失败：navedit.txt 已还原，bin 没动");
    return 0;
  }
  g_nrN = 0; g_dirty = 0; g_exN = 0; g_mode = 0;
  rb_free(&rb);
  g_nmDirty = 1;
  toast_ok("已合并：%d 顶点 / %d 三角；文本归档到 _backup\\bake\\；重进图生效", outV, outT);
  elog("navedit: merged into %s (%d v / %d t, add=%d)", path, outV, outT, addN);
  return 1;
}

/* ---- 菜单 / 鼠标 / 每帧 ---------------------------------------------- */
void nmrect_menu(int arg) {
  /* 成品档只读：补块 / 挖洞都写不了盘，别让人白画 */
  if (g_navSearch) { toast_bad("成品档只读：要改可走面，用控制台「编辑中」档启动"); return; }
  switch (arg) {
    case 0:
      if (g_mode == 0) {
        nr_ensure(g_nrDir);   /* 开画就先把 navedit 读进内存，文件里的块才不会丢 */
        g_mode = 1;
        toast_ok("准星定第一个角：按 5 或按住左键拖（Esc 取消）");
      }
      else if (g_mode == 1) { if (nr_set_a()) { g_mode = 2; g_drag = 0; } }
      else if (g_mode == 2) { if (nr_commit()) g_mode = 1; }
      break;
    case 1: nr_move_menu(); break;
    case 2: nr_delete(); break;
    case 3: nr_reground(); break;
    case 5: if (nr_merge_confirm()) nr_merge_to_bin(); break;
    default: break;
  }
}

int nmrect_mouse(int btn) {
  if (g_mode < 1) return 0;
  /* 只认当前页 / 当前行：挪到别的项上再点，交给菜单自己处理 */
  if (g_mode == 1 || g_mode == 2) {
    if (g_wpMenuSub != PG_NAV || g_wpMenuSubSel != 0) return 0;
  } else if (g_mode == 3) {
    if (g_wpMenuSub != PG_NAV || g_wpMenuSubSel != 1) return 0;
  }
  if (btn == 1) {
    if (g_mode == 1) {
      if (!nr_set_a()) return 1;
      g_mode = 2; g_drag = 1;
      return 1;
    }
    if (g_mode == 2) {
      if (nr_commit()) g_mode = 1;
      g_drag = 0;
      return 1;
    }
    if (g_mode == 3) { nr_move_menu(); return 1; }
  } else if (btn == 2) {
    nmrect_cancel();
    toast_ok("已取消");
    return 1;
  }
  return 0;
}

void nmrect_tick(void) {
  if (g_mode == 2 && g_drag && !(GetAsyncKeyState(VK_LBUTTON) & 0x8000)) {
    g_drag = 0;
    if (g_wpMenuSub != PG_NAV || g_wpMenuSubSel != 0) { nmrect_cancel(); return; }
    if (nr_commit()) g_mode = 1;
  }
}

void nmrect_cell_step(int dir) {
  static const float cells[3] = { 0.75f, 1.25f, 2.50f };
  int i;
  for (i = 0; i < 3; i++) if (fabsf(cells[i] - g_cell) < 0.01f) break;
  if (i >= 3) i = 1;
  i = (i + (dir > 0 ? 1 : 2)) % 3;
  g_cell = cells[i];
  toast_ok("格距 %.2f m", g_cell);
}

int nmrect_snap(void) { return g_snap; }
float nmrect_cell(void) { return g_cell; }

/* ---- 待生效层（2026-12-13）------------------------------------------
 * 当场生效默认关着：补块写进 navedit.txt，要重进图才合进面网。这段时间
 * ed_ghost 按这里的块自己画一层实线网格（青色），和真正可走面的绿线框分开。
 * pend 只表示「本会话改过」；读盘进来的块面网里已经有了，pend=0。 */
int nmrect_version(void) { return g_nrVer; }
int nmrect_pending_count(void) {
  int i, n = 0;
  for (i = 0; i < g_nrN; i++) if (g_nr[i].pend) n++;
  return n;
}
int nmrect_pending_get(int k, V3* a, float* yaw, float* w, float* d,
                       int* nx, int* nz, const float** h) {
  int i, n = 0;
  if (k < 0) return 0;
  for (i = 0; i < g_nrN; i++) {
    const NMRECT* r = &g_nr[i];
    if (!r->pend) continue;
    if (n++ != k) continue;
    if (a) *a = r->a;
    if (yaw) *yaw = r->yaw;
    if (w) *w = r->w;
    if (d) *d = r->d;
    if (nx) *nx = r->nx;
    if (nz) *nz = r->nz;
    if (h) *h = r->h;
    return 1;
  }
  return 0;
}
void nmrect_pending_clear(void) {
  int i;
  for (i = 0; i < g_nrN; i++) g_nr[i].pend = 0;
  g_nrVer++;
}
void nmrect_stats(int* n, int* verts, int* iso, int* edges) {
  if (n) *n = g_nrN;
  if (verts) *verts = g_statV;
  if (iso) *iso = g_statIso;
  if (edges) *edges = g_statEdge;
}

void nmrect_scene_reset(void) {
  g_mode = 0; g_drag = 0; g_moveId = -1;
  g_nrN = 0; g_loaded = 0; g_dirty = 0; g_nrDir[0] = 0;
  g_exN = 0; g_statV = g_statIso = g_statEdge = 0;
  g_mergeArm = 0;
}
