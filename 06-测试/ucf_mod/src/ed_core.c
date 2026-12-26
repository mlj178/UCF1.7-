/* ed_core.c - 插件启动与主 tick 调度、路径与测试包解析、控制台命令、公开入口（按键 / 退出）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_core.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */

/* ---- 手动保存（2026-11-25 用户要求）--------------------------------------
 * 游戏内所有编辑只改内存 / 场景；只有 Ctrl+S（或 F2 菜单「撤销 / 保存」里的
 * 「保存」，或控制台 cmd=save）才落盘。不保存就退出房间 = 改动丢弃。
 * 这里只记「哪一边有没落盘的改动」，用来在菜单里显示、并在退房间时打日志；
 * 保存时也只写脏的那一边 —— 控制台 / 录制可能刚往同一个文件追加过内容，
 * 没改过的文件不重写，免得把别人的追加盖掉。 */
static int  g_dirtyMk;             /* markers.txt：蹲守 / 守卫 / 标签 / 出生点 */

static char g_packFpLabel[64];    /* 只用于显示 */

static char g_packStat[224] = "数据 正式版（nav）";   /* 日志里的数据来源一行 */


/* ---- 控制台命令通道（游戏运行中切包 / 重读 / 保存）----------------------
 * 控制台写 <插件目录>\ucf_navcmd.txt，插件每 ~0.5 s 查一次 seq；seq 变了才执行。
 * 启动时先读一遍 seq 但不执行，上一次进程留下的旧命令不会被新进程重放。
 *   seq=...  cmd=apply|reload|save|off  pack=<名>  fp=<指纹>
 * apply/reload 会先把图还原成原生底图，再重新读文件套用（见 nav_base_restore）。 */
static unsigned long long g_navCmdSeq;   /* 控制台写毫秒时间戳，32/64 位都收 */

static char g_navCmdPath[MAX_PATH];

static int g_sceneReadyOnce;      /* 本张图已经稳定过一次 */

static int g_pfCnt;

/* ---- 本文件内部用的前置声明 ---- */
static int pack_ok_name(const char* s);
static int pack_ok_id(const char* s);
static void pack_norm_id(char* s);
static void dir_choice(const char* envName, const char* cfgKey, const char* def,
                       char* out, int cap);
static void nav_dir_official(char* out, int cap);
static int nav_cmd_set_pack(P g, const char* pack, const char* fp);

/* editor.c - ucf_mod in-game AI marker editor
 *
 * phase 1: crouch / nano guard pos / nano guard area placement + save/load
 * phase 2: per-type colours, typed marker delete (F2 menu 5), on-screen HUD
 *
 * 2026-11-26 热键大精简：游戏里只留 F2 菜单 + 下面这几个键。
 * 删掉的：Ctrl+0/1/2/3/4/5/6/7/8/9（编辑模式那一套）、Ctrl+Shift+A/N/J/D/Z/R/S、
 * Ctrl+Shift+6（可走面）。它们做的事 F2 菜单里都有；可视化各层改由控制台
 * 「插件开关 → 可视化」实时下发（ucf_navcmd 的 cmd=vis，0.5 s 内生效）。
 *
 * Ctrl+S  SAVE ALL（markers + 点图）        Ctrl+V  可视化总开关（数据 + 点位小球）
 * Delete  删准星最近标记（3 m 内）          F2 / 长按 T 0.45 s  路点菜单
 * Ctrl+E  手动导出 JSON                    Ctrl+Shift+X  只读采集（这两个待定）
 *
 * 2026-11-25 用户要求：游戏内编辑**必须手动保存**。所有加点/删点/连线/跳链/
 * 蹲守点/守卫区/标签/出生点只在内存和场景里生效，只有 Ctrl+S（F2 菜单
 * 「撤销 / 保存」里的「保存」，或控制台 cmd=save）才写文件；不保存就退出
 * 房间 = 改动全部丢弃。以前每次编辑自动落盘、另外还给过另存快捷键（已全部删除），
 * 这些口子全部取消（用户明确「其他快捷键的保存都不要」）。
 * F2 menu 5: typed point delete (1 crouch 2 guard pos 3 jump 4 tag 5 spawn BL
 *            6 spawn GR 7 any point)   F2 menu 6: delete area (guard area)
 * Ctrl+Shift+6  A* navmesh wireframe on/off            (cfg navmesh_show)
 *
 * Marker colours: crouch=red  nanopos=green  area=blue  jumplink=yellow
 */
int  editor_unsaved(void) { return g_dirtyMk || g_dirtyNav || nmrect_dirty(); }
void editor_dirty_mk(void)  { g_dirtyMk = 1; }
void editor_dirty_nav(void) { g_dirtyNav = 1; }

void editor_on_scene(void* astar) {
  if (!astar) return;
  if (!ed_init()) return;
  if (astar == g_lastAstar) return;
  elog("scene: enter astar=%p inited=%d", astar, g_inited);
  g_lastAstar = (P)astar;
  if (ucf_user_mode()) {
    /* 用户身份：只加载路线 / 标记这些 AI 要用的数据，不建 UI、可视化、编辑层。 */
    g_dirtyNav = 0;
    g_dirtyMk = 0;
    spawn_restore_orig();
    reset_markers();
    g_sceneAge = 0;
    g_sceneReadyOnce = 0;
    g_nedGraph = 0;
    g_nedApplied = 0;
    g_nedWaitN = -1;
    g_nedHasA = 0;
    g_nedN = 0;
    g_nedBlank = 0;
    g_nedGrow = 0;
    g_nedKeep = 0;
    g_nedPath[0] = 0;
    ed_history_reset();
    elog("scene user mode: markers/route only");
    load_file();
    return;
  }
  /* 2026-11-25：换房间 = 没按 Ctrl+S 的编辑作废（用户要求：不保存，退出房间就没了）。
   * 这里先按旧图的状态打一行日志，再交给下面的 reset/load 清内存。 */
  if (editor_unsaved()) {
    elog("scene: 退出房间，丢弃未保存的编辑（点图 %d 项 / 标记 %d 个 / 可走面 %d 块 / 出生点 新增 %d+%d+%d 删除 %d+%d+%d）"
         "-- 只有 Ctrl+S 才会落盘",
         g_nedN, g_n, nmrect_count(), g_spawnAddN[0], g_spawnAddN[1], g_spawnAddN[2],
         g_spawnDelN[0], g_spawnDelN[1], g_spawnDelN[2]);
  }
  g_dirtyNav = 0;
  g_dirtyMk = 0;
  /* 换图前如果字段里还是我们写回去的数组，先还原成快照里的原生点脚，
   * 再 reset/load；避免上一张图的改动静默留在新图数组里。 */
  spawn_restore_orig();
  reset_markers();
  elog("scene: markers reset");
  overlay_reset();
  elog("scene: ui reset");
  vis_scene_reset();
  elog("scene: vis reset");
  pathtest_scene_reset();
  elog("scene: pathtest reset");
  ghost_reset();          /* 预置虚线框/虚线点随场景一起没了，网格缓存也要重来 */
  nmrect_scene_reset();   /* 可走面补块的预览 / 文件缓存跟着换图清掉 */
  roots_clear();          /* 上一张图的对象已经销毁，句柄还回去 */
  g_rootsFull = 0;
  g_sceneAge = 0;
  g_sceneReadyOnce = 0;
  g_nedGraph = 0;
  g_nedApplied = 0;
  g_nedWaitN = -1;
  g_nedHasA = 0;
  g_nedN = 0;
  ed_history_reset();
  /* 自由视角：上一张图的相机/虚拟相机指针已经销毁，下一帧重新找 */
  g_freeCam = 0;
  g_freeVcamGo = 0;
  g_freeVcamOff = 0;
  g_freeInited = 0;
  g_freeWarned = 0;
  g_freeBrain = 0;
  g_nedBlank = 0;
  g_nedPath[0] = 0;
  elog("scene changed (astar=%p) - loading markers", astar);
  load_file();
  overlay_refresh();
}

/* called by navfix after it rebuilds the point graph */
void editor_mark_dirty(void) {
  g_visDirty = 1;
}

/* ---- 唯一的保存入口（2026-11-25 用户要求）----------------------------------
 * Ctrl+S / F2 菜单「撤销 / 保存」→「保存」/ 控制台 cmd=save 都走这里。
 * 只写脏的那一边；两边都没改就不写 —— 控制台和录制会直接改盘上的同一个文件，
 * 没改过的文件重写一次就可能把它们刚追加的行盖掉。 */
void editor_save_all(void) {
  if (ucf_user_mode()) return;
  int ok = 1, wrote = 0;
  if (!ed_init()) return;
  if (!navfix_point_graph()) {
    elog("save: 不在房间里（没有 PointGraph），没有可保存的编辑");
    toast_bad("不在房间里：没有可保存的编辑");
    return;
  }
  if (!editor_unsaved()) {
    elog("save: 没有改动（Ctrl+S 只保存改过的内容；不保存就退房间 = 改动丢弃）");
    toast_ok("没有改动：当前内容已经是保存状态");
    menu_refresh();
    return;
  }
  if (g_dirtyNav) {
    if (!g_nedPath[0]) {
      elog("save: 本图没有点图编辑文件（测试包被跳过 / 图还没就绪），点图改动没保存");
      ok = 0;
    } else if (!nav_save()) {
      ok = 0;
    } else {
      g_dirtyNav = 0;
      wrote = 1;
    }
  }
  if (g_dirtyMk) {
    if (!save_file()) ok = 0;
    else { g_dirtyMk = 0; wrote = 1; }
  }
  if (nmrect_dirty()) {
    if (!nmrect_save()) ok = 0;
    else wrote = 1;
  }
  if (ok && wrote) {
    elog("save: 已保存（Ctrl+S）-- 点图 %d 项 / 标记 %d 个 / 可走面 %d 块 / 出生点 新增 %d+%d+%d 删除 %d+%d+%d；退出房间后仍然有效",
         g_nedN, g_n, nmrect_count(), g_spawnAddN[0], g_spawnAddN[1], g_spawnAddN[2],
         g_spawnDelN[0], g_spawnDelN[1], g_spawnDelN[2]);
    toast_ok("已保存：点图 %d 项 / 标记 %d 个 / 可走面 %d 块（退房间后仍然有效）", g_nedN, g_n, nmrect_count());
  } else if (!ok) {
    elog("save: 有改动没写进去（见上面的错误），未保存状态保留");
    toast_bad("有改动没写进去（看游戏日志），还是未保存状态");
  }
  menu_refresh();
  overlay_refresh();
}

/* ---- 测试包：把环境变量翻译成「读哪个目录」+ 日志一行数据来源 ------------ */
void pack_stat(void) {
  const char* want = g_packFpLabel[0] ? g_packFpLabel : g_packFp;
  if (g_navSearch) {
    /* 成品档：g_packName 已经由图名补上（给 grow 链路用），日志仍按成品说 */
    snprintf(g_packStat, sizeof g_packStat, "数据 成品（各图 %s\\，按指纹找）%s",
             g_navSub[0] ? g_navSub : ".", g_mapDirName[0] ? g_mapDirName : " · 当前图无成品");
  } else if (!g_packName[0]) {
    snprintf(g_packStat, sizeof g_packStat, "数据 正式版（nav）");
  } else if (!g_packFp[0]) {
    snprintf(g_packStat, sizeof g_packStat, "数据 测试包 %s · 不限图%s",
             g_packName, g_nedBlank ? " · 空白地图" : "");
  } else if (g_packSkip) {
    snprintf(g_packStat, sizeof g_packStat,
             "数据 测试包 %s · 只对 %s 生效 · 当前图已跳过", g_packName, want);
  } else {
    snprintf(g_packStat, sizeof g_packStat,
             "数据 测试包 %s · 只对 %s 生效 · 包内 %d 项改动%s",
             g_packName, want, g_nedN, g_nedBlank ? " · 空白地图" : "");
  }
  elog("pack data: %s", g_packStat);
}

/* 包名/指纹只允许 ASCII 字母数字 _ -：插件用 ANSI 的 CreateDirectoryA/fopen，
 * 中文路径没验证过，先在入口挡掉，别等运行期才发现打不开。 */
static int pack_ok_name(const char* s) {
  int i;
  if (!s || !s[0] || strlen(s) > 48) return 0;
  for (i = 0; s[i]; i++) {
    char c = s[i];
    if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
          (c >= '0' && c <= '9') || c == '_' || c == '-')) return 0;
  }
  return 1;
}

/* 测试包 id：允许最多三层，如 TransportShip运输船\edit\output（/ 也认）。
 * 地图文件夹可以是中文（系统代码页 GBK 下 ANSI 路径能读；UTF-8 beta 模式会挂）。
 * 只挡 Windows 非法字符、空格（navcmd 用空格分字段）和 . / .. 段。 */
static int pack_ok_id(const char* s) {
  int i, segs = 1, seglen = 0, dot = 0;
  unsigned char c;
  if (!s || !s[0] || strlen(s) > 120) return 0;
  for (i = 0; s[i]; i++) {
    c = (unsigned char)s[i];
    if (c == '\\' || c == '/') {
      int only_dots = (dot && (seglen == dot));
      if (seglen == 0 || segs >= 3) return 0;
      if (only_dots && seglen <= 2) return 0;   /* "." / ".." */
      segs++;
      seglen = 0;
      dot = 0;
      continue;
    }
    if (c < 0x20 || c == ' ' || strchr(":*?\"<>|", c)) return 0;
    if (c == '.') dot++;
    if (++seglen > 60) return 0;
  }
  if (seglen == 0) return 0;
  if (dot && seglen == dot && seglen <= 2) return 0;   /* "." / ".." */
  return 1;
}

/* / 统一成 \，拼路径和日志都省心。 */
static void pack_norm_id(char* s) {
  int i;
  for (i = 0; s[i]; i++) if (s[i] == '/') s[i] = '\\';
}

/* 环境变量优先，其次 ucf_mod.json，最后退回插件目录（旧行为）。 */
static void dir_choice(const char* envName, const char* cfgKey, const char* def,
                       char* out, int cap) {
  char buf[MAX_PATH];
  out[0] = 0;
  if (GetEnvironmentVariableA(envName, buf, sizeof buf) > 0 && buf[0]) {
    strncpy(out, buf, cap - 1);
  } else {
    cfg_str(cfgKey, "", out, cap);
    if (!out[0]) strncpy(out, def, cap - 1);
  }
  out[cap - 1] = 0;
}
/* 正式版数据目录：UCF_NAV_DIR > cfg nav_dir > <插件目录>\nav。
 * 2026-11-19：nav\ 不再写死在游戏目录里——工程端可以把正式版数据放到游戏外，
 * 让游戏目录只读（写盘全部落在插件自己的目录或工程端）。 */
static void nav_dir_official(char* out, int cap) {
  char def[MAX_PATH];
  sprintf(def, "%s\\nav", g_dir);
  dir_choice("UCF_NAV_DIR", "nav_dir", def, out, cap);
}

/* 成品档：按指纹在 <root>\<图>\<sub>\<指纹>.txt 里找。
 * 找到 1：path 填完整文件路径，folder 填图文件夹名（markers 要跟着走）。 */
int nav_find_fp_file(const char* root, const char* sub, const char* fp,
                            char* path, int cap, char* folder, int folderCap) {
  char pat[MAX_PATH];
  WIN32_FIND_DATAA fd;
  HANDLE h;
  if (!root || !root[0] || !fp || !fp[0]) return 0;
  snprintf(pat, sizeof pat, "%s\\*", root);
  h = FindFirstFileA(pat, &fd);
  if (h == INVALID_HANDLE_VALUE) return 0;
  do {
    char p[MAX_PATH];
    FILE* f;
    if (!(fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) continue;
    if (!fd.cFileName[0] || fd.cFileName[0] == '.') continue;
    if (sub && sub[0]) snprintf(p, sizeof p, "%s\\%s\\%s\\%s.txt", root, fd.cFileName, sub, fp);
    else snprintf(p, sizeof p, "%s\\%s\\%s.txt", root, fd.cFileName, fp);
    f = fopen(p, "rb");
    if (!f) continue;
    fclose(f);
    if (path && cap) snprintf(path, cap, "%s", p);
    if (folder && folderCap) snprintf(folder, folderCap, "%s", fd.cFileName);
    FindClose(h);
    return 1;
  } while (FindNextFileA(h, &fd));
  FindClose(h);
  return 0;
}

void pack_init(void) {
  char buf[320];
  g_packName[0] = g_packFp[0] = g_packFpLabel[0] = 0;
  g_packSkip = 0;
  g_mapDirName[0] = 0;
  g_mkFp[0] = 0;
  g_navSearch = 0;
  g_navSub[0] = 0;
  if (GetEnvironmentVariableA("UCF_NAV_SEARCH", buf, sizeof buf) > 0 && buf[0] && strcmp(buf, "0")) {
    g_navSearch = 1;
    if (GetEnvironmentVariableA("UCF_NAV_SUB", buf, sizeof buf) > 0 && buf[0] && pack_ok_id(buf))
      strcpy(g_navSub, buf);
    /* 成品档没有“这一张图”，也就不该在插件目录里建 nav\：根指向 packRoot 就够了 */
    snprintf(g_navDir, sizeof g_navDir, "%s", g_packRoot);
  } else {
    nav_dir_official(g_navDir, sizeof g_navDir);
  }
  if (GetEnvironmentVariableA("UCF_PACK", buf, sizeof buf) > 0 && buf[0]) {
    if (!pack_ok_id(buf)) {
      elog("pack: ignore UCF_PACK=%s (map/pack, [A-Za-z0-9_-], <=60 chars)", buf);
    } else {
      strcpy(g_packName, buf);
      pack_norm_id(g_packName);
      /* 2026-12-15：新布局运行时文件在 <图>\edit\output\；旧控制台还传 <图>\edit，
       * 只要 output\ 目录在就自动补上，免得拿旧路径进图是空的。 */
      {
        size_t nl = strlen(g_packName);
        if (nl > 5 && _stricmp(g_packName + nl - 5, "\\edit") == 0 && nl < 100) {
          char probe[MAX_PATH];
          snprintf(probe, sizeof probe, "%s\\%s\\output", g_packRoot, g_packName);
          if ((GetFileAttributesA(probe) & FILE_ATTRIBUTE_DIRECTORY) != 0)
            strcat(g_packName, "\\output");
        }
      }
      ucf_mkdir_p(g_packRoot);
      sprintf(g_navDir, "%s\\%s", g_packRoot, g_packName);
      ucf_mkdir_p(g_navDir);          /* 地图文件夹 + 包目录一起建 */
    }
  }
  if (GetEnvironmentVariableA("UCF_FP", buf, sizeof buf) > 0 && buf[0]) {
    if (pack_ok_name(buf)) strcpy(g_packFp, buf);
    else elog("pack: ignore bad UCF_FP=%s", buf);
  }
  if (GetEnvironmentVariableA("UCF_FPLABEL", buf, sizeof buf) > 0 && buf[0]) {
    strncpy(g_packFpLabel, buf, sizeof(g_packFpLabel) - 1);   /* 图名，允许中文 */
    g_packFpLabel[sizeof(g_packFpLabel) - 1] = 0;
  }
  /* 控制台命令文件：只记下当前 seq，旧命令不在新进程里重放。 */
  sprintf(g_navCmdPath, "%s\\ucf_navcmd.txt", g_dir);
  {
    FILE* f = fopen(g_navCmdPath, "r");
    if (f) {
      char line[256];
      unsigned long long s;
      while (fgets(line, sizeof line, f)) {
        if (sscanf(line, "seq=%llu", &s) == 1) g_navCmdSeq = s;
      }
      fclose(f);
    }
  }
  pack_stat();
  elog("pack: %s  dir=%s  target=%s", g_packName[0] ? g_packName : "(none / official nav)",
       g_navDir, g_packFp[0] ? g_packFp : "(any map)");
}

/* ---- 控制台命令：游戏运行中切包 / 重读 / 保存 --------------------------
 * 控制台点「载入到游戏」「重新应用」「保存路线」「回正式版」时写 ucf_navcmd.txt。
 * 这里在主线程 tick 里轮询，不在别的线程碰 Unity 对象。 */
static int nav_cmd_set_pack(P g, const char* pack, const char* fp) {
  int dirty, mapChanged;
  if (pack && pack[0] && !pack_ok_id(pack)) {
    elog("navcmd: bad pack name '%s'", pack);
    return 0;
  }
  if (fp && fp[0] && !pack_ok_name(fp)) {
    elog("navcmd: bad fp '%s'", fp);
    return 0;
  }
  dirty = g_nedApplied && (g_nedN || (g_nedBlank && g_packName[0]));
  if (g && dirty && !nav_base_restore(g)) {
    elog("navcmd: refuse switch: base snapshot unavailable (re-enter the map)");
    return 0;
  }
  /* 2026-11-25：切包 / 重新载入 = 以磁盘为准；内存里没按 Ctrl+S 的编辑会被丢掉。
   * 用户从控制台主动点「载入到游戏」时这是有意的，但日志里必须留一行。 */
  if (editor_unsaved())
    elog("navcmd: 切包 / 重新载入会丢弃未保存的游戏内编辑（点图 %d 项 / 标记 %d 个）-- 先 Ctrl+S 才能保留",
         g_nedN, g_n);
  mapChanged = !fp || !fp[0] || strcmp(fp, g_packFp) != 0;
  if (pack && pack[0]) {
    strcpy(g_packName, pack);
    pack_norm_id(g_packName);
    ucf_mkdir_p(g_packRoot);
    sprintf(g_navDir, "%s\\%s", g_packRoot, g_packName);
    ucf_mkdir_p(g_navDir);          /* 地图文件夹 + 包目录一起建 */
    if (fp && fp[0]) strcpy(g_packFp, fp);
    else g_packFp[0] = 0;
  } else {
    g_packName[0] = 0;
    g_packFp[0] = 0;
    nav_dir_official(g_navDir, sizeof g_navDir);
  }
  if (mapChanged) g_packFpLabel[0] = 0;   /* 换图后旧图名不再适用，宁可显示指纹 */
  g_packSkip = 0;
  g_nedApplied = 0;
  g_nedWaitN = -1;
  g_nedN = 0;
  ed_history_reset();
  g_nedBlank = 0;
  g_nedGrow = 0;
  g_nedKeep = 0;
  g_growGraph = 0;
  g_growBase = 0;
  g_growMade = 0;
  g_jumpSeenN = 0;
  g_nedPath[0] = 0;
  g_nedExpect = 0;
  g_nedGraph = g;
  /* 换包 = 换地图：编辑标记换成这张图自己的那份（markers\<包名>\markers.txt），
   * 顺手把场景里的旧标记重放一遍，别让上一张图的蹲守点留在这一张图里。 */
  mk_set_path();
  spawn_restore_orig();       /* 换包前先把数组还原成原生，别把上一次的出生点当原生快照 */
  reset_markers();
  load_file();
  g_dirtyNav = 0;             /* 内存清单 / 标记都换成磁盘内容了 */
  g_dirtyMk = 0;
  elog("markers: map file -> %s", g_file);
  pack_stat();
  elog("navcmd: pack -> %s (fp %s)", g_packName[0] ? g_packName : "(official nav)",
       g_packFp[0] ? g_packFp : "(any map)");
  /* 命令里点名了包和指纹，文件就在磁盘上：下一拍直接套用，不用再等
   * 「0 节点连续 5 拍」和「节点数两拍稳定」（grow 图以前要多等 ~1.5 s）。 */
  g_nedForceApply = 1;
  return 1;
}

void nav_cmd_tick(P g) {
  FILE* f;
  char line[256];
  char cmd[24] = "";
  char pack[160] = "";
  char fp[48] = "";
  char brush[24] = "";
  char menu[8] = "";
  char act[16] = "";
  char who[16] = "";
  char mapname[64] = "";
  char label[64] = "";
  char out[MAX_PATH] = "";
  char botout[MAX_PATH] = "";      /* 人机寻路路线日志（可选，独立文件） */
  float gap = 0.0f, link = 0.0f;   /* 手动走图采点：可选参数，0 = 用 WG_* 默认值 */
  int hz = 0;
  unsigned long long seq = 0;
  int have = 0;
  /* 可视化实时下发（控制台「插件开关 → 可视化」）：-1 = 这条命令没带这个字段，别动 */
  int v_on = -1, v_nodes = -1, v_nano = -1, v_alabel = -1, v_crouch = -1, v_born = -1, v_supply = -1;
  int v_jump = -1, v_tag = -1, v_navmesh = -1;
  int v_entry = -1, v_escape = -1, v_eline = -1, v_box = -1, v_nmlink = -1, v_bot = -1;
  int v_botall = -1, v_pathtest = -1;
  if (!g_navCmdPath[0]) return;
  f = fopen(g_navCmdPath, "r");
  if (!f) return;
  while (fgets(line, sizeof line, f)) {
    if (sscanf(line, "seq=%llu", &seq) == 1) { have = 1; continue; }
    if (sscanf(line, "cmd=%23s", cmd) == 1) continue;
    if (sscanf(line, "pack=%159s", pack) == 1) continue;
    if (sscanf(line, "fp=%47s", fp) == 1) continue;
    if (sscanf(line, "brush=%23s", brush) == 1) continue;
    if (sscanf(line, "menu=%7s", menu) == 1) continue;
    if (sscanf(line, "act=%15s", act) == 1) continue;
    if (sscanf(line, "who=%15s", who) == 1) continue;
    if (sscanf(line, "hz=%d", &hz) == 1) continue;
    if (sscanf(line, "map=%63s", mapname) == 1) continue;
    if (sscanf(line, "label=%63s", label) == 1) continue;
    if (sscanf(line, "gap=%f", &gap) == 1) continue;
    if (sscanf(line, "link=%f", &link) == 1) continue;
    if (sscanf(line, "on=%d", &v_on) == 1) continue;
    if (sscanf(line, "nodes=%d", &v_nodes) == 1) continue;
    if (sscanf(line, "nano=%d", &v_nano) == 1) continue;
    if (sscanf(line, "alabel=%d", &v_alabel) == 1) continue;
    if (sscanf(line, "crouch=%d", &v_crouch) == 1) continue;
    if (sscanf(line, "born=%d", &v_born) == 1) continue;
    if (sscanf(line, "supply=%d", &v_supply) == 1) continue;
    if (sscanf(line, "box=%d", &v_box) == 1) continue;
    if (sscanf(line, "jump=%d", &v_jump) == 1) continue;
    if (sscanf(line, "nmlink=%d", &v_nmlink) == 1) continue;
    if (sscanf(line, "botall=%d", &v_botall) == 1) continue;
    if (sscanf(line, "pathtest=%d", &v_pathtest) == 1) continue;
    if (sscanf(line, "bot=%d", &v_bot) == 1) continue;
    if (sscanf(line, "tag=%d", &v_tag) == 1) continue;
    if (sscanf(line, "navmesh=%d", &v_navmesh) == 1) continue;
    if (sscanf(line, "entry=%d", &v_entry) == 1) continue;
    if (sscanf(line, "escape=%d", &v_escape) == 1) continue;
    if (sscanf(line, "eline=%d", &v_eline) == 1) continue;
    if (!strncmp(line, "botout=", 7)) {           /* 路线日志路径：和 out 一样整行取 */
      char* q = line + 7;
      size_t n2;
      while (*q == ' ' || *q == '\t') q++;
      n2 = strlen(q);
      while (n2 && (q[n2 - 1] == '\n' || q[n2 - 1] == '\r' || q[n2 - 1] == ' ')) q[--n2] = 0;
      strncpy(botout, q, sizeof botout - 1);
      botout[sizeof botout - 1] = 0;
      continue;
    }
    if (!strncmp(line, "out=", 4)) {              /* 路径里可能有空格：取整行 */
      char* q = line + 4;
      size_t n2;
      while (*q == ' ' || *q == '\t') q++;
      n2 = strlen(q);
      while (n2 && (q[n2 - 1] == '\n' || q[n2 - 1] == '\r' || q[n2 - 1] == ' ')) q[--n2] = 0;
      strncpy(out, q, sizeof out - 1);
      out[sizeof out - 1] = 0;
      continue;
    }
  }
  fclose(f);
  if (!have || seq == g_navCmdSeq) return;
  g_navCmdSeq = seq;
  elog("navcmd: seq=%llu cmd=%s pack=%s fp=%s", seq,
       cmd[0] ? cmd : "(none)", pack[0] ? pack : "(none)", fp[0] ? fp : "(any)");
  if (ucf_user_mode()) {
    elog("navcmd: ignored in user role (%s)", cmd[0] ? cmd : "(none)");
    return;
  }
  if (!strcmp(cmd, "save")) {
    /* 控制台 / 自动化：和 Ctrl+S 走同一个入口（只写改过的那一边） */
    editor_save_all();
    return;
  }
  if (!strcmp(cmd, "undo")) { ed_undo(); return; }
  if (!strcmp(cmd, "redo")) { ed_redo(); return; }
  if (!strcmp(cmd, "brush")) { set_brush(brush_from_name(brush)); return; }
  if (!strcmp(cmd, "menu")) {
    if (menu[0] == '0' || !strcmp(menu, "off")) menu_close();
    else if (menu[0] == '1' || !strcmp(menu, "on")) menu_open();
    return;
  }
  /* 录制 / 采集：同一套采样会话（2026-11-27）。kind 只决定 header 和控制台怎么用：
   * rec = 走完一段 → 复盘成点图；trace = 只留日志 / 跳跃报告。who 是会话参数。 */
  if (!strcmp(cmd, "rec") || !strcmp(cmd, "trace")) {
    int kind = (!strcmp(cmd, "rec")) ? SS_REC : SS_TRACE;
    int whoMask = 1;
    if (!strcmp(who, "bots")) whoMask = 2;
    else if (!strcmp(who, "all")) whoMask = 3;
    if (!strcmp(act, "start")) {
      ss_begin(kind, out, hz, whoMask, mapname, label, pack, fp, botout);
    } else if (!strcmp(act, "stop")) {
      ss_stop("console");
    } else if (!strcmp(act, "pause")) {
      g_ss.paused = 1;
      elog("sample: paused (%s)", ss_kind_name());
    } else if (!strcmp(act, "resume")) {
      g_ss.paused = 0;
      g_ss.nextT = ss_now();
      elog("sample: resumed (%s)", ss_kind_name());
    } else {
      elog("navcmd: %s needs act=start|stop|pause|resume", cmd);
    }
    return;
  }
  if (!strcmp(cmd, "walk")) {                     /* 2026-12-08 手动走图采点 */
    if (!strcmp(act, "stop") || !strcmp(act, "off")) wg_stop("console");
    else wg_start(gap > 0.5f ? gap : WG_GAP, link > 0.5f ? link : WG_LINK);
    return;
  }
  if (!strcmp(cmd, "vis")) {                      /* 可视化实时开关：控制台勾选框下发，不重进图 */
    if (v_nodes   >= 0) g_visNodes  = v_nodes ? 1 : 0;
    if (v_nano    >= 0) g_visNano   = v_nano ? 1 : 0;
    if (v_alabel  >= 0) g_visAreaLabel = v_alabel ? 1 : 0;
    if (v_entry   >= 0) g_visEntry  = v_entry ? 1 : 0;
    if (v_escape  >= 0) g_visEscape = v_escape ? 1 : 0;
    if (v_eline   >= 0) g_visELine  = v_eline ? 1 : 0;
    if (v_crouch  >= 0) g_visCrouch = v_crouch ? 1 : 0;
    if (v_born    >= 0) g_visBorn   = v_born ? 1 : 0;
    if (v_supply  >= 0) g_visSupply = v_supply ? 1 : 0;
    if (v_box     >= 0) g_visBox    = v_box ? 1 : 0;
    if (v_jump    >= 0) g_visJump   = v_jump ? 1 : 0;
    if (v_nmlink  >= 0) g_visNmlink = v_nmlink ? 1 : 0;
    if (v_bot     >= 0) g_visBot    = v_bot ? 1 : 0;
    if (v_botall  >= 0) g_visBotAll = v_botall ? 1 : 0;
    if (v_pathtest >= 0) pathtest_set_enabled(v_pathtest);
    if (v_tag     >= 0) g_visTag    = v_tag ? 1 : 0;
    if (v_on      >= 0) g_visOn     = v_on ? 1 : 0;
    if (v_navmesh >= 0) { g_nmShow = v_navmesh ? 1 : 0; g_nmDirty = 1; nm_tick(); }
    if (g_visOn) vis_rebuild();
    else { vis_show(0); g_visDirty = 0; }
    mk_vis_apply();
    area_label_tick();              /* 编号标签跟着 vis_nano / vis_alabel 立即显隐 */
    elog("vis cmd: on=%d nodes=%d nmlink=%d bot=%d botall=%d pathtest=%d nano=%d alabel=%d entry=%d escape=%d eline=%d crouch=%d born=%d supply=%d box=%d jump=%d tag=%d nm=%d",
         g_visOn, g_visNodes, g_visNmlink, g_visBot, g_visBotAll, v_pathtest, g_visNano, g_visAreaLabel, g_visEntry, g_visEscape, g_visELine, g_visCrouch, g_visBorn, g_visSupply,
         g_visBox, g_visJump, g_visTag, g_nmShow);
    return;
  }
  if (!strcmp(cmd, "stopall")) {                  /* 关控制台的收尾命令（旧版控制台还在发） */
    ss_stop("console");
    return;
  }
  if (!strcmp(cmd, "off")) { nav_cmd_set_pack(g, "", ""); return; }
  if (!strcmp(cmd, "apply") || !strcmp(cmd, "reload")) {
    nav_cmd_set_pack(g, pack, fp);
    return;
  }
  elog("navcmd: unknown cmd '%s'", cmd);
}

/* autotest.c 用：把当前地图的中文名读出来（读不到就留空） */
void editor_map_name(char* out, int cap) {
  if (!out || cap <= 0) return;
  out[0] = 0;
  if (!g_inited) return;
  map_name_from_minimap(out, cap);
}

static void editor_user_tick(void) {
  unsigned long long p0 = ucf_perf_us(), p1, p2, p3, p4, p5, p6, p7, p8;
  static unsigned long long perfSeq;
  if (g_sceneAge < 1000000) g_sceneAge++;
  if (g_sceneAge >= VIS_SCENE_WAIT) g_sceneReadyOnce = 1;
  nm_load_tick();             /* 离线可走面：只挂数据，不画 */
  p1 = ucf_perf_us();
  spawn_early_tick();
  p2 = ucf_perf_us();
  spawn_tick();
  p3 = ucf_perf_us();
  box_tick();
  p4 = ucf_perf_us();
  nav_edit_tick();            /* 成品 / 编辑中路线加载 */
  p5 = ucf_perf_us();
  climb_tick();               /* 梯子攀爬是玩法机制：用户身份也要能爬，只隐藏可视化 */
  p6 = ucf_perf_us();
  crouch_jump_tick();
  p7 = ucf_perf_us();
  crouch_walk_tick();
  p8 = ucf_perf_us();
  if (ucf_perf_enabled()) {
    perfSeq++;
    ucf_perf_log("user.tick n=%llu age=%d total_ms=%.3f | nm=%.3f spawnE=%.3f spawn=%.3f box=%.3f nav=%.3f climb=%.3f crouchJ=%.3f crouchW=%.3f",
                 perfSeq, g_sceneAge, (double)(p8 - p0) / 1000.0,
                 (double)(p1 - p0) / 1000.0, (double)(p2 - p1) / 1000.0,
                 (double)(p3 - p2) / 1000.0, (double)(p4 - p3) / 1000.0,
                 (double)(p5 - p4) / 1000.0, (double)(p6 - p5) / 1000.0,
                 (double)(p7 - p6) / 1000.0, (double)(p8 - p7) / 1000.0);
  }
}

void editor_tick(void) {
  static int ticks;
  if (!g_inited) return;
  bots_shared_reset();            /* 每个主线程心跳只重建一次 Bot 名单，供下面三项复用 */
  if (ucf_user_mode()) { editor_user_tick(); return; }
  {                           /* 守卫区静态列表体检：2 tick 一次 = 0.5 s 一次 */
    static int w, pf = -1;
    if (pf < 0) pf = cfg_bool("perf", 0) ? 1 : 0;
    if ((++w & 1) == 0) {
      if (pf) {
        LARGE_INTEGER a, b, fr;
        double us;
        QueryPerformanceCounter(&a);
        area_watch();
        QueryPerformanceCounter(&b);
        QueryPerformanceFrequency(&fr);
        us = (double)(b.QuadPart - a.QuadPart) * 1e6 / (double)fr.QuadPart;
        g_pfSum += us; g_pfCnt++; if (us > g_pfMax) g_pfMax = us;
        if (g_pfCnt >= 120) {              /* 120 次 x 0.5 s = 60 s */
          elog("perf: area_watch avg=%.1fus max=%.1fus n=%d (~%.3f%% of one core)",
               g_pfSum / g_pfCnt, g_pfMax, g_pfCnt, (g_pfSum / g_pfCnt) * 2.0 / 10000.0);
          g_pfSum = g_pfMax = 0; g_pfCnt = 0;
        }
      } else area_watch();
    }
  }
  if (g_sceneAge < 1000000) g_sceneAge++;
  if (g_sceneAge >= VIS_SCENE_WAIT) g_sceneReadyOnce = 1;
  nm_load_tick();             /* 离线烘焙的可走面：本图有就挂上（2026-11-28） */
  spawn_early_tick();         /* 出生点：MapManager 一出现就套（抢在人机第一次出生前） */
  spawn_tick();               /* 出生点覆盖：进图后重套 / 游戏重建数组后自愈 */
  box_tick();                 /* 红蓝升级箱点位：进图后并进 MapManager 的数组 */
  menu_tick();                /* F2 / 长按 T 路点菜单 */
  toast_tick();               /* 屏幕中央提示：到点隐藏 */
  ss_tick();                  /* 采样会话（录制 / 采集同一套）：控制台开了才写文件，与可视化无关 */
  nav_edit_tick();            /* 等图稳定后自动套用本图的编辑（不看 vis 开关） */
  climb_tick();               /* 梯子：待建节点 + 玩家/人机攀爬状态 */
  { static int bt; if ((++bt & 1) == 0) { botinfo_tick(); botall_tick(); } }   /* 人机路径/目标/行为：~2 Hz */
  botroute_tick();            /* 人机路线查看（F9）：只画选中那只的路径 + 轨迹 */
  { static int pr; if ((++pr % 20) == 0) bot_probe(); }   /* 人机状态探针：~5 s 一次 */
  crouch_jump_tick();         /* 蹲跳：录到 ct 的跳链，人机在空中时顶成蹲（~10 Hz） */
  crouch_walk_tick();         /* 蹲走：人机路过蹲点（node add 第 5 列）时顶成蹲（~10 Hz） */
  { static int dg; if ((++dg % 4) == 0) nav_diag(); }      /* 寻路诊断：~1 s 一行（只在测试包） */
  nav_path_probe();           /* 进图 25 s 后跑一次：BFS + ABPath，查清 A* 为什么不给路 */
  nav_route_probe();          /* 守卫点能不能走到：起点/终点连通块、可达、点链挂没挂上 */
  pathtest_tick();            /* 寻路测试：真实 ABPath 查询 / 画面（F8 现场点 A/B） */
  nm_tick();                  /* 可走面独立于可视化：Ctrl+V 关着也能显示 */
  ghost_tick();               /* 放置前的虚影预览：独立于可视化，菜单一开就在 */
  nmrect_pending_tick();      /* 落块后、重进图前的「待生效」补块：实线青色网格 */
  dir_tick();                 /* 蹲守点 / 守卫点的朝向：只画准星正对着的那一个 */
  wpinfo_tick();              /* 路点悬停信息：10 ms 定时器没开时当 4 Hz 兜底 */
  area_label_tick();          /* 守卫区头顶编号 A/B/C + 区内守卫点数（vis 关掉时自己隐藏） */
  wg_tick();                  /* 手动走图采点：采点 / 连边 / 状态行 */
  edge_dir_sync();            /* 单向/双向边箭头：跟随路点层常显 */
  if (!g_visOn) {
    if ((++ticks % 8) == 0) overlay_refresh();   /* 可视化关着也保持面板数字是活的 */
    return;
  }
  if ((ticks % 60) == 0) {
    P pg = navfix_point_graph();
    elog("hb: interactive tick=%d age=%d nodes=%d vis=%d dirty=%d badtr=%d",
         ticks, g_sceneAge, pg ? *(int*)((char*)pg + 0xEC) : -1, g_visOn, g_visDirty, g_badTr);
  }
  /* 材质被卸载后，已经建好的那些网格不会自己换材质 —— 查一次，死了就整层重建 */
  if (g_visObjN && (ticks % 8) == 0) {
    int mi, dead = 0;
    for (mi = 1; mi <= 16; mi++)
      if (g_matSlot[mi] && !mat_alive(g_matSlot[mi])) { dead = 1; break; }
    if (dead) {
      elog("vis: material dead after scene load - rebuild all layers");
      mat_reset("material dead");
      g_visDirty = 1;
    }
  }
  if (g_visDirty) {
    /* 刚进图时游戏自己的组件表还挂着上一张图的组件（见 VIS_SCENE_WAIT 注释）。
     * 等场景稳定再读；可走面和水走面线框已经在 nm_tick 里画好了，不受影响。 */
    if (g_sceneAge < VIS_SCENE_WAIT) {
      if ((ticks % 20) == 0)
        elog("vis: defer rebuild (scene age %d/%d)", g_sceneAge, VIS_SCENE_WAIT);
    } else {
      g_visDirty = 0;
      vis_rebuild();
    }
  }
  /* 待激活守卫区的金框每 tick 维护：不吃 VIS_SCENE_WAIT 的推迟（见 pend_area_tick 注释） */
  pend_area_tick();
  if ((++ticks % 8) == 0) overlay_refresh();   /* keep the spawn legend live at ~2 s */
}

/* 练习场开关：<插件目录>\nav\nogen.txt 存在时，插件不再自己铺路点。
 * 用来把暴风这种本来没有路点的图变成「真正的空场」，方便新手从 0 开始画。 */
int editor_nogen(void) {
  char p[MAX_PATH + 40];
  FILE* f;
  if (!g_dir[0]) return 0;
  /* 测试包里也可以放一份 nogen.txt：测「空场从 0 画点」时不必动正式版的开关 */
  if (g_navDir[0]) {
    sprintf(p, "%s\\nogen.txt", g_navDir);
    f = fopen(p, "r");
    if (f) { fclose(f); return 1; }
  }
  sprintf(p, "%s\\nav\\nogen.txt", g_dir);
  f = fopen(p, "r");
  if (!f) return 0;
  fclose(f);
  return 1;
}

/* warm up the il2cpp lookups on a quiet main-thread tick, not during a scene load */
void editor_ensure_init(void) { ed_init(); }

void editor_delete_nearest(void) {
  if (ucf_user_mode()) return;
  if (!ed_init()) return;
  delete_nearest();
}

void editor_on_key_mod(unsigned vk, int shift) {
  if (ucf_user_mode()) return;
  if (!ed_init()) return;

  /* 2026-11-26 用户要求：游戏内只留 F2 菜单 + Ctrl+S + Ctrl+V + Delete。
   * 下线的键：Ctrl+0/1/2/3/4/5/6/7/8/9（编辑模式那一套）、Ctrl+Shift+A/N/J/D/Z/R/S、
   * Ctrl+Shift+6（可走面）。理由：它们做的事 F2 菜单里都有；
   * 可视化那几类改成控制台「插件开关 → 可视化」实时下发（ucf_navcmd 的 cmd=vis），
   * 不再占手键，也不用为了切图层去记键位。
   * 同一天又删了 Ctrl+E（手动导出 JSON）和 Ctrl+Shift+X（只读采集）。 */
  if (shift) return;
  if (vk == 'S') { editor_save_all(); return; }          /* 唯一保存入口 */
  if (vk == 'V') { vis_toggle(); return; }               /* 可视化总开关（含标记球） */
  if (vk == 'B') { botinfo_pin_next(); return; }         /* 钉住准星人机 / 再按切下一只 */
  if (vk == VK_DELETE) { delete_nearest(); return; }     /* 删准星最近标记（原在编辑模式内） */
}

void editor_on_key(unsigned vk) { editor_on_key_mod(vk, 0); }

/* headless entry used by the WM_APP+0x53 test hook (no keyboard focus needed) */
void editor_on_key_any(unsigned vk, int shift) {
  if (ucf_user_mode()) return;
  if (!ed_init()) return;
  elog("test-key vk=0x%02X shift=%d menu=%d", vk & 0xFF, shift, g_wpMenuOpen);
  /* 菜单开着时，数字/Enter/W/S/Esc 必须先给菜单，不能被编辑器开关抢走 */
  if (g_wpMenuOpen) {
    (void)editor_menu_key(vk, 0);
    return;   /* 菜单开着只走菜单键，别让测试钩子顺带触发编辑器 Ctrl 热键 */
  }
  if (vk == VK_F2 || vk == 'E') {
    if (editor_menu_key(vk, 0)) return;
  }
  editor_on_key_mod(vk, shift);
}

void editor_on_quit(void) {
  if (ucf_user_mode()) { nav_conn_roots_release(); return; }
  if (editor_unsaved())
    elog("quit: 退出游戏，丢弃未保存的游戏内编辑（点图 %d 项 / 标记 %d 个）-- 只有 Ctrl+S 会落盘",
         g_nedN, g_n);
  ss_stop("quit");            /* 游戏退出：把采样文件收尾（写 end 行），别留半截 */
  elog("quit: editor stop (markers=%d vis nodes=%d features=%d)", g_n, g_vnN, g_vfN);
  nav_conn_roots_release();
}

void editor_start(const char* modDir) {
  if (!modDir) return;
  strncpy(g_dir, modDir, sizeof(g_dir) - 1);
  ucf_log_file(g_log, sizeof g_log, g_dir, "ucf_mod.log");
  /* 四版路径先定下来：pack_init 要用 g_packRoot。
   * 控制台启动游戏时会带 UCF_PACK_DIR / UCF_NAV_READONLY。 */
  {
    char def[MAX_PATH], ro[8];
    sprintf(def, "%s\\packs", g_dir);
    dir_choice("UCF_PACK_DIR", "pack_dir", def, g_packRoot, sizeof g_packRoot);
    ucf_mkdir_p(g_packRoot);
    g_navReadOnly = (GetEnvironmentVariableA("UCF_NAV_READONLY", ro, sizeof ro) > 0 &&
                     ro[0] == '1') ? 1 : 0;
  }
  pack_init();   /* UCF_PACK / UCF_FP：这次读哪个目录、只对哪张图生效 */
  mk_set_path(); /* 编辑标记按地图分文件夹：markers\<包名>\markers.txt（pack_init 之后才知道包名） */
  { void nav_precache_start(void); nav_precache_start(); }   /* 成品路线在后台线程预读/预解析，只备纯 C 数据 */
  /* 开关全部来自 ucf_mod.json（cfg.c）：这里各取一次，日志里写清楚，
   * 关掉哪个在日志里都看得见，不用猜。 */
  g_visOn      = cfg_bool("visualizer", 0);
  g_nmShow     = cfg_bool("navmesh_show", 1);
  g_visNodes   = cfg_bool("vis_nodes", 1);
  g_visNmlink  = cfg_bool("vis_nmlink", 1);
  g_visBot     = cfg_bool("vis_bot", 1);
  g_visBotAll  = cfg_bool("vis_bot_all", 1);
  g_visNano    = cfg_bool("vis_nano", 1);
  g_visAreaLabel = cfg_bool("vis_alabel", 1);
  g_visEntry   = cfg_bool("vis_entry", 1);
  g_visEscape  = cfg_bool("vis_escape", 1);
  g_visELine   = cfg_bool("vis_eline", 1);
  g_visCrouch  = cfg_bool("vis_crouch", 1);
  g_visBorn    = cfg_bool("vis_born", 1);
  g_visSupply  = cfg_bool("vis_supply", 1);
  g_visBox     = cfg_bool("vis_box", 1);
  g_visJump    = cfg_bool("vis_jump", 1);
  g_visTag     = cfg_bool("vis_tag", 1);
  g_wpMenuOn   = cfg_bool("wp_menu", 1);
  g_wpAutoGround = cfg_bool("wp_autoground", 1);
  /* 方向层样式：0=关 1=射线 2=扇形（游戏里用「朝向工具」页切，cfg 只是记住上次） */
  g_dirStyle = cfg_int("wp_dir_style", 1);
  if (g_dirStyle < 0 || g_dirStyle > 2) g_dirStyle = 1;
  cfg_str("wp_brush", "normal", g_wpBrushName, sizeof g_wpBrushName);
  g_wpBrush    = brush_from_name(g_wpBrushName);
  /* 出生点：先把 markers 里的 spawn 行读进来（进图第一波出生比任何 tick 都早），
   * 再把游戏的取点函数换成我们的（spawn_hook=false 可整体关掉）。 */
  spawn_preload();
  /* 钩子不在这里装：此时 g_ga 还没有（ed_init 未跑），装了也是静默失败。
   * 真正安装点在 ed_init 末尾（日志里会出现 "spawn: hook GetSpawnPoint @…"）。 */
  if (!cfg_bool("spawn_hook", 1))
    elog("spawn: hook 被配置关掉（spawn_hook=false），第一波出生仍会用原生点");
  elog("editor ready: visualizer=%d navmesh=%d file=%s", g_visOn, g_nmShow, g_file);
  elog("wpmenu: on=%d autoground=%d brush=%s", g_wpMenuOn, g_wpAutoGround, g_wpBrushName);
  elog("vis data: nodes=%d nmlink=%d bot=%d nano=%d alabel=%d entry=%d escape=%d eline=%d crouch=%d born=%d supply=%d box=%d jump=%d tag=%d",
       g_visNodes, g_visNmlink, g_visBot, g_visNano, g_visAreaLabel, g_visEntry, g_visEscape, g_visELine,
       g_visCrouch, g_visBorn, g_visSupply, g_visBox, g_visJump, g_visTag);
  pathtest_init();
  elog("packs=%s officialNavSave=%s",
       g_packRoot, g_navReadOnly ? "blocked(read-only)" : "allowed");
  veh_install();   /* 挂了 VEH：任何崩溃都会把调用链写进 ucf_mod.log */
  if (!ucf_user_mode()) { void autotest_start(const char*); autotest_start(g_dir); }   /* UCF_AUTOTEST=7,10 才动作 */
}
