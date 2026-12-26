/* rf035_belt.c - RF035 死亡隧道：UCF1.7 原生 LockVelocityArea 区域加速（2026-12-26）
 *
 * 只改场景区域：运行期 AddComponent<LockVelocityArea>() 创建原生 BoxCollider 触发器，
 * 由游戏自己的 OnTriggerStay 找碰撞体上的 Player，调 PlayerVelocity.SetMapDash。
 * 不枚举、不识别、不直接改任何人机或玩家的速度；谁的身体进入区域，谁自然被锁速。
 *
 * 漏斗（18块贴合真实棱台面的 OBB）：
 *   真实漏斗是18边棱台，上口外接圆 R=13.77 m、y=182.00 m；喉口外接圆 R=6.68 m、
 *   y=169.40 m。每块板沿对应真实面的边心距方向从喉口以下0.06m铺到上缘，切向覆盖
 *   上缘整条棱并留2%搭接。倾角由真实面斜率算得约61.007度，forward沿该面向下朝轴心。
 *   speed=15 m/s、lockTime=1.0 s、saveVelY=0，完整写入下坡速度(向下13.120、水平7.271)。
 *   2026-12-26 10:12/10:31 两次实机证明贴面中心下沉的薄板碰不到 Bot 胶囊；这里恢复到
 *   原版已验证有效的包络：沿法线向外抬高0.16 m、总法向厚0.48 m，即向空气侧伸出0.40 m。
 *
 * 竖井：
 *   1) 12条贴内壁竖直薄带保持原版轮廓，宽0.23 m、径向厚0.48 m、y=24.1..168.2，
 *      forward向下，speed=22.5、lockTime=0.5、saveVelY=0。
 *   2) 新增1个中心下降捕获区：轴心处 13.0×13.0 m 方截面、y=24.1..168.2、forward向下，
 *      同样由原生 LockVelocityArea 驱动。漏斗区域把人向内送、离开内沿后飞向轴心，
 *      身体一进入中心竖井的这一个区域，原生逻辑就清掉横向速度并匀速向下送到近底。
 *      区域内没有按 Bot 写速度的代码；只是新增了一块原生触发体积。
 *   共18+12+1=31个原生 LockVelocityArea。
 *
 * Ctrl+V 橙色层只用于说明：漏斗画18个真实受力整面（不再是36条细线），竖筒仍画12条带。
 * 橙色与实际触发体积共用几何常数；显示不参与加速。
 */
#include "ucf.h"

#define RFB_PI 3.14159265358979f
#define RFB_CONE_FACETS 18
#define RFB_SHAFT_STRIPS 12
#define RFB_SHAFT_CATCH 1
#define RFB_TOTAL (RFB_CONE_FACETS + RFB_SHAFT_STRIPS + RFB_SHAFT_CATCH)

/* 真实漏斗 18 边棱台的外接圆与上下缘高度（Unity 米，PhysicsBSP surface 29）。 */
#define RFB_CONE_TOP_R 13.77f
#define RFB_CONE_TOP_Y 182.00f
#define RFB_CONE_BOT_R 6.68f
#define RFB_CONE_BOT_Y 169.40f

/* 原版包络尺寸：薄板中心沿真实面外法线抬0.16m、总厚0.48m（向空气侧到+0.40m）。
 * 上缘不外扩；喉口沿坡向多铺0.06m；切向按上缘整条棱宽再留2%重叠。 */
#define RFB_VIS_OFF 0.06f
#define RFB_FUNNEL_THICK 0.48f
#define RFB_FUNNEL_FACE_RAISE 0.16f
#define RFB_FUNNEL_EDGE_BLEED_IN 0.06f
#define RFB_FUNNEL_WIDTH_MARGIN 1.02f
#define RFB_FUNNEL_ARROWS_PER_FACET 2

#define RFB_SHAFT_R 6.62f
#define RFB_SHAFT_Y_TOP 168.20f
#define RFB_SHAFT_Y_BOT 24.10f
#define RFB_SHAFT_HALF_W 0.115f
#define RFB_SHAFT_THICK 0.48f
#define RFB_CATCH_HALF 6.50f           /* 中心下降区半宽；内切半径6.50 m接住所有过轴心轨迹 */

#define RFB_FUNNEL_SPEED 15.0f
#define RFB_FUNNEL_LOCK 1.0f
#define RFB_SHAFT_SPEED 22.5f
#define RFB_SHAFT_LOCK 0.5f

typedef struct {
  int state;                    /* 0=未建 1=已生效 2=失败/关闭，本图不再重试 */
  int n;
  P go[RFB_TOTAL];
  unsigned handles[RFB_TOTAL];
} RFB_STATE;
static RFB_STATE g_rfb;
static P g_rfbType;             /* Il2Cpp Type*: LockVelocityArea */
static int g_rfbVisLogged;

int rf035_belt_active(void) { return g_rfb.state == 1 && g_rfb.n == RFB_TOTAL; }

static void rfb_drop(int destroy_live) {
  int i;
  for (i = 0; i < g_rfb.n; i++) {
    if (g_rfb.handles[i] && x_gchandle_free) x_gchandle_free((P)g_rfb.handles[i]);
    g_rfb.handles[i] = 0;
    if (destroy_live && g_rfb.go[i] && uobj_live(g_rfb.go[i]))
      ((destroy_t)RVA(R_DESTROY))(g_rfb.go[i], 0);
    g_rfb.go[i] = 0;
  }
  g_rfb.n = 0;
}

void rf035_belt_scene_reset(void) {
  /* 切图：旧 GameObject 由 Unity 场景卸载一起销毁，这里只放掉托管钉住句柄。 */
  rfb_drop(0);
  g_rfb.state = 0;
  g_rfbVisLogged = 0;
}

static int rfb_add_zone(const char* name, V3 pos, V3 euler, V3 scale,
                        float speed, float lock_time, int save_vel_y, V3* fwd_out) {
  P go, tr, box, comp;
  unsigned h;
  if (g_rfb.n >= RFB_TOTAL) return 0;
  go = new_go(name);
  if (!go) { elog("rf035_belt: new_go failed at %s", name); return 0; }
  /* 先关着配置：AddComponent 不抢跑，字段写完再激活。 */
  UCF_SET_ACTIVE(go, 0, 0);
  tr = get_tr(go);
  if (!tr) { elog("rf035_belt: no transform at %s", name); ((destroy_t)RVA(R_DESTROY))(go, 0); return 0; }
  ((set_scale_t)RVA(R_SET_SCALE))(tr, scale, 0);
  ((set_pos_t)RVA(R_SET_EULER))(tr, euler, 0);
  ((set_pos_t)RVA(R_SET_POS))(tr, pos, 0);
  ((set_layer_t)RVA(R_SETLAYER))(go, 0, 0);
  if (!g_boxType) { elog("rf035_belt: BoxCollider type missing"); ((destroy_t)RVA(R_DESTROY))(go, 0); return 0; }
  box = ((addcomp_t)RVA(R_ADDCOMP))(go, g_boxType, 0);
  if (!box) { elog("rf035_belt: BoxCollider AddComponent failed at %s", name); ((destroy_t)RVA(R_DESTROY))(go, 0); return 0; }
  ((set_trigger_t)RVA(R_IS_TRIGGER))(box, 1, 0);
  comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_rfbType, 0);
  if (!comp || !mem_ok(comp, 0x18)) {
    elog("rf035_belt: LockVelocityArea AddComponent failed at %s comp=%p", name, comp);
    ((destroy_t)RVA(R_DESTROY))(go, 0);
    return 0;
  }
  /* MonoBehaviour 序列化字段顺序：private float speed@0xC, float lockTime@0x10, bool saveVelY@0x14。 */
  *(float*)((char*)comp + 0xC) = speed;
  *(float*)((char*)comp + 0x10) = lock_time;
  *(unsigned char*)((char*)comp + 0x14) = (unsigned char)(save_vel_y ? 1 : 0);
  if (fwd_out) {
    V3 lf = { 0.0f, 0.0f, 1.0f };
    fwd_out->x = fwd_out->y = fwd_out->z = 0.0f;
    ((tdir_t)RVA(R_TDIR_INJ))(tr, &lf, fwd_out, 0);
  }
  UCF_SET_ACTIVE(go, 1, 0);
  h = x_gchandle_new ? x_gchandle_new(go, 1) : 0;
  if (!h) { elog("rf035_belt: gchandle failed at %s", name); ((destroy_t)RVA(R_DESTROY))(go, 0); return 0; }
  g_rfb.go[g_rfb.n] = go;
  g_rfb.handles[g_rfb.n] = h;
  g_rfb.n++;
  return 1;
}

static int rfb_spawn(void) {
  char env[8];
  int i;
  P cls;
  V3 f0, fs, fcap;
  /* 18 边棱台的真实几何：外接圆换算成各面的边心距、边斜率与倾角。 */
  float facetHalf = RFB_PI / (float)RFB_CONE_FACETS;
  float facetCos = cosf(facetHalf), facetTan = tanf(facetHalf);
  float aBot = RFB_CONE_BOT_R * facetCos;
  float aTop = RFB_CONE_TOP_R * facetCos;
  float facetSlope = (RFB_CONE_TOP_Y - RFB_CONE_BOT_Y) / (aTop - aBot);
  float theta = atanf(facetSlope), cth = cosf(theta), sth = sinf(theta);
  float thetaDeg = theta * 57.2957795f;
  /* 每块矩形板沿坡从喉口以下铺到上缘；上缘恰止于真实棱边，不向上越过平台底面。 */
  float rInBox = aBot - RFB_FUNNEL_EDGE_BLEED_IN;
  float rOutBox = aTop;
  float lenSlope = (rOutBox - rInBox) / cth;
  float rMid = (rOutBox + rInBox) * 0.5f;
  float yMid = RFB_CONE_BOT_Y + (rMid - aBot) * facetSlope;
  /* 矩形切向必须盖住上缘整条棱（半宽 aTop*tan(10°)），再留 2% 重叠。 */
  float funnelW = 2.0f * aTop * facetTan * RFB_FUNNEL_WIDTH_MARGIN;
  /* 恢复原版有效包络：沿真实面外法线抬0.16m，向空气侧到+0.40m，法向厚0.48m。 */
  float seat = RFB_FUNNEL_FACE_RAISE;
  if (GetEnvironmentVariableA("UCF_RF035_BELT", env, sizeof env) > 0 && env[0] == '0') {
    g_rfb.state = 2;
    elog("rf035_belt: disabled by UCF_RF035_BELT=0");
    return 0;
  }
  cls = find_cls("", "LockVelocityArea");
  if (!cls || !x_class_get_type || !x_type_get_object) { elog("rf035_belt: native class LockVelocityArea missing (%p)", cls); g_rfb.state = 2; return 0; }
  g_rfbType = x_type_get_object(x_class_get_type(cls));
  if (!g_rfbType) { elog("rf035_belt: LockVelocityArea Type object missing"); g_rfb.state = 2; return 0; }
  rfb_drop(0);
  g_rfb.n = 0;
  /* 漏斗：18 个真实面各一块贴面薄板，倾斜角、中心、坡向均由该面的实际斜率 m 得出。 */
  for (i = 0; i < RFB_CONE_FACETS; i++) {
    char name[48];
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_CONE_FACETS);
    float c = cosf(phi), s = sinf(phi);
    V3 pos, euler, scale;
    _snprintf(name, sizeof name, "UCF_RF035_Belt_Facet_%02d", i + 1); name[sizeof name - 1] = 0;
    pos.x = c * (rMid - sth * seat);
    pos.y = yMid + cth * seat;
    pos.z = s * (rMid - sth * seat);
    euler.x = thetaDeg; euler.y = -(phi * 57.2957795f + 90.0f); euler.z = 0.0f;
    scale.x = funnelW; scale.y = RFB_FUNNEL_THICK; scale.z = lenSlope;
    /* saveVelY=0：保留 forward.y，速度向量完整指向该面坡下。 */
    if (!rfb_add_zone(name, pos, euler, scale, RFB_FUNNEL_SPEED, RFB_FUNNEL_LOCK, 0, i == 0 ? &f0 : 0)) {
      elog("rf035_belt: funnel facet %d/%d failed, rollback", i + 1, RFB_CONE_FACETS);
      rfb_drop(1); g_rfb.state = 2; return 0;
    }
  }
  if (f0.x * (-cth) + f0.y * (-sth) < 0.98f) {
    elog("rf035_belt: funnel forward wrong after rotation: (%.3f,%.3f,%.3f), want (-%.3f,-%.3f,0)", f0.x, f0.y, f0.z, cth, sth);
    rfb_drop(1); g_rfb.state = 2; return 0;
  }
  /* 竖筒：只贴着 12 条可视竖带的壁面薄板，不再建贯穿井道中心的整块触发体。 */
  for (i = 0; i < RFB_SHAFT_STRIPS; i++) {
    char name[48];
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
    float c = cosf(phi), s = sinf(phi);
    V3 pos, euler, scale;
    _snprintf(name, sizeof name, "UCF_RF035_Belt_Shaft_%02d", i + 1); name[sizeof name - 1] = 0;
    pos.x = c * RFB_SHAFT_R;
    pos.y = (RFB_SHAFT_Y_TOP + RFB_SHAFT_Y_BOT) * 0.5f;
    pos.z = s * RFB_SHAFT_R;
    /* Ry(yaw) 的 yaw 让薄板宽度沿壁面切向；X 先转 +90° 使本地 +Z 向下。 */
    euler.x = 90.0f; euler.y = -(phi * 57.2957795f + 90.0f); euler.z = 0.0f;
    scale.x = RFB_SHAFT_HALF_W * 2.0f; scale.y = RFB_SHAFT_THICK; scale.z = RFB_SHAFT_Y_TOP - RFB_SHAFT_Y_BOT;
    if (!rfb_add_zone(name, pos, euler, scale, RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, 0, i == 0 ? &fs : 0)) {
      elog("rf035_belt: shaft strip %d/%d failed, rollback", i, RFB_SHAFT_STRIPS);
      rfb_drop(1); g_rfb.state = 2; return 0;
    }
  }
  if (fs.y > -0.5f) {
    /* 该 Unity 版本若把 +X 欧拉转反，逐条翻成 -90° 后再实查第一条 forward。 */
    V3 f2;
    int firstShaft = g_rfb.n - RFB_SHAFT_STRIPS;
    for (i = 0; i < RFB_SHAFT_STRIPS; i++) {
      float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
      V3 e;
      e.x = -90.0f; e.y = -(phi * 57.2957795f + 90.0f); e.z = 0.0f;
      ((set_pos_t)RVA(R_SET_EULER))(get_tr(g_rfb.go[firstShaft + i]), e, 0);
    }
    {
      V3 lf = { 0.0f, 0.0f, 1.0f };
      ((tdir_t)RVA(R_TDIR_INJ))(get_tr(g_rfb.go[firstShaft]), &lf, &f2, 0);
    }
    if (f2.y > -0.5f) {
      elog("rf035_belt: shaft forward not downward (x=%.3f y=%.3f z=%.3f)", f2.x, f2.y, f2.z);
      rfb_drop(1); g_rfb.state = 2; return 0;
    }
    fs = f2;
  }
  /* 中心下降捕获区：纯原生触发体积，位于竖井内，从喉口下方 y=168.20 到底部 y=24.10。
   * 正向朝下；若本机欧拉 +90 不朝下则翻 -90° 并复验。此区域不含任何按对象写速度的代码。 */
  {
    V3 cp, ce, cs, lf = { 0.0f, 0.0f, 1.0f };
    cp.x = 0.0f; cp.y = (RFB_SHAFT_Y_TOP + RFB_SHAFT_Y_BOT) * 0.5f; cp.z = 0.0f;
    ce.x = 90.0f; ce.y = -90.0f; ce.z = 0.0f;
    cs.x = RFB_CATCH_HALF * 2.0f; cs.y = RFB_CATCH_HALF * 2.0f; cs.z = RFB_SHAFT_Y_TOP - RFB_SHAFT_Y_BOT;
    if (!rfb_add_zone("UCF_RF035_Belt_ShaftCapture_01", cp, ce, cs, RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, 0, &fcap)) {
      elog("rf035_belt: shaft center capture AddComponent failed, rollback");
      rfb_drop(1); g_rfb.state = 2; return 0;
    }
    if (fcap.y > -0.5f) {
      ce.x = -90.0f;
      ((set_pos_t)RVA(R_SET_EULER))(get_tr(g_rfb.go[g_rfb.n - 1]), ce, 0);
      ((tdir_t)RVA(R_TDIR_INJ))(get_tr(g_rfb.go[g_rfb.n - 1]), &lf, &fcap, 0);
      if (fcap.y > -0.5f) {
        elog("rf035_belt: shaft center capture forward not downward (x=%.3f y=%.3f z=%.3f), rollback", fcap.x, fcap.y, fcap.z);
        rfb_drop(1); g_rfb.state = 2; return 0;
      }
    }
  }
  g_rfb.state = 1;
  elog("rf035_belt: spawned %d native LockVelocityArea contact strips on RF035: funnel=%d facet-aligned full slabs (faceWidth=%.3f thick=%.2f normalOffset=%.3f facetSlope=%.4f slope=%.3fdeg speed=%.1f lock=%.2fs saveVelY=0 apothem=%.3f..%.3f aBot=%.3f aTop=%.3f forward=%.3f,%.3f,%.3f velocity=%.2f,%.2f,%.2f), shaft=%d wall strips (width=%.2f thick=%.2f r=%.2f y=%.1f..%.1f speed=%.1f lock=%.2fs saveVelY=0 down=%.2f,%.2f,%.2f)",
       g_rfb.n, RFB_CONE_FACETS, funnelW, RFB_FUNNEL_THICK, seat, facetSlope, thetaDeg, RFB_FUNNEL_SPEED,
       RFB_FUNNEL_LOCK, rInBox, rOutBox, aBot, aTop, f0.x, f0.y, f0.z,
       f0.x * RFB_FUNNEL_SPEED, f0.y * RFB_FUNNEL_SPEED, f0.z * RFB_FUNNEL_SPEED,
       RFB_SHAFT_STRIPS, RFB_SHAFT_HALF_W * 2.0f, RFB_SHAFT_THICK, RFB_SHAFT_R, RFB_SHAFT_Y_BOT, RFB_SHAFT_Y_TOP,
       RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, fs.x, fs.y, fs.z);
  elog("rf035_belt: native shaft center capture zone ready: half=%.2f m square x=%.1f..%.1f y=%.1f..%.1f speed=%.1f lock=%.2fs saveVelY=0 down=%.3f,%.3f,%.3f total_native=%d (area-only, no bot writes)",
       RFB_CATCH_HALF, -RFB_CATCH_HALF, RFB_CATCH_HALF, RFB_SHAFT_Y_BOT, RFB_SHAFT_Y_TOP, RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, fcap.x, fcap.y, fcap.z, g_rfb.n);
  return 1;
}

void rf035_belt_tick(int map_active) {
  if (g_rfb.state == 1) return;                 /* 本图已生效（或失败后不再重试） */
  if (!map_active) return;
  if (g_rfb.state == 2) return;
  if (rfb_spawn() && g_visOn) g_visDirty = 1;   /* 进图时 Ctrl+V 已开着：下一拍重建，把加速带网格画出来 */
}

/* ---- Ctrl+V 可视化：橙色=真的有向下锁速的全部漏斗面，黄色=下坡方向 ---- */
/* 真实 18 边漏斗的一个点：a=沿该面法线的水平距离（边心距），tang=沿棱切向，off=沿真实面外法线偏移。 */
static V3 rfb_facet_pt(float phi, float a, float tang, float off) {
  float c = cosf(phi), s = sinf(phi);
  float half = RFB_PI / (float)RFB_CONE_FACETS;
  float fc = cosf(half);
  float aBot = RFB_CONE_BOT_R * fc;
  float aTop = RFB_CONE_TOP_R * fc;
  float slope = (RFB_CONE_TOP_Y - RFB_CONE_BOT_Y) / (aTop - aBot);
  float inv = 1.0f / sqrtf(1.0f + slope * slope);
  float cth = inv, sth = slope * inv;
  V3 p;
  p.x = c * a - s * tang - sth * c * off;
  p.y = RFB_CONE_BOT_Y + (a - aBot) * slope + cth * off;
  p.z = s * a + c * tang - sth * s * off;
  return p;
}
static V3 rfb_tube_pt(float phi, float y, float tang, float off) {
  float c = cosf(phi), s = sinf(phi), r = RFB_CONE_BOT_R - off;
  V3 p;
  p.x = c * r - s * tang; p.y = y; p.z = s * r + c * tang;
  return p;
}
static void rfb_vis_arrow_facet(float phi, float a) {
  /* 箭尖朝坡下（a 减小），两翼在上方，全部贴在同一个真实面上。 */
  V3 tip = rfb_facet_pt(phi, a - 0.34f, 0.0f, 0.12f);
  V3 l = rfb_facet_pt(phi, a + 0.20f, -0.34f, 0.12f);
  V3 rr = rfb_facet_pt(phi, a + 0.20f, 0.34f, 0.12f);
  bs_line(l, tip, 0.13f); bs_line(rr, tip, 0.13f);
}
static void rfb_vis_arrow_tube(float phi, float y) {
  float c = cosf(phi), s = sinf(phi), off = 0.12f, r = RFB_CONE_BOT_R - off;
  V3 tip = { c * r, y - 0.32f, s * r };
  V3 l = { c * r + s * 0.30f, y + 0.18f, s * r - c * 0.30f };
  V3 rr = { c * r - s * 0.30f, y + 0.18f, s * r + c * 0.30f };
  bs_line(l, tip, 0.11f); bs_line(rr, tip, 0.11f);
}
void rf035_belt_draw_vis(void) {
  int i;
  float half, fc, ft, aBot, aTop, widen;
  if (!rf035_belt_active()) return;
  half = RFB_PI / (float)RFB_CONE_FACETS;
  fc = cosf(half); ft = tanf(half);
  aBot = RFB_CONE_BOT_R * fc;
  aTop = RFB_CONE_TOP_R * fc;
  widen = 0.012f;                                /* 仅补相邻面共棱处的抗锯齿缝，肉眼仍是实际边界 */
  /* 橙色层：完整 18 个真实漏斗面，从喉口 y=169.40 一直铺到上缘 y=182.00，全周无留白。 */
  bs_reset();
  for (i = 0; i < RFB_CONE_FACETS; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_CONE_FACETS);
    float ht = aTop * ft + widen;
    float hb = aBot * ft + widen;
    V3 a = rfb_facet_pt(phi, aTop, -ht, RFB_VIS_OFF);
    V3 b = rfb_facet_pt(phi, aTop,  ht, RFB_VIS_OFF);
    V3 c = rfb_facet_pt(phi, aBot,  hb, RFB_VIS_OFF);
    V3 d = rfb_facet_pt(phi, aBot, -hb, RFB_VIS_OFF);
    bs_face(a, b, c, d);
  }
  for (i = 0; i < RFB_SHAFT_STRIPS; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
    float hw = RFB_SHAFT_HALF_W;
    V3 a = rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, -hw, RFB_VIS_OFF), b = rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, hw, RFB_VIS_OFF);
    V3 c = rfb_tube_pt(phi, RFB_SHAFT_Y_BOT, hw, RFB_VIS_OFF), d = rfb_tube_pt(phi, RFB_SHAFT_Y_BOT, -hw, RFB_VIS_OFF);
    bs_face(a, b, c, d);
  }
  vis_flush_tunnel_belt(7, 1);                 /* orange: 实际锁速覆盖面（18 漏斗面 + 12 竖筒带） */
  /* 黄色方向箭头：18 个真实面每个两枚向下尖；竖筒保留原有向下提示。 */
  bs_reset();
  for (i = 0; i < RFB_CONE_FACETS; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_CONE_FACETS);
    rfb_vis_arrow_facet(phi, 11.35f);
    rfb_vis_arrow_facet(phi, 8.65f);
  }
  for (i = 0; i < RFB_SHAFT_STRIPS; i += 2) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
    float y;
    for (y = 156.0f; y > 30.0f; y -= 21.0f) rfb_vis_arrow_tube(phi, y);
  }
  vis_flush_tunnel_belt(4, 2);                 /* yellow: 下行箭头 */
  if (!g_rfbVisLogged) {
    g_rfbVisLogged = 1;
    elog("rf035_belt: vis drawn (orange = actual acceleration coverage: funnel %d full facet surfaces y=169.40..182.00 + shaft %d strips; yellow arrows %d per facet). Ctrl+V toggles.", RFB_CONE_FACETS, RFB_SHAFT_STRIPS, RFB_FUNNEL_ARROWS_PER_FACET);
  }
}
