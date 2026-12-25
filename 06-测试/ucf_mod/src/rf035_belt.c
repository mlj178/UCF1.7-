/* rf035_belt.c - RF035 死亡隧道：原版风格接触式加速带（2026-12-25）
 *
 * 来源：生化酒店两座滑梯的 16 段 LockVelocityArea。OnTriggerStay 每物理帧
 * 找碰撞体上的 Player，调 PlayerVelocity.SetMapDash(forward*speed, lockTime,
 * saveVelY)。原版盒子是贴着滑道面的薄板，不是贯穿整个房间的立柱。
 *
 * 本图的可见范围由 Ctrl+V 画出：漏斗 36 条橙色径向带 + 黄色向下箭头，竖筒
 * 12 条内侧橙色竖带 + 黄色向下箭头。触发器与这 48 条带面一一对应：
 *   1) 漏斗每段沿实际圆锥切线方向倾斜 60.64 度，厚 0.48 m、宽 0.38 m，
 *      只覆盖画出的 r=13.42..7.04 带面及其上下接触误差。SetMapDash 收到
 *      forward×15 m/s，方向沿坡向、朝轴心并向下。漏斗设 saveVelY=0，让向量
 *      的完整 x/y/z 落进角色速度；若设 1，原生代码会用当前 vy 覆盖向下分量，
 *      只剩水平朝轴心的速度，角色会离开斜面来回横弹。
 *   2) 竖筒每段是贴在内壁上的竖直薄板，宽 0.23 m、径向厚 0.48 m，高度与
 *      可视橙带同为 y=24.1..168.2。forward 向下，speed=22.5、lockTime=0.5、
 *      saveVelY=0。只有身体真正贴到某条竖带才触发，井筒中心不再有体积。
 *
 * 触发盒由游戏运行时 AddComponent<LockVelocityArea>() 创建；本文件只写序列化
 * 字段 speed@0xC / lockTime@0x10 / saveVelY@0x14，不调用 / 不修改原版脚本源码。
 */
#include "ucf.h"

#define RFB_PI 3.14159265358979f
#define RFB_LANES 36
#define RFB_SHAFT_STRIPS 12
#define RFB_TOTAL (RFB_LANES + RFB_SHAFT_STRIPS)

/* 物理面的真实尺寸（Unity 米，来自原版 PhysicsBSP surface 29 的 18 边锥/筒）。 */
#define RFB_CONE_TOP_R 13.77f
#define RFB_CONE_TOP_Y 182.00f
#define RFB_CONE_BOT_R 6.68f
#define RFB_CONE_BOT_Y 169.40f
#define RFB_CONE_SLOPE ((RFB_CONE_TOP_Y - RFB_CONE_BOT_Y) / (RFB_CONE_TOP_R - RFB_CONE_BOT_R))

/* 可视带面与接触盒共用同一组边界，禁止触发器再自行外扩。 */
#define RFB_VIS_OFF 0.06f
#define RFB_LANE_R_OUT 13.42f
#define RFB_LANE_R_IN 7.04f
#define RFB_LANE_HALF_W 0.19f
#define RFB_LANE_THICK 0.48f
#define RFB_LANE_RAISE 0.16f
#define RFB_SHAFT_R 6.62f
#define RFB_SHAFT_Y_TOP 168.20f
#define RFB_SHAFT_Y_BOT 24.10f
#define RFB_SHAFT_HALF_W 0.115f
#define RFB_SHAFT_THICK 0.48f

#define RFB_LANE_SPEED 15.0f
#define RFB_LANE_LOCK 1.0f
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
  V3 f0, fs;
  float slope = RFB_CONE_SLOPE;
  float theta = atanf(slope), cth = cosf(theta), sth = sinf(theta);
  float thetaDeg = theta * 57.2957795f;
  float lenSlope = (RFB_LANE_R_OUT - RFB_LANE_R_IN) / cth;
  float rIn = RFB_LANE_R_IN, rOut = RFB_LANE_R_OUT;
  float rMid = (rOut + rIn) * 0.5f;
  float yMid = RFB_CONE_BOT_Y + (rMid - RFB_CONE_BOT_R) * slope;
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
  /* 漏斗：每个可视径向带一个沿锥面切线倾斜的薄 OBB。法线方向抬高 RAISE，厚度向两侧各 THICK/2。 */
  for (i = 0; i < RFB_LANES; i++) {
    char name[48];
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_LANES);
    float c = cosf(phi), s = sinf(phi);
    V3 pos, euler, scale;
    _snprintf(name, sizeof name, "UCF_RF035_Belt_Lane_%02d", i + 1); name[sizeof name - 1] = 0;
    pos.x = c * (rMid - sth * RFB_LANE_RAISE);
    pos.y = yMid + cth * RFB_LANE_RAISE;
    pos.z = s * (rMid - sth * RFB_LANE_RAISE);
    euler.x = thetaDeg; euler.y = -(phi * 57.2957795f + 90.0f); euler.z = 0.0f;
    scale.x = RFB_LANE_HALF_W * 2.0f; scale.y = RFB_LANE_THICK; scale.z = lenSlope;
    /* saveVelY=0：保留 forward.y，速度向量完整指向坡下箭头方向。 */
    if (!rfb_add_zone(name, pos, euler, scale, RFB_LANE_SPEED, RFB_LANE_LOCK, 0, i == 0 ? &f0 : 0)) {
      elog("rf035_belt: funnel lane %d/%d failed, rollback", i, RFB_LANES);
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
  g_rfb.state = 1;
  elog("rf035_belt: spawned %d native LockVelocityArea contact strips on RF035: funnel=%d lanes (width=%.2f thick=%.2f slope=%.2fdeg speed=%.1f lock=%.2fs saveVelY=0 r=%.2f..%.2f forward=%.3f,%.3f,%.3f velocity=%.2f,%.2f,%.2f), shaft=%d wall strips (width=%.2f thick=%.2f r=%.2f y=%.1f..%.1f speed=%.1f lock=%.2fs saveVelY=0 down=%.2f,%.2f,%.2f)",
       g_rfb.n, RFB_LANES, RFB_LANE_HALF_W * 2.0f, RFB_LANE_THICK, thetaDeg, RFB_LANE_SPEED,
       RFB_LANE_LOCK, RFB_LANE_R_IN, RFB_LANE_R_OUT, f0.x, f0.y, f0.z,
       f0.x * RFB_LANE_SPEED, f0.y * RFB_LANE_SPEED, f0.z * RFB_LANE_SPEED,
       RFB_SHAFT_STRIPS, RFB_SHAFT_HALF_W * 2.0f, RFB_SHAFT_THICK, RFB_SHAFT_R, RFB_SHAFT_Y_BOT, RFB_SHAFT_Y_TOP,
       RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, fs.x, fs.y, fs.z);
  return 1;
}

void rf035_belt_tick(int map_active) {
  if (g_rfb.state == 1) return;                 /* 本图已生效（或失败后不再重试） */
  if (!map_active) return;
  if (g_rfb.state == 2) return;
  if (rfb_spawn() && g_visOn) g_visDirty = 1;   /* 进图时 Ctrl+V 已开着：下一拍重建，把加速带网格画出来 */
}

/* ---- Ctrl+V 可视化：橙色条带与接触式触发盒一一对应，黄色箭头标方向 ---- */
static V3 rfb_cone_pt(float phi, float r, float tang, float off) {
  float c = cosf(phi), s = sinf(phi);
  float slope = RFB_CONE_SLOPE;
  float nrm = sqrtf(1.0f + slope * slope);
  float nr = slope / nrm;         /* 朝轴心（内上方）的法线水平分量 */
  float ny = 1.0f / nrm;
  V3 p;
  p.x = c * r - s * tang - c * nr * off;
  p.y = RFB_CONE_BOT_Y + (r - RFB_CONE_BOT_R) * slope + ny * off;
  p.z = s * r + c * tang - s * nr * off;
  return p;
}
static V3 rfb_tube_pt(float phi, float y, float tang, float off) {
  float c = cosf(phi), s = sinf(phi), r = RFB_CONE_BOT_R - off;
  V3 p;
  p.x = c * r - s * tang; p.y = y; p.z = s * r + c * tang;
  return p;
}
static void rfb_vis_arrow_cone(float phi, float r) {
  V3 tip = rfb_cone_pt(phi, r - 0.34f, 0.0f, 0.12f);
  V3 l = rfb_cone_pt(phi, r + 0.20f, -0.34f, 0.12f);
  V3 rr = rfb_cone_pt(phi, r + 0.20f, 0.34f, 0.12f);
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
  if (!rf035_belt_active()) return;
  /* 橙色带面：漏斗 36 条径向带 + 竖筒 12 条竖带，与触发薄板的边界相同。 */
  bs_reset();
  for (i = 0; i < RFB_LANES; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_LANES);
    float hw = RFB_LANE_HALF_W;
    V3 a = rfb_cone_pt(phi, RFB_LANE_R_OUT, -hw, RFB_VIS_OFF), b = rfb_cone_pt(phi, RFB_LANE_R_OUT, hw, RFB_VIS_OFF);
    V3 c = rfb_cone_pt(phi, RFB_LANE_R_IN, hw, RFB_VIS_OFF), d = rfb_cone_pt(phi, RFB_LANE_R_IN, -hw, RFB_VIS_OFF);
    bs_face(a, b, c, d);
  }
  for (i = 0; i < RFB_SHAFT_STRIPS; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
    float hw = RFB_SHAFT_HALF_W;
    V3 a = rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, -hw, RFB_VIS_OFF), b = rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, hw, RFB_VIS_OFF);
    V3 c = rfb_tube_pt(phi, RFB_SHAFT_Y_BOT, hw, RFB_VIS_OFF), d = rfb_tube_pt(phi, RFB_SHAFT_Y_BOT, -hw, RFB_VIS_OFF);
    bs_face(a, b, c, d);
  }
  vis_flush_tunnel_belt(7, 1);                 /* orange: 滑带面 */
  /* 黄色方向箭头：漏斗每条带上两个向下的尖；竖筒在少数竖带上重复向下提示。 */
  bs_reset();
  for (i = 0; i < RFB_LANES; i++) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_LANES);
    rfb_vis_arrow_cone(phi, 11.35f);
    rfb_vis_arrow_cone(phi, 8.65f);
  }
  for (i = 0; i < RFB_SHAFT_STRIPS; i += 2) {
    float phi = (float)i * (2.0f * RFB_PI / (float)RFB_SHAFT_STRIPS);
    float y;
    for (y = 156.0f; y > 30.0f; y -= 21.0f) rfb_vis_arrow_tube(phi, y);
  }
  vis_flush_tunnel_belt(4, 2);                 /* yellow: 下行箭头 */
  if (!g_rfbVisLogged) {
    g_rfbVisLogged = 1;
    elog("rf035_belt: vis drawn (orange ribbons: funnel %d lanes + shaft %d strips; yellow downhill arrows). Ctrl+V toggles.", RFB_LANES, RFB_SHAFT_STRIPS);
  }
}
