/* ucf_unity.c - Unity 对象与集合助手：Transform、材质、UGUI 文字、Vector3[]/List 操作、准星射线
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ucf_unity.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */
static P g_matProto;     /* working template material (game shader) */

static char g_shaderName[96]; /* cached shader path, so materials survive asset unloads */

static unsigned g_matSlotH[17];  /* 每个槽位材质的 gchandle（换图时释放，见 mat_reset） */

static unsigned g_matProtoH;     /* g_matProto 的 gchandle */

static unsigned g_matSetupFailMs; /* mat_setup 失败冷却：别每帧跑 8 次 Shader.Find */

static int g_tintLogged; /* one-shot material/shader diagnostic */

static const COL COL_AREA   = { 0.15f, 0.40f, 1.00f, 1.0f };  /* blue   */

static const COL COL_JUMP   = { 1.00f, 0.88f, 0.05f, 1.0f };  /* yellow */

/* visualizer palette (slots 5..15) */
static const COL COL_NODE   = { 0.80f, 0.88f, 1.00f, 1.0f };  /* graph node, tag 1 */

static const COL COL_NODE1  = { 1.00f, 0.55f, 0.05f, 1.0f };  /* graph node, tag != 0 / guard pos */

static const COL COL_EDGE   = { 0.25f, 0.45f, 0.95f, 1.0f };  /* point graph connection */

static const COL COL_CYAN   = { 0.10f, 0.95f, 0.95f, 1.0f };

static const COL COL_NMLINK = { 0.20f, 1.00f, 0.35f, 1.0f };  /* green: point <-> navmesh NodeLink */

static const COL COL_PINK   = { 1.00f, 0.35f, 0.70f, 1.0f };

static const COL COL_GOLD   = { 1.00f, 0.85f, 0.20f, 1.0f };

static const COL COL_GRAY   = { 0.70f, 0.70f, 0.70f, 1.0f };

static const COL COL_NAVM   = { 0.15f, 1.00f, 0.55f, 1.0f };  /* A* 可走面（NavMeshGraph 三角网） */

static const COL COL_LINKED = { 0.80f, 0.35f, 1.00f, 1.0f };  /* 已接面网的路线（点和边） */

/* ---- 守卫区列表看门狗 -------------------------------------------------
 * 2026-11-17 12:39 的闪退（沙漠要塞、进图 13 s、有人机）：
 *   Bot.Update -> BotAction.NanoGuard.Update -> Bot_NanoGuardArea.GetPos
 *     -> SpareAreaList.Remove(this) -> List.IndexOf
 *     -> ObjectEqualityComparer.IndexOf -> 对 0xacf898f8（没映射）做虚调用 → 崩
 * 即 SpareAreaList 的 _items 里混进了一个不是对象的野值。现在插件不再自动造
 * 守卫区，这个列表只由游戏自己和编辑器手动操作写入。
 * 所以每 2 tick 抄一遍槽位指纹：一变就记一行，出现野值立刻打 !!! + 最近日志，
 * 用来定位「什么时候、在哪一步被写坏的」。
 * ---------------------------------------------------------------------- */
/* 类指针速查表。为什么需要：每校验一个槽位都要看它的类对象，而
 * looks_like_class() 要**逐字节**读类名（Bot_NanoGuardArea 17 字节），每读一个字节
 * 都走一遍 VirtualQuery —— 本机实测 391 ns/次，即一个槽位约 13 us。新寂静村 10 个
 * 守卫区 x 各自 posList，一秒 4 遍就是几十万次 VirtualQuery。同一个列表里的槽位几乎
 * 总是同一个类，所以把「已验证通过的类指针」记住，只在第一次遇到新类时扫名字。
 * il2cpp 的 Il2CppClass 生命周期等于进程，记住不会失效。 */
static P g_clsMemo[8];

/* ---- 本文件内部用的前置声明 ---- */
static const COL* col_of(int slot);
static int mat_usable(P m);
static void tint(P go, int slot);
static void cls_memo_put(P k);
static int list_has(P l, P item);

P get_tr(P go) { return go ? ((get_tr_t)RVA(R_GET_TR))(go, 0) : 0; }

/* 存下来的 GameObject 指针要先确认“活着且真的是 GameObject”。
 * 只查 m_CachedPtr(+8) 不够：托管壳被 GC 回收后地址会被别的类型复用
 * （退房时 SetActive 收到 RectTransform 就是这么来的）。 */
int go_alive(P o) {
  if (!o) return 0;
  if (!g_goCls) return uobj_live(o);
  if (*(P*)((char*)o + 0x8) == 0) return 0;
  return *(P*)o == g_goCls;
}

void go_set_active(P o, int on) {
  if (!go_alive(o)) return;
  ((set_active_t)RVA(R_SETACTIVE))(o, (unsigned char)(on ? 1 : 0), 0);
}
P new_go(const char* name) {
  P go = x_object_new(g_goCls);
  if (!go) return 0;
  ((ctor_str_t)RVA(R_CTOR_STR))(go, x_string_new(name), 0);
  return go;
}

int cam_ray(V3* cpos, V3* fwd) {
  P cam, go, tr;
  V3 dir;
  cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  if (!cam) return 0;
  go = ((get_go_t)RVA(R_GETGO))(cam, 0);
  tr = get_tr(go);
  if (!tr) return 0;
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, cpos, 0);
  dir.x = 0.0f; dir.y = 0.0f; dir.z = 1.0f;
  ((tdir_t)RVA(R_TDIR_INJ))(tr, &dir, fwd, 0);
  return 1;
}

/* 屏幕中心（准星）射线：Camera.ScreenPointToRay(屏幕中心)。
 * 为什么不用 cam_ray()（相机位置 + transform.forward）：
 * 2026-11-26 用户反馈「连接路径选点，准星和路点之间得有偏差才能选中」。
 * forward 只有在投影矩阵严格居中时才等于准星那条线；相机带镜头位移/投影偏移时
 * （这个游戏用的是 Cinemachine，投影矩阵是后期算的），forward 指向的是「屏幕中心
 * 偏一点」的方向，拿它当准星使，落点就整体偏。ScreenPointToRay 走的是相机真实的
 * projection 矩阵，屏幕中心在哪它就指哪。取不到就退回老路子。 */
int cam_xray(V3* o, V3* d) {
  P cam = ((cam_main_t)RVA(R_CAM_MAIN))(0);
  int w, h;
  if (!cam) return 0;
  w = ((screen_dim_t)RVA(R_SCREEN_W))(0);
  h = ((screen_dim_t)RVA(R_SCREEN_H))(0);
  if (w > 0 && h > 0) {
    V2 sp;
    RAY ray;
    sp.x = (float)w * 0.5f;
    sp.y = (float)h * 0.5f;
    memset(&ray, 0, sizeof ray);
    ((spr_t)RVA(R_SPR_INJ))(cam, &sp, 2 /* MonoOrStereoscopicEye.Mono */, &ray, 0);
    if (ray.d.x == ray.d.x && ray.d.y == ray.d.y && ray.d.z == ray.d.z) {
      float len = sqrtf(ray.d.x * ray.d.x + ray.d.y * ray.d.y + ray.d.z * ray.d.z);
      if (len > 0.5f && len < 1.5f) {
        V3 fo, ff;
        ray.d.x /= len; ray.d.y /= len; ray.d.z /= len;
        *o = ray.o;
        *d = ray.d;
        if (cam_ray(&fo, &ff)) {
          float dot = d->x * ff.x + d->y * ff.y + d->z * ff.z;
          if (dot > 1.0f) dot = 1.0f; else if (dot < -1.0f) dot = -1.0f;
          g_xrAng = (float)(acos((double)dot) * 57.29577951308232);
        }
        return 1;
      }
    }
  }
  if (!cam_ray(o, d)) return 0;
  g_xrAng = 0.0f;
  return 1;
}

/* 准星落点：屏幕中心射线打到地面/墙上的那个点（放置类功能用它）。
 * ro/rd 可选：把这条准星射线本身带出去，选点的人就不用再算一遍。
 * nrm 可选：把命中面的法线带出去（RaycastHit.normal @ +0x0C，ed_spawn.c 读 +0x10 的
 * normal.y 是同一套布局）。梯子贴墙要靠它定朝向。 */
static int cam_point_core(V3* out, V3* ro, V3* rd, V3* nrm) {
  V3 pos, dir, fw;
  char hit[128];
  raycast_t rc = (raycast_t)RVA(R_RAYCAST);
  if (!cam_xray(&pos, &fw)) return 0;
  if (ro) *ro = pos;
  if (rd) *rd = fw;
  pos.x += fw.x * 0.4f; pos.y += fw.y * 0.4f; pos.z += fw.z * 0.4f;
  if (rc(pos, fw, hit, 300.0f, 1, 0)) {
    *out = *(V3*)hit;
    if (nrm) *nrm = *(V3*)(hit + 0x0C);
    return 1;
  }
  dir.x = 0.0f; dir.y = -1.0f; dir.z = 0.0f;
  if (rc(pos, dir, hit, 120.0f, 1, 0)) {
    *out = *(V3*)hit;
    if (nrm) *nrm = *(V3*)(hit + 0x0C);
    return 1;
  }
  return 0;
}

int cam_point_ray(V3* out, V3* ro, V3* rd) { return cam_point_core(out, ro, rd, 0); }

int cam_point(V3* out) { return cam_point_core(out, 0, 0, 0); }

/* 2026-12-13：严格准星。只认准星那一条射线，不再用「相机正下方垂直打」兜底。
 * 补块 / 拉框用它：对着空洞或天空时应该明确打不到，而不是把 A 点偷偷挪回脚下。 */
int cam_point_strict(V3* out) {
  V3 pos, dir;
  char hit[128];
  raycast_t rc = (raycast_t)RVA(R_RAYCAST);
  if (!out) return 0;
  if (!cam_xray(&pos, &dir)) return 0;
  if (rc(pos, dir, hit, 300.0f, 1, 0)) { *out = *(V3*)hit; return 1; }
  return 0;
}

int cam_point_normal(V3* out, V3* nrm) { return cam_point_core(out, 0, 0, nrm); }

static const COL* col_of(int slot) {
  switch (slot) {
    case 1: return &COL_CROUCH;
    case 2: return &COL_POS;
    case 3: return &COL_WHITE;   /* 原生逃跑点白方块 */
    case 4: return &COL_JUMP;
    case 5: return &COL_NODE;
    case 6: return &COL_CYAN;
    case 7: return &COL_NODE1;
    case 8: return &COL_NMLINK;
    case 9: return &COL_PINK;
    case 10: return &COL_EDGE;
    case 11: return &COL_AREA;
    case 12: return &COL_CROUCH;
    case 13: return &COL_GRAY;
    case 14: return &COL_GOLD;
    case 15: return &COL_NAVM;
    case 16: return &COL_LINKED;
    default: return &COL_WHITE;
  }
}

static int mat_usable(P m) {
  has_prop_t hasProp = (has_prop_t)RVA(R_MAT_HASPROP);
  if (!m) return 0;
  return hasProp(m, x_string_new("_BaseColor"), 0) || hasProp(m, x_string_new("_Color"), 0);
}

/* The runtime primitive ships with Hidden/InternalErrorShader (the build stripped
 * Unity's default material), so every marker gets a material we build ourselves. */
int mat_setup(void) {
  static const char* cand[] = {
    "Universal Render Pipeline/Unlit",
    "Universal Render Pipeline/Lit",
    "Universal Render Pipeline/Simple Lit",
    "Sprites/Default",
    "Unlit/Color",
    "Standard",
    "Legacy Shaders/Diffuse",
    "Hidden/Internal-Colored"
  };
  int i;
  if (g_matReady) return 1;
  /* 上一次一个候选都没拿到：冷却 1 秒再试（换图瞬间 shader 可能还没加载回来），
   * 冷却期一过就重试，别一失败就整局不画；也不会每帧跑 8 次 Shader.Find。 */
  if (g_matSetupFailMs && GetTickCount() - g_matSetupFailMs < 1000) return 0;
  if (!g_matCls) { elog("mat: no Material class"); return 0; }
  for (i = 0; i < (int)(sizeof(cand) / sizeof(cand[0])); i++) {
    P sh = ((shader_find_t)RVA(R_SHADER_FIND))(x_string_new(cand[i]), 0);
    P m;
    if (!sh) continue;
    m = x_object_new(g_matCls);
    if (!m) continue;
    ((ctor_sh_t)RVA(R_MAT_CTOR_SH))(m, sh, 0);
    if (mat_usable(m)) {
      g_matProto = m;
    root_put(m);
      g_matProtoH = x_gchandle_new ? x_gchandle_new(m, 1) : 0;
      g_matSetupFailMs = 0;
      g_matReady = 1;
      strncpy(g_shaderName, cand[i], sizeof(g_shaderName) - 1);
      elog("mat: using shader '%s' (candidate #%d)", cand[i], i);
      return 1;
    }
  }
  if (g_rendType) {   /* fallback: clone a material the scene already renders with */
    P any = ((find_obj_t)RVA(R_FINDOBJ))(g_rendType, 1, 0);
    P src = any ? ((get_shmat_t)RVA(R_REND_GETSM))(any, 0) : 0;
    if (src && mat_usable(src)) {
      P m = x_object_new(g_matCls);
      if (m) {
        char nm[96];
        ((ctor_mat_t)RVA(R_MAT_CTOR_MT))(m, src, 0);
        g_matProto = m;
    root_put(m);
        g_matProtoH = x_gchandle_new ? x_gchandle_new(m, 1) : 0;
        g_matSetupFailMs = 0;
        g_matReady = 1;
        str_ascii(((get_name_t)RVA(R_OBJ_NAME))(src, 0), nm, sizeof(nm));
        elog("mat: cloned scene material '%s'", nm);
        return 1;
      }
    }
  }
  elog("mat: no usable shader - markers stay invisible");
  g_matSetupFailMs = GetTickCount();
  if (!g_matSetupFailMs) g_matSetupFailMs = 1;   /* 0 是"没失败"，别撞上 */
  return 0;
}

P mat_for(int slot) {
  COL c;
  P m;
  has_prop_t hasProp;
  set_col_s_t setColS;
  if (slot < 0 || slot > 16) slot = 0;
  if (g_matSlot[slot]) return g_matSlot[slot];
  if (!g_matReady && !mat_setup()) return 0;
  c = *col_of(slot);
  m = 0;
  if (g_shaderName[0]) {
    P sh = ((shader_find_t)RVA(R_SHADER_FIND))(x_string_new(g_shaderName), 0);
    if (sh) {
      m = x_object_new(g_matCls);
      if (m) ((ctor_sh_t)RVA(R_MAT_CTOR_SH))(m, sh, 0);
    }
  }
  if (!m) {
    elog("mat_for %d: no shader, cloning prototype", slot);
    if (!g_matProto) return 0;
    m = x_object_new(g_matCls);
    if (!m) return 0;
    ((ctor_mat_t)RVA(R_MAT_CTOR_MT))(m, g_matProto, 0);
  }
  hasProp = (has_prop_t)RVA(R_MAT_HASPROP);
  setColS = (set_col_s_t)RVA(R_MAT_SETCOL_S);
  if (hasProp(m, x_string_new("_BaseColor"), 0)) setColS(m, x_string_new("_BaseColor"), c, 0);
  if (hasProp(m, x_string_new("_Color"), 0)) setColS(m, x_string_new("_Color"), c, 0);
  g_matSlot[slot] = m;
  /* root: C globals are not GC roots。句柄要存下来，换图时 mat_reset 才能还回去
   * （以前是建了句柄就丢，每换一张图漏 15 个）。 */
  g_matSlotH[slot] = x_gchandle_new ? x_gchandle_new(m, 1) : 0;
  return m;
}

/* ---- 材质有效性 / 换图重建 ------------------------------------------------
 * 2026-11-20：同一张图、同一个 DLL，两次启动一次线框是绿的、一次是洋红 #FF00FF。
 * 取色证实洋红不是调色板里的任何颜色，而是 Unity 对「没有 shader 的材质」的兜底
 * 错误材质（Hidden/InternalErrorShader）。根因：g_matSlot 是「这一局第一张图」
 * 建的那套材质，换图只重建网格、从不重建材质（vis_scene_reset 只清网格和计数），
 * 旧材质的 shader 随场景资源卸载后就一直失效 —— 整局洋红，重启才重掷一次。
 * 处理：① 换图时把材质缓存整批丢掉，下一张图重新 Shader.Find + 上色；
 *       ② 用之前自检一次，死了就地重建，重建不出来就这一帧不画，
 *          绝不把网格挂到坏材质上（那条路必出洋红）。
 * ------------------------------------------------------------------------- */
int mat_alive(P m) {
  P sh;
  if (!m || !uobj_live(m)) return 0;                 /* 材质对象本身被销毁 */
  sh = ((get_shader_t)RVA(R_MAT_GETSH))(m, 0);
  if (!sh || !uobj_live(sh)) return 0;               /* shader 被卸载 */
  return 1;
}

void mat_drop(int slot) {
  if (slot < 1 || slot > 16) return;
  if (g_matSlotH[slot] && x_gchandle_free) x_gchandle_free((P)g_matSlotH[slot]);
  g_matSlotH[slot] = 0;
  g_matSlot[slot] = 0;
}

/* 换图 / 检测到材质失效：整批丢掉，下一帧按当前场景重新建 */
void mat_reset(const char* why) {
  int i, n = 0;
  for (i = 1; i <= 16; i++) { if (g_matSlot[i]) n++; mat_drop(i); }
  if (g_matProtoH && x_gchandle_free) x_gchandle_free((P)g_matProtoH);
  g_matProtoH = 0;
  g_matProto = 0;
  g_matReady = 0;
  g_matSetupFailMs = 0;
  g_shaderName[0] = 0;
  g_tintLogged = 0;
  g_matDeadLog = 0;
  if (n) elog("mat: reset %d slot(s) (%s) - rebuild for this scene", n, why);
}

static void tint(P go, int slot) {
  P rend, mat;
  if (!go || !g_rendType) return;
  rend = ((getcomp_t)RVA(R_GETCOMP))(go, g_rendType, 0);
  if (!rend) return;
  ((set_int1_t)RVA(R_REND_SHADOW))(rend, 0, 0);      /* no shadows */
  mat = mat_for(slot);
  if (mat && !mat_alive(mat)) { mat_drop(slot); g_matReady = 0; mat = mat_for(slot); }
  if (mat) {
    ((set_shmat_t)RVA(R_REND_SETSM))(rend, mat, 0);
    if (!g_tintLogged) {
      char mn[96], sn[96];
      P sh = ((get_shader_t)RVA(R_MAT_GETSH))(mat, 0);
      str_ascii(((get_name_t)RVA(R_OBJ_NAME))(mat, 0), mn, sizeof(mn));
      if (sh) str_ascii(((get_name_t)RVA(R_OBJ_NAME))(sh, 0), sn, sizeof(sn)); else strcpy(sn, "<null>");
      elog("tint: slot=%d material='%s' shader='%s'", slot, mn, sn);
      g_tintLogged = 1;
    }
    return;
  }
  mat = ((get_mat_t)RVA(R_REND_GETMAT))(rend, 0);
  if (mat) ((set_col_t)RVA(R_MAT_SETCOL))(mat, *col_of(slot), 0);
}

P spawn_vis(V3 p, float s, int slot) {
  if (ucf_user_mode()) return 0;
  P go, tr, col;
  V3 sc = { s, s, s }, up = { p.x, p.y + 0.45f, p.z };
  /* 2026-11-26：不再看 g_vis —— 球一律建出来，显隐统一交给 mk_vis_apply（Ctrl+V 且 Ctrl+0）。
   * 以前 Ctrl+0 关着时放的点根本没有球，之后再打开也变不出来，只能重进图。 */
  go = ((create_prim_t)RVA(R_GOCREATE))(0, 0);
  if (!go) return 0;
  /* layer must be inside Camera.cullingMask (measured 0x1f3 - layer 2 "Ignore
   * Raycast" is NOT included, which made phase-1 markers invisible) */
  ((set_layer_t)RVA(R_SETLAYER))(go, 0, 0);
  tr = get_tr(go);
  if (tr) {
    ((set_scale_t)RVA(R_SET_SCALE))(tr, sc, 0);
    ((set_pos_t)RVA(R_SET_POS))(tr, up, 0);
  }
  if (g_colType) {
    col = ((getcomp_t)RVA(R_GETCOMP))(go, g_colType, 0);
    if (col) ((destroy_t)RVA(R_DESTROY))(col, 0);
  }
  tint(go, slot);
  return go;
}

/* --- readers ------------------------------------------------------------ */
P static_obj(P cls, const char* field) {
  P f, v = 0;
  if (!cls || !x_class_get_field_from_name) return 0;
  f = x_class_get_field_from_name(cls, field);
  if (!f) return 0;
  x_field_static_get_value(f, &v);
  return v;
}
int list_n(P l) { return l ? *(int*)((char*)l + 0x0C) : 0; }
P list_items(P l) { return l ? *(P*)((char*)l + 0x08) : 0; }
static void cls_memo_put(P k) {
  static int rot;
  g_clsMemo[rot++ & 7] = k;
}
int obj_klass_ok(P o) {
  P k = 0;
  int i;
  if (!o) return 1;                        /* null 合法 */
  if (!safe_rd((const void*)o, &k, 4)) return 0;
  for (i = 0; i < 8; i++) if (g_clsMemo[i] == k) return 1;
  if (!looks_like_class(k)) return 0;
  cls_memo_put(k);
  return 1;
}

/* 用 il2cpp 自己的元数据核对 List<T> 的字段偏移，别靠猜。
 * FieldInfo{name@0, type@4, parent@8, offset@0xc, token@0x10} */
int field_off(P cls, const char* name) {
  P f;
  if (!cls || !x_class_get_field_from_name) return -1;
  f = x_class_get_field_from_name(cls, name);
  if (!f) return -1;
  return *(int*)((char*)f + 0xC);
}

P field_type_class(P cls, const char* name) {
  P f, ty;
  if (!cls || !x_class_get_field_from_name || !x_class_from_il2cpp_type) return 0;
  f = x_class_get_field_from_name(cls, name);
  if (!f) return 0;
  ty = *(P*)((char*)f + 4);              /* FieldInfo.type */
  return ty ? x_class_from_il2cpp_type(ty) : 0;
}

/* 类名：走 il2cpp 自己的 type_get_name，不猜字段偏移 */
const char* type_name(P klass) {
  static char buf[160];
  char* s;
  if (!klass || !x_class_get_type || !x_type_get_name) return "?";
  s = x_type_get_name(x_class_get_type(klass));
  if (!s) return "?";
  strncpy(buf, s, sizeof buf - 1);
  buf[sizeof buf - 1] = 0;
  if (x_free) x_free(s);
  return buf;
}
/* A destroyed UnityEngine.Object keeps its managed wrapper but clears
 * m_CachedPtr (+0x8).  Calling GetComponent/GetPosition on it raises a
 * managed MissingReferenceException.  There is no managed catch here, so
 * IL2CPP calls abort() -> the "Microsoft Visual C++ Runtime Library"
 * dialog.  This happens right after a scene change, when SpareAreaList /
 * SpareList_BL/GR still hold components from the previous level. */
P comp_tr(P comp) {
  if (!uobj_live(comp)) return 0;
  return ((get_tr_t)RVA(R_COMP_TR))(comp, 0);
}
int comp_pos(P comp, V3* out) {
  P tr;
  if (!comp || !mem_ok(comp, 0x10)) return 0;
  tr = comp_tr(comp);
  if (!tr || !mem_ok(tr, 0x10) || !uobj_live(tr)) return 0;
  /* 组件表里可能混进「根本不是 Component」的指针：拿到的 tr 不是 Transform 类，
   * 再调 GetPosition 就崩在 UnityPlayer 里（沙漠要塞那次）。这里直接拦掉。 */
  if (g_trKlass && *(P*)tr != g_trKlass && *(P*)tr != g_trBaseKlass) { g_badTr++; return 0; }
  ((get_pos_t)RVA(R_GET_POS_INJ))(tr, out, 0);
  return 1;
}

/* 场景切换时游戏自己的静态组件表（SpareAreaList / SpareList_BL/GR / MapManager）
 * 里还挂着上一张图的组件；元素被销毁甚至被别的分配覆盖后，读出来的根本不是对象。
 * 2026-11-17 10:58 那次就是这么崩的：SpareAreaList[0] 读出来是 0x43ef6323
 * （一个 float 478.77），当成 Component 传给 Component.get_transform，
 * 崩在 UnityPlayer.dll+0x755e86。所以列表里的元素逐个校验 klass。 */
int obj_is(P o, P cls) {
  if (!o || !cls) return 0;
  if (!mem_ok(o, 0x10)) return 0;
  return *(P*)o == cls;
}

/* ---- on-screen mode hint ------------------------------------------------ */
P mk_text_ui(P canvasTr, const char* name, float ax, float ay, float px, float py,
                    float x, float y, float w, float h, int fs) {
  P go, comp, tr;
  V2 v;
  /* 2026-12-04 闪退（ucf_mod+0xCFF0，调用链 area_label_tick -> mk_text_ui）：
   * 换图那一瞬 Text 类型 / GameObject / Transform / 字体有一个是空的或已销毁，
   * 以前直接往下写 RectTransform 就是空指针写，游戏直接消失。
   * 现在每一步都先确认活着；任何一步不成立就返回 0，让调用方下一帧再试。 */
  if (!g_textType || !x_object_new) return 0;
  go = new_go(name);
  if (!go || !uobj_live(go)) return 0;
  comp = ((addcomp_t)RVA(R_ADDCOMP))(go, g_textType, 0);
  if (!comp || !uobj_live(comp)) return 0;
  tr = get_tr(go);
  if (!tr || !uobj_live(tr)) return 0;
  if (canvasTr && uobj_live(canvasTr)) ((set_parent_t)RVA(R_SET_PARENT))(tr, canvasTr, 0, 0);
  v.x = ax; v.y = ay; ((set_v2_t)RVA(R_RT_AMIN))(tr, v, 0);
  v.x = ax; v.y = ay; ((set_v2_t)RVA(R_RT_AMAX))(tr, v, 0);
  v.x = px; v.y = py; ((set_v2_t)RVA(R_RT_PIVOT))(tr, v, 0);
  v.x = x;  v.y = y;  ((set_v2_t)RVA(R_RT_APOS))(tr, v, 0);
  v.x = w;  v.y = h;  ((set_v2_t)RVA(R_RT_SDELTA))(tr, v, 0);
  if (g_guiFont && uobj_live(g_guiFont))
    ((set_font_t)RVA(R_TEXT_SETFONT))(comp, g_guiFont, 0);
  ((set_int1_t)RVA(R_TEXT_SETSIZE))(comp, fs, 0);
  ((set_int1_t)RVA(R_TEXT_ALIGN))(comp, 0, 0);
  ((set_int1_t)RVA(R_TEXT_HOVER))(comp, 1, 0);
  ((set_int1_t)RVA(R_TEXT_VOVER))(comp, 1, 0);
  ((set_int1_t)RVA(R_GRAPHIC_RAY))(comp, 0, 0);
  ((set_col_t)RVA(R_GRAPHIC_COL))(comp, COL_WHITE, 0);
  return comp;
}

/* 选一个真的带中文字形的字体。
 * 2026-11-16：原来直接拿 FindObjectOfType(Text) 的第一个字体，常常拿到
 * FPS/数字字体，图例和菜单的中文标签全被吞掉，屏幕上只剩 "00000000" 和 "|++|"。
 * 这里遍历场景里所有 UGUI Text 的字体，用 Font.HasCharacter('中') 验证。 */
P find_cjk_font(void) {
  P arr;
  int n, i, j;
  static const unsigned short probe[] = { 0x4E2D, 0x56FD, 0x7684, 0x623F, 0x95F4 };
  if (!g_textType) return 0;
  arr = ((find_objs_t)RVA(R_FINDOBJS))(g_textType, 1, 0);
  if (!arr) return 0;
  n = *(int*)((char*)arr + 0x0C);
  if (n > 600) n = 600;
  for (i = 0; i < n; i++) {
    P t = *(P*)((char*)arr + 0x10 + i * 4);
    P font;
    if (!t || !uobj_live(t)) continue;
    font = ((get_font_t)RVA(R_TEXT_GETFONT))(t, 0);
    if (!font || !uobj_live(font)) continue;
    for (j = 0; j < (int)(sizeof(probe) / sizeof(probe[0])); j++) {
      if (((has_char_t)RVA(R_FONT_HASCHAR))(font, probe[j], 0)) {
        elog("ui: cjk font %p from Text #%d (probe U+%04X)", font, i, probe[j]);
        return font;
      }
    }
  }
  elog("ui: no cjk font among %d Text objects", n);
  return 0;
}

/* 守卫区 / 守卫点：现造要补的字段（2026-11-25 修「加守卫点」闪退）------
 * 细节见文件头那段说明。要点：数组先补成空数组/至少 1 个 zoom 方向，再 Init，
 * 最后把点挂进 area.posList；守卫区等第一个点挂好再激活。 */
P vec3_arr_new(const V3* v, int n) {
  P a;
  if (!x_array_new || !g_vec3Cls) return 0;
  if (n < 0) n = 0;
  a = x_array_new(g_vec3Cls, (unsigned)n);
  if (a && v && n > 0) memcpy((char*)a + 0x10, v, (size_t)n * 12);
  return a;
}

/* 守卫区里的两个 Vector3[]：entrancePos@0x0C / escapePos@0x1C。
 * 游戏只读数组，不帮我们扩容；菜单加点时自己重建数组（保留旧元素 + 新点）。 */
int vec3_arr_count(P arr) {
  int n;
  if (!arr || !mem_ok(arr, 0x10)) return 0;
  n = *(int*)((char*)arr + 0x0C);
  if (n < 0 || n > 4096) return 0;
  if (n && !mem_ok((char*)arr + 0x10, (size_t)n * 12)) return 0;
  return n;
}

int vec3_arr_push(P comp, int off, const V3* p) {
  P old, na;
  V3* buf;
  int n, i;
  if (!comp || !p || !mem_ok(comp, off + 4)) return 0;
  old = *(P*)((char*)comp + off);
  n = vec3_arr_count(old);
  buf = (V3*)malloc(sizeof(V3) * (size_t)(n + 1));
  if (!buf) return 0;
  for (i = 0; i < n; i++) buf[i] = *(V3*)((char*)old + 0x10 + i * 12);
  buf[n] = *p;
  na = vec3_arr_new(buf, n + 1);
  free(buf);
  if (!na) return 0;
  *(P*)((char*)comp + off) = na;
  return 1;
}

int vec3_arr_remove(P comp, int off, const V3* p) {
  P old, na;
  V3* buf;
  int n, i, k = 0, found = -1;
  if (!comp || !p || !mem_ok(comp, off + 4)) return 0;
  old = *(P*)((char*)comp + off);
  n = vec3_arr_count(old);
  if (n <= 0) return 0;
  for (i = 0; i < n; i++) {
    V3 v = *(V3*)((char*)old + 0x10 + i * 12);
    float dx = v.x - p->x, dy = v.y - p->y, dz = v.z - p->z;
    if (dx * dx + dy * dy + dz * dz <= 0.0025f) { found = i; break; }   /* 5 cm */
  }
  if (found < 0) return 0;
  if (n == 1) {
    na = vec3_arr_new(0, 0);
    if (!na) return 0;
    *(P*)((char*)comp + off) = na;
    return 1;
  }
  buf = (V3*)malloc(sizeof(V3) * (size_t)(n - 1));
  if (!buf) return 0;
  for (i = 0; i < n; i++) {
    if (i == found) continue;
    buf[k++] = *(V3*)((char*)old + 0x10 + i * 12);
  }
  na = vec3_arr_new(buf, n - 1);
  free(buf);
  if (!na) return 0;
  *(P*)((char*)comp + off) = na;
  return 1;
}

/* 就地平移 Vector3[] 的元素（入口 / 逃跑点是世界坐标，整体移动区时必须一起挪）。
 * 只改 float 元素，不重建数组、也不写托管引用，不需要 GC 写屏障。 */
int vec3_arr_shift(P comp, int off, const V3* d) {
  P arr;
  V3* v;
  int n, i;
  if (!comp || !d || !mem_ok(comp, off + 4)) return 0;
  arr = *(P*)((char*)comp + off);
  n = vec3_arr_count(arr);
  if (n <= 0) return 0;
  v = (V3*)((char*)arr + 0x10);
  for (i = 0; i < n; i++) {
    v[i].x += d->x;
    v[i].y += d->y;
    v[i].z += d->z;
  }
  return n;
}

int list_count(P l) {
  int n;
  if (!l || !mem_ok(l, 0x14)) return -1;
  n = *(int*)((char*)l + 0x0C);
  return (n < 0 || n > 200000) ? -1 : n;
}

static int list_has(P l, P item) {
  int i, n = list_count(l);
  P items = list_items(l);
  if (n <= 0 || !items || !mem_ok((char*)items + 0x10, (size_t)n * 4)) return 0;
  for (i = 0; i < n; i++) {
    unsigned tmp = 0;
    memcpy(&tmp, (char*)items + 0x10 + i * 4, 4);   /* 4 字节读：别信宽写，见 purge 注释 */
    if ((P)tmp == item) return 1;
  }
  return 0;
}

/* 用游戏自己的 List<T>.Add 挂对象。exc 传非空指针 -> 托管异常变成返回值，
 * 不会一路 terminate 成闪退。 */
int list_add_via(P madd, P l, P item, const char* tag) {
  void* args[1];
  P exc = 0;
  if (!madd || !l || !item || !x_runtime_invoke) { elog("%s: List.Add 不可用", tag); return 0; }
  if (list_has(l, item)) return 1;                   /* 已经在里面就别重复挂 */
  args[0] = item;
  x_runtime_invoke(madd, l, args, &exc);
  if (exc) { elog("%s: List.Add 抛异常（已吞掉）", tag); return 0; }
  return 1;
}
