/* ed_freecam.c - 车测自由视角（UCF_FREECAM=1 才启用）
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ed_freecam.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static DWORD g_freeLastTick;

static V3 g_freePos;

/* ---- 本文件内部用的前置声明 ---- */
static void freecam_env(void);
static P freecam_find_go(const char* name);
static void freecam_kill_vcam(P cam);
static int freecam_cam(P* camOut, P* trOut);
static void freecam_apply(P tr);
static int freecam_center(V3* c, float* span);
static int freecam_place(P tr);
static void freecam_input(P tr);


static void freecam_env(void) {
  char a[16], b[8];
  if (g_freeEnvRead) return;
  g_freeEnvRead = 1;
  if (GetEnvironmentVariableA("UCF_AUTOTEST", a, sizeof a) <= 0) return;
  if (GetEnvironmentVariableA("UCF_FREECAM", b, sizeof b) <= 0 || b[0] != '1') return;
  g_freeEnv = 1;
  g_freeOn = 1;
  elog("freecam: enabled by UCF_FREECAM (WASD + RMB, F7 toggles)");
}

static P freecam_find_go(const char* name) {
  P m, s, go;
  void* args[1];
  void* exc = 0;
  if (!x_class_get_method_from_name || !x_runtime_invoke || !x_string_new || !g_goCls) return 0;
  m = x_class_get_method_from_name(g_goCls, "Find", 1);
  if (!m) return 0;
  s = x_string_new(name);
  if (!s) return 0;
  args[0] = s;
  go = x_runtime_invoke(m, 0, args, &exc);
  return exc ? 0 : go;
}

static void freecam_kill_vcam(P cam) {
  P go = cam ? ((get_go_t)RVA(R_GETGO))(cam, 0) : 0;
  P brain = 0, type = 0;
  g_freeVcamOff = 1;                 /* 只尝试一次；失败也不反复刷日志 */
  /* 优先关 CinemachineBrain（挂在 Main Camera 上，每帧把 Transform 拽回 vcam 的机位）。
   * 不靠 GameObject.Find("CM FreeLook")：实测按名字找不到（多半是未激活/改名）。 */
  if (!g_freeBrainCls) g_freeBrainCls = find_cls("Cinemachine", "CinemachineBrain");
  if (!g_freeBrainCls) g_freeBrainCls = find_cls("", "CinemachineBrain");
  if (g_freeBrainCls && x_class_get_type && x_type_get_object) {
    type = x_type_get_object(x_class_get_type(g_freeBrainCls));
  }
  if (go && type) {
    brain = ((getcomp_t)RVA(R_GETCOMP))(go, type, 0);   /* 唯一的 GetComponent(Type) 重载 */
  }
  if (brain && mem_ok(brain, 0x10)) {
    ((set_active_t)RVA(R_SET_ENABLED))(brain, 0, 0);
    g_freeBrain = brain;
    elog("freecam: disabled CinemachineBrain (%p)", brain);
    return;
  }
  {
    P vc;
    elog("freecam: CinemachineBrain not found (cls=%p brain=%p); trying CM FreeLook",
         g_freeBrainCls, brain);
    vc = freecam_find_go("CM FreeLook");
    if (vc) {
      ((set_active_t)RVA(R_SETACTIVE))(vc, 0, 0);
      g_freeVcamGo = vc;
      elog("freecam: disabled CM FreeLook (%p)", vc);
    } else {
      elog("freecam: no CinemachineBrain / CM FreeLook found (camera may still be driven)");
    }
  }
}

static int freecam_cam(P* camOut, P* trOut) {
  P cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  P go, tr;
  if (!cam || !mem_ok(cam, 0x20) || !uobj_live(cam)) return 0;
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr || !mem_ok(tr, 0x10) || !uobj_live(tr)) return 0;
  if (!g_freeTrCls) g_freeTrCls = find_cls("UnityEngine", "Transform");
  if (g_freeTrCls && *(P*)tr != g_freeTrCls) return 0;
  if (camOut) *camOut = cam;
  if (trOut) *trOut = tr;
  return 1;
}

static void freecam_apply(P tr) {
  V3 e;
  ((set_pos_t)RVA(R_SET_POS))(tr, g_freePos, 0);
  e.x = g_freePitch; e.y = g_freeYaw; e.z = 0.0f;
  ((set_pos_t)RVA(R_SET_EULER))(tr, e, 0);
}

/* 用路点图的包围盒算一个能俯视全图的机位；没有路点图的图返回 0（保持游戏机位） */
static int freecam_center(V3* c, float* span) {
  P g = navfix_point_graph();
  int i, n, cnt = 0;
  double sx = 0, sy = 0, sz = 0;
  float minx = 1e9f, maxx = -1e9f, minz = 1e9f, maxz = -1e9f;
  if (!g) return 0;
  n = nav_count(g);
  if (n <= 0) return 0;
  for (i = 0; i < n; i++) {
    P nd = nav_node(g, i);
    V3 p;
    if (!nd || !mem_ok(nd, 0x28)) continue;
    nav_pos(nd, &p);
    if (!(p.x > -20000.0f && p.x < 20000.0f)) continue;
    if (!(p.z > -20000.0f && p.z < 20000.0f)) continue;
    if (!(p.y > -5000.0f && p.y < 5000.0f)) continue;
    sx += p.x; sy += p.y; sz += p.z; cnt++;
    if (p.x < minx) minx = p.x;
    if (p.x > maxx) maxx = p.x;
    if (p.z < minz) minz = p.z;
    if (p.z > maxz) maxz = p.z;
  }
  if (cnt < 8) return 0;
  c->x = (float)(sx / cnt);
  c->y = (float)(sy / cnt);
  c->z = (float)(sz / cnt);
  {
    float dx = maxx - minx, dz = maxz - minz;
    *span = dx > dz ? dx : dz;
    if (*span < 30.0f) *span = 30.0f;
    if (*span > 400.0f) *span = 400.0f;
  }
  return 1;
}

static int freecam_place(P tr) {
  V3 c;
  float span = 0.0f;
  g_freeLastTick = GetTickCount();
  if (freecam_center(&c, &span)) {
    float dx, dy, dz, len;
    g_freePos.x = c.x;
    g_freePos.z = c.z - span * 0.75f;
    g_freePos.y = c.y + span * 0.45f + 15.0f;
    dx = c.x - g_freePos.x; dy = c.y - g_freePos.y; dz = c.z - g_freePos.z;
    len = sqrtf(dx * dx + dy * dy + dz * dz);
    if (len < 1.0f) len = 1.0f;
    g_freeYaw = atan2f(dx, dz) * 57.29578f;
    g_freePitch = -asinf(dy / len) * 57.29578f;
    elog("freecam: place %.1f %.1f %.1f yaw=%.0f pitch=%.0f (graph view, span=%.0f)",
         g_freePos.x, g_freePos.y, g_freePos.z, g_freeYaw, g_freePitch, span);
    return 1;
  }
  {
    V3 cur;
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &cur, 0);
    /* 大厅/加载中：相机还在原点、也没有路点图 -> 这一帧不接管，等真正进图再放机位 */
    if (fabsf(cur.x) + fabsf(cur.y) + fabsf(cur.z) < 1.0f) return 0;
    g_freePos = cur;
    g_freeYaw = 0.0f;
    g_freePitch = 12.0f;
    elog("freecam: place %.1f %.1f %.1f (keep scene camera, no point graph)",
         g_freePos.x, g_freePos.y, g_freePos.z);
    return 1;
  }
}

static void freecam_input(P tr) {
  DWORD now = GetTickCount();
  float dt = (now - g_freeLastTick) / 1000.0f;
  HWND hwnd = navfix_hwnd();
  int fg = hwnd && GetForegroundWindow() == hwnd;
  V3 np;
  if (dt < 0.001f) return;
  if (dt > 0.15f) dt = 0.15f;       /* 卡顿/切图后不要一下飞很远 */
  g_freeLastTick = now;
  if (!fg) return;                  /* 游戏不在前台：只保持机位，不读键鼠 */

  if (GetAsyncKeyState(VK_RBUTTON) & 0x8000) {
    RECT rc;
    POINT pt, ctr;
    if (GetClientRect(hwnd, &rc)) {
      ctr.x = (rc.right - rc.left) / 2;
      ctr.y = (rc.bottom - rc.top) / 2;
      ClientToScreen(hwnd, &ctr);
      GetCursorPos(&pt);
      {
        float dx = (float)(pt.x - ctr.x), dy = (float)(pt.y - ctr.y);
        if (dx != 0.0f || dy != 0.0f) {
          g_freeYaw += dx * 0.16f;
          g_freePitch += dy * 0.16f;
          if (g_freePitch > 89.0f) g_freePitch = 89.0f;
          if (g_freePitch < -89.0f) g_freePitch = -89.0f;
          SetCursorPos(ctr.x, ctr.y);
        }
      }
    }
  }

  {
    float sp = 15.0f, step, cy, sy, cyaw, syaw;
    V3 fw, rt;
    np = g_freePos;
    if (GetAsyncKeyState(VK_SHIFT) & 0x8000) sp *= 4.0f;
    step = sp * dt;
    cy = cosf(g_freePitch / 57.29578f);
    sy = sinf(g_freePitch / 57.29578f);
    cyaw = cosf(g_freeYaw / 57.29578f);
    syaw = sinf(g_freeYaw / 57.29578f);
    fw.x = syaw * cy; fw.y = -sy; fw.z = cyaw * cy;
    rt.x = cyaw;      rt.y = 0.0f; rt.z = -syaw;
    if (GetAsyncKeyState('W') & 0x8000) { np.x += fw.x * step; np.y += fw.y * step; np.z += fw.z * step; }
    if (GetAsyncKeyState('S') & 0x8000) { np.x -= fw.x * step; np.y -= fw.y * step; np.z -= fw.z * step; }
    if (GetAsyncKeyState('D') & 0x8000) { np.x += rt.x * step; np.z += rt.z * step; }
    if (GetAsyncKeyState('A') & 0x8000) { np.x -= rt.x * step; np.z -= rt.z * step; }
    if (GetAsyncKeyState(VK_SPACE) & 0x8000) np.y += step;
    if (GetAsyncKeyState(VK_CONTROL) & 0x8000) np.y -= step;
  }
  g_freePos = np;
  freecam_apply(tr);
}

void editor_freecam_toggle(void) {
  if (ucf_user_mode()) return;
  freecam_env();
  if (!g_freeEnv) return;
  g_freeOn = !g_freeOn;
  elog("freecam: %s", g_freeOn ? "ON" : "OFF");
  if (!g_freeOn) {
    if (g_freeBrain) {
      ((set_active_t)RVA(R_SET_ENABLED))(g_freeBrain, 1, 0);
      elog("freecam: CinemachineBrain re-enabled");
    }
    if (g_freeVcamGo) {
      ((set_active_t)RVA(R_SETACTIVE))(g_freeVcamGo, 1, 0);
      elog("freecam: CM FreeLook re-enabled");
    }
    g_freeBrain = 0;
    g_freeVcamGo = 0;
    g_freeVcamOff = 0;
  }
}

void editor_freecam_tick(void) {
  P cam, tr;
  freecam_env();
  if (!g_freeEnv || !g_freeOn || !g_inited) return;
  if (!autotest_in_map()) return;    /* 大厅/热身阶段不接管相机 */
  if (!freecam_cam(&cam, &tr)) return;
  if (cam != g_freeCam) {
    g_freeCam = cam;
    g_freeInited = 0;
    g_freeVcamOff = 0;
    g_freeVcamGo = 0;
    g_freeBrain = 0;
    g_freeWarned = 0;
  }
  if (!g_freeVcamOff) {
    if (!freecam_place(tr)) return;     /* 大厅/加载中：下一 tick 再试 */
    g_freeInited = 1;
    freecam_kill_vcam(cam);
    freecam_apply(tr);
  } else if (!g_freeInited) {
    if (!freecam_place(tr)) return;
    g_freeInited = 1;
    freecam_apply(tr);
  }
  if (!g_freeWarned) {
    V3 cur;
    ((get_pos_t)RVA(R_GET_POS_INJ))(tr, &cur, 0);
    if (fabsf(cur.x - g_freePos.x) + fabsf(cur.y - g_freePos.y) +
        fabsf(cur.z - g_freePos.z) > 3.0f) {
      elog("freecam: camera is being overwritten (vcam still active?) - check 'CM FreeLook'");
      g_freeWarned = 1;
    }
  }
  freecam_input(tr);
}
