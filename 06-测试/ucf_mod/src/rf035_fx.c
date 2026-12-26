/* rf035_fx.c - RF035 死亡隧道专属增强（不改任何游戏规则）
 *
 * 1) 进图时按源 DAT 的 68 盏点光源位置/颜色/亮度创建 68 个运行时 Unity Point Light。
 *    运行期 AddComponent<Light>() 默认就是 Point、Range=10m、Shadows=None；
 *    源半径 1/3/4.5/6/12/18/50/80m 用强度按 reach=clamp(radius/10,0.24,2.2) 近似。R5: 下限0.35→0.24，
 *    实测R4半径3m的短灯默认10m扩散成过曝红斑，压回局部亮度（未改源位置/颜色）。
 *    颜色取源 LightColor，强度=源BrightScale*reach*1.6。全部主线程在 nav_tick 调用。
 * 2) 为 MapAsset 注入提供原版标题图 rf192.rez: UI/MapIcon/LobbyMap61.BIN（203x75「死亡隧道」）
 *    的 Sprite；原始 BGRA 解码为 RGBA 后按 Unity 底向上行序嵌在 rf035_icon_rgba.h，大厅即创建。
 * 失败时只写 ucf_mod.log 并保持原版行为，不崩溃、不改别的地图。
 */
#include "ucf.h"
#include "rf035_lights_data.h"
#include "rf035_icon_rgba.h"

typedef void (*rf_lightcol_t)(P, COL, void*);
typedef void (*rf_lightfloat_t)(P, float, void*);
typedef P    (*rf_matgettex_t)(P, P, void*);
typedef struct { float x, y, width, height; } RfRect;
typedef P    (*rf_spritecreate_t)(P, RfRect, V2, float, void*);
typedef P    (*rf_texctor_t)(P, int, int, int, int, void*);
typedef void (*rf_setpixels_t)(P, P, void*);
typedef void (*rf_apply_t)(P, void*);

#define RF_LIGHT_COUNT 68
#define RF_LIGHT_GAIN  1.6f

static P g_rfLightGos[RF_LIGHT_COUNT];
static unsigned g_rfLightHandles[RF_LIGHT_COUNT];
static int g_rfState;          /* 0=待检查 1=本图灯光已建 2=非本图/不处理 */
static int g_rfThisMap;        /* 1=当前场景确实是 RF035（灯光失败不影响加速带启用） */
static P g_rfLampMat;
static P g_rfIconSprite;
static unsigned g_rfIconHandle;
static unsigned g_rfIconTexHandle;
static P g_rfWaterRend, g_rfWaterSrcMat, g_rfWaterClone;
static unsigned g_rfWaterHandle;
static unsigned long g_rfTicks;
static int g_rfLoggedNoMat;
static P g_rfLightCls, g_rfLightType;
static P g_rfTexCls, g_rfColorCls;

static void rf_tune_water(void);

static void rf_release_lights(void) {
  int i;
  for (i = 0; i < RF_LIGHT_COUNT; i++) {
    if (g_rfLightHandles[i] && x_gchandle_free) x_gchandle_free((P)g_rfLightHandles[i]);
    g_rfLightHandles[i] = 0;
    g_rfLightGos[i] = 0;
  }
}

/* 返回1=当前场景含 RF035 材质；0=不是。顺带记下 lamp 材质供图标取贴图。 */
static int rf_scan_scene(void) {
  P arr;
  int n, i, found = 0;
  g_rfLampMat = 0; g_rfWaterRend = 0; g_rfWaterSrcMat = 0;
  /* 用具体 MeshRenderer 类型枚举；R0/R1 实测基类 Renderer 列表没有命中识别（R1问题记录 F2）。 */
  if (!g_mrType) return 0;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_mrType, 1, 0);
  if (!arr) return 0;
  n = *(int*)((char*)arr + 0xC);
  elog("rf035_fx: scan MeshRenderer objects n=%d mrType=%p", n, g_mrType);
  if (n <= 0 || n > 8000) return 0;
  for (i = 0; i < n; i++) {
    P r = *(P*)((char*)arr + 0x10 + i * 4);
    P m;
    P s;
    char nm[160];
    if (!r || !uobj_live(r)) continue;
    m = ((get_shmat_t)RVA(R_REND_GETSM))(r, 0);
    if (!m || !uobj_live(m)) continue;
    s = ((get_name_t)RVA(R_OBJ_NAME))(m, 0);
    if (!s) continue;
    str_ascii(s, nm, sizeof(nm));
    /* R2诊断实证：运行时材质名带资产前缀与 (Instance) 后缀，如 "MAT_knife_downtd_02 (Instance)"、
     * "GrimReaperWater001 (Instance)"；R1/R2首轮查的是无前缀无后缀名，所以永远未命中。 */
    if (strstr(nm, "knife_downtd_") != 0) {
      found = 1;
      elog("rf035_fx: MATCH RF035 renderer[%d] material='%s'", i, nm);
    }
    if (strstr(nm, "MAT_lamp") != 0) g_rfLampMat = m;
    if (strstr(nm, "GrimReaperWater001") != 0) {
      g_rfWaterRend = r; g_rfWaterSrcMat = m;
      elog("rf035_fx: MATCH RF035 water renderer[%d] material='%s'", i, nm);
    }
  }
  elog("rf035_fx: scan done n=%d found_RF035=%d waterFound=%d lampFound=%d", n, found, g_rfWaterRend ? 1 : 0, g_rfLampMat ? 1 : 0);
  return found;
}

static int rf_spawn_lights(void) {
  int i;
  unsigned long long lt0 = ucf_perf_us(), la, lb;
  if (ucf_perf_enabled()) ucf_perf_log("rf.lights.begin count=%d", RF_LIGHT_COUNT);
  if (!g_rfLightCls) g_rfLightCls = find_cls("UnityEngine", "Light");
  if (g_rfLightCls && !g_rfLightType && x_class_get_type && x_type_get_object)
    g_rfLightType = x_type_get_object(x_class_get_type(g_rfLightCls));
  if (!g_rfLightCls || !g_rfLightType) {
    elog("rf035_fx: UnityEngine.Light class/type missing (%p/%p)", g_rfLightCls, g_rfLightType);
    return 0;
  }
  if (!g_goCls || !x_gchandle_new || !x_object_new) {
    elog("rf035_fx: GameObject helpers unavailable");
    return 0;
  }
  for (i = 0; i < RF_LIGHT_COUNT; i++) {
    const RfLight* d = &g_rf035_lights[i];
    char name[48];
    P go, comp, tr;
    V3 p;
    COL c;
    float reach = d->radius * 0.01f / 10.0f;
    float intensity, kindGain = 1.0f; const char* kind = "neutral";
    /* R11: 用户给出原版底部/管道/上层参照。源68灯位置/颜色不变，只按原始颜色角色分配强度：
     * 底部与管道以源红灯为主；源池底青蓝灯过强，曾把整个底部染绿，压低为水下冷色点缀；
     * 上层暖白补光略提，灰白补光保持。 */
    /* R12: role gains keep red sconce lights on real fixtures; broad red fills stay soft, not fake lamps. */
    if (d->r > 0.72f && d->g < 0.48f) {
      if (d->radius >= 4000.0f && d->y < 60.0f) { kindGain = 1.10f; kind = "red_fill"; }
      else if (d->radius >= 1000.0f && d->y < 30.0f) { kindGain = 0.45f; kind = "red_ambient"; }
      else if (d->radius <= 500.0f) { kindGain = 1.60f; kind = "red_fixture"; }
      else { kindGain = 1.00f; kind = "red_rim"; }
    }
    else if (d->b > 0.72f && d->g > 0.35f && d->r < 0.50f) { kindGain = 0.15f; kind = "cyan_dim"; }
    else if (d->r > 0.80f && d->g > 0.60f) { kindGain = 1.15f; kind = "warm_fill"; }
    _snprintf(name, sizeof(name), "RF035_PointLight_%02d", i + 1);
    name[sizeof(name) - 1] = 0;
    go = new_go(name);
    if (!go) { elog("rf035_fx: new_go failed at light %d", i + 1); rf_release_lights(); return 0; }
    comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_rfLightType, 0);
    if (!comp) { elog("rf035_fx: AddComponent(Light) failed at %d", i + 1); rf_release_lights(); return 0; }
    tr = get_tr(go);
    if (!tr) { elog("rf035_fx: get transform failed at %d", i + 1); rf_release_lights(); return 0; }
    p.x = d->x; p.y = d->y; p.z = d->z;
    ((set_pos_t)RVA(R_SET_POS))(tr, p, 0);
    c.r = d->r; c.g = d->g; c.b = d->b; c.a = 1.0f;
    ((rf_lightcol_t)RVA(0x336ED0))(comp, c, 0);          /* Light.set_color(Color) */
    if (reach < 0.24f) reach = 0.24f;
    if (reach > 2.20f) reach = 2.20f;
    intensity = d->brightness * reach * RF_LIGHT_GAIN * kindGain;
    ((rf_lightfloat_t)RVA(0x336F00))(comp, intensity, 0); /* Light.set_intensity(float) */
    g_rfLightGos[i] = go;
    g_rfLightHandles[i] = x_gchandle_new(go, 0);
    if (ucf_perf_enabled() && ((i + 1) % 8) == 0) {
      lb = ucf_perf_us();
      ucf_perf_log("rf.lights.progress made=%d ms=%.3f", i + 1, (double)(lb - lt0) / 1000.0);
    }
    if (i == 0 || i == 9 || i == 8 || i == 26 || i == 42 || i == 66)
      elog("rf035_fx: light[%d] kind=%s color=(%.2f,%.2f,%.2f) rawBright=%.1f kindGain=%.2f finalIntensity=%.3f", i, kind, d->r, d->g, d->b, d->brightness, kindGain, intensity);
  }
  elog("rf035_fx: spawned 68 runtime point lights (source positions/colors; Unity default range 10m; base gain %.1f; R12 role gains red_fixture 1.6 / red_ambient 0.45 / red_fill 1.1 / red_rim 1.0 / cyan_dim 0.15 / warm_fill 1.15 / neutral 1.0; no shadows)", RF_LIGHT_GAIN);
  lb = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("rf.lights.built ms=%.3f", (double)(lb - lt0) / 1000.0);
  la = ucf_perf_us();
  rf_tune_water();
  lb = ucf_perf_us();
  if (ucf_perf_enabled()) ucf_perf_log("rf.water_tune ms=%.3f", (double)(lb - la) / 1000.0);
  return 1;
}

extern void rf035_audio_enter(void);
extern void rf035_audio_leave(void);

/* nav_tick 主线程每次 heartbeat 调；新场景通知时先 rf035_on_scene 清状态。 */
void rf035_on_scene(void* astar) {
  (void)astar;
  rf035_belt_scene_reset();                                      /* 切图：释放本图加速带对象句柄 */
  g_rfThisMap = 0;
  rf035_audio_leave();                                           /* R10: restore native footstep/jump entries before leaving */
  rf_release_lights();
  g_rfState = 0;
  g_rfTicks = 0;
  g_rfLampMat = 0;
  g_rfLoggedNoMat = 0;
  if (g_rfWaterHandle && x_gchandle_free) x_gchandle_free((P)g_rfWaterHandle);
  g_rfWaterHandle = 0; g_rfWaterClone = 0; g_rfWaterRend = 0; g_rfWaterSrcMat = 0;
}

/* RF035 水面打磨：复制原生 Custom/Water 材质再调参，绝不改共享的原版资源。
 * 方向是更宽缓的涌动 + 稍明显的流动法线，保留原版反射/折射/焦散；失败时沿用原材质。 */
typedef void (*rf_matsetfloat_t)(P, P, float, void*);
static void rf_tune_water(void) {
  P clone;
  if (!g_rfWaterRend || !g_rfWaterSrcMat || !g_matCls) return;
  clone = x_object_new(g_matCls);
  if (!clone) { elog("rf035_fx: water material clone alloc failed"); return; }
  ((ctor_mat_t)RVA(R_MAT_CTOR_MT))(clone, g_rfWaterSrcMat, 0);
#define RF_WATER_FLOAT(key, val) ((rf_matsetfloat_t)RVA(0x4E19E0))(clone, x_string_new(key), (val), 0)
  RF_WATER_FLOAT("_WavesHeight", 0.125f);
  RF_WATER_FLOAT("_WavesScale", 8.0f);
  RF_WATER_FLOAT("_WavesSpeed", 2.4f);
  RF_WATER_FLOAT("_NormalScale", 1.15f);
  RF_WATER_FLOAT("_NormalSpeed", 0.14f);
  RF_WATER_FLOAT("_RefractionPower", 0.85f);
#undef RF_WATER_FLOAT
  ((set_shmat_t)RVA(R_REND_SETSM))(g_rfWaterRend, clone, 0);
  g_rfWaterClone = clone;
  g_rfWaterHandle = x_gchandle_new ? x_gchandle_new(clone, 0) : 0;
  elog("rf035_fx: water tuned on dedicated clone (waves 0.125/8.0/2.4, normals 1.15/0.14, refraction 0.85; source material untouched)");
}

void rf035_tick(void) {
  unsigned long long rt0 = ucf_perf_us(), ra, rb;
  g_rfTicks++;
  if (g_rfState == 1) {
    if (g_rfLightGos[0] && uobj_live(g_rfLightGos[0])) {       /* 仍在同一张图 */
      if (g_rfThisMap) rf035_belt_tick(1);
      return;
    }
    rf035_audio_leave();
    rf_release_lights();
    g_rfState = 0;                                              /* 场景被销毁，重新检查 */
  }
  if (g_rfState != 0) { if (g_rfThisMap) rf035_belt_tick(1); return; }
  if (g_rfTicks > 1 && (g_rfTicks % 16) != 0) return;            /* 非本图时最多约每秒扫一次 */
  if (ucf_perf_enabled()) ucf_perf_log("rf.scan.begin rf_ticks=%lu", g_rfTicks);
  { int hit;
    hit = rf_scan_scene();
    rb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.scan ms=%.3f hit=%d", (double)(rb - rt0) / 1000.0, hit);
    if (hit) {
    g_rfThisMap = 1;
    ra = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.belt.begin");
    rf035_belt_tick(1);                                          /* R28：先铺原生加速带，灯光失败也保留 */
    rb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.belt.end ms=%.3f", (double)(rb - ra) / 1000.0);
    ra = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.audio.begin");
    rf035_audio_enter();                                         /* R10: only inside RF035 route step/jump to original Water/Metal/Stone keys */
    rb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.audio.end ms=%.3f", (double)(rb - ra) / 1000.0);
    ra = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.spawn.begin");
    if (rf_spawn_lights()) g_rfState = 1;
    else g_rfState = 2;                                          /* 失败只记一次，不反复尝试 */
    rb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.spawn.end ms=%.3f state=%d", (double)(rb - ra) / 1000.0, g_rfState);
  } else {
    g_rfThisMap = 0;
    elog("rf035_fx: scene is not RF035 (no knife_downtd_* material found)");
    g_rfState = 2;                                               /* 当前不是 RF035；下次换图通知重置 */
    rb = ucf_perf_us();
    if (ucf_perf_enabled()) ucf_perf_log("rf.tick.nonrf total_ms=%.3f", (double)(rb - rt0) / 1000.0);
  }
  }
}

/* plugin_tick 主线程调用：返回可直接写入 MapAsset.Map.mapIcon(+0x8) 的 Sprite*。
 * 首次成功创建后保持 gchandle，跨场景复用；失败返回0，让 inject_one 保留模板图标。 */
P rf035_icon_sprite(void) {
  P tex, colors, sp;
  unsigned hc = 0;
  int i, count = RF035_ICON_W * RF035_ICON_H;
  float* f;
  RfRect rc;
  V2 pivot;
  if (g_rfIconSprite && uobj_live(g_rfIconSprite)) return g_rfIconSprite;
  g_rfIconSprite = 0;
  if (!x_object_new || !x_array_new || !x_gchandle_new) { elog("rf035_fx: icall table lacks object/array alloc for icon"); return 0; }
  if (!g_rfTexCls) g_rfTexCls = find_cls("UnityEngine", "Texture2D");
  if (!g_rfColorCls) g_rfColorCls = find_cls("UnityEngine", "Color");
  if (!g_rfTexCls || !g_rfColorCls) { elog("rf035_fx: Texture2D/Color class missing (%p/%p)", g_rfTexCls, g_rfColorCls); return 0; }
  tex = x_object_new(g_rfTexCls);
  if (!tex) { elog("rf035_fx: Texture2D alloc failed"); return 0; }
  ((rf_texctor_t)RVA(0x3F0D90))(tex, RF035_ICON_W, RF035_ICON_H, 4 /*RGBA32*/, 0 /*no mip*/, 0);
  if (!uobj_live(tex)) { elog("rf035_fx: Texture2D ctor failed (%p)", tex); return 0; }
  g_rfIconTexHandle = x_gchandle_new(tex, 0);
  colors = x_array_new(g_rfColorCls, (unsigned)count);
  if (!colors) { elog("rf035_fx: Color[] alloc failed (%d pixels)", count); return 0; }
  hc = x_gchandle_new(colors, 0);
  /* UnityEngine.Color[] managed array data begins at +0x10; each element is RGBA float32 x4. */
  f = (float*)((char*)colors + 0x10);
  for (i = 0; i < count; i++) {
    const unsigned char* s = &g_rf035_icon_rgba[i * 4];
    f[i * 4 + 0] = (float)s[0] / 255.0f;
    f[i * 4 + 1] = (float)s[1] / 255.0f;
    f[i * 4 + 2] = (float)s[2] / 255.0f;
    f[i * 4 + 3] = (float)s[3] / 255.0f;
  }
  ((rf_setpixels_t)RVA(0x3F0AA0))(tex, colors, 0);   /* Texture2D.SetPixels(Color[]) */
  ((rf_apply_t)RVA(0x3F02C0))(tex, 0);               /* Texture2D.Apply() */
  if (hc && x_gchandle_free) x_gchandle_free((P)hc);
  rc.x = 0.0f; rc.y = 0.0f; rc.width = (float)RF035_ICON_W; rc.height = (float)RF035_ICON_H;
  pivot.x = 0.5f; pivot.y = 0.5f;
  sp = ((rf_spritecreate_t)RVA(0x3EC540))(tex, rc, pivot, 100.0f, 0);
  if (!sp || !uobj_live(sp)) { elog("rf035_fx: Sprite.Create failed (%p)", sp); return 0; }
  g_rfIconSprite = sp;
  if (g_rfIconHandle && x_gchandle_free) x_gchandle_free((P)g_rfIconHandle);
  g_rfIconHandle = x_gchandle_new(sp, 0);
  elog("rf035_fx: original titled map icon LobbyMap61 Sprite created from embedded %dx%d RGBA pixels tex=%p sprite=%p", RF035_ICON_W, RF035_ICON_H, tex, sp);
  return sp;
}
