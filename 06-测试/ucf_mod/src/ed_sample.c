/* ed_sample.c - 录制 / 采集会话、玩家状态读数、跟随式可通行性采样
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_sample.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static CJREC g_cj[CJ_MAX];

static double g_trEye = 2.29;         /* 相机 − 脚底；只在退回相机时用 */


static GFCELL  g_gf[GF_MAX];

static int     g_gfIdx[GF_HASH];

static int     g_gfN;                 /* 表里多少格 */

static int     g_gfOn;                /* 采集中 */

static int     g_gfDirty;             /* 网格要重建 */

static unsigned g_gfVer = 1;          /* 格子集合的版本号（网格指纹） */

static V3      g_gfP;                 /* 最近一次采样时的玩家脚底 */

static int     g_gfSessN;             /* 本次开了以后新采到多少格 */

static int     g_gfSec;               /* 心跳计数（4 次 = 1 s：刷状态文件） */

static int     g_gfStatTurn;          /* 状态文件刷了多少次（10 次 = 10 s：写一行统计日志） */

static int     g_gfNoPl;              /* 拿不到玩家位置时只提示一次 */

static int     g_gfGrounded = 1;      /* 玩家此刻是不是踩在地上（空中不采：位置不准） */

static int     g_gfNoWrite;           /* 追加失败只提示一次 */

static char    g_gfDat[MAX_PATH];     /* <图>\edit\ground_samples.txt */

static char    g_gfMap[160];          /* 当前路径对应的图名（进图 / 换图后重算路径用） */

static char    g_gfLogP[MAX_PATH];    /* ground_follow.log */

static char    g_gfStatP[MAX_PATH];   /* ground_follow.status */

static unsigned g_gfSig[3];

static int      g_gfShowA[3];

/* 手动走图采点：和跟随采样共用左上角那行 HUD，gf_tick 关的时候不能把走图的字一起隐藏 */
static int      g_wgOn;

/* ---- 本文件内部用的前置声明 ---- */
static void tr_json(const char* s, char* out, int cap);
static void tr_player_lookup(void);
static P tr_player(void);
static int tr_read_player(P pl, PlSt* st);
static void snap_feet(V3* p);
static void jr_reset(JumpRec* j, FILE* fp);
static void jr_line(JumpRec* j, const PlSt* st, double t);
static void jr_step(JumpRec* j, const PlSt* st, double t, double run);
static int tr_read_state(PlSt* st, P* objOut);
static const char* ss_who_name(void);
static void ss_header(void);
static void ss_sample_player(void);
static unsigned gf_slot(int kx, int kz);
static int gf_find(int kx, int kz);
static int gf_wall_near(float cx, float cz, float gy, const V3* foot);
static int gf_put(int kx, int kz, float x, float z, float y);
static void gf_clear(void);
static const char* gfp(const char* ansi);
static void gflog(const char* fmt, ...);
static void gf_paths(int force);
static void gf_header(void);
static int gf_player_feet(V3* out);
static int gf_load(void);
static void gf_status(void);
static void gf_quad(float cx, float cz, float y, float r);
static int gf_apply(int k, int slot, unsigned sig);
static void gf_layer_hide(int k);
static void gf_hide(void);
static void gf_draw_cells(void);
static void gf_draw_ring(void);
static void gf_hud(int on);
static int gf_step(void);
static float sane_f(float v, float bad);
static void sane_v3(V3* v);
static void ss_sample_bots(void);            /* 定义在 bot 工具函数之后（依赖那一段） */
static void ss_sample_botpaths(void);        /* 人机寻路路线：只写独立日志，不混主轨迹 */
static void bp_header(void);                 /* 路线日志 header（第一份路线样本时写） */
void cj_remember(P startNode, const float* at, float ct0, float ct1) {
  int i;
  if (!startNode || g_cjN >= CJ_MAX) return;
  for (i = 0; i < g_cjN; i++) if (g_cj[i].startNode == startNode) return;
  g_cj[g_cjN].startNode = startNode;
  if (at) { g_cj[g_cjN].x = at[0]; g_cj[g_cjN].y = at[1]; g_cj[g_cjN].z = at[2]; }
  else { g_cj[g_cjN].x = g_cj[g_cjN].y = g_cj[g_cjN].z = 0.0f; }
  g_cj[g_cjN].ct0 = ct0;
  g_cj[g_cjN].ct1 = ct1;
  g_cjN++;
  elog("crouchjump: 登记跳链起点 %p (%.1f %.1f %.1f) 空中蹲 [%.2f, %.2f] s",
       startNode, at ? at[0] : 0.0f, at ? at[1] : 0.0f, at ? at[2] : 0.0f, ct0, ct1);
}

/* navcmd 是 GBK 写的；日志统一 UTF-8，中文图名 / 包名才不会变乱码。
 * 顺带把 " \ 和回车转义掉，保证每一行都是合法 JSON。 */
static void tr_json(const char* s, char* out, int cap) {
  wchar_t w[256];
  char u8[768];
  int i, j = 0, n;
  out[0] = 0;
  if (!s || !s[0] || cap < 4) return;
  u8[0] = 0;
  n = MultiByteToWideChar(CP_ACP, 0, s, -1, w, 256);
  if (n > 0 && WideCharToMultiByte(CP_UTF8, 0, w, -1, u8, sizeof u8, 0, 0) <= 0)
    u8[0] = 0;
  if (!u8[0]) {
    strncpy(u8, s, sizeof u8 - 1);
    u8[sizeof u8 - 1] = 0;
  }
  for (i = 0; u8[i] && j < cap - 2; i++) {
    unsigned char c = (unsigned char)u8[i];
    if (c == '"' || c == '\\') { out[j++] = '\\'; out[j++] = (char)c; }
    else if (c < 0x20) out[j++] = ' ';
    else out[j++] = (char)c;
  }
  out[j] = 0;
}

/* 会话内相对时间（秒）。t0q 在第一个样本落盘时重置，所以大厅里等的时间不计入。 */
double ss_now(void) {
  LARGE_INTEGER c;
  QueryPerformanceCounter(&c);
  if (!g_ss.freq.QuadPart) return 0.0;
  return (double)(c.QuadPart - g_ss.t0q.QuadPart) / (double)g_ss.freq.QuadPart;
}

/* ---- 本地玩家 ----------------------------------------------------------
 * 2026-11-24 采样改造：坐标改成"玩家脚底"，不再用相机（相机比脚底高 2.3 m，
 * 蹲下还会变，用它算跳高/落点会系统性偏）。
 * 拿玩家靠 find_objs(Player) + get_isMyPlayer（RVA 见 dump.cs 234492），
 * 每 2 s 最多找一次，指针靠 m_CachedPtr 判活；拿不到就退回相机估算并在
 * header 里写 "src":"camera"，分析端能一眼看出这份数据能不能当准。 */
static void tr_player_lookup(void) {
  P arr;
  int n, i;
  if (!g_plType) {
    if (!g_plCls) g_plCls = find_cls("", "Player");
    if (g_plCls && x_class_get_type && x_type_get_object)
      g_plType = x_type_get_object(x_class_get_type(g_plCls));
    if (!g_plType) return;
  }
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_plType, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0xC);
  if (n <= 0 || n > 256) return;
  for (i = 0; i < n; i++) {
    P pl = *(P*)((char*)arr + 0x10 + i * 4);
    if (!pl || !uobj_live(pl)) continue;
    /* 返回值是 il2cpp 的 bool（只有 AL 有效），按 int 收会把高位垃圾当成 true，
     * 可能挑到一个人机的 Player —— 必须用 unsigned char。 */
    if (((unsigned char(*)(P))RVA(R_PL_ISMY))(pl)) { g_trPlayer = pl; return; }
  }
}

static P tr_player(void) {
  static unsigned long long lastTry;
  unsigned long long now;
  if (g_trPlayer && uobj_live(g_trPlayer)) return g_trPlayer;
  g_trPlayer = 0;
  now = GetTickCount64();
  if (lastTry && now - lastTry < 2000) return 0;   /* 找不到别每帧扫全场景 */
  lastTry = now;
  tr_player_lookup();
  return g_trPlayer;
}

static int tr_read_player(P pl, PlSt* st) {
  P tr, vel;
  if (!pl || !uobj_live(pl)) return 0;
  tr = *(P*)((char*)pl + PL_CHAR_CONT);
  if (!tr || !mem_ok(tr, 0x20)) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &st->pos, 0);
  if (!isfinite(st->pos.x) || !isfinite(st->pos.y) || !isfinite(st->pos.z)) return 0;
  if (fabsf(st->pos.x) > 100000.0f || fabsf(st->pos.z) > 100000.0f) return 0;
  st->grounded = (*(unsigned char*)((char*)pl + PL_GROUNDED) != 0);
  st->vy = 0.0;
  vel = *(P*)((char*)pl + PL_VELDATA);
  if (vel && mem_ok(vel, PV_VELOCITY + 12)) st->vy = *(float*)((char*)vel + PV_VELOCITY + 4);
  return 1;
}

/* 任意 Player 的脚底坐标（人机也走这个）。梯子的攀爬体积判定用它：
 * 用 Player 根 Transform 的话，那个点在胶囊中心，比脚高约 0.9 m，
 * 判定就得靠"竖直放宽 1 m"去凑，接缝处会挂住状态（2026-12-12 的坑）。 */
int player_feet_any(P pl, V3* out) {
  PlSt st;
  if (!pl || !out) return 0;
  if (tr_read_player(pl, &st)) { *out = st.pos; return 1; }
  return 0;
}

/* 菜单归区用：本地玩家脚底。和 gf_player_feet 同一套取法，但不写跟随采样的
 * grounded 状态（菜单每 0.2 s 刷一次，不该改采样开关）。
 * 1 = 真的读到玩家；2 = 退回「相机 - 眼高」（同一套口径）；0 = 取不到。 */
int editor_player_feet(V3* out) {
  PlSt st;
  P pl = tr_player();
  P cam, go, tr;
  V3 c;
  if (!out) return 0;
  if (pl && tr_read_player(pl, &st)) { *out = st.pos; return 1; }
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam) return 0;
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &c, 0);
  c.y -= (float)g_trEye;
  *out = c;
  return 2;
}

/* ---- 跳跃结算 ----------------------------------------------------------
 * 2026-11-24：起跳判据从"离地 0.3 m"换成**竖直速度**（游戏 JumpPower = 10.5，
 * 玩家实测 9.5~10.5），落地用游戏自己的 isGrounded。落地那一帧直接结算一行事件：
 *   {"t":32.490,"ev":"jump","a":[起跳点],"b":[落点],"h":水平跳距,"rise":跳高,
 *    "air":滞空,"v0":起跳竖直速度,"run":起跳水平速度,"kind":"gap|mount|down|hop"}
 * kind：h < 0.5 = hop（原地小跳）；落点比起点高 0.5 m 以上 = mount（跳上高台/箱子）；
 *       低 0.5 m 以上 = down（跳下）；否则 gap（同高度跨缺口）。 */
static void jr_reset(JumpRec* j, FILE* fp) {
  memset(j, 0, sizeof *j);
  j->fp = fp;
}

static void jr_line(JumpRec* j, const PlSt* st, double t) {
  double h, dy, rise, air;
  const char* kind;
  V3 a = j->a, b = st->pos, af = a, bf = b;
  if (!j->fp) return;
  snap_feet(&af);                 /* 2026-12-04：事件里的起落点也按脚底写 */
  snap_feet(&bf);
  air = t - j->t0;
  if (air < 0.06 || air > 3.0) return;
  h = sqrt((double)(b.x - a.x) * (b.x - a.x) + (double)(b.z - a.z) * (b.z - a.z));
  dy = (double)b.y - (double)a.y;
  rise = j->apex - (double)a.y;
  if (h < 0.5) kind = "hop";
  else if (dy > 0.5) kind = "mount";
  /* 2026-11-27：主动起跳优先于「跳下」。v0 够大 + 滞空够久就是真跳，落点低一点也按 gap；
   * 否则蹲跳 / 跨缺口落到低 0.5~1 m 的台子会被记成 down，然后因为落差不够 2 m 被静默丢掉
   * （11-27 风暴那次 6.93 m 蹲跳就是这么没的）。判据和 ucf_rec._kind 必须一致。 */
  else if (j->v0 >= 9.0 && air >= 0.3) kind = "gap";
  else if (dy < -0.5) kind = "down";
  else kind = "gap";
  if (!strcmp(kind, "gap")) j->gap++;
  else if (!strcmp(kind, "mount")) j->mount++;
  else if (!strcmp(kind, "down")) j->down++;
  else j->hop++;
  j->n++;
  fprintf(j->fp, "{\"t\":%.3f,\"ev\":\"jump\",\"a\":[%.3f,%.3f,%.3f],"
                 "\"b\":[%.3f,%.3f,%.3f],\"h\":%.3f,\"rise\":%.3f,"
                 "\"air\":%.3f,\"v0\":%.1f,\"run\":%.1f,\"kind\":\"%s\","
                 "\"ct\":[%.3f,%.3f],\"ctb\":%d}\n",
          t, af.x, af.y, af.z, bf.x, bf.y, bf.z, h, rise, air, j->v0, j->run, kind,
          j->ct0, j->ct1, j->ctb);
}

static void jr_step(JumpRec* j, const PlSt* st, double t, double run) {
  if (!j->air) {
    if (st->vy > 6.0 && j->hasPrev && j->grounded) {
      j->air = 1;
      j->a = j->prev;                 /* 离地前最后一个接地样本 = 起跳点 */
      j->t0 = j->lastT;
      j->v0 = st->vy;
      j->run = run;
      j->apex = j->prev.y;            /* 跳高基准 = 起跳脚底 */
      j->ctb = j->prevCt;             /* 起跳前那一帧蹲着 = 「蹲着起跳」 */
      j->ct0 = -1.0;
      j->ct1 = -1.0;
      j->ctOn = 0;
    }
  } else {
    if ((double)st->pos.y > j->apex) j->apex = st->pos.y;
    /* 空中蹲的起止：只记「离地 -> 落地」这一段；落地后的蹲行不算进这一跳 */
    if (st->ct) {
      if (!j->ctOn) {
        j->ctOn = 1;
        if (j->ct0 < 0.0) j->ct0 = t - j->t0;
      }
    } else if (j->ctOn) {
      j->ctOn = 0;
      if (j->ct1 < 0.0) j->ct1 = t - j->t0;
    }
    if (st->grounded && (t - j->t0) > 0.06) {
      jr_line(j, st, t);
      j->air = 0;
    } else if (t - j->t0 > 3.0) {
      j->air = 0;                     /* 卡住 / 掉进虚空：这一跳作废 */
    }
  }
  j->prev = st->pos;
  j->hasPrev = 1;
  j->grounded = st->grounded;
  j->lastT = t;
  j->prevCt = st->ct;
}

/* 读一帧玩家状态：1 = 从玩家对象读到，2 = 退回相机 + 眼高估算，0 = 这一帧拿不到。
 * 相机模式的射线只用来判"是否在地面"和跟住眼高，绝不再当成坐标高度
 * （它会被楼层/平台骗，2026-11-24 实测一帧能跳 9.5 m）。 */
static int tr_read_state(PlSt* st, P* objOut) {
  V3 camPos, dir;
  char hb[128];
  P cam, go, tr;
  double gap = 0.0;
  int hit = 0;
  P obj = tr_player();
  if (obj && tr_read_player(obj, st)) {
    if (objOut) *objOut = obj;
    return 1;
  }
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam) return 0;
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &camPos, 0);
  dir.x = 0.0f; dir.y = -1.0f; dir.z = 0.0f;
  if (((raycast_t)RVA(R_RAYCAST))(camPos, dir, hb, 120.0f, 1, 0)) {
    gap = (double)camPos.y - (double)((V3*)hb)->y;
    hit = 1;
  }
  st->grounded = 0;
  if (hit && fabs(gap - g_trEye) < 0.35) {
    st->grounded = 1;
    g_trEye += (gap - g_trEye) * 0.02;
  }
  st->pos.x = camPos.x;
  st->pos.y = (float)((double)camPos.y - g_trEye);
  st->pos.z = camPos.z;
  st->vy = 0.0;      /* 相机模式没有真实竖直速度：调用方用相邻两帧的位移补 */
  if (objOut) *objOut = cam;
  return 2;
}

/* ---- header / stop / begin -------------------------------------------- */
const char* ss_kind_name(void) { return (g_ss.kind == SS_REC) ? "rec" : "trace"; }

static const char* ss_who_name(void) {
  return (g_ss.who == 1) ? "player" : ((g_ss.who == 2) ? "bots" : "all");
}

/* 第一行：字段表自描述。第一个样本落盘时才写 —— 这时才知道图名、也才知道
 * 坐标到底是玩家脚底还是相机估算。 */
static void ss_header(void) {
  SYSTEMTIME st;
  char sc[72], map[384], lab[384], pk[384], fp[128];
  const char* srcName = (g_ss.srcMode == 1) ? "player" : "camera";
  GetLocalTime(&st);
  map_name_from_minimap(sc, sizeof sc);
  if (sc[0]) strcpy(g_ss.scene, sc);
  tr_json(g_ss.meta[0], map, sizeof map);
  tr_json(g_ss.meta[1], lab, sizeof lab);
  tr_json(g_ss.meta[2], pk, sizeof pk);
  tr_json(g_ss.meta[3], fp, sizeof fp);
  fprintf(g_ss.fp,
          "{\"kind\":\"%s\",\"schema\":\"" SS_SCHEMA "\",\"who\":\"%s\",\"hz\":%d,"
          "\"t0\":\"%04d-%02d-%02d %02d:%02d:%02d\",\"scene\":\"%s\","
          "\"map\":\"%s\",\"label\":\"%s\",\"pack\":\"%s\",\"fp\":\"%s\","
          "\"src\":\"%s\","
          "\"fields\":[\"t\",\"dt\",\"x\",\"y\",\"z\",\"g\",\"vy\",\"sp\",\"ct\"],"
          "\"notes\":\"t/dt s; xyz = player feet in world; g = grounded 1/0; "
          "vy = vertical speed m/s; sp/ct = space/ctrl; "
          "jump event line: {t,ev:jump,a:[x,y,z] takeoff,b:[x,y,z] landing,h,rise,air,v0,run,kind,"
          "ct:[c0,c1] crouch start/end in air (s from takeoff, -1 = none),ctb: crouched at takeoff}; "
          "bot line: {t,k:b,id,spd,act,tgt,tsrc,goal,guard,hasg,crouch,hasc,esc,hase,epos,ed,epl,pend,hasp}; "
          "tsrc/goal = current target source and xyz (escape|crouch|saunter|guard|enemy|path|none); "
          "guard/crouch/esc/epos/pend = raw target xyz per source; ed = enemy distance, epl = enemy is player\","
          "\"kind_note\":\"gap = 同高度跨缺口, mount = 跳上高台, down = 跳下, hop = 原地小跳\"}\n",
          ss_kind_name(), ss_who_name(), g_ss.hz,
          st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond,
          g_ss.scene, map, lab, pk, fp, srcName);
  g_ss.hdr = 1;
}

void ss_stop(const char* why) {
  double dur = 0.0;
  long ticks = 0;
  unsigned bpn;
  int had;
  if (!g_ss.fp && !g_ss.bfp) { g_ss.on = g_ss.paused = 0; return; }
  had = g_ss.fp ? 1 : 0;
  bpn = g_ss.bpn;
  if (g_ss.fp) {
    dur = ss_now();
    ticks = navfix_hires_ticks() - g_ss.tick0;
    if (g_ss.hdr)
      fprintf(g_ss.fp, "{\"end\":1,\"t\":%.3f,\"n\":%u,\"bots\":%u,\"dist\":%.2f,"
                       "\"missed\":%d,\"ticks\":%ld,\"jumps\":%d}\n",
              dur, g_ss.n, g_ss.bn, g_ss.dist, g_ss.missed, ticks, g_ss.jump.n);
    fflush(g_ss.fp);
    fclose(g_ss.fp);
    g_ss.fp = 0;
  }
  if (g_ss.bfp) {                      /* 人机寻路路线日志：独立收尾，独立 end 行 */
    if (g_ss.bhdr)
      fprintf(g_ss.bfp, "{\"end\":1,\"t\":%.3f,\"lines\":%u,\"bots\":%d}\n",
              ss_now(), g_ss.bpn, g_ss.bpbots);
    fflush(g_ss.bfp);
    fclose(g_ss.bfp);
    g_ss.bfp = 0;
  }
  g_ss.on = g_ss.paused = 0;
  g_ss.bon = g_ss.bhdr = 0;
  g_ss.jump.air = 0;                  /* 半空停止：这一跳不结算（样本还在，离线可算） */
  g_ss.jump.fp = 0;
  navfix_hires_release();
  if (had) {
    elog("sample: stop kind=%s (%s) samples=%u bots=%u dur=%.1fs avg=%.1fHz missed=%d ticks=%ld "
         "jumps=%d (gap=%d mount=%d down=%d hop=%d) who=%s src=%s -> %s",
         ss_kind_name(), why, g_ss.n, g_ss.bn, dur, dur > 0.2 ? (double)g_ss.n / dur : 0.0,
         g_ss.missed, ticks, g_ss.jump.n, g_ss.jump.gap, g_ss.jump.mount,
         g_ss.jump.down, g_ss.jump.hop, ss_who_name(),
         g_ss.srcMode == 1 ? "player" : "camera", g_ss.path);
    if (g_ss.n > 1) hz_warn(ss_kind_name(), g_ss.n, dur, g_ss.hz, ticks);
  }
  if (bpn)
    elog("botroute: stop (%s) lines=%u bots=%d %.1fs -> %s",
         why, bpn, g_ss.bpbots, ss_now(), g_ss.bpath);
}

int ss_begin(int kind, const char* path, int hz, int who,
                    const char* map, const char* label, const char* pack, const char* fp,
                    const char* botpath) {
  PlSt st;
  if (!path || !path[0]) {
    elog("%s: start without out= path", kind == SS_REC ? "rec" : "trace");
    return 0;
  }
  if (strlen(path) >= sizeof g_ss.path) {
    elog("%s: path too long", kind == SS_REC ? "rec" : "trace");
    return 0;
  }
  ss_stop("restart");                  /* 一个写入者：接管前先把上一个会话收尾 */
  strcpy(g_ss.path, path);
  g_ss.fp = fopen(g_ss.path, "wb");
  if (!g_ss.fp) {
    elog("%s: cannot create %s", kind == SS_REC ? "rec" : "trace", g_ss.path);
    return 0;
  }
  /* 人机寻路路线：单独一份文件，打不开也不影响主轨迹（只关掉路线采集）。 */
  g_ss.bfp = 0; g_ss.bon = 0; g_ss.bhdr = 0;
  g_ss.bpath[0] = 0;
  g_ss.bpn = 0; g_ss.bpbots = 0; g_ss.bpNext = 0;
  if (botpath && botpath[0]) {
    if (strlen(botpath) >= sizeof g_ss.bpath) {
      elog("botroute: path too long (route log off)");
    } else {
      strcpy(g_ss.bpath, botpath);
      g_ss.bfp = fopen(g_ss.bpath, "wb");
      if (g_ss.bfp) {
        g_ss.bon = 1;
        elog("botroute: armed %d Hz -> %s", SS_BOTPATH_HZ, g_ss.bpath);
      } else {
        elog("botroute: cannot create %s (route log off)", g_ss.bpath);
      }
    }
  }
  navfix_hires_acquire();
  g_ss.tick0 = navfix_hires_ticks();
  g_ss.kind = kind;
  g_ss.hz = (hz >= 5 && hz <= 120) ? hz : 30;
  g_ss.who = (who & 3) ? (who & 3) : 1;
  g_ss.on = 1; g_ss.paused = 0;
  g_ss.hdr = 0; g_ss.srcMode = 0;
  g_ss.n = 0; g_ss.bn = 0; g_ss.missed = 0; g_ss.dist = 0.0;
  g_ss.hasPrev = 0; g_ss.prevT = 0.0; g_ss.nextT = 0.0; g_ss.sceneT = 0.0;
  g_ss.obj = 0; g_ss.scene[0] = 0; g_ss.botNext = 0;
  strncpy(g_ss.meta[0], map ? map : "", sizeof g_ss.meta[0] - 1);
  g_ss.meta[0][sizeof g_ss.meta[0] - 1] = 0;
  strncpy(g_ss.meta[1], label ? label : "", sizeof g_ss.meta[1] - 1);
  g_ss.meta[1][sizeof g_ss.meta[1] - 1] = 0;
  strncpy(g_ss.meta[2], pack ? pack : "", sizeof g_ss.meta[2] - 1);
  g_ss.meta[2][sizeof g_ss.meta[2] - 1] = 0;
  strncpy(g_ss.meta[3], fp ? fp : "", sizeof g_ss.meta[3] - 1);
  g_ss.meta[3][sizeof g_ss.meta[3] - 1] = 0;
  jr_reset(&g_ss.jump, g_ss.fp);
  QueryPerformanceFrequency(&g_ss.freq);
  QueryPerformanceCounter(&g_ss.t0q);
  g_ss.t0set = 0;                     /* 时间原点由第一个落盘的采样器定（轨迹 / 路线共用） */
  {  /* 先试玩家对象：拿到就能写脚底坐标 + 真实 grounded / vy */
    g_trPlayer = 0;
    if (tr_player() && tr_read_player(g_trPlayer, &st)) {
      V3 camPos;
      P cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
      g_ss.srcMode = 1;
      camPos.x = camPos.y = camPos.z = 0.0f;
      if (cam) {
        P go = ((get_go_t)RVA(R_GETGO))(cam, 0);
        P ctr = get_tr(go);
        if (ctr) ((get_pos_t)RVA(R_GET_POS_INJ))(ctr, &camPos, 0);
      }
      /* 一行标定：玩家容器 vs 相机，差多少就是"眼睛比脚底高多少" —— 第一次跑完看这行
       * 就知道 characterContainer 是不是脚底；就算它是模型胸口，也是常量偏移，
       * 跳高/高差都是差值，不受影响。 */
      elog("%s: player=%p feet=(%.2f %.2f %.2f) grounded=%d vy=%.2f cam=(%.2f %.2f %.2f) dy=%.2f",
           ss_kind_name(), (void*)g_trPlayer, st.pos.x, st.pos.y, st.pos.z,
           st.grounded, st.vy, camPos.x, camPos.y, camPos.z,
           cam ? (double)camPos.y - (double)st.pos.y : 0.0);
    } else {
      g_ss.srcMode = 2;
      elog("%s: player object NOT found - 退回相机坐标 + 眼高估算（header src=camera）",
           ss_kind_name());
    }
  }
  elog("sample: start kind=%s %d Hz who=%s (timer ticks=%ld) -> %s",
       ss_kind_name(), g_ss.hz, ss_who_name(), g_ss.tick0, g_ss.path);
  return 1;
}

/* ---- 采样 ------------------------------------------------------------- */
/* 容器中心 -> 脚底 的高度差。打不到地面时按它补；打得到时慢速更新（蹲下 / 换角色会变）。 */
static float g_feetGap = 1.34f;

/* 2026-12-04 用户要求：录制坐标按脚底。玩家对象给的是容器中心（实测比地板高约 1.3 m），
 * 从它正下方向下打一条射线取地板高度。
 * 2026-12-05：只认「脚底下这一层」。以前 120 m 的射线会穿过箱子打到楼面 —— 跳箱子时
 * 落地那一帧写成楼下高度（实测 8.97 的平台写 3.37），下一帧又回到箱顶，录制里就多出
 * 一条「掉下去又跳上来」的假链，人机照着跳就是 5~7 m 的跳链。
 * 射线打空 / 打到楼下好几层时按 g_feetGap 补，别把 y 拽到楼面。 */
static void snap_feet(V3* p) {
  V3 g;
  if (ground_below(*p, 0.10f, 120.0f, &g)) {
    float d = (float)((double)p->y - (double)g.y);
    if (d > 0.5f && d < 2.5f) {          /* 脚底下这一层：正常命中 */
      g_feetGap += (d - g_feetGap) * 0.05f;
      p->y = g.y;
      return;
    }
  }
  p->y -= g_feetGap;                     /* 打空 / 打到楼下：按最近量到的脚底差补 */
}

/* 玩家：一个样本一行（字段表见 header 的 fields），落地那一帧插件多写一行 ev=jump。
 * 换玩家对象（换图 / 重生）写 ev=cam 断段；场景名变了每秒最多写一行 ev=scene。 */
static void ss_sample_player(void) {
  PlSt st;
  P obj;
  double t, dt, run;
  int sp, ct, src;

  if (!g_ss.fp || !(g_ss.who & 1)) return;
  t = ss_now();
  src = tr_read_state(&st, &obj);
  if (!src) return;
  if (!g_ss.hdr) {
    /* 第一个样本才写 header：这时才知道图名、也才知道坐标来源。
     * 同时把时间原点挪到这里 —— 在大厅等的那几分钟不该算进轨迹。 */
    g_ss.srcMode = (src == 1) ? 1 : 2;
    if (!g_ss.t0set) {                       /* 路线日志可能先落盘：原点只定一次，两份 t 能对 */
      QueryPerformanceCounter(&g_ss.t0q);
      g_ss.t0set = 1;
      t = 0.0;
    }
    g_ss.nextT = 1.0 / (double)g_ss.hz;      /* 下一条按正常间隔来 */
    g_ss.sceneT = 0.0;
    ss_header();
  }
  if (src == 2 && g_ss.hasPrev && t > g_ss.prevT + 0.0005)   /* 相机模式：速度靠差分 */
    st.vy = ((double)st.pos.y - (double)g_ss.prev.y) / (t - g_ss.prevT);
  if (obj != g_ss.obj) {
    if (g_ss.obj) {
      fprintf(g_ss.fp, "{\"t\":%.3f,\"ev\":\"cam\"}\n", t);
      g_ss.jump.air = 0;                      /* 换图时半空的跳不结算 */
    }
    g_ss.obj = obj;
    g_ss.hasPrev = 0;
  }
  /* 场景名（小地图贴图名）变了也留一行；每秒最多查一次 */
  if (t - g_ss.sceneT >= 1.0) {
    char sc[72];
    g_ss.sceneT = t;
    map_name_from_minimap(sc, sizeof sc);
    if (sc[0] && strcmp(sc, g_ss.scene)) {
      char esc[160];
      tr_json(sc, esc, sizeof esc);
      strcpy(g_ss.scene, sc);
      fprintf(g_ss.fp, "{\"t\":%.3f,\"ev\":\"scene\",\"n\":\"%s\"}\n", t, esc);
    }
  }
  dt = g_ss.hasPrev ? t - g_ss.prevT : 0.0;
  if (dt < 0.0) dt = 0.0;
  run = (g_ss.hasPrev && dt > 0.0005)
          ? sqrt(((double)st.pos.x - g_ss.prev.x) * ((double)st.pos.x - g_ss.prev.x) +
                 ((double)st.pos.z - g_ss.prev.z) * ((double)st.pos.z - g_ss.prev.z)) / dt
          : 0.0;
  if (g_ss.hasPrev) {
    double dx = (double)st.pos.x - g_ss.prev.x, dz = (double)st.pos.z - g_ss.prev.z;
    double dd = sqrt(dx * dx + dz * dz);
    if (dd < 20.0) g_ss.dist += dd;           /* 传送 / 换图不计进里程 */
  }
  sp = (GetAsyncKeyState(VK_SPACE) & 0x8000) ? 1 : 0;
  ct = (GetAsyncKeyState(VK_CONTROL) & 0x8000) ? 1 : 0;
  st.ct = ct;                                 /* 跳事件按这一帧的蹲状态结算（空中蹲） */
  jr_step(&g_ss.jump, &st, t, run);           /* 起跳/落地结算（录制和采集同一套） */
  {
    V3 feet = st.pos;
    snap_feet(&feet);                         /* 落盘坐标按脚底，内部判定仍用容器 */
    fprintf(g_ss.fp, "{\"t\":%.3f,\"dt\":%.3f,\"x\":%.3f,\"y\":%.3f,\"z\":%.3f,"
                     "\"g\":%d,\"vy\":%.2f,\"sp\":%d,\"ct\":%d}\n",
            t, dt, feet.x, feet.y, feet.z, st.grounded ? 1 : 0, st.vy, sp, ct);
  }
  g_ss.prev = st.pos;
  g_ss.hasPrev = 1;
  g_ss.prevT = t;
  g_ss.n++;
  if ((g_ss.n % 32) == 0) fflush(g_ss.fp);     /* 控制台 0.5 s 读一次 */
  if ((g_ss.n % 300) == 0)
    elog("sample: %u samples, %.1f m, %.1f s, jumps=%d", g_ss.n, g_ss.dist, t, g_ss.jump.n);
}

/* 采样闸门：按 hz 定采样时刻。25% 提前量是 2026-11-24 实测定下来的 ——
 * WM_TIMER 只在游戏主循环泵消息时派发，档位接近帧率时（60 Hz 配 60 fps）
 * 严格「到点才采」会因为 ±1 帧抖动隔三差五丢一帧，实测只有 ~50 Hz。
 * 时间表仍是绝对的（nextT += iv），所以平均频率不会跑偏。 */
void ss_tick(void) {
  double now, iv;
  if (!g_ss.on || !g_ss.fp || g_ss.paused) return;
  if (g_ss.bon) ss_sample_botpaths();        /* 路线：对象固定全部人机，和 who 无关 */
  if (g_ss.who & 2) ss_sample_bots();        /* 人机：自己还有 SS_BOT_HZ 闸门 */
  if (!(g_ss.who & 1)) return;
  now = ss_now();
  iv = 1.0 / (double)g_ss.hz;
  if (now + iv * 0.25 < g_ss.nextT) return;
  if (now - g_ss.nextT > 0.5) {
    g_ss.nextT = now;                        /* 卡顿超过 0.5 s：重新对齐，记一次 missed */
    g_ss.missed++;
  } else {
    g_ss.nextT += iv;
  }
  if (g_ss.nextT < now) g_ss.nextT = now + iv;
  ss_sample_player();
}

/* navfix 的采样定时器（10 ms）也调一次：editor_tick 只跟着 4 Hz 心跳走，
 * 只靠它会录成 4 Hz；这里补到 ~100 次/秒的机会（ss_tick 自己按 hz 闸门采，
 * 重复调用没事）。名字沿用 editor_rec_tick：navfix.c 只认这个入口。 */
void editor_rec_tick(void) {
  ss_tick();
}

/* ---- 小工具 ------------------------------------------------------------- */
static unsigned gf_slot(int kx, int kz) {
  unsigned h = (unsigned)kx * 2654435761u + (unsigned)kz * 2246822519u;
  return (h ^ (h >> 15)) & (GF_HASH - 1);
}

static int gf_find(int kx, int kz) {              /* 返回下标，-1 = 没有 */
  unsigned i = gf_slot(kx, kz);
  int guard = 0;
  while (g_gfIdx[i]) {
    GFCELL* c = &g_gf[g_gfIdx[i] - 1];
    if (c->kx == kx && c->kz == kz) return g_gfIdx[i] - 1;
    i = (i + 1) & (GF_HASH - 1);
    if (++guard > GF_HASH) break;
  }
  return -1;
}

static int gf_put(int kx, int kz, float x, float z, float y) {
  unsigned i = gf_slot(kx, kz);
  int guard = 0;
  GFCELL* c;
  while (g_gfIdx[i]) {
    c = &g_gf[g_gfIdx[i] - 1];
    if (c->kx == kx && c->kz == kz) return g_gfIdx[i] - 1;
    i = (i + 1) & (GF_HASH - 1);
    if (++guard > GF_HASH) return -1;
  }
  if (g_gfN >= GF_MAX) return -1;
  c = &g_gf[g_gfN];
  c->kx = kx; c->kz = kz; c->x = x; c->z = z; c->y = y;
  c->t = GetTickCount64();
  g_gfIdx[i] = g_gfN + 1;
  g_gfN++;
  return g_gfN - 1;
}

static void gf_clear(void) {
  memset(g_gfIdx, 0, sizeof g_gfIdx);
  g_gfN = 0;
  g_gfVer++;
}

/* 日志正文是 UTF-8（源码里的中文），Win32 A 接口给的路径是 ANSI(GBK)：
 * 直接 %s 打进去就是一串乱码（2026-11-28 实测 ground_follow.log 里
 * 「06-测试」「飓风危城」全是问号）。打路径一律先过这个函数。
 * 两个槽轮着用，同一条日志里出现两个路径也不会互相盖掉。 */
static const char* gfp(const char* ansi) {
  static char buf[2][MAX_PATH + 8];
  static int turn;
  char* out = buf[turn++ & 1];
  if (!ansi || !ansi[0]) { out[0] = 0; return out; }
  ucf_path_to_utf8(ansi, out, MAX_PATH + 8);
  return out;
}

/* 会话日志：同时进 ground_follow.log 和 ucf_mod.log（排查时看哪份都行） */
static void gflog(const char* fmt, ...) {
  char buf[400];
  va_list ap;
  va_start(ap, fmt);
  vsnprintf(buf, sizeof buf, fmt, ap);
  va_end(ap);
  if (g_gfLogP[0]) {
    FILE* f = fopen(g_gfLogP, "a");
    if (f) {
      SYSTEMTIME st;
      GetLocalTime(&st);
      fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d [follow] %s\n",
              st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, buf);
      fclose(f);
    }
  }
  elog("follow: %s", buf);
}

/* 路径：按「当前图」分文件 —— 不同地图的地面高度表混在一个文件里就没法用了。
 * 2026-11-30：数据跟图走，写 <根>\<图>\edit\ground_samples.txt
 *   （根 = UCF_PACK_DIR / g_packRoot = 工程端 data\maps；和 markers / navmesh 同一套布局）。
 *   编辑中档 g_packName 自带 \edit（10_…\edit），成品档只有图名（g_mapDirName）要补 \edit。
 *   认不出图（大厅 / 还没进图）时退回日志目录 ground_samples.txt。
 * 地图名要等场景里认出来才有，所以 force=1 时重算一次（第一次采样时再对一次）。 */
static void gf_paths(int force) {
  char dir[MAX_PATH];
  const char* map;
  if (!force && g_gfDat[0]) return;
  map = g_mapDirName[0] ? g_mapDirName : (g_packName[0] ? g_packName : "");
  if (map[0]) {
    const char* root = g_packRoot[0] ? g_packRoot : g_dir;
    size_t dl;
    snprintf(dir, sizeof dir, "%s\\%s", root, map);
    dl = strlen(dir);
    if (dl < 5 || _stricmp(dir + dl - 5, "\\edit") != 0)
      snprintf(dir + dl, sizeof(dir) - dl, "\\edit");
    ucf_mkdir_p(dir);
    snprintf(g_gfDat, sizeof g_gfDat, "%s\\ground_samples.txt", dir);
  } else {
    ucf_log_file(g_gfDat, sizeof g_gfDat, g_dir, "ground_samples.txt");
  }
  snprintf(g_gfMap, sizeof g_gfMap, "%s", map);
  ucf_log_file(g_gfLogP, sizeof g_gfLogP, g_dir, "ground_follow.log");
  ucf_log_file(g_gfStatP, sizeof g_gfStatP, g_dir, "ground_follow.status");
}

/* 文件头只在新建 / 空文件时写：参数留在文件里，以后能复现这次采样。
 * 进图后才对上图文件（gf_step 里切路径）时也要补一次，所以单独成函数。 */
static void gf_header(void) {
  FILE* f;
  long sz = 0;
  if (!g_gfDat[0]) return;
  f = fopen(g_gfDat, "r");
  if (f) { if (fseek(f, 0, SEEK_END) == 0) sz = ftell(f); fclose(f); }
  if (sz > 0) return;
  f = fopen(g_gfDat, "w");
  if (!f) return;
  fprintf(f, "# ucf-ground-samples v1 cell=%.2f radius=%.2f up=%.2f down=%.2f tol=%.2f flat=%.2f wall=%.2f\n",
          GF_CELL, GF_R, GF_UP, GF_DOWN, GF_TOL, GF_FLAT_NY, GF_WALL_R);
  fprintf(f, "# 跟随式可通行性采样：只采水平面（法线 y >= %.2f），每行 x z y（米）。\n",
          GF_FLAT_NY);
  fclose(f);
}

/* 玩家脚底。返回 1 = 玩家自己的脚底；2 = 拿不到玩家，退回「相机 - 眼高」
 * （和采样会话同一套口径，日志里会写明是哪一种）；0 = 连相机都没有。 */
static int gf_player_feet(V3* out) {
  PlSt st;
  P pl = tr_player();
  P cam, go, tr;
  V3 c;
  if (pl && tr_read_player(pl, &st)) {
    *out = st.pos;
    g_gfGrounded = st.grounded ? 1 : 0;   /* 腾空那一瞬脚底不在任何地面上：跳过这一步 */
    return 1;
  }
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam) return 0;
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &c, 0);
  c.y -= (float)g_trEye;
  *out = c;
  return 2;
}

/* 读回以前采的（同一个图再玩一次不用重采，屏幕上也立刻有地毯） */
static int gf_load(void) {
  FILE* f;
  char line[160];
  int n = 0, lines = 0;
  f = fopen(g_gfDat, "r");
  if (!f) return 0;
  while (fgets(line, sizeof line, f)) {
    float x, z, y;
    int kx, kz;
    lines++;
    if (line[0] == '#') continue;
    if (sscanf(line, "%f %f %f", &x, &z, &y) != 3) continue;
    if (!isfinite(x) || !isfinite(z) || !isfinite(y)) continue;
    kx = (int)floorf(x / GF_CELL);
    kz = (int)floorf(z / GF_CELL);
    if (gf_find(kx, kz) >= 0) continue;
    if (gf_put(kx, kz, x, z, y) >= 0) n++;
  }
  fclose(f);
  if (lines) elog("follow: 读回 %s（%d 行 -> %d 格）", gfp(g_gfDat), lines, n);
  return n;
}

/* 状态文件：控制台「开发者选项」页每秒读一次，显示计数。
 * 2026-12-02：dat= 给控制台的「烘焙并安装可走面」按钮认图用；路径按 UTF-8 写。 */
static void gf_status(void) {
  FILE* f;
  if (!g_gfStatP[0]) return;
  f = fopen(g_gfStatP, "w");
  if (!f) return;
  fprintf(f, "on=%d\ncells=%d\nsess=%d\ncell=%.2f\nradius=%.2f\ndat=%s\n",
          g_gfOn, g_gfN, g_gfSessN, GF_CELL, GF_R, gfp(g_gfDat));
  fclose(f);
}

/* 一格 = 一片平的小方块（高度表本身是平的，斜坡上看起来就是一段段台阶，
 * 正好一眼能看出"这里是采到的地面"）。 */
static void gf_quad(float cx, float cz, float y, float r) {
  V3 a = { cx - r, y, cz - r };
  V3 b = { cx + r, y, cz - r };
  V3 c = { cx + r, y, cz + r };
  V3 d = { cx - r, y, cz + r };
  bs_face(a, b, c, d);
}

/* 用当前 bs_ 批次里的顶点更新第 k 层对象（网格只在指纹变了才重建） */
static int gf_apply(int k, int slot, unsigned sig) {
  P mat;
  if (g_gfObj[k] && !uobj_live(g_gfObj[k])) { g_gfObj[k] = 0; g_gfMf[k] = g_gfMr[k] = 0; }
  if (g_gfMesh[k] && !uobj_live(g_gfMesh[k])) g_gfMesh[k] = 0;
  if (sig != g_gfSig[k] || !g_gfMesh[k]) {
    if (g_gfMesh[k] && uobj_live(g_gfMesh[k])) ((destroy_t)RVA(R_DESTROY))(g_gfMesh[k], 0);
    g_gfMesh[k] = build_mesh();          /* 批次为空时返回 0，不会挂空网格 */
    g_gfSig[k] = sig;
    if (g_gfMesh[k]) root_put(g_gfMesh[k]);
  }
  if (!g_gfMesh[k]) return 0;
  if (!g_gfObj[k]) {
    mat = mat_for(slot);
    if (!mat_alive(mat)) return 0;
    g_gfObj[k] = new_go(k == 2 ? "UCF_FollowRing" : "UCF_FollowCells");
    if (!g_gfObj[k]) return 0;
    ((set_layer_t)RVA(R_SETLAYER))(g_gfObj[k], 0, 0);
    g_gfMf[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_gfObj[k], g_mfType, 0);
    g_gfMr[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_gfObj[k], g_mrType, 0);
    if (!g_gfMf[k] || !g_gfMr[k]) {
      ((destroy_t)RVA(R_DESTROY))(g_gfObj[k], 0);
      g_gfObj[k] = g_gfMf[k] = g_gfMr[k] = 0;
      return 0;
    }
    ((set_shmat_t)RVA(R_REND_SETSM))(g_gfMr[k], mat, 0);
    ((set_int1_t)RVA(R_REND_SHADOW))(g_gfMr[k], 0, 0);
    root_put(g_gfObj[k]);
  }
  if (g_gfMf[k]) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_gfMf[k], g_gfMesh[k], 0);
  UCF_SET_ACTIVE(g_gfObj[k], 1, 0);
  g_gfShowA[k] = 1;
  return 1;
}

static void gf_layer_hide(int k) {
  if (g_gfShowA[k] && g_gfObj[k] && uobj_live(g_gfObj[k]))
    UCF_SET_ACTIVE(g_gfObj[k], 0, 0);
  g_gfShowA[k] = 0;
}

static void gf_hide(void) {
  int k;
  for (k = 0; k < 3; k++) gf_layer_hide(k);
}

/* 已采（青）/ 刚采（亮绿）两层。只画玩家周围 GF_DRAW_R 内，顶点有上限。 */
static void gf_draw_cells(void) {
  unsigned long long now = GetTickCount64();
  float r2 = GF_DRAW_R * GF_DRAW_R;
  int i, cn = 0, nn = 0;
  bs_reset();
  for (i = 0; i < g_gfN && cn < 1800; i++) {
    float dx = g_gf[i].x - g_gfP.x, dz = g_gf[i].z - g_gfP.z;
    if (dx * dx + dz * dz > r2) continue;
    if (g_gf[i].t + GF_NEW_MS > now) continue;          /* 刚采的走绿层 */
    gf_quad(g_gf[i].x, g_gf[i].z, g_gf[i].y + 0.04f, 0.40f);
    cn++;
  }
  if (cn) gf_apply(0, 6, g_gfVer); else gf_layer_hide(0);   /* 6 = 青 */
  bs_reset();
  for (i = 0; i < g_gfN && nn < 1800; i++) {
    float dx = g_gf[i].x - g_gfP.x, dz = g_gf[i].z - g_gfP.z;
    if (dx * dx + dz * dz > r2) continue;
    if (g_gf[i].t + GF_NEW_MS <= now) continue;
    gf_quad(g_gf[i].x, g_gf[i].z, g_gf[i].y + 0.06f, 0.44f);
    nn++;
  }
  if (nn) gf_apply(1, 2, g_gfVer); else gf_layer_hide(1);   /* 2 = 亮绿 */
}

/* 采样环：半径 GF_R 的一圈线 + 竖直短柱（地形起伏时也看得见）。
 * 玩家挪了 0.2 m 以上才重建（很便宜，但没必要每帧建）。 */
static void gf_draw_ring(void) {
  const int seg = 36;
  int s;
  unsigned sig;
  V3 c = g_gfP;
  sig = (unsigned)(int)(c.x * 5.0f) * 73856093u
      ^ (unsigned)(int)(c.z * 5.0f) * 19349663u
      ^ (unsigned)(int)(c.y * 5.0f) * 83492791u;
  if (sig == g_gfSig[2] && g_gfShowA[2]) return;
  bs_reset();
  for (s = 0; s < seg; s++) {
    float a0 = 6.2831853f * (float)s / (float)seg;
    float a1 = 6.2831853f * (float)(s + 1) / (float)seg;
    V3 A = { c.x + cosf(a0) * GF_R, c.y + 0.10f, c.z + sinf(a0) * GF_R };
    V3 B = { c.x + cosf(a1) * GF_R, c.y + 0.10f, c.z + sinf(a1) * GF_R };
    bs_line(A, B, 0.09f);
    if ((s % 3) == 0) {                       /* 每 30° 一根竖柱：别被土丘埋掉 */
      V3 t0 = A, t1 = A;
      t1.y += 0.90f;
      bs_line(t0, t1, 0.07f);
    }
  }
  gf_apply(2, 4, sig);                        /* 4 = 黄 */
}

/* 左上角状态行：只在字变了才 SetText（每帧建字符串会喂 GC） */
static void gf_hud(int on) {
  char s[160];
  if (!g_gfHud || !uobj_live(g_gfHud)) {
    g_gfHud = 0; g_gfHudGo = 0;
    return;
  }
  if (!on) {
    if (g_gfHudGo && uobj_live(g_gfHudGo)) UCF_SET_ACTIVE(g_gfHudGo, 0, 0);
    return;
  }
  if (g_cjk)
    snprintf(s, sizeof s, "跟随采样 ON · 已采 %d 格 · 本次 +%d", g_gfN, g_gfSessN);
  else
    snprintf(s, sizeof s, "follow sampling ON - cells %d (+%d)", g_gfN, g_gfSessN);
  if (strcmp(g_gfHudText, s) != 0) {
    strncpy(g_gfHudText, s, sizeof(g_gfHudText) - 1);
    g_gfHudText[sizeof(g_gfHudText) - 1] = 0;
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_gfHud, x_string_new(g_gfHudText), 0);
  }
  if (g_gfHudGo) UCF_SET_ACTIVE(g_gfHudGo, 1, 0);
}

/* 2026-12-03：格子附近有没有竖面（墙 / 石头 / 栏杆）。
 * 跟随采样只往下打，墙不在数据里；1 m 格子跨在墙上时，烘出来的面会把墙两侧
 * 连成一条边，A* 就规划穿墙直线。这里在格子自己的地面高度 +GF_WALL_UP 向 8 个
 * 方向探 GF_WALL_R，命中竖面就把这格丢掉。
 * 低矮路缘（< 0.3 m）射线从它上面过去，不挡；玩家/人机自己的胶囊按距离忽略。 */
static int gf_wall_near(float cx, float cz, float gy, const V3* foot) {
  static const float DXY[8][2] = {
    { 1.0f, 0.0f }, { -1.0f, 0.0f }, { 0.0f, 1.0f }, { 0.0f, -1.0f },
    { 0.7071f, 0.7071f }, { -0.7071f, 0.7071f }, { 0.7071f, -0.7071f }, { -0.7071f, -0.7071f }
  };
  raycast_t rc = (raycast_t)RVA(R_RAYCAST);
  char hit[128];
  int d;
  for (d = 0; d < 8; d++) {
    V3 o = { cx, gy + GF_WALL_UP, cz };
    V3 dir = { DXY[d][0], 0.0f, DXY[d][1] };
    float hx, hz, dist, ny;
    if (!rc(o, dir, hit, GF_WALL_R, 1, 0)) continue;
    hx = *(float*)(hit + 0); hz = *(float*)(hit + 8);
    ny = *(float*)(hit + 16);                       /* RaycastHit.normal.y */
    dist = sqrtf((hx - o.x) * (hx - o.x) + (hz - o.z) * (hz - o.z));
    if (dist < GF_WALL_SKIP) continue;              /* 贴着射线起点：玩家/人机自己 */
    if (foot && sqrtf((hx - foot->x) * (hx - foot->x) + (hz - foot->z) * (hz - foot->z)) < 0.55f)
      continue;                                     /* 玩家自己的胶囊，别误伤整圈格子 */
    if (ny >= 0.0f && ny < GF_WALL_NY) return 1;    /* 竖面 / 陡面 */
  }
  return 0;
}

/* 一次采样：玩家周围没采过的格打一根向下的射线。返回这次采到多少格。 */
static int gf_step(void) {
  V3 p = g_gfP, hit;
  int ix0, iz0, ix, iz, add = 0, first, R, rays = 0;
  unsigned long long now = GetTickCount64();
  if (!g_gfOn) return 0;
  if (g_gfNextMs && now < g_gfNextMs) return 0;
  g_gfNextMs = now + GF_PERIOD_MS;
  /* 图名变了（大厅 -> 进图 / 换图）就换文件：数据要写进这张图自己的 edit\。
   * 刚进图时文件多半还不存在，顺带补文件头并读回以前采的。 */
  {
    const char* m = g_mapDirName[0] ? g_mapDirName : (g_packName[0] ? g_packName : "");
    if (!g_gfDat[0] || strcmp(m, g_gfMap) != 0) {
      gf_paths(1);
      gf_header();
      gf_load();
      g_gfVer++;
      g_gfDirty = 1;
      gflog("切到这张图的文件：%s", gfp(g_gfDat));
    }
  }
  R = (int)(GF_R / GF_CELL);
  ix0 = (int)floorf(p.x / GF_CELL);
  iz0 = (int)floorf(p.z / GF_CELL);
  first = g_gfN;
  for (ix = ix0 - R; ix <= ix0 + R; ix++) {
    for (iz = iz0 - R; iz <= iz0 + R; iz++) {
      float cx = ((float)ix + 0.5f) * GF_CELL;
      float cz = ((float)iz + 0.5f) * GF_CELL;
      float dx = cx - p.x, dz = cz - p.z;
      V3 o;
      float ny = 1.0f;
      if (dx * dx + dz * dz > GF_R * GF_R) continue;   /* 圆盘，不是方块 */
      if (gf_find(ix, iz) >= 0) continue;             /* 采过：不再打射线 */
      o.x = cx; o.y = p.y; o.z = cz;
      rays++;
      if (!ground_below_n(o, GF_UP, GF_DOWN, &hit, &ny)) continue;
      if (ny < GF_FLAT_NY) continue;                  /* 斜坡 / 凹凸：不采，只留水平面 */
      if (hit.y > p.y + GF_UP) continue;              /* 打到的在头顶上：不是脚下这层 */
      if (hit.y < p.y - GF_TOL) continue;             /* 低太多：桥下 / 悬崖下，另一层 */
      if (gf_wall_near(cx, cz, hit.y, &p)) continue;  /* 2026-12-03：贴墙/石头/栏杆的格子不采 */
      if (gf_put(ix, iz, cx, cz, hit.y) < 0) continue;
      add++;
    }
  }
  if (add) {
    FILE* f = fopen(g_gfDat, "a");
    if (f) {
      int k;
      for (k = first; k < g_gfN; k++)
        fprintf(f, "%.2f %.2f %.3f\n", g_gf[k].x, g_gf[k].z, g_gf[k].y);
      fclose(f);
      g_gfSessN += add;
      g_gfVer++;
      g_gfDirty = 1;
      g_gfLastAddMs = now;
    } else if (!g_gfNoWrite) {
      g_gfNoWrite = 1;
      gflog("!!! 写不进 %s（已采的留在内存里，这次关掉就没了）", gfp(g_gfDat));
    }
  }
  /* 每步都写日志会刷爆 ucf_mod.log（走动时 4 条/秒）：只在"一次采到一大片"时记
   * 一笔（换区域 / 刚进图 / 冲进室内），细账看 10 s 一行的那条统计。 */
  if (add > 80) elog("follow: step rays=%d add=%d total=%d", rays, add, g_gfN);
  return add;
}

/* 心跳里每 tick 调一次（4 Hz）。采样 / 画 / 状态都从这里走，和 Ctrl+V 无关。 */
void gf_tick(void) {
  unsigned long long now;
  V3 p;
  int st;
  if (!g_gfOn) {
    if (g_gfShowA[0] || g_gfShowA[1] || g_gfShowA[2]) gf_hide();
    if (!g_wgOn) gf_hud(0);   /* 走图采点可能正共用这行 HUD */
    return;
  }
  /* 位置每 tick 取一次（4 Hz）：采样环要跟着人走，采样本身按 250 ms 节流 */
  st = gf_player_feet(&p);
  if (!st) {
    if (!g_gfNoPl) { g_gfNoPl = 1; gflog("拿不到位置（玩家和相机都读不到）：先确认已经进图"); }
    gf_layer_hide(2);
    return;
  }
  if (!isfinite(p.x) || !isfinite(p.y) || !isfinite(p.z)) return;
  if (fabsf(p.x) > 20000.0f || fabsf(p.z) > 20000.0f) return;
  if (st == 2 && !g_gfNoPl) {
    g_gfNoPl = 1;
    gflog("读不到玩家对象，退回「相机 - 眼高」。数据仍可用，但蹲下时会偏一点");
  }
  g_gfP = p;
  /* 只有"踩在地上"才采：跳跃 / 下落的那一两帧，脚底位置不代表任何一层地面，
   * 拿它当射线起点会把半空中的位置当成地面高度。环照画，采样跳过。 */
  if (g_gfGrounded) gf_step();
  now = GetTickCount64();
  /* 绿浪过期：整层重画一次，让这一片回到青色 */
  if (g_gfLastAddMs && now > g_gfLastAddMs + GF_NEW_MS) {
    g_gfLastAddMs = 0;
    g_gfVer++;
    g_gfDirty = 1;
  }
  if (g_gfDirty) { g_gfDirty = 0; gf_draw_cells(); }
  gf_draw_ring();
  gf_hud(1);
  if (++g_gfSec >= 4) {                  /* 4 心跳 = 1 s：刷状态文件 */
    g_gfSec = 0;
    gf_status();
    if ((g_gfStatTurn++ % 10) == 0)
      gflog("采集中：%d 格（本次 +%d）· 格 %.1f m · 半径 %.1f m · %s",
            g_gfN, g_gfSessN, GF_CELL, GF_R, gfp(g_gfDat));
  }
}

void gf_start(void) {
  char stamp[64];
  int back = 0;
  SYSTEMTIME st;
  if (g_gfOn) { gflog("已经在采（%d 格）", g_gfN); return; }
  wg_stop("follow start");   /* 两个采样共用一条 HUD / 一套射线预算，开一个停另一个 */
  gf_paths(1);
  gf_clear();
  g_gfSessN = 0;
  g_gfNoWrite = 0;
  g_gfNoPl = 0;
  g_gfNextMs = 0;
  g_gfLastAddMs = 0;
  g_gfDirty = 1;
  gf_header();                 /* 新建 / 空文件时写参数头 */
  back = gf_load();
  g_gfVer++;
  GetLocalTime(&st);
  snprintf(stamp, sizeof stamp, "%04d-%02d-%02d %02d:%02d:%02d",
           st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
  g_gfOn = 1;
  gflog("==== start %s ====", stamp);
  gflog("图=%s 读回 %d 格 · 格 %.2f m 半径 %.2f m 起点=脚+%.2f 向下 %.2f 容差 %.2f",
        gfp(g_mapDirName[0] ? g_mapDirName : (g_packName[0] ? g_packName : "?")),
        back, GF_CELL, GF_R, GF_UP, GF_DOWN, GF_TOL);
  gflog("输出 %s", gfp(g_gfDat));
  gflog("状态 %s", gfp(g_gfStatP));
  gf_status();
  toast_ok("跟随采样：开（读回 %d 格）· 走一圈地图，脚下方块会一片片冒出来", back);
}

void gf_stop(const char* why) {
  if (!g_gfOn) return;
  g_gfOn = 0;
  gf_status();
  gf_hide();
  gflog("==== stop(%s) 共 %d 格（本次新采 %d）-> %s ====",
        why ? why : "-", g_gfN, g_gfSessN, gfp(g_gfDat));
  toast_ok("跟随采样：停（本次新采 %d 格，共 %d）", g_gfSessN, g_gfN);
}

/* 换图：正在采就停掉。理由：加载那几秒玩家位置是假的，且新图的地面要写进
 * 新图自己的文件（路径按图名分），中途换过去会把两张图的数据写到一起。 */
void gf_scene_off(void) {
  if (!g_gfOn) return;
  gf_stop("scene change");
  g_gfDat[0] = 0;      /* 下一张图重新算路径 */
}

/* =============== 手动走图采点（walk graph sampling） ===============
 * 2026-12-08：按 docs/guide/手动走图-采点连边/README.md 实现。
 * 采点：心跳 4 Hz，只认本地玩家对象（不用相机兜底），脚下 0.5~2.5 m、
 * 法线 >= WG_NY 的地面才落点；2 m 间距 / 0.35 m 偏离 / 0.45 m 竖直变化
 * 任一满足就补点，3D 0.35 m 内复用旧点。
 * 连边：走过的相邻两点直接连 walk 边（|dy| <= 0.6、水平 <= 3 m）；
 * 新点按 8 个水平扇区各取最近候选，三根射线都通才连 ray 边。
 * 落盘：<图>\edit\walk_graph\walk_graph.txt，追加写，走几趟累计。
 * 画：绿边 / 青点 / 黄轨迹 / 粉十字；HUD 和跟随采样共用一行（互斥）。
 * ================================================================= */
#define WG_HASH   4096
#define WG_TRAIL  64
#define WG_WALK   0
#define WG_RAY    1

typedef struct { float x, y, z; unsigned first; unsigned hnext; int id; } WGNODE;
typedef struct { unsigned a, b, nextA, nextB; unsigned char kind; } WGEDGE;

static WGNODE   g_wgNode[WG_MAX];
static WGEDGE   g_wgEdge[WG_EMAX];
static int      g_wgN, g_wgEN;
static int      g_wgDirty, g_wgPrev = -1;
static int      g_wgHaveLast, g_wgHavePrevG;
static int      g_wgHaveNy;              /* 2026-12-10：上一次接受的地面法线（判曲面） */
static float    g_wgLastNy = 1.0f;
static int      g_wgNextId;
static int      g_wgSessN, g_wgSessE;
static int      g_wgSec, g_wgStatTurn;
static int      g_wgNoPl, g_wgNoWrite;
static int      g_wgFull;                /* 2026-12-10：点和边撞上限，只提示一次 */
static int      g_wgIdMap[WG_MAX];
static int      g_wgHead[WG_HASH];
static float    g_wgGap = WG_GAP, g_wgLink = WG_LINK;
static V3       g_wgLast, g_wgPrevG, g_wgP;
static unsigned g_wgVer = 1, g_wgTrailVer = 1;
static V3       g_wgTrail[WG_TRAIL];
static int      g_wgTrailN, g_wgTrailI;
static char     g_wgDat[MAX_PATH], g_wgLogP[MAX_PATH], g_wgStatP[MAX_PATH];
static char     g_wgMap[160];
static FILE*    g_wgFp;
static P        g_wgObj[4], g_wgMesh[4], g_wgMf[4], g_wgMr[4];
static unsigned g_wgSig[4];
static int      g_wgShowA[4];

static void wglog(const char* fmt, ...);   /* 定义在下面，补点撞上限时要提前用 */

static unsigned wg_hash_cell(int ix, int iz) {
  unsigned h = ((unsigned)ix * 73856093u) ^ ((unsigned)iz * 19349663u);
  return h & (WG_HASH - 1);
}

static void wg_hash_add(int i) {
  int ix = (int)floorf(g_wgNode[i].x / g_wgLink);
  int iz = (int)floorf(g_wgNode[i].z / g_wgLink);
  unsigned b = wg_hash_cell(ix, iz);
  g_wgNode[i].hnext = (unsigned)g_wgHead[b];
  g_wgHead[b] = i + 1;
}

static void wg_rehash(void) {
  int i;
  for (i = 0; i < WG_HASH; i++) g_wgHead[i] = 0;
  for (i = 0; i < g_wgN; i++) wg_hash_add(i);
}

static int wg_connected(int a, int b) {
  unsigned e;
  if (a < 0 || b < 0 || a >= g_wgN || b >= g_wgN) return 0;
  for (e = g_wgNode[a].first; e; ) {
    WGEDGE* ed = &g_wgEdge[e - 1];
    int other = (ed->a == (unsigned)a) ? (int)ed->b : (int)ed->a;
    if (other == b) return 1;
    e = (ed->a == (unsigned)a) ? ed->nextA : ed->nextB;
  }
  return 0;
}

static int wg_edge_add(int a, int b, int kind) {
  WGEDGE* e;
  int idx;
  if (a == b || a < 0 || b < 0 || a >= g_wgN || b >= g_wgN) return 0;
  if (wg_connected(a, b)) return 0;
  if (g_wgEN >= WG_EMAX) return 0;
  idx = g_wgEN++;
  e = &g_wgEdge[idx];
  e->a = (unsigned)a;
  e->b = (unsigned)b;
  e->kind = (unsigned char)kind;
  e->nextA = g_wgNode[a].first;
  g_wgNode[a].first = (unsigned)(idx + 1);
  e->nextB = g_wgNode[b].first;
  g_wgNode[b].first = (unsigned)(idx + 1);
  if (g_wgFp)
    fprintf(g_wgFp, "E %d %d %s\n", g_wgNode[a].id, g_wgNode[b].id,
            kind == WG_WALK ? "walk" : "ray");
  return 1;
}

static int wg_find_near(const V3* p) {
  int ix = (int)floorf(p->x / g_wgLink);
  int iz = (int)floorf(p->z / g_wgLink);
  int dx, dz, best = -1;
  float bestd = WG_DUP * WG_DUP;
  for (dx = -1; dx <= 1; dx++) {
    for (dz = -1; dz <= 1; dz++) {
      unsigned h;
      for (h = (unsigned)g_wgHead[wg_hash_cell(ix + dx, iz + dz)]; h;
           h = g_wgNode[h - 1].hnext) {
        int j = (int)h - 1;
        float ddx = g_wgNode[j].x - p->x;
        float ddy = g_wgNode[j].y - p->y;
        float ddz = g_wgNode[j].z - p->z;
        float d2 = ddx * ddx + ddy * ddy + ddz * ddz;
        if (d2 < bestd) { bestd = d2; best = j; }
      }
    }
  }
  return best;
}

static int wg_node_add(const V3* p) {
  int i = wg_find_near(p);
  if (i >= 0) return i;
  if (g_wgN >= WG_MAX) return -1;
  i = g_wgN++;
  g_wgNode[i].x = p->x;
  g_wgNode[i].y = p->y;
  g_wgNode[i].z = p->z;
  g_wgNode[i].first = 0;
  g_wgNode[i].hnext = 0;
  g_wgNode[i].id = g_wgNextId++;
  wg_hash_add(i);
  if (g_wgFp)
    fprintf(g_wgFp, "N %d %.3f %.3f %.3f\n", g_wgNode[i].id,
            g_wgNode[i].x, g_wgNode[i].y, g_wgNode[i].z);
  return i;
}

static int wg_sector(const WGNODE* a, const WGNODE* b) {
  float ang = atan2f(b->z - a->z, b->x - a->x);
  int k = (int)floorf((ang + 3.14159265358979f) * (float)WG_SECT / 6.28318530717959f);
  if (k < 0) k = 0;
  if (k >= WG_SECT) k = WG_SECT - 1;
  return k;
}

static int wg_los(const WGNODE* a, const WGNODE* b) {
  static const float H[3] = { 0.35f, 0.95f, 1.55f };
  float dx = b->x - a->x, dy = b->y - a->y, dz = b->z - a->z;
  float len = sqrtf(dx * dx + dy * dy + dz * dz);
  raycast_t rc = (raycast_t)RVA(R_RAYCAST);
  int i;
  if (len < 0.30f) return 0;
  for (i = 0; i < 3; i++) {
    V3 o = { a->x, a->y + H[i], a->z };
    V3 t = { b->x, b->y + H[i], b->z };
    V3 d = { t.x - o.x, t.y - o.y, t.z - o.z };
    float l = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
    char hit[128];
    if (l < 0.05f) continue;
    d.x /= l; d.y /= l; d.z /= l;
    if (rc(o, d, hit, len - 0.20f, 1, 0)) return 0;
  }
  return 1;
}

static int wg_link_new(int id) {
  int best[WG_SECT];
  float bestd[WG_SECT];
  int ix = (int)floorf(g_wgNode[id].x / g_wgLink);
  int iz = (int)floorf(g_wgNode[id].z / g_wgLink);
  int dx, dz, k, added = 0;
  for (k = 0; k < WG_SECT; k++) { best[k] = -1; bestd[k] = g_wgLink; }
  for (dx = -1; dx <= 1; dx++) {
    for (dz = -1; dz <= 1; dz++) {
      unsigned h;
      for (h = (unsigned)g_wgHead[wg_hash_cell(ix + dx, iz + dz)]; h;
           h = g_wgNode[h - 1].hnext) {
        int j = (int)h - 1;
        float ddx, ddy, ddz, d3;
        int s;
        if (j == id) continue;
        ddx = g_wgNode[j].x - g_wgNode[id].x;
        ddy = g_wgNode[j].y - g_wgNode[id].y;
        ddz = g_wgNode[j].z - g_wgNode[id].z;
        d3 = sqrtf(ddx * ddx + ddy * ddy + ddz * ddz);
        if (d3 < WG_MIN || d3 > g_wgLink) continue;
        if (fabsf(ddy) > WG_RISE) continue;
        if (wg_connected(id, j)) continue;
        s = wg_sector(&g_wgNode[id], &g_wgNode[j]);
        if (d3 < bestd[s]) { bestd[s] = d3; best[s] = j; }
      }
    }
  }
  for (k = 0; k < WG_SECT; k++) {
    if (best[k] < 0) continue;
    if (wg_los(&g_wgNode[id], &g_wgNode[best[k]]))
      added += wg_edge_add(id, best[k], WG_RAY);
  }
  return added;
}

static int wg_walk_ok(const WGNODE* a, const WGNODE* b) {
  float dx = b->x - a->x, dz = b->z - a->z;
  float h = sqrtf(dx * dx + dz * dz);
  return h <= 3.0f && fabsf(b->y - a->y) <= WG_RISE;
}

static int wg_player_center(V3* out, int* grounded) {
  PlSt st;
  P pl = tr_player();
  if (!pl || !tr_read_player(pl, &st)) return 0;
  *out = st.pos;
  *grounded = st.grounded ? 1 : 0;
  return 1;
}

/* 2026-12-10：额外回传法线，调用方按它分平面 / 曲面。 */
static int wg_ground_here(const V3* pc, V3* out, float* nyOut) {
  V3 hit;
  float ny = 1.0f;
  if (!ground_below_n(*pc, 0.10f, 3.0f, &hit, &ny)) return 0;
  if (pc->y - hit.y < 0.5f || pc->y - hit.y > 2.5f) return 0;
  if (ny < WG_NY) return 0;
  *out = hit;
  if (nyOut) *nyOut = ny;
  return 1;
}

static void wg_trail_clear(void) {
  g_wgTrailN = 0;
  g_wgTrailI = 0;
  g_wgTrailVer++;
  g_wgDirty = 1;
}

static void wg_trail_push(const V3* p) {
  if (g_wgTrailN > 0) {
    int last = (g_wgTrailI - 1 + WG_TRAIL) % WG_TRAIL;
    float dx = p->x - g_wgTrail[last].x;
    float dy = p->y - g_wgTrail[last].y;
    float dz = p->z - g_wgTrail[last].z;
    if (dx * dx + dy * dy + dz * dz < 0.0225f) return;   /* 0.15 m 一格 */
  }
  g_wgTrail[g_wgTrailI] = *p;
  g_wgTrailI = (g_wgTrailI + 1) % WG_TRAIL;
  if (g_wgTrailN < WG_TRAIL) g_wgTrailN++;
  g_wgTrailVer++;
  g_wgDirty = 1;
}

static void wg_break(void) {
  g_wgPrev = -1;
  g_wgHaveLast = 0;
  g_wgHavePrevG = 0;
  g_wgHaveNy = 0;
  g_wgLastNy = 1.0f;
  wg_trail_clear();
}

static int wg_is_teleport(const V3* p) {
  float dx, dz;
  if (g_wgHavePrevG) {
    dx = p->x - g_wgPrevG.x;
    dz = p->z - g_wgPrevG.z;
  } else if (g_wgHaveLast) {
    dx = p->x - g_wgLast.x;
    dz = p->z - g_wgLast.z;
  } else {
    return 0;
  }
  return dx * dx + dz * dz > WG_TELE * WG_TELE;
}

/* curved = 1：脚下是斜面 / 土丘（或者刚拐上曲面），用加密门槛。
 * 平面还是原来的 2 m / 0.45 m，斜坡 / 土丘用 0.80 m / 0.35 m。 */
static int wg_need_node(const V3* g, int curved) {
  float dx, dz, h, dy, dev;
  float v1x, v1z, v2x, v2z, l1, l2, dot;
  float gap = curved ? WG_GAP_SLOPE : g_wgGap;
  float step = curved ? WG_STEP_SLOPE : WG_STEP;
  if (g_wgPrev < 0 || !g_wgHaveLast) return 1;
  dx = g->x - g_wgLast.x;
  dz = g->z - g_wgLast.z;
  h = sqrtf(dx * dx + dz * dz);
  dy = fabsf(g->y - g_wgLast.y);
  if (dy > step) return 1;
  if (h >= gap) return 1;
  if (!g_wgHavePrevG || h < 0.20f) return 0;

  /* 上一帧偏离 上一点->当前点 这条弦多远：拐角 / 绕柱子要补一个点 */
  {
    float ax = dx / h, az = dz / h;
    float px = g_wgPrevG.x - g_wgLast.x;
    float pz = g_wgPrevG.z - g_wgLast.z;
    float t = px * ax + pz * az;
    float qx = t * ax, qz = t * az;
    dev = sqrtf((px - qx) * (px - qx) + (pz - qz) * (pz - qz));
  }
  if (dev > WG_DEV) return 2;

  /* 方向变化 > 60°：低速转弯也要补点 */
  v1x = g_wgPrevG.x - g_wgLast.x;
  v1z = g_wgPrevG.z - g_wgLast.z;
  v2x = g->x - g_wgPrevG.x;
  v2z = g->z - g_wgPrevG.z;
  l1 = sqrtf(v1x * v1x + v1z * v1z);
  l2 = sqrtf(v2x * v2x + v2z * v2z);
  if (l1 > 0.30f && l2 > 0.30f) {
    dot = (v1x * v2x + v1z * v2z) / (l1 * l2);
    if (dot < 0.5f) return 2;
  }
  return 0;
}

/* 2026-12-10 斜坡 / 土丘补点：上一个节点到当前地面点之间按 WG_FILL_STEP 的
 * 高差切段，每段在那个 x/z 竖直打一根射线确认真地面（从弦线上方 1.5 m 往下
 * 打 4 m，命中点必须落在弦线 ±1 m 内）。补出来的点全部串成 walk 链，当前点
 * 再接最后一个补点。
 * 打不到地面 / 偏离弦线太多 / 法线不够 -> 返回 0，这一段不连（宁可断，不跨墙）。
 * 跨度 > WG_FILL_MAX 不补：一帧走这么远，补出来的点没法信。 */
static int wg_fill(int from, const V3* to) {
  const WGNODE* a = &g_wgNode[from];
  float dx = to->x - a->x, dz = to->z - a->z, dy = to->y - a->y;
  float h = sqrtf(dx * dx + dz * dz);
  int n, i, prev = from;
  if (g_wgN >= WG_MAX || g_wgEN >= WG_EMAX) {
    if (!g_wgFull) {
      g_wgFull = 1;
      wglog("!!! 到上限（点 %d / 边 %d），后面的点不再记", g_wgN, g_wgEN);
    }
    return 0;
  }
  if (h > WG_FILL_MAX) return 1;
  n = (int)ceilf(fabsf(dy) / WG_FILL_STEP);
  if (n < 2) return 1;
  if (n > WG_FILL_MAXN) n = WG_FILL_MAXN;
  for (i = 1; i < n; i++) {
    float t = (float)i / (float)n;
    V3 q, hit;
    float ny = 1.0f;
    int id;
    q.x = a->x + dx * t;
    q.y = a->y + dy * t;
    q.z = a->z + dz * t;
    if (!ground_below_n(q, WG_FILL_UP, WG_FILL_DOWN, &hit, &ny)) return 0;
    if (fabsf(hit.y - q.y) > WG_FILL_BAND) return 0;
    if (ny < WG_NY) return 0;
    id = wg_node_add(&hit);
    if (id < 0) return 0;
    if (id == prev) continue;
    if (wg_walk_ok(&g_wgNode[prev], &g_wgNode[id]) &&
        wg_edge_add(prev, id, WG_WALK)) g_wgSessE++;
    g_wgPrev = id;
    prev = id;
  }
  return 1;
}

/* ---- 画：绿边 / 青点 / 黄轨迹 / 粉十字，沿用 gf_apply 的分层做法 ---- */
static int wg_apply(int k, int slot, unsigned sig) {
  P mat;
  const char* nm;
  if (k < 0 || k >= 4) return 0;
  if (g_wgObj[k] && !uobj_live(g_wgObj[k])) {
    g_wgObj[k] = 0; g_wgMf[k] = 0; g_wgMr[k] = 0;
  }
  if (g_wgMesh[k] && !uobj_live(g_wgMesh[k])) g_wgMesh[k] = 0;
  if (sig != g_wgSig[k] || !g_wgMesh[k]) {
    if (g_wgMesh[k] && uobj_live(g_wgMesh[k]))
      ((destroy_t)RVA(R_DESTROY))(g_wgMesh[k], 0);
    g_wgMesh[k] = build_mesh();
    g_wgSig[k] = sig;
    if (g_wgMesh[k]) root_put(g_wgMesh[k]);
  }
  if (!g_wgMesh[k]) return 0;
  if (!g_wgObj[k]) {
    mat = mat_for(slot);
    if (!mat_alive(mat)) return 0;
    nm = (k == 0) ? "UCF_WalkEdges" : (k == 1) ? "UCF_WalkNodes" :
         (k == 2) ? "UCF_WalkTrail" : "UCF_WalkMark";
    g_wgObj[k] = new_go(nm);
    if (!g_wgObj[k]) return 0;
    ((set_layer_t)RVA(R_SETLAYER))(g_wgObj[k], 0, 0);
    g_wgMf[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_wgObj[k], g_mfType, 0);
    g_wgMr[k] = ((addcomp_t)RVA(R_ADDCOMP))(g_wgObj[k], g_mrType, 0);
    if (!g_wgMf[k] || !g_wgMr[k]) {
      ((destroy_t)RVA(R_DESTROY))(g_wgObj[k], 0);
      g_wgObj[k] = 0; g_wgMf[k] = 0; g_wgMr[k] = 0;
      return 0;
    }
    ((set_shmat_t)RVA(R_REND_SETSM))(g_wgMr[k], mat, 0);
    ((set_int1_t)RVA(R_REND_SHADOW))(g_wgMr[k], 0, 0);
    root_put(g_wgObj[k]);
  }
  if (g_wgMf[k]) ((mf_setmesh_t)RVA(R_MF_SETMESH))(g_wgMf[k], g_wgMesh[k], 0);
  UCF_SET_ACTIVE(g_wgObj[k], 1, 0);
  g_wgShowA[k] = 1;
  return 1;
}

static void wg_layer_hide(int k) {
  if (g_wgShowA[k] && g_wgObj[k] && uobj_live(g_wgObj[k]))
    UCF_SET_ACTIVE(g_wgObj[k], 0, 0);
  g_wgShowA[k] = 0;
}

static void wg_hide(void) {
  int k;
  for (k = 0; k < 4; k++) wg_layer_hide(k);
}

static void wg_draw(void) {
  int i, n, start;
  float r2 = WG_DRAW_R * WG_DRAW_R;
  unsigned sig = g_wgVer;
  bs_reset();
  n = 0;
  for (i = g_wgEN - 1; i >= 0 && n < WG_DRAW_E; i--) {
    WGEDGE* e = &g_wgEdge[i];
    WGNODE* a = &g_wgNode[e->a];
    WGNODE* b = &g_wgNode[e->b];
    float mx = (a->x + b->x) * 0.5f;
    float mz = (a->z + b->z) * 0.5f;
    float dx = mx - g_wgP.x, dz = mz - g_wgP.z;
    V3 A, B;
    if (dx * dx + dz * dz > r2) continue;
    A.x = a->x; A.y = a->y + 0.05f; A.z = a->z;
    B.x = b->x; B.y = b->y + 0.05f; B.z = b->z;
    bs_line(A, B, 0.035f);
    n++;
  }
  if (n) wg_apply(0, 2, sig); else wg_layer_hide(0);

  bs_reset();
  n = 0;
  for (i = g_wgN - 1; i >= 0 && n < 1800; i--) {
    WGNODE* a = &g_wgNode[i];
    float dx = a->x - g_wgP.x, dz = a->z - g_wgP.z;
    if (dx * dx + dz * dz > r2) continue;
    gf_quad(a->x, a->z, a->y + 0.06f, 0.10f);
    n++;
  }
  if (n) wg_apply(1, 6, sig); else wg_layer_hide(1);

  bs_reset();
  n = 0;
  start = (g_wgTrailI - g_wgTrailN + WG_TRAIL) % WG_TRAIL;
  for (i = 0; i + 1 < g_wgTrailN; i++) {
    V3 A = g_wgTrail[(start + i) % WG_TRAIL];
    V3 B = g_wgTrail[(start + i + 1) % WG_TRAIL];
    A.y += 0.05f;
    B.y += 0.05f;
    bs_line(A, B, 0.05f);
    n++;
  }
  if (n) wg_apply(2, 4, g_wgTrailVer); else wg_layer_hide(2);

  bs_reset();
  if (g_wgPrev >= 0 && g_wgPrev < g_wgN) {
    WGNODE* a = &g_wgNode[g_wgPrev];
    V3 c = { a->x, a->y + 0.02f, a->z };
    V3 t = c, p = c, q = c;
    t.y += 0.85f;
    p.x -= 0.18f; q.x += 0.18f;
    bs_line(c, t, 0.05f);
    bs_line(p, q, 0.045f);
    p = c; q = c;
    p.z -= 0.18f; q.z += 0.18f;
    bs_line(p, q, 0.045f);
    wg_apply(3, 9, sig * 31u + (unsigned)g_wgPrev);
  } else {
    wg_layer_hide(3);
  }
}

static void wg_hud(int on) {
  char s[160];
  if (!g_gfHud || !uobj_live(g_gfHud)) {
    g_gfHud = 0; g_gfHudGo = 0;
    return;
  }
  if (!on) {
    if (g_gfHudGo && uobj_live(g_gfHudGo))
      UCF_SET_ACTIVE(g_gfHudGo, 0, 0);
    return;
  }
  if (g_cjk)
    snprintf(s, sizeof s, "走图采点 ON · 点 %d · 边 %d · 本次 +%d/%d",
             g_wgN, g_wgEN, g_wgSessN, g_wgSessE);
  else
    snprintf(s, sizeof s, "walk sampling ON - nodes %d edges %d (+%d/%d)",
             g_wgN, g_wgEN, g_wgSessN, g_wgSessE);
  if (strcmp(g_gfHudText, s) != 0) {
    strncpy(g_gfHudText, s, sizeof(g_gfHudText) - 1);
    g_gfHudText[sizeof(g_gfHudText) - 1] = 0;
    ((set_txt_t)RVA(R_TEXT_SETTEXT))(g_gfHud, x_string_new(g_gfHudText), 0);
  }
  if (g_gfHudGo) UCF_SET_ACTIVE(g_gfHudGo, 1, 0);
}

static void wglog(const char* fmt, ...) {
  char buf[400];
  va_list ap;
  va_start(ap, fmt);
  vsnprintf(buf, sizeof buf, fmt, ap);
  va_end(ap);
  if (g_wgLogP[0]) {
    FILE* f = fopen(g_wgLogP, "a");
    if (f) {
      SYSTEMTIME st;
      GetLocalTime(&st);
      fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d [walk] %s\n",
              st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, buf);
      fclose(f);
    }
  }
  elog("walk: %s", buf);
}

static void wg_paths(int force) {
  char dir[MAX_PATH];
  char wdir[MAX_PATH];
  const char* map;
  if (!force && g_wgDat[0]) return;
  map = g_mapDirName[0] ? g_mapDirName : (g_packName[0] ? g_packName : "");
  if (map[0]) {
    const char* root = g_packRoot[0] ? g_packRoot : g_dir;
    size_t dl;
    snprintf(dir, sizeof dir, "%s\\%s", root, map);
    dl = strlen(dir);
    if (dl < 5 || _stricmp(dir + dl - 5, "\\edit") != 0)
      snprintf(dir + dl, sizeof(dir) - dl, "\\edit");
    ucf_mkdir_p(dir);
    snprintf(wdir, sizeof wdir, "%s\\walk_graph", dir);
    ucf_mkdir_p(wdir);
    snprintf(g_wgDat, sizeof g_wgDat, "%s\\walk_graph.txt", wdir);
  } else {
    ucf_log_file(g_wgDat, sizeof g_wgDat, g_dir, "walk_graph.txt");
  }
  snprintf(g_wgMap, sizeof g_wgMap, "%s", map);
  ucf_log_file(g_wgLogP, sizeof g_wgLogP, g_dir, "walk_graph.log");
  ucf_log_file(g_wgStatP, sizeof g_wgStatP, g_dir, "walk_graph.status");
}

static void wg_header(void) {
  FILE* f;
  long sz = 0;
  if (!g_wgDat[0]) return;
  f = fopen(g_wgDat, "r");
  if (f) {
    if (fseek(f, 0, SEEK_END) == 0) sz = ftell(f);
    fclose(f);
  }
  if (sz > 0) return;
  f = fopen(g_wgDat, "w");
  if (!f) return;
  fprintf(f, "# ucf-walk-graph v1 gap=%.2f slopegap=%.2f dup=%.2f link=%.2f rise=%.2f"
             " ny=%.2f flat=%.2f sect=%d\n",
          g_wgGap, WG_GAP_SLOPE, WG_DUP, g_wgLink, WG_RISE, WG_NY, WG_FLAT_NY, WG_SECT);
  fprintf(f, "# N <id> <x> <y> <z>   y = 地面高度（米）\n");
  fprintf(f, "# E <a> <b> <walk|ray> 无向边，a < b\n");
  fclose(f);
}

static void wg_load(void) {
  FILE* f;
  char line[256];
  int i, n = 0, en = 0;
  g_wgN = 0;
  g_wgEN = 0;
  g_wgNextId = 0;
  for (i = 0; i < WG_MAX; i++) g_wgIdMap[i] = -1;
  for (i = 0; i < WG_HASH; i++) g_wgHead[i] = 0;
  f = fopen(g_wgDat, "r");
  if (!f) return;
  while (fgets(line, sizeof line, f)) {
    if (line[0] == '#' || line[0] == '\n' || line[0] == '\r' || line[0] == 0) continue;
    if (line[0] == 'N') {
      int id;
      float x, y, z;
      if (sscanf(line, "N %d %f %f %f", &id, &x, &y, &z) != 4) continue;
      if (id < 0 || id >= WG_MAX || g_wgIdMap[id] >= 0 || g_wgN >= WG_MAX) continue;
      g_wgNode[g_wgN].x = x;
      g_wgNode[g_wgN].y = y;
      g_wgNode[g_wgN].z = z;
      g_wgNode[g_wgN].first = 0;
      g_wgNode[g_wgN].hnext = 0;
      g_wgNode[g_wgN].id = id;
      g_wgIdMap[id] = g_wgN;
      g_wgN++;
      if (id >= g_wgNextId) g_wgNextId = id + 1;
      n++;
    } else if (line[0] == 'E') {
      int a, b;
      char kind[8];
      if (sscanf(line, "E %d %d %7s", &a, &b, kind) != 3) continue;
      if (a < 0 || a >= WG_MAX || b < 0 || b >= WG_MAX) continue;
      if (g_wgIdMap[a] < 0 || g_wgIdMap[b] < 0) continue;
      if (wg_edge_add(g_wgIdMap[a], g_wgIdMap[b],
                      strcmp(kind, "walk") == 0 ? WG_WALK : WG_RAY))
        en++;
    }
  }
  fclose(f);
  wg_rehash();
  if (n || en) elog("walk: 读回 %s（%d 点 / %d 边）", gfp(g_wgDat), n, en);
}

static void wg_status(void) {
  FILE* f;
  if (!g_wgStatP[0]) return;
  f = fopen(g_wgStatP, "w");
  if (!f) return;
  fprintf(f, "on=%d\nnodes=%d\nedges=%d\nsess_nodes=%d\nsess_edges=%d\n"
             "gap=%.2f\nlink=%.2f\ndat=%s\n",
          g_wgOn, g_wgN, g_wgEN, g_wgSessN, g_wgSessE, g_wgGap, g_wgLink,
          gfp(g_wgDat));
  fclose(f);
}

void wg_start(float gap, float link) {
  char stamp[64];
  SYSTEMTIME st;
  if (g_wgOn) {
    wglog("已经在采（%d 点 / %d 边）", g_wgN, g_wgEN);
    return;
  }
  gf_stop("walk start");
  g_wgGap = gap >= 0.5f ? gap : WG_GAP;
  g_wgLink = link >= 0.5f ? link : WG_LINK;
  g_wgSessN = 0;
  g_wgSessE = 0;
  g_wgNoPl = 0;
  g_wgNoWrite = 0;
  g_wgFull = 0;
  g_wgSec = 0;
  g_wgStatTurn = 0;
  g_wgPrev = -1;
  g_wgHaveLast = 0;
  g_wgHavePrevG = 0;
  g_wgHaveNy = 0;
  g_wgLastNy = 1.0f;
  g_wgTrailN = 0;
  g_wgTrailI = 0;
  g_wgTrailVer++;
  g_wgDirty = 1;
  g_wgVer++;
  g_wgFp = 0;
  wg_paths(1);
  wg_header();
  wg_load();
  g_wgFp = fopen(g_wgDat, "a");
  if (!g_wgFp) {
    g_wgNoWrite = 1;
    wglog("!!! 写不进 %s（只在内存里，关掉就没了）", gfp(g_wgDat));
  }
  g_wgOn = 1;
  GetLocalTime(&st);
  snprintf(stamp, sizeof stamp, "%04d-%02d-%02d %02d:%02d:%02d",
           st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
  wglog("==== start %s ====", stamp);
  /* 同一张图会一趟一趟往里加，数据文件里标一下这一趟的口径：
   * 文件头只在新建时写一次，混着旧数据时靠这行认哪段是新采的。 */
  if (g_wgFp) {
    fprintf(g_wgFp, "# --- %s 开走：ny %.2f 平面 %.2f 间距 %.2f 坡上 %.2f 连边 %.2f\n",
            stamp, WG_NY, WG_FLAT_NY, g_wgGap, WG_GAP_SLOPE, g_wgLink);
    fflush(g_wgFp);
  }
  wglog("图=%s 读回 %d 点 / %d 边 · 间距 %.2f m（坡上 %.2f）连边 %.2f m 判重 %.2f m · 法线 >=%.2f（平面 %.2f）",
        g_wgMap[0] ? g_wgMap : "?", g_wgN, g_wgEN, g_wgGap, WG_GAP_SLOPE,
        g_wgLink, WG_DUP, WG_NY, WG_FLAT_NY);
  wglog("输出 %s", gfp(g_wgDat));
  wg_status();
  toast_ok("走图采点：开（读回 %d 点 / %d 边）· 把能走的地方走一遍", g_wgN, g_wgEN);
}

void wg_stop(const char* why) {
  if (!g_wgOn) return;
  g_wgOn = 0;
  if (g_wgFp) {
    fflush(g_wgFp);
    fclose(g_wgFp);
    g_wgFp = 0;
  }
  wg_status();
  wg_hide();
  wg_hud(0);
  wg_trail_clear();
  g_wgPrev = -1;
  wglog("==== stop(%s) 共 %d 点 / %d 边（本次 +%d/+%d）-> %s ====",
        why ? why : "-", g_wgN, g_wgEN, g_wgSessN, g_wgSessE, gfp(g_wgDat));
  toast_ok("走图采点：停（本次 +%d 点 / +%d 边，共 %d / %d）",
           g_wgSessN, g_wgSessE, g_wgN, g_wgEN);
}

void wg_scene_off(void) {
  int k;
  if (g_wgOn) wg_stop("scene change");
  g_wgDat[0] = 0;
  g_wgPrev = -1;
  g_wgHaveLast = 0;
  g_wgHavePrevG = 0;
  g_wgHaveNy = 0;
  g_wgLastNy = 1.0f;
  for (k = 0; k < 4; k++) {
    g_wgObj[k] = 0;
    g_wgMesh[k] = 0;
    g_wgMf[k] = 0;
    g_wgMr[k] = 0;
    g_wgSig[k] = 0;
    g_wgShowA[k] = 0;
  }
}

void wg_tick(void) {
  V3 p, g;
  int grounded, mode, id, added, curved, ok, n0;
  float ny = 1.0f;
  const char* m;
  if (!g_wgOn) {
    if (g_wgShowA[0] || g_wgShowA[1] || g_wgShowA[2] || g_wgShowA[3]) wg_hide();
    if (!g_gfOn) wg_hud(0);
    return;
  }
  if (!wg_player_center(&p, &grounded)) {
    if (!g_wgNoPl) {
      g_wgNoPl = 1;
      wglog("拿不到位置（玩家对象读不到）：先确认已经进图");
    }
    return;
  }
  if (!isfinite(p.x) || !isfinite(p.y) || !isfinite(p.z)) return;
  if (fabsf(p.x) > 20000.0f || fabsf(p.z) > 20000.0f) return;

  m = g_mapDirName[0] ? g_mapDirName : (g_packName[0] ? g_packName : "");
  if (!g_wgDat[0] || strcmp(m, g_wgMap) != 0) {
    if (g_wgFp) { fclose(g_wgFp); g_wgFp = 0; }
    wg_paths(1);
    wg_header();
    wg_load();
    if (!g_wgNoWrite) {
      g_wgFp = fopen(g_wgDat, "a");
      if (!g_wgFp) g_wgNoWrite = 1;
    }
    wg_break();
    wglog("切到这张图的文件：%s", gfp(g_wgDat));
  }

  if (!grounded) { wg_break(); wg_hud(1); return; }
  if (wg_is_teleport(&p)) { wg_break(); return; }
  if (!wg_ground_here(&p, &g, &ny)) return;
  g_wgP = g;
  /* 2026-12-10：斜面、或者两次采样之间法线跳变（土丘肩 / 顶），都按曲面加密 */
  curved = (ny < WG_FLAT_NY) ? 1 : 0;
  if (g_wgHaveNy && fabsf(ny - g_wgLastNy) > WG_NY_DELTA) curved = 1;
  mode = wg_need_node(&g, curved);
  if (mode) {
    const V3* pos = (mode == 2) ? &g_wgPrevG : &g;
    ok = 1;
    n0 = g_wgN;
    if (g_wgPrev >= 0 && g_wgHaveLast) ok = wg_fill(g_wgPrev, pos);
    id = wg_node_add(pos);
    if (id < 0 && !g_wgFull) {
      g_wgFull = 1;
      wglog("!!! 到上限（点 %d / 边 %d），后面的点不再记", g_wgN, g_wgEN);
    }
    if (id >= 0) {
      g_wgSessN += g_wgN - n0;
      if (ok && g_wgPrev >= 0 && g_wgPrev != id &&
          wg_walk_ok(&g_wgNode[g_wgPrev], &g_wgNode[id])) {
        if (wg_edge_add(g_wgPrev, id, WG_WALK)) g_wgSessE++;
      }
      /* 曲面上不连射线：外凸地面两点连线一定钻进土里，三根射线过不去 */
      if (ny >= WG_FLAT_NY) {
        added = wg_link_new(id);
        g_wgSessE += added;
      }
      g_wgPrev = id;
      g_wgHaveLast = 1;
      g_wgLast.x = g_wgNode[id].x;
      g_wgLast.y = g_wgNode[id].y;
      g_wgLast.z = g_wgNode[id].z;
      g_wgDirty = 1;
      g_wgVer++;
    }
  }
  g_wgPrevG = g;
  g_wgHavePrevG = 1;
  g_wgLastNy = ny;
  g_wgHaveNy = 1;
  wg_trail_push(&g);
  if (g_wgDirty) { wg_draw(); g_wgDirty = 0; }
  wg_hud(1);
  if (++g_wgSec >= 4) {
    g_wgSec = 0;
    wg_status();
    if ((g_wgStatTurn++ % 10) == 0)
      wglog("采集中：%d 点 / %d 边（本次 +%d/+%d）· 间距 %.2f m 连边 %.2f m · %s",
            g_wgN, g_wgEN, g_wgSessN, g_wgSessE, g_wgGap, g_wgLink, gfp(g_wgDat));
  }
}
/* ---- 人机会话采样（10 Hz，k="b"）2026-11-26，2026-11-27 并入采样会话 ----
 * 字段只取「分析用得上」的：位置/着地/竖直速度/水平速度/行为名/闲逛目标/有没有敌人。
 * id 用 Bot 指针（同一次会话内稳定）。只在 who=bots|all 时才跑，只采玩家时一行不写。
 * 录制页（人机验证）和采集页（批量取证）走的是同一个函数。 */
/* 蹲跳：每 ~100 ms 扫一遍人机，空中 + 正走这条蹲跳链 -> 把 crouchEndTime 顶住。
 * 判据只用「已经在空中」（g=0）：「还在地面」时先不蹲，免得蹲着跳不起来。 */
void crouch_jump_tick(void) {
  static unsigned last;
  static unsigned long long lastLog, lastProbe;
  static int probeN;
  unsigned long long now = GetTickCount64();
  P arr, bt;
  int n, i, k;
  if (!g_cjN) return;
  if (!cfg_bool("bot_crouchjump", 1)) return;
  if (now - last < 100) return;
  last = (unsigned)now;
  bt = bot_type_get();
  if (!bt) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n <= 0 || n > 32) return;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4), pl, njs;
    if (!b || !uobj_live(b) || !pr_readable(b, 0xF4)) continue;
    njs = *(P*)((char*)b + 0xC8);                       /* Bot.nextJumpStartNode */
    if (!njs) {
      /* 2026-12-02 21:10 探针：人机已经站在跳链起点上（2 m 内），可
       * nextJumpStartNode 还是空 —— 说明游戏的 OnPathComplete 没认出这条链
       * （路径里「起点节点 -> 落点节点」没排成相邻，或者 GetLink 查不到）。
       * 这行日志就是回答「为什么不跳」。 */
      V3 p;
      int j;
      if (!comp_pos(b, &p)) continue;
      for (j = 0; j < g_cjN; j++) {
        float dx = p.x - g_cj[j].x, dy = p.y - g_cj[j].y, dz = p.z - g_cj[j].z;
        if (dx * dx + dy * dy + dz * dz < 4.0f) break;
      }
      if (j >= g_cjN) continue;
      if (now - lastProbe > 1000 && probeN < 24) {
        lastProbe = now; probeN++;
        elog("jumpprobe: bot=%p 站在跳链起点 (%.1f %.1f %.1f) 旁 %.2f m，njs=0（游戏没认出跳链）",
             b, g_cj[j].x, g_cj[j].y, g_cj[j].z,
             sqrtf((p.x - g_cj[j].x) * (p.x - g_cj[j].x) + (p.y - g_cj[j].y) * (p.y - g_cj[j].y) +
                   (p.z - g_cj[j].z) * (p.z - g_cj[j].z)));
      }
      continue;
    }
    for (k = 0; k < g_cjN; k++) if (g_cj[k].startNode == njs) break;
    if (k >= g_cjN) continue;
    if (g_cj[k].ct0 < 0.0f) continue;   /* 没录到蹲的跳链不触发（-1 = 录制时全程没蹲） */
    pl = pr_readable((char*)b + 0x24, 0x10) ? *(P*)((char*)b + 0x24) : 0;
    if (!pl || !pr_readable(pl, 0x100)) continue;
    if (*(unsigned char*)((char*)pl + 0x70)) continue;   /* 还在地面：等它跳起来 */
    *(float*)((char*)b + 0xF0) =                         /* Bot.crouchEndTime */
        ((float (*)(void*))RVA(R_TIME_GET))(0) + 0.6f;
    if (now - lastLog > 1000) {
      lastLog = now;
      elog("crouchjump: bot=%p 空中，顶 crouchEndTime（链 ct=[%.2f, %.2f]）",
           b, g_cj[k].ct0, g_cj[k].ct1);
    }
  }
}

/* 蹲走：录制时蹲着走过来的路点（node add 第 5 列），人机路过时顶成蹲（2026-12-03）。
 * 判据和游戏自己的 Bot.TryCrouch 一模一样：gNode_Nearset@0x88 或 gNode_Next@0x8C
 * 是蹲点就蹲。只对人机、只写 Bot.crouchEndTime@0xF0 —— 不碰节点的 Tag 字段
 * （那 5 个 bit 是 A* 的 tag penalty 和「标签区」共用的，改了会互相打架）。
 * 关掉：ucf_mod.json 里 "bot_crouchwalk": false。 */
void crouch_walk_tick(void) {
  static unsigned last, lastLog, tick;
  unsigned long long now = GetTickCount64();
  P arr, bt;
  int n, i;
  int probe;                                     /* 每两拍做一次位置兜底（~5 Hz） */
  if (!cfg_bool("bot_crouchwalk", 1)) return;
  if (now - last < 100) return;
  last = (unsigned)now;
  bt = bot_type_get();
  if (!bt) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n <= 0 || n > 32) return;
  tick++;
  probe = (tick & 1) == 0;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4), nnd, nxt;
    int byptr;
    if (!b || !uobj_live(b) || !pr_readable(b, 0xF4)) continue;
    nnd = *(P*)((char*)b + 0x88);           /* Bot.gNode_Nearset */
    nxt = *(P*)((char*)b + 0x8C);           /* Bot.gNode_Next    */
    byptr = cw_has(nnd) || cw_has(nxt);
    if (!byptr) {
      /* 兜底：节点指针对不上（人机走的是另一张图 / 指针变了）时按位置判。
       * 1.6 m 是录到的蹲点间距的一半左右，竖直 1.2 m 容下蹲下时 0.4 m 的重心差。 */
      V3 p;
      if (!probe) continue;
      if (!comp_pos(b, &p)) continue;
      if (!cw_near(&p, 1.6f, 1.2f)) continue;
    }
    *(float*)((char*)b + 0xF0) =            /* Bot.crouchEndTime */
        ((float (*)(void*))RVA(R_TIME_GET))(0) + 0.5f;
    if (now - lastLog > 2000) {
      lastLog = now;
      elog("crouchwalk: bot=%p 蹲点命中（%s）near=%p next=%p -> 顶 crouchEndTime",
           b, byptr ? "节点" : "位置", nnd, nxt);
    }
  }
}

/* IL2CPP 数组取第 idx 个 Vector3：长度@0xC，元素从 0x10 起，步长 12。
 * 返回 1 = 读到了，0/-1 = 空/越界/不可读。用来读 zoomPos / entrancePos / vectorPath。 */
int arr_v3(P arr, int idx, V3* out) {
  int n;
  if (!arr || !pr_readable(arr, 0x14)) return 0;
  n = *(int*)((char*)arr + 0xC);
  if (n <= 0 || n > 65536) return -1;
  if (idx < 0 || idx >= n) return -1;
  if (!pr_readable((char*)arr + 0x10 + idx * 12, 12)) return 0;
  out->x = *(float*)((char*)arr + 0x10 + idx * 12);
  out->y = *(float*)((char*)arr + 0x10 + idx * 12 + 4);
  out->z = *(float*)((char*)arr + 0x10 + idx * 12 + 8);
  return 1;
}

/* 内存里的 float 可能是 inf / NaN（BotEnemyInfo.distance 没敌人时就是 inf），
 * JSON 不认这两个字面量，写盘前统一压成有限值。 */
static float sane_f(float v, float bad) {
  if (v != v || v > 1e7f || v < -1e7f) return bad;
  return v;
}
static void sane_v3(V3* v) {
  v->x = sane_f(v->x, 0.0f);
  v->y = sane_f(v->y, 0.0f);
  v->z = sane_f(v->z, 0.0f);
}

/* ---- 人机寻路路线日志（独立文件，2026-12-06）---------------------------
 * 对象固定为全部活人机，和 who 无关；每 SS_BOTPATH_HZ 写一次每只人机的
 * Bot.path.vectorPath 全量折线。没有路径的也写一行（n=0, path=[]），
 * 分析时能看出 A* 什么时候没给路。写不进 / 没有 Bot 就跳过，不影响主轨迹。 */
static int bp_read_path(P b, V3* out, int cap) {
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
  for (i = 0; i < n; i++) if (arr_v3(items, i, &out[i]) != 1) break;
  return i;
}

static void bp_header(void) {
  SYSTEMTIME st;
  char sc[72], map[384], lab[384], pk[384], fp[128];
  GetLocalTime(&st);
  map_name_from_minimap(sc, sizeof sc);
  if (sc[0]) strcpy(g_ss.scene, sc);
  tr_json(g_ss.meta[0], map, sizeof map);
  tr_json(g_ss.meta[1], lab, sizeof lab);
  tr_json(g_ss.meta[2], pk, sizeof pk);
  tr_json(g_ss.meta[3], fp, sizeof fp);
  fprintf(g_ss.bfp,
          "{\"kind\":\"botroute\",\"schema\":\"" SS_BOTPATH_SCHEMA "\",\"who\":\"bots\",\"hz\":%d,"
          "\"t0\":\"%04d-%02d-%02d %02d:%02d:%02d\",\"scene\":\"%s\","
          "\"map\":\"%s\",\"label\":\"%s\",\"pack\":\"%s\",\"fp\":\"%s\","
          "\"fields\":[\"t\",\"id\",\"x\",\"y\",\"z\",\"n\",\"path\"],"
          "\"notes\":\"t s (same origin as the trace log); xyz = bot position; "
          "n = A* vectorPath point count; path = [[x,y,z],...] in world; "
          "one line per live bot per sample; path=[] when the bot has no path\"}\n",
          SS_BOTPATH_HZ, st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond,
          g_ss.scene, map, lab, pk, fp);
  g_ss.bhdr = 1;
  elog("botroute: start %d Hz -> %s", SS_BOTPATH_HZ, g_ss.bpath);
}

static void ss_sample_botpaths(void) {
  static V3 path[SS_BOTPATH_MAX];
  unsigned long long now = GetTickCount64();
  double t;
  P arr, bt;
  int n, i, cnt = 0;
  if (!g_ss.bfp || !g_ss.bon) return;
  if (now < g_ss.bpNext) return;
  g_ss.bpNext = now + (1000 / SS_BOTPATH_HZ);
  bt = bot_type_get();
  if (!bt) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr || !pr_readable(arr, 0x10)) return;
  n = *(int*)((char*)arr + 0xC);
  if (n < 0) n = 0;
  if (n > 64) n = 64;
  t = ss_now();
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4), tr;
    V3 p;
    int pn, k;
    if (!b || !uobj_live(b)) continue;
    tr = ((get_tr_t)RVA(R_COMP_TR))(b, 0);
    if (!tr) continue;
    /* header 和会话时间原点都等「第一只活人机」再定：大厅里人机还没刷，
     * 不能因为空采样把原点定在大厅。 */
    if (!g_ss.bhdr) {
      if (!g_ss.t0set) { QueryPerformanceCounter(&g_ss.t0q); g_ss.t0set = 1; }
      bp_header();
      t = ss_now();
    }
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &p, 0);
    sane_v3(&p);
    pn = bp_read_path(b, path, SS_BOTPATH_MAX);
    fprintf(g_ss.bfp, "{\"t\":%.3f,\"id\":\"%08x\",\"x\":%.3f,\"y\":%.3f,\"z\":%.3f,\"n\":%d,\"path\":[",
            t, (unsigned)(size_t)b, p.x, p.y, p.z, pn);
    for (k = 0; k < pn; k++) {
      const char* sep = k ? "," : "";
      sane_v3(&path[k]);
      fprintf(g_ss.bfp, "%s[%.2f,%.2f,%.2f]", sep,
              path[k].x, path[k].y, path[k].z);
    }
    fprintf(g_ss.bfp, "]}\n");
    cnt++;
  }
  if (cnt) {
    g_ss.bpn += (unsigned)cnt;
    g_ss.bpbots = cnt;
    fflush(g_ss.bfp);
  }
}

static void ss_sample_bots(void) {
  static struct { P bot; V3 p; unsigned t; } bp[32];
  unsigned long long now = GetTickCount64();
  double t;
  P arr, bt;
  int n, i, k;
  if (!g_ss.fp || !(g_ss.who & 2)) return;
  if (now < g_ss.botNext) return;
  g_ss.botNext = now + (1000 / SS_BOT_HZ);
  if (!g_ss.hdr) {
    /* 只采人机（who=bots）时没有玩家样本，header 在这里写；
     * 路线日志可能已经先定了时间原点，这里就不再重置。 */
    if (!g_ss.t0set) { QueryPerformanceCounter(&g_ss.t0q); g_ss.t0set = 1; }
    g_ss.srcMode = 1;
    g_ss.nextT = 1.0 / (double)g_ss.hz;
    memset(bp, 0, sizeof bp);          /* 新会话：速度基线别拿上一场的样本算 */
    ss_header();
  }
  t = ss_now();
  bt = bot_type_get();
  if (!bt) return;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(bt, 1, 0);
  if (!arr) return;
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0) n = 0;
  if (n > 32) n = 32;
  for (i = 0; i < n; i++) {
    P b = *(P*)((char*)arr + 0x10 + i * 4), tr, sa, pl, vel, acts;
    V3 p, tgt, goal, guard, crouch, esc, epos, pend, zero;
    P njs = 0, nearN = 0, path = 0, ng = 0, gpos = 0, garea = 0;
    P einfo = 0, eobj = 0;
    int pts = -1;
    float vy = 0.0f, spd = -1.0f, dt, ed = -1.0f;
    int g = -1, en = 0, j = 0, an = 0;
    int hasg = 0, hasc = 0, hase = 0, hasp = 0, epl = 0, saOn = 0;
    const char* tsrc = "none";
    char names[120];
    if (!b || !uobj_live(b) || !pr_readable(b, 0xE0)) continue;
    tr = ((get_tr_t)RVA(R_COMP_TR))(b, 0);
    if (!tr) continue;
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &p, 0);
    pl = pr_readable((char*)b + 0x24, 0x10) ? *(P*)((char*)b + 0x24) : 0;
    if (pl && pr_readable(pl, 0x100)) {
      g = *(unsigned char*)((char*)pl + 0x70) ? 1 : 0;
      vel = *(P*)((char*)pl + 0x90);
      if (vel && pr_readable(vel, 0x18)) vy = *(float*)((char*)vel + 0x10);
    }
    j = (g == 0) ? 1 : 0;
    zero.x = zero.y = zero.z = 0.0f;
    goal = guard = crouch = esc = epos = pend = zero;
    sa = pr_readable((char*)b + 0x64, 0x30) ? *(P*)((char*)b + 0x64) : 0;
    tgt.x = tgt.y = tgt.z = 0.0f;
    if (sa && pr_readable(sa, 0x30)) {
      saOn = *(unsigned char*)((char*)sa + 0x10) ? 1 : 0;   /* Saunter.isSaunter：真在闲逛 */
      tgt.x = *(float*)((char*)sa + 0x14);
      tgt.y = *(float*)((char*)sa + 0x18);
      tgt.z = *(float*)((char*)sa + 0x1C);
    }
    /* 攻击/追击目标：Bot.enemyInfo@0x28 -> enemy@0xC / isPlayer@0x18 / enemyPos@0x1C / distance@0x28 */
    einfo = pr_readable((char*)b + 0x28, 0x10) ? *(P*)((char*)b + 0x28) : 0;
    if (einfo && pr_readable(einfo, 0x30)) {
      eobj = *(P*)((char*)einfo + 0xC);
      epl  = *(unsigned char*)((char*)einfo + 0x18) ? 1 : 0;
      epos.x = *(float*)((char*)einfo + 0x1C);
      epos.y = *(float*)((char*)einfo + 0x20);
      epos.z = *(float*)((char*)einfo + 0x24);
      ed     = *(float*)((char*)einfo + 0x28);
      en = eobj ? 1 : 0;
    }
    /* 守卫/逃跑：Bot.nanoGuard@0xC4 -> guardArea@0x10 / guardPos@0x14 / isEscaping@0x1C / escapePos@0x20 */
    ng = pr_readable((char*)b + 0xC4, 4) ? *(P*)((char*)b + 0xC4) : 0;
    if (ng && pr_readable(ng, 0x30)) {
      garea = *(P*)((char*)ng + 0x10);
      gpos  = *(P*)((char*)ng + 0x14);
      hase  = *(unsigned char*)((char*)ng + 0x1C) ? 1 : 0;
      esc.x = *(float*)((char*)ng + 0x20);
      esc.y = *(float*)((char*)ng + 0x24);
      esc.z = *(float*)((char*)ng + 0x28);
      if (gpos && pr_readable(gpos, 0x20)) {
        if (arr_v3(*(P*)((char*)gpos + 0x10), *(int*)((char*)gpos + 0x18), &guard) == 1) hasg = 1;
      }
      if (!hasg && garea && pr_readable(garea, 0x20)) {
        if (arr_v3(*(P*)((char*)garea + 0xC), 0, &guard) == 1) hasg = 1;
      }
    }
    acts = *(P*)((char*)b + 0x58);
    names[0] = 0;
    if (pr_readable(acts, 0x20)) {
      P items = *(P*)((char*)acts + 0x8);
      const char* on[10];
      const char* all[10];
      int nOn = 0, nAll = 0, a;
      an = *(int*)((char*)acts + 0xC);
      if (pr_readable(items, 0x20)) {
        int lim = an > 10 ? 10 : an;
        for (a = 0; a < lim; a++) {
          P o = *(P*)((char*)items + 0x10 + a * 4);
          const char* nm = pr_readable(o, 0x10) ? type_name(*(P*)o) : "?";
          /* BotActionBase.isFinished@0xC：动作实例常驻 actionList，只有这个位能区分在不在跑 */
          int fin = !pr_readable(o, 0x10) || *(unsigned char*)((char*)o + 0xC);
          if (!nm) nm = "?";
          if (!strncmp(nm, "BotAction.", 10)) nm += 10;
          all[nAll++] = nm;
          if (!fin) on[nOn++] = nm;
          /* 蹲守点：GoCrouchPos 未结束 -> target@0x10(Bot_CrouchPos) -> zoomPos[zoomPosIndex] */
          if (!fin && !strcmp(nm, "GoCrouchPos") && pr_readable(o, 0x20)) {
            P ct = *(P*)((char*)o + 0x10);
            if (ct && pr_readable(ct, 0x20)) {
              if (arr_v3(*(P*)((char*)ct + 0x10), *(int*)((char*)ct + 0x14), &crouch) == 1) hasc = 1;
            }
          }
        }
        /* act 优先写还在跑的动作；全结束了才退化成注册顺序前 3 个 */
        {
          int use = nOn > 0 ? nOn : nAll, cap = use > 3 ? 3 : use, q;
          for (q = 0; q < cap; q++) {
            const char* nm = nOn > 0 ? on[q] : all[q];
            if (q) strncat(names, "|", sizeof names - strlen(names) - 1);
            strncat(names, nm, sizeof names - strlen(names) - 1);
          }
        }
      }
    }
    for (k = 0; k < 32; k++) if (bp[k].bot == b) break;
    if (k == 32) {
      for (k = 0; k < 32; k++) if (!bp[k].bot) { bp[k].bot = b; bp[k].p = p; bp[k].t = (unsigned)now; break; }
    }
    if (k < 32 && bp[k].bot == b) {
      dt = (float)((unsigned)now - bp[k].t) / 1000.0f;
      if (dt > 0.05f) {
        spd = sqrtf((p.x - bp[k].p.x) * (p.x - bp[k].p.x) + (p.z - bp[k].p.z) * (p.z - bp[k].p.z)) / dt;
        bp[k].p = p; bp[k].t = (unsigned)now;
      }
    }
    njs = pr_readable((char*)b + 0xC8, 4) ? *(P*)((char*)b + 0xC8) : 0;
    nearN = pr_readable((char*)b + 0x88, 4) ? *(P*)((char*)b + 0x88) : 0;
    path = *(P*)((char*)b + 0x80);
    if (pr_readable(path, 0x40)) {
      P lst = *(P*)((char*)path + 0x2C);          /* vectorPath: List<Vector3> */
      if (pr_readable(lst, 0x20)) {
        pts = *(int*)((char*)lst + 0xC);
        if (pts > 0 && arr_v3(*(P*)((char*)lst + 0x8), pts - 1, &pend) == 1) hasp = 1;
      }
    }
    /* 当前真正想去哪：按 DestinationPriority 由高到低挑（Escape 10 > Saunter 7 > Guard 6 > Enemy 5） */
    if (hase)            { goal = esc;    tsrc = "escape"; }
    else if (hasc)       { goal = crouch; tsrc = "crouch"; }
    else if (saOn)       { goal = tgt;    tsrc = "saunter"; }
    else if (hasg)       { goal = guard;  tsrc = "guard"; }
    else if (en)         { goal = epos;   tsrc = "enemy"; }
    else if (hasp)       { goal = pend;   tsrc = "path"; }
    sane_v3(&tgt); sane_v3(&guard); sane_v3(&crouch); sane_v3(&esc);
    sane_v3(&epos); sane_v3(&pend); sane_v3(&goal);
    ed  = sane_f(ed, -1.0f);
    vy  = sane_f(vy, 0.0f);
    spd = sane_f(spd, -1.0f);
    fprintf(g_ss.fp,
            "{\"t\":%.3f,\"k\":\"b\",\"id\":\"%08x\",\"x\":%.3f,\"y\":%.3f,\"z\":%.3f,"
            "\"g\":%d,\"vy\":%.2f,\"spd\":%.2f,\"j\":%d,\"en\":%d,\"act\":\"%s\","
            "\"tgt\":[%.2f,%.2f,%.2f],\"njs\":\"%08x\",\"near\":\"%08x\",\"pts\":%d,"
            "\"tsrc\":\"%s\",\"goal\":[%.1f,%.1f,%.1f],"
            "\"guard\":[%.1f,%.1f,%.1f],\"hasg\":%d,"
            "\"crouch\":[%.1f,%.1f,%.1f],\"hasc\":%d,"
            "\"esc\":[%.1f,%.1f,%.1f],\"hase\":%d,"
            "\"epos\":[%.1f,%.1f,%.1f],\"ed\":%.1f,\"epl\":%d,"
            "\"pend\":[%.1f,%.1f,%.1f],\"hasp\":%d}\n",
            t, (unsigned)(size_t)b,
            p.x, p.y, p.z, g, vy, spd, j, en, names, tgt.x, tgt.y, tgt.z,
            (unsigned)(size_t)njs, (unsigned)(size_t)nearN, pts,
            tsrc, goal.x, goal.y, goal.z,
            guard.x, guard.y, guard.z, hasg,
            crouch.x, crouch.y, crouch.z, hasc,
            esc.x, esc.y, esc.z, hase,
            epos.x, epos.y, epos.z, ed, epl,
            pend.x, pend.y, pend.z, hasp);
    g_ss.bn++;
  }
  for (k = 0; k < 32; k++) if (bp[k].bot && !uobj_live(bp[k].bot)) bp[k].bot = 0;
  fflush(g_ss.fp);
}
