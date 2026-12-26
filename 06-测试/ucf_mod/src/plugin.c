#include <windows.h>
#include <stdio.h>
#include <string.h>
#include <stdarg.h>
#include "cfg.h"
#include "ucf_api.h"
#include "original_loading_pages.h"


static HMODULE GA;
static char gDir[MAX_PATH];
static char gLog[MAX_PATH];
static int gGameMode = 6;
static int g_hiddenMap = 1;   /* cfg: features.hidden_map */
static char gScene[128] = "Nano30_Storm";
static char gLabel[256] = "隐藏地图 飓风危城";
/* 新地图：默认开启，控制台关掉 map_mexico205 后才不在团队模式列表追加 */
static int g_mapMexico205 = 1;  /* cfg: features.map_mexico205 */
static char gScene205[128] = "Desert205";
static char gLabel205[256] = "沙漠灰205";
static int gGameMode205 = 0;
/* RF035 死亡隧道：独立开关（默认开），只追加到特殊战 MapAsset（GM=2），不写任何模式规则 */
static int g_mapKnife035 = 1;
static char gScene035[128] = "KnifeDownTD035";
static char gLabel035[256] = "死亡隧道035";
static int gGameMode035 = 2;

extern volatile LONG g_appQuit;
extern HWND navfix_hwnd(void);


static P g_field;   /* UI_GameRoom singleton instance field */

/* UCF 1.7.1 GameAssembly.dll 中原生方法 MapAsset.UpdateMapDropDown(Dropdown)。
 * 游戏自己的 UI_GameRoom.OnMatchTypeChange 也是直接调用这个入口，栈参数是
 * (this=MapAsset, dropdown, 0)。注入只换了 MapAsset.datas 数组；当前大厅
 * 已经建好的 Dropdown.options 还是旧的，所以注入成功后要再调一次刷新界面。 */
#define RV_UPDATE_MAP_DROPDOWN 0x00AEA4B0u
typedef void (*update_map_dropdown_fn)(P ma, P dropdown, void* unused);

/* UnityEngine.Object.m_CachedPtr; destroyed components leave a fake-null
 * managed wrapper.  Touching one from native code raises a managed
 * MissingReferenceException and aborts the process. */
static int p_live(P o) { return o && *(P*)((char*)o + 0x8) != 0; }

static void logf_(const char* fmt, ...) {
  FILE* f = fopen(gLog, "a");
  if (!f) return;
  SYSTEMTIME st; GetLocalTime(&st);
  fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d ", st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
  va_list ap; va_start(ap, fmt); vfprintf(f, fmt, ap); va_end(ap);
  fprintf(f, "\n"); fclose(f);
}

static int str_eq_il2cpp(P s, const char* ascii) {
  if (!s) return 0;
  int len = *(int*)((char*)s + 8);
  unsigned short* ch = (unsigned short*)((char*)s + 12);
  int i = 0;
  for (; i < len && ascii[i]; i++) if (ch[i] != (unsigned char)ascii[i]) return 0;
  return (i == len && ascii[i] == 0);
}

/* 配置读取统一走 cfg.c（2026-11-16 之前这里的 read_config 从没被调用过，
 * 所以 ucf_mod.json 整个文件是死的）。 */

static P find_image(const char* name) {
  int n = 0;
  P arr = p_domain_get_assemblies(p_domain_get(), &n);
  for (int i = 0; i < n; i++) {
    P asm_ = *(P*)((char*)arr + 0x10 + i*4);
    P img;
    if (!asm_) break;
    img = p_assembly_get_image(asm_);
    if (img && strcmp(p_image_get_name(img), name) == 0) return img;
  }
  return 0;
}

extern P rf035_icon_sprite(void);
extern P mexico205_icon_sprite(void);
extern P storm_icon_sprite(void);

static int inject_one(P ma, const char* scene, const char* label) {
  P arr, klass, elem, na, sScene, sLabel;
  P hna = 0, hs = 0, hl = 0;
  P customIcon = 0;
  P entry, loadingBL = 0, loadingGR = 0;
  int n, i;
  char* data;
  if (!p_live(ma)) return 0;
  arr = *(P*)((char*)ma + 0x14);
  if (!arr) return 0;
  n = *(int*)((char*)arr + 0xC);
  data = (char*)arr + 0x10;
  for (i = 0; i < n; i++) if (str_eq_il2cpp(*(P*)(data + i*0x1C), scene)) return 0;

  /* Strings/arrays are managed objects held only in native locals here.  Root
   * them across the next allocations: a GC in p_array_new/p_string_new would
   * otherwise free them and the MapAsset field would point at dead memory,
   * which crashes the next GC (0xC0000005 in GameAssembly GC mark). */
  sScene = p_string_new(scene);
  if (p_gchandle_new) hs = (P)p_gchandle_new(sScene, 0);
  sLabel = p_string_new(label);
  if (p_gchandle_new) hl = (P)p_gchandle_new(sLabel, 0);

  klass = *(P*)arr;
  elem = p_class_get_element_class(klass);
  na = p_array_new(elem, n+1);
  if (!na) {
    if (hs && p_gchandle_free) p_gchandle_free(hs);
    if (hl && p_gchandle_free) p_gchandle_free(hl);
    return 0;
  }
  if (p_gchandle_new) hna = (P)p_gchandle_new(na, 0);
  /* 新数组必须真有 n+1 个 MapAsset.Map（每个 0x1C）槽位，否则下面的 memcpy
   * 会写出界，把托管堆写花。 */
  if (*(int*)((char*)na + 0xC) != n + 1) {
    logf_("!!! inject: array len mismatch %d != %d - skipped", *(int*)((char*)na + 0xC), n + 1);
    if (hna && p_gchandle_free) p_gchandle_free(hna);
    if (hl && p_gchandle_free) p_gchandle_free(hl);
    if (hs && p_gchandle_free) p_gchandle_free(hs);
    return 0;
  }

  memcpy((char*)na + 0x10, data, n*0x1C);
  memcpy((char*)na + 0x10 + n*0x1C, data, 0x1C);
  entry = (P)((char*)na + 0x10 + n*0x1C);
  *(P*)((char*)entry) = sScene;
  *(P*)((char*)entry + 4) = sLabel;
  /* 每个新增/隐藏地图的 MapAsset.Map：先复制模板槽位，再按地图覆盖原版标题 Sprite
   * mapIcon(+0x8)。Desert205、KnifeDownTD035 覆盖 CF 原版双阵营加载页，
   * Nano30_Storm 覆盖本工程手绘的双阵营加载页，三者都写
   * loadingTex_BL(+0xC)/loadingTex_GR(+0x10)。每项仅在创建成功后写入，失败时
   * 该字段保留模板引用。 */
  if (strcmp(scene, "Nano30_Storm") == 0) {
    customIcon = storm_icon_sprite();
    if (customIcon) {
      *(P*)((char*)entry + 8) = customIcon;
      logf_("map_hidden_storm: custom original titled LobbyMap438 Sprite %p injected", customIcon);
    } else {
      logf_("map_hidden_storm: custom titled icon unavailable; template icon kept");
    }
    loadingBL = original_loading_page(ORIGINAL_LOADING_STORM_BL);
    loadingGR = original_loading_page(ORIGINAL_LOADING_STORM_GR);
    if (loadingBL && loadingGR) {
      *(P*)((char*)entry + 0x0C) = loadingBL;
      *(P*)((char*)entry + 0x10) = loadingGR;
      logf_("map_hidden_storm: custom loading pages injected loadingTex_BL=%p loadingTex_GR=%p", loadingBL, loadingGR);
    } else {
      logf_("map_hidden_storm: custom loading pages unavailable BL=%p GR=%p; template loading textures kept", loadingBL, loadingGR);
    }
  } else if (strcmp(scene, "Desert205") == 0) {
    customIcon = mexico205_icon_sprite();
    if (customIcon) {
      *(P*)((char*)entry + 8) = customIcon;
      logf_("map_mexico205: custom original titled LobbyMap12 Sprite %p injected", customIcon);
    } else {
      logf_("map_mexico205: custom titled icon unavailable; template icon kept");
    }
    loadingBL = original_loading_page(ORIGINAL_LOADING_MEXICO205_BL);
    loadingGR = original_loading_page(ORIGINAL_LOADING_MEXICO205_GR);
    if (loadingBL && loadingGR) {
      *(P*)((char*)entry + 0x0C) = loadingBL;
      *(P*)((char*)entry + 0x10) = loadingGR;
      logf_("map_mexico205: original CF loading pages injected loadingTex_BL=%p loadingTex_GR=%p", loadingBL, loadingGR);
    } else {
      logf_("map_mexico205: original loading pages unavailable BL=%p GR=%p; template loading textures kept", loadingBL, loadingGR);
    }
  } else if (strcmp(scene, "KnifeDownTD035") == 0) {
    customIcon = rf035_icon_sprite();
    if (customIcon) {
      *(P*)((char*)entry + 8) = customIcon;
      logf_("map_knife035: custom original mapIcon Sprite %p injected", customIcon);
    } else {
      logf_("map_knife035: custom mapIcon unavailable; template icon kept");
    }
    loadingBL = original_loading_page(ORIGINAL_LOADING_RF035_BL);
    loadingGR = original_loading_page(ORIGINAL_LOADING_RF035_GR);
    if (loadingBL && loadingGR) {
      *(P*)((char*)entry + 0x0C) = loadingBL;
      *(P*)((char*)entry + 0x10) = loadingGR;
      logf_("map_knife035: original CF loading pages injected loadingTex_BL=%p loadingTex_GR=%p", loadingBL, loadingGR);
    } else {
      logf_("map_knife035: original loading pages unavailable BL=%p GR=%p; template loading textures kept", loadingBL, loadingGR);
    }
  }
  p_wbarrier(ma, (char*)ma + 0x14, na);
  *(P*)((char*)ma + 0x14) = na;

  if (hna && p_gchandle_free) p_gchandle_free(hna);
  if (hl && p_gchandle_free) p_gchandle_free(hl);
  if (hs && p_gchandle_free) p_gchandle_free(hs);
  return n + 1;
}

static P active_map_asset(P inst) {
  P cur = *(P*)((char*)inst + 0x30);
  P matchDd, mapDatas;
  if (p_live(cur)) return cur;
  matchDd = *(P*)((char*)inst + 0x0C);
  mapDatas = *(P*)((char*)inst + 0x2C);
  if (p_live(matchDd) && p_live(mapDatas)) {
    int idx = *(int*)((char*)matchDd + 0xC4);   /* Dropdown.m_Value */
    int n = *(int*)((char*)mapDatas + 0xC);
    if (idx >= 0 && idx < n) return *(P*)((char*)mapDatas + 0x10 + idx*4);
  }
  return 0;
}

static int dropdown_option_count(P dd) {
  P optList, list;
  if (!p_live(dd)) return -1;
  optList = *(P*)((char*)dd + 0xC8);            /* Dropdown.m_Options */
  if (!optList) return -1;
  list = *(P*)((char*)optList + 0x8);           /* OptionDataList.m_Options */
  if (!list) return -1;
  return *(int*)((char*)list + 0xC);
}

static void refresh_map_dropdown(P inst, P ma) {
  P dd, active;
  update_map_dropdown_fn fn;
  if (!p_live(inst) || !p_live(ma)) return;
  active = active_map_asset(inst);
  if (active != ma) {
    logf_("refresh map dropdown skipped: active MapAsset=%p injected=%p", active, ma);
    return;
  }
  dd = *(P*)((char*)inst + 0x10);              /* UI_GameRoom.mapDropdown */
  if (!p_live(dd)) {
    logf_("refresh map dropdown skipped: mapDropdown=%p not live", dd);
    return;
  }
  fn = (update_map_dropdown_fn)((char*)GA + RV_UPDATE_MAP_DROPDOWN);
  fn(ma, dd, 0);
  logf_("refreshed map dropdown: MapAsset=%p dropdown=%p option_count=%d value=%d",
        ma, dd, dropdown_option_count(dd), *(int*)((char*)dd + 0xC4));
}

/* ---- 2026-12-20：删除沙漠灰205 的插件自动补人机 -----------------------------
 * 旧实现（2026-12-19）在大厅预先调一次 GenerateBotClient，按 auto_bots205=8 加 8 个
 * ClientData，并误把大厅阶段 probe: bots=0 当成进图后不会有人机。实机日志证明游戏自身
 * 的开局流程仍按房间页面设置生成：玩家在页面设总数 16（含玩家）时原生生成 15 只，
 * 插件预加的 8 只叠上去变成 23 只；更早会话插件同样预加 8 只时进图实际为 16 只，
 * 说明原生部分一直另有生成。沙漠灰205 的人数
 * 语义与运输船相同，全部交给原生 UI_GameRoom / GameManager 处理，插件不再写下拉值、
 * 不再调 GenerateBotClient。旧配置键 auto_bots205 只提示已忽略，0 或删除均可。 */

/* runs on the game's main thread (posted from the inject worker) */
void plugin_tick(void) {
  P inst = 0;
  if (InterlockedCompareExchange(&g_appQuit, 0, 0)) return;
  if (!g_field) return;
  if (!g_hiddenMap && !g_mapMexico205 && !g_mapKnife035) return;   /* 三个地图开关都关 = 不注入 */
  p_field_static_get_value(g_field, &inst);
  if (!p_live(inst)) return;
  {
    P mapDatas = *(P*)((char*)inst + 0x2C);
    if (mapDatas) {
      int n = *(int*)((char*)mapDatas + 0xC);
      for (int i = 0; i < n; i++) {
        P ma = *(P*)((char*)mapDatas + 0x10 + i*4);
        if (!p_live(ma)) continue;
        int gm = *(int*)((char*)ma + 0xC);
        if (g_hiddenMap && gGameMode >= 0 && gm == gGameMode) {
          int r = inject_one(ma, gScene, gLabel);
          if (r) {
            logf_("injected hidden map into MapAsset %p (mode=%d) -> %d entries", ma, gm, r);
            refresh_map_dropdown(inst, ma);
          }
        }
        if (g_mapMexico205 && gGameMode205 >= 0 && gm == gGameMode205) {
          int r = inject_one(ma, gScene205, gLabel205);
          if (r) {
            logf_("injected map_mexico205 into MapAsset %p (mode=%d) -> %d entries", ma, gm, r);
            refresh_map_dropdown(inst, ma);
          }
        }
        if (g_mapKnife035 && gGameMode035 >= 0 && gm == gGameMode035) {
          int r = inject_one(ma, gScene035, gLabel035);
          if (r) {
            logf_("injected map_knife035 into MapAsset %p (mode=%d) -> %d entries", ma, gm, r);
            refresh_map_dropdown(inst, ma);
          }
        }
      }
    }
  }
}

static DWORD WINAPI worker(LPVOID x) {
  for (int i = 0; i < 600; i++) {
    GA = GetModuleHandleA("GameAssembly.dll");
    if (GA) break;
    Sleep(200);
  }
  if (!GA) { logf_("GameAssembly not found"); return 0; }
  logf_("GameAssembly=%p", GA);
  ucf_il2cpp_load(GA);   /* 四份绑定表合并：一次解析完（2026-12-02） */
  for (int i = 0; i < 300; i++) { if (p_domain_get && p_domain_get()) break; Sleep(200); }
  if (!p_domain_get || !p_domain_get()) { logf_("domain not ready"); return 0; }
  p_thread_attach(p_domain_get());
  P img = 0;
  for (int k = 0; k < 300; k++) { img = find_image("Assembly-CSharp.dll"); if (img) break; Sleep(200); }
  if (!img) { logf_("Assembly-CSharp not found"); return 0; }
  P uiCls = 0;
  for (int k = 0; k < 300 && !uiCls; k++) { uiCls = p_class_from_name(img, "", "UI_GameRoom"); if (!uiCls) Sleep(200); }
  if (!uiCls) { logf_("UI_GameRoom not found"); return 0; }
  P base = p_class_get_parent(uiCls);
  logf_("UI_GameRoom=%p base=%p", uiCls, base);
  const char* names[] = {"<instance>k__BackingField", "instance", "_instance", "m_Instance"};
  for (int i = 0; i < 4 && !g_field; i++) g_field = p_class_get_field_from_name(base, names[i]);
  if (!g_field) { logf_("singleton instance field not found"); return 0; }
  if (p_runtime_class_init) p_runtime_class_init(base);
  logf_("inject: waiting for lobby (main-thread ticks)");

  for (;;) {
    HWND h;
    if (InterlockedCompareExchange(&g_appQuit, 0, 0)) { logf_("quit: inject worker stop"); break; }
    h = navfix_hwnd();
    if (h) PostMessageA(h, WM_APP + 0x54, 0, 0);
    Sleep(1000);
  }
  return 0;
}

BOOL APIENTRY DllMain(HMODULE h, DWORD reason, LPVOID reserved) {
  if (reason == DLL_PROCESS_ATTACH) {
    /* ---- 通行证 ----
     * 只有从「UCF 控制台」启动游戏时，父进程才会把这枚环境变量递进来。
     * 直接双击 UnityCrossFire.exe：这里立刻返回 —— 不起线程、不读配置、
     * 不写日志、不装窗口钩子。游戏行为和原版一致。
     * （加载器 winhttp.dll 仍然会被加载，它只做纯转发，不会碰 ucf_mod.dll 以外的东西） */
    {
      char gate[8];
      DWORD n = GetEnvironmentVariableA("UCF_MOD", gate, sizeof(gate));
      if (n == 0 || gate[0] != '1') return TRUE;   /* 原版模式：到此为止 */
    }
    char path[MAX_PATH]; GetModuleFileNameA(h, path, MAX_PATH);
    char* p = strrchr(path, '\\'); if (p) *p = 0;
    /* 2026-11-25：开发直读时 DLL 在工程 run\build，但配置/数据根仍应指向
     * 部署端 <游戏目录>\ucf_mod；控制台启动时注入 UCF_MOD_DIR。没注入才用 DLL 目录。 */
    {
      char over[MAX_PATH];
      DWORD n = GetEnvironmentVariableA("UCF_MOD_DIR", over, sizeof over);
      strcpy(gDir, (n > 0 && over[0]) ? over : path);
    }
    ucf_perf_init(gDir);
    ucf_perf_session("boot");
    /* 2026-11-23：日志主位置在工程端（控制台注入 UCF_LOG_DIR）；没注入就落
     * <modDir>\log\；再不行退回 <modDir> —— 三步都不许静默丢日志。 */
    ucf_log_file(gLog, sizeof gLog, gDir, "ucf_mod.log");
    ucf_log_rotate(gLog);
    {
      /* 排查先看这一行：日志在哪、走的哪一级、这次是哪个部署 */
      char _ld[MAX_PATH];
      char _ldu[MAX_PATH * 4], _gdu[MAX_PATH * 4];
      int _kind = ucf_log_dir(_ld, sizeof _ld, gDir);
      ucf_path_to_utf8(_ld, _ldu, sizeof _ldu);
      ucf_path_to_utf8(gDir, _gdu, sizeof _gdu);
      logf_("log: dir=%s env=%d fallback=%d mod=%s", _ldu,
            _kind == 2 ? 1 : 0, _kind == 0 ? 1 : 0, _gdu);
    }
    DisableThreadLibraryCalls(h);

    /* 配置必须最先读：三个子系统启动时都要看开关 */
    cfg_init(gDir);
    cfg_dump();
    cfg_str("scene", "Nano30_Storm", gScene, sizeof(gScene));
    cfg_str("label", "隐藏地图 飓风危城", gLabel, sizeof(gLabel));
    gGameMode = cfg_int("game_mode", 6);
    g_hiddenMap = cfg_bool("hidden_map", 1);
    g_mapMexico205 = cfg_bool("map_mexico205", 1);
    cfg_str("map_mexico205_scene", "Desert205", gScene205, sizeof(gScene205));
    cfg_str("map_mexico205_label", "沙漠灰205", gLabel205, sizeof(gLabel205));
    gGameMode205 = cfg_int("map_mexico205_game_mode", 0);
  g_mapKnife035 = cfg_bool("map_knife035", 1);
  cfg_str("map_knife035_scene", "KnifeDownTD035", gScene035, sizeof(gScene035));
  cfg_str("map_knife035_label", "死亡隧道035", gLabel035, sizeof(gLabel035));
  gGameMode035 = cfg_int("map_knife035_game_mode", 2);
    logf_("config: scene=%s label=%s game_mode=%d hidden_map=%d",
          gScene, gLabel, gGameMode, g_hiddenMap);
    logf_("config: map_mexico205=%d scene=%s label=%s game_mode=%d",
          g_mapMexico205, gScene205, gLabel205, gGameMode205);
    logf_("config: map_knife035=%d scene=%s label=%s game_mode=%d",
          g_mapKnife035, gScene035, gLabel035, gGameMode035);
    {
      int legacyAuto = cfg_int("auto_bots205", 0);
      if (legacyAuto != 0)
        logf_("config: auto_bots205=%d ignored (native room total count is authoritative; use 0/remove)", legacyAuto);
    }

    if (!cfg_bool("enabled", 1)) {
      logf_("master switch OFF (enabled=false) - loaded but idle, nothing will run");
      return TRUE;
    }

    CreateThread(0, 0, worker, 0, 0, 0);
    { void navfix_start(const char*); navfix_start(gDir); }
    { void editor_start(const char*); editor_start(gDir); }
  } else if (reason == DLL_PROCESS_DETACH) {
    InterlockedExchange(&g_appQuit, 1);
  }
  return TRUE;
}
