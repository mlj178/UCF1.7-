/* ucf.h - ucf_mod 插件内部共享头（editor.c 拆分后的唯一声明面）
 *
 * 三部分，顺序固定：
 *   1. 原 editor.c 顶部那段类型 / 宏 / RVA 地址表 / 静态原型，原样搬过来
 *   2. 跨文件函数的原型（按定义自动补齐，防隐式声明）
 *   3. 共享状态的 extern（定义集中在 ed_state.c，一个变量只落两处）
 *
 * 规则：本文件只放声明。只在一个模块里用的函数不进这里，留在各自的 .c 顶部。
 */
#pragma once

#include <windows.h>
#include <stdio.h>
#include <string.h>
#include <stdarg.h>
#include <stdlib.h>
#include <math.h>

#include "cfg.h"
#include "ucf_api.h"   /* P / V3 / V2 / COL 与 il2cpp 统一绑定表 */



#define MAXM      600
#define MAX_AID   64
#define DEL_RADIUS 3.0f

/* 原生底图快照：切包 / 回正式版时把 PointGraph 还原成进图时的样子。
 * 连接按 nodeIndex 存（不存 PointNode 指针），场景重建后也不会指到旧对象。 */
typedef struct { unsigned char walk; V3 pos; int cn; unsigned char* conn; } NAVBASENODE;

/* 路点图编辑（定义在文件后半段，这里提前声明给 ed_init/editor_on_scene 用） */
typedef struct {
  int kind; int dir; V3 a, b;      /* dir: 0 双向 / 1 A->B / 2 B->A */
  float jspeed;                    /* 跳链 needSpeed（-1 = 用默认 0） */
  float jacc;                      /* 跳链 accuracy（-1 = 用默认 0.0，不做方向要求） */
  int   jdir;                      /* 跳链 direction: 0 = B-A 归一化 / 1 = 正上 / 2 = 前上 */
  /* 蹲（2026-11-27）：录制结算出来的「这一跳要蹲」。
   * jct0 / jct1 = 空中开始 / 结束蹲（相对起跳秒，-1 = 没蹲 / 蹲到落地）；
   * jctb = 起跳那一帧是否蹲着；jctb < 0 = 老文件没有这三列（未知）。 */
  float jct0, jct1;
  int   jctb;
  /* 撤销步号：一次用户动作（放一个点 / 连一条边 / 贴一次地）里的条目同号。
   * 2026-11-26：以前「撤销一步」只弹一条记录，加点 + 自动连边是两条、跳点是三条，
   * 用户按一次撤销只看到一半变化（甚至只弹掉一条没有可见效果的 jump add），
   * 以为撤销坏了。现在一次动作整组反做。0 = 读盘的旧条目（没有组，一次撤一条）。 */
  int   grp;
  /* 蹲走（2026-12-03）：node add 的第 5 列。1 = 这个点是录制时蹲着走过来的，
   * 人机路过要蹲（见 ed_sample.c 的 crouch_walk_tick）；0 = 普通点，老文件没有第 5 列也是 0。
   * 只对 NADD 有意义 —— 删点 / 边 / 跳链都用不到它。 */
  int   crouch;
} NAVED;
/* 点图编辑的种类（NAVED.kind）。定义放前面：del_index / 撤销记录都要用。 */
#define NADD 1     /* node add */
#define NDEL 2     /* node del */
#define EADD 3     /* edge add */
#define EDEL 4     /* edge del */
#define JADD 5     /* jump add：进图套完点和边后建 Bot_JumpLink（跳箱 / 上下层） */
#define NMOVE 6    /* 贴地：a = 原坐标，b = 新坐标（会话级，不落盘） */
#define NPOPADD 7  /* 删掉「本次会话里加的点」：a = 坐标，dir = g_drop 槽位 */
#define NMOVEP 8   /* node move：a = 原坐标，b = 新坐标（落盘；keep 包改原生点靠它） */
#define NAV_ED_MAX 65536  /* 2026-12-19：走图会持续把多段并进一张图，8192 在沙漠灰第二段就满。单条无向边只存一行；65536 给累积路线留足余量。 */
#define NAV_MAXN 20000
/* 删掉「本次会话里加的点」时从清单摘掉的条目：撤销要把它们原样补回去。
 * 条目顺序 = 原来的 node add + 相关边，补回清单后重套/落盘行为不变。 */
#define NAVDROP_MAX 64
#define NAVDROP_SLOTS 8
typedef struct { int step; int n; NAVED e[NAVDROP_SLOTS]; } NAVDROP;
/* 本次进图已经建过的跳链（起终点坐标）：重套包时只补新建的，不整批重建。
 * Bot_JumpLink 组件删不掉，重复建会「一图多条」。 */
#define JSEEN_MAX 128
#define TOAST_MS 3000
#define TOAST_Y  90.0f
#define TOAST_MS_OK  1600
#define TOAST_MS_ERR 3000

#define RVA(x) ((void*)((char*)g_ga + (unsigned)(x)))

#define R_GOCREATE    0x331AF0
#define R_ADDCOMP     0x331A90
#define R_NL_APPLY    0x5E4390   /* Pathfinding.NodeLink.Apply：用 GetNearest 连两端 */
#define R_GETCOMP     0x331C10
#define R_CTOR_STR    0x331EA0
#define R_GET_TR      0x332010
#define R_SETACTIVE   0x331CF0
#define R_SET_ENABLED 0x3253E0   /* Behaviour.set_enabled(bool)            */
#define R_SETLAYER    0x332040
#define R_GETGO       0x32CEB0
#define R_SET_POS     0x3F4840
#define R_GET_POS_INJ 0x3F4280
#define R_SET_EULER   0x3F44F0   /* Transform.set_eulerAngles(Vector3)     */
#define R_PL_SETCLIMB 0xB56700   /* Player.set_climbStair(Transform)       */
#define R_PV_CLEARGRAV 0xB153F0  /* PlayerVelocity.ClearGravity()          */
#define R_TDIR_INJ    0x3F3B70
#define R_SET_SCALE   0x3F4730
#define R_SET_PARENT  0x3F3AB0
#define R_CAM_MAIN    0x328310
#define R_DESTROY     0x4E9210
#define R_IS_TRIGGER  0xAB86E0
#define R_RAYCAST     0xABB0A0
#define R_POS_INIT    0xB30E80
/* phase 2: colours + HUD */
#define R_REND_GETMAT  0x3E4BE0   /* Renderer.get_material  (instanced)      */
#define R_REND_SHADOW  0x3E50C0   /* Renderer.set_shadowCastingMode(enum)    */
#define R_MAT_HASPROP  0x4E1830   /* Material.HasProperty(string)            */
#define R_MAT_SETCOL_S 0x4E18D0   /* Material.SetColor(string, Color)        */
#define R_MAT_SETCOL   0x4E25C0   /* Material.set_color(Color)               */
#define R_CANVAS_MODE  0xAC6D10   /* Canvas.set_renderMode                   */
#define R_CANVAS_SORT  0xAC6DB0   /* Canvas.set_sortingOrder                 */
#define R_TEXT_GETFONT 0x9621D0
#define R_FONT_HASCHAR 0xAC7E00   /* Font.HasCharacter(char) —— 字体到底有没有中文字形 */
#define R_TEXT_SETFONT 0x9629D0
#define R_TEXT_SETTEXT 0x962CE0
#define R_TEXT_SETSIZE 0x962930
#define R_TEXT_ALIGN   0x9628E0
#define R_TEXT_HOVER   0x962AF0
#define R_TEXT_VOVER   0x962DA0
#define R_GRAPHIC_COL  0x321260   /* Graphic.set_color(Color)                */
#define R_GRAPHIC_RAY  0x321340   /* Graphic.set_raycastTarget(bool)         */
#define R_RT_AMIN      0x4F4AB0
#define R_RT_AMAX      0x4F4A50
#define R_RT_PIVOT     0x4F5030
#define R_RT_APOS      0x4F4B90
#define R_RT_SDELTA    0x4F5090
#define R_FINDOBJ      0x4E95A0   /* Object.FindObjectOfType(Type, bool)     */
#define R_RES_BUILTIN  0x3E5530   /* Resources.GetBuiltinResource(Type,str)  */
#define R_MAT_GETSH   0x4E2590   /* Material.get_shader                     */
#define R_SHADER_FIND 0x3E8A70   /* Shader.Find(string)                     */
#define R_MAT_CTOR_SH 0x4E21F0   /* Material..ctor(Shader)                  */
#define R_MAT_CTOR_MT 0x4E2170   /* Material..ctor(Material source)         */
#define R_REND_GETSM  0x3E4C40   /* Renderer.get_sharedMaterial             */
#define R_REND_SETSM  0x3E4CA0   /* Renderer.set_sharedMaterial             */
#define R_OBJ_NAME    0x4EA1B0   /* Object.get_name                         */
/* phase 3: real-graph visualizer */
#define R_COMP_TR     0x32CF40   /* Component.get_transform                 */
#define R_W2S_INJ     0x327EE0   /* Camera.WorldToScreenPoint_Injected      */
#define R_W2S         0x327F70   /* Camera.WorldToScreenPoint(Vector3)      */
#define R_SPR_INJ     0x327AD0   /* Camera.ScreenPointToRay_Injected        */
#define R_SCREEN_W    0x3E6820   /* Screen.get_width                        */
#define R_SCREEN_H    0x3E6800   /* Screen.get_height                       */
#define R_FINDOBJS    0x4E9620   /* Object.FindObjectsOfType(Type,bool)     */
#define R_TIME_GET    0x3F2540   /* UnityEngine.Time.get_time() -> float     */
#define R_MESH_CTOR   0x4E8030   /* Mesh..ctor()                            */
#define R_MESH_VERTS  0x4E8510   /* Mesh.set_vertices(Vector3[])            */
#define R_MESH_TRIS   0x4E8420   /* Mesh.set_triangles(int[])               */
#define R_MESH_VCOUNT 0x4E82C0   /* Mesh.get_vertexCount() */
#define R_MESH_GTRI   0x4E8230   /* Mesh.get_triangles() -> int[] */
#define R_MESH_BOUNDS 0x4E6F50   /* Mesh.RecalculateBounds()                */
#define R_MF_SETMESH  0x4E62A0   /* MeshFilter.set_mesh(Mesh)               */

typedef unsigned char (*raycast_t)(V3, V3, void*, float, int, void*);
typedef void (*ctor_str_t)(P, P, void*);
typedef P    (*get_tr_t)(P, void*);
typedef P    (*get_go_t)(P, void*);
typedef void (*set_pos_t)(P, V3, void*);
typedef void (*get_pos_t)(P, V3*, void*);
typedef void (*tdir_t)(P, V3*, V3*, void*);
typedef void (*set_parent_t)(P, P, unsigned char, void*);
typedef void (*set_scale_t)(P, V3, void*);
typedef void (*set_active_t)(P, unsigned char, void*);
typedef void (*set_layer_t)(P, int, void*);
typedef void (*set_trigger_t)(P, unsigned char, void*);
typedef void (*destroy_t)(P, void*);
typedef P    (*create_prim_t)(int, void*);
typedef P    (*addcomp_t)(P, P, void*);
typedef P    (*getcomp_t)(P, P, void*);
typedef P    (*cam_main_t)(void*);
typedef void (*pos_init_t)(P, P, void*);
typedef P    (*get_mat_t)(P, void*);
typedef void (*set_int1_t)(P, int, void*);
typedef unsigned char (*has_prop_t)(P, P, void*);
typedef void (*set_col_s_t)(P, P, COL, void*);
typedef void (*set_col_t)(P, COL, void*);
typedef P    (*find_obj_t)(P, unsigned char, void*);
typedef P    (*builtin_t)(P, P, void*);
typedef void (*set_txt_t)(P, P, void*);
typedef P    (*get_font_t)(P, void*);
typedef unsigned char (*has_char_t)(P, unsigned short, void*);
typedef void (*set_font_t)(P, P, void*);
typedef void (*set_v2_t)(P, V2, void*);
typedef P    (*get_name_t)(P, void*);
typedef P    (*get_shader_t)(P, void*);
typedef P    (*shader_find_t)(P, void*);
typedef void (*ctor_sh_t)(P, P, void*);
typedef void (*ctor_mat_t)(P, P, void*);
typedef P    (*get_shmat_t)(P, void*);
typedef void (*set_shmat_t)(P, P, void*);
typedef void (*w2s_t)(P, V3*, int, V3*);
typedef V3   (*w2s2_t)(P, V3, void*);
/* 屏幕中心射线 / 投影。IDA 0x10327AD0 确认签名（x86 cdecl，全是栈参）：
 *   void ScreenPointToRay_Injected(Camera*, Vector2* pos, int eye, Ray* ret, MethodInfo*)
 *   void WorldToScreenPoint_Injected(Camera*, Vector3* pos, int eye, Vector3* ret, MethodInfo*)
 * eye：MonoOrStereoscopicEye.Mono = 2。Ray 是 24 字节（origin 0x0 / direction 0xC），
 * 走 out 指针返回 —— 别按结构体返回值调，x86 上那是另一套约定。 */
typedef struct { V3 o, d; } RAY;
typedef void (*spr_t)(P, V2*, int, RAY*, void*);
typedef void (*w2s_inj_t)(P, V3*, int, V3*, void*);
typedef int  (*screen_dim_t)(void*);   /* Screen.get_width/height(const MethodInfo*) */
typedef P    (*find_objs_t)(P, unsigned char, void*);
typedef void (*mesh_ctor_t)(P, void*);
typedef void (*mesh_arr_t)(P, P, void*);
typedef void (*mesh_1_t)(P, void*);
typedef void (*mf_setmesh_t)(P, P, void*);

typedef struct {
  int type;     /* MT_*: 1 crouch 2 nanopos 3 area 4 jumplink 5 tag */
  V3  p;
  int aid;
  int parent;
  int prm;
  float yaw;    /* 朝向（度，0=北 90=东，与朝向工具同一套；YAW_NONE = 未知） */
  int always;   /* 蹲守点：0=普通（遇敌结束），1=常驻（原生 Bot_CrouchPos.always=true） */
  P   go;
  P   comp;
  P   vis;
} MK;

#define CLIMB_MAX      16
#define CLIMB_MAX_NODE 48

/* 梯子：插件托管的攀爬体积。p = 底部中心，refTr 在顶部中心。
 * nodeIdx/nodePos 是运行时生成的点图节点；不写进点图草稿。
 * anchorBot/Top = 接地点节点下标，-1 = 没接上。 */
typedef struct {
  int   live;          /* 节点已生成 */
  int   pending;       /* 等点图就绪 */
  int   tried;         /* 已经试过，别每 tick 刷日志 */
  int   id;            /* 1..CLIMB_MAX，显示用 */
  V3    p;             /* 底部中心 */
  float yaw;           /* 正面朝向（从梯子指向玩家），0=北 90=东 */
  float w, h, d;       /* 宽 / 高 / 厚 */
  float step;          /* 路点间距 */
  int   flags;         /* bit0 人机 / bit1 本地玩家 / bit2 自动接地点 */
  P     refGo;
  P     refTr;         /* 顶部中心参考 Transform */
  int   nodeIdx[CLIMB_MAX_NODE];
  V3    nodePos[CLIMB_MAX_NODE];
  int   nodeN;
  int   anchorBot, anchorTop;
  V3    anchorBotP, anchorTopP;
} CLIMB;

/* 梯子撤销记录（2026-12-12）：和点图 / 标记共用步号 g_edStep，按步号比较先后。
 * 只存能落盘的那几个字段；refGo / refTr / 节点链不进快照，撤销时按快照重建。
 *   CED_ADD：a 为空，b = 新建后的状态
 *   CED_DEL：a = 删除前的状态，b 为空
 *   CED_CHG：a = 改前，b = 改后（宽 / 高 / 厚 / 朝向 / 移动 / 影响对象）
 * 梯子节点不写点图草稿，所以撤销梯子只动 g_climb 的一个槽位，不生成 node add/del。 */
#define CLIMB_ED_MAX 64
#define CED_ADD 1
#define CED_DEL 2
#define CED_CHG 3
typedef struct {
  V3    p;                 /* 底面中心 */
  float yaw, w, h, d, step;
  int   flags;
} CLIMB_SNAP;
typedef struct {
  int step;                /* g_edStep */
  int kind;                /* CED_ADD / CED_DEL / CED_CHG */
  int slot;                /* g_climb 槽位（0..CLIMB_MAX-1） */
  int id;                  /* 提示用；恢复时换了槽，id 跟着变 */
  CLIMB_SNAP a, b;
} CED;

/* 标记类型（g_mk[].type）。删除标记按这些值分支出 1-5 项：
 * 守卫点就在守卫区那个 3 m 框里，只按"准星最近"挑很容易删错对象。 */
#define MT_CROUCH  1
#define MT_NANOPOS 2
#define MT_AREA    3
#define MT_JUMP    4
#define MT_TAG     5
#define MT_SPAWN_BL 6   /* 出生点：MapManager.SP_BL（幽灵 / 潜伏者） */
#define MT_SPAWN_GR 7   /* 出生点：MapManager.SP_GR（保卫者 / 人类） */
#define MT_SPAWN_NT 8   /* 出生点：MapManager.SP_Netural（中立；个人竞技全员用它） */
#define MT_ENTRY   9    /* 守卫区入口点：Bot_NanoGuardArea.entrancePos（只做张望方向） */
#define MT_ESCAPE  10   /* 守卫区逃跑点：Bot_NanoGuardArea.escapePos（被压时跑的落点） */
#define MT_REDBOX  11   /* 升级箱点位：MapManager.SP_RedBox（幽灵方，62 s 掉） */
#define MT_BLUEBOX 12   /* 升级箱点位：MapManager.SP_BlueBox（人类方，91 s 掉） */
#define MT_CLIMB   13   /* 梯子：插件托管攀爬体积（不是原生 ClimbArea tag） */

/* 梯子页动作（ed_menu.c -> climb_menu_action） */
#define C_NEW   0
#define C_W     1
#define C_H     2
#define C_D     3
#define C_YAW   4
#define C_MOVE  5
#define C_LINK  6
#define C_WHO   7
#define C_DEL   8

#define WP_BRUSH_N 13   /* 笔刷总数（0 普通 / 1-5 点位类，2=蹲守红球 / 6-8 三种出生点 / 9-10 红蓝箱 / 11=蹲守蓝球 / 12=蹲守黄球中立） */
/* 蹲守点三个菜单项各带一种球色；颜色由选中的菜单项（笔刷）直接决定，不读玩家或人机的实时阵营：
 *   红球 = 槽 1（CROUCH_BALL_RED），同时写 Bot_CrouchPos.team=0 进 SpareList_BL 给人机用；
 *   蓝球 = 槽 11（CROUCH_BALL_BLUE），同时写 team=1 进 SpareList_GR；
 *   黄球 = 槽 14（CROUCH_BALL_NEUTRAL），写原生 Team.Neutral=2；原生名单仍把它收进 SpareList_BL。 */
#define WP_BRUSH_CROUCH_RED  2
#define WP_BRUSH_CROUCH_BLUE 11
#define WP_BRUSH_CROUCH_NEUTRAL 12
#define CROUCH_BALL_RED  1
#define CROUCH_BALL_BLUE 11
#define CROUCH_BALL_NEUTRAL 14
#define CROUCH_TEAM_BL 0
#define CROUCH_TEAM_GR 1
#define CROUCH_TEAM_NT 2
/* 删除「点位」页最后一项"任意"：只扫点位型标记，不含守卫区（区域单独一页）。
 * 老的无类型删除（游戏内 Delete / delete_nearest()）仍是 0 = 任意含区域。 */
#define MT_ANY_POINT (-2)

/* ---- 朝向：蹲守点 / 守卫点 -------------------------------------------------
 * 2026-11-27（用户要求「光显示一个球看不出方向」）：
 *   游戏里这两类点「站定后朝哪看」都存在 zoomPos（Vector3[]）：
 *     Bot_GuardPos.zoomPos@0x10（蹲守点 Bot_CrouchPos 继承同一个字段）
 *     Bot_NanoGuardPos.zoomPos@0x10
 *   原生数据已用 UnityPy 解场景核实：**是世界目标点**，不是单位向量
 *   （实测距离 7~53 m，例如 生化酒店 (-48.5, 5.4, -18.1)）；人机站在点位上朝它看。
 *   守卫区 Init() 还会把 area.entrancePos 并进每个守卫点的 zoomPos ——
 *   所以原生守卫点多数 zoomPos 是空的，实际张望方向来自入口点（实测 沙漠要塞 51 个里
 *   只有 2 个自带 zoomPos）。
 * 我们只存一个角度（度，0=北、90=东，和朝向工具同一套约定），
 * 写回游戏时换算成 p + dir*DIR_RANGE 的世界点（同高度 = 只定方向、不定俯仰）。
 * YAW_NONE = 没设过 / 读不到：画虚线 + 菜单写「未知」，绝不默认成 0° 骗人。 */
#define YAW_NONE   (-999.0f)
#define DIR_RANGE  10.0f     /* 写回游戏的视线长度（米）：只用来算方向 */
#define DIR_MAXN   3         /* 一个点多方向时最多画/记 3 个 */
/* zoomPos 读写（定义在 make_crouch 前面；read_nano / read_crouch 先用到） */
int write_zoom(P comp, const V3* p, float yaw);
int read_zoom(P comp, const V3* p, float* out, int cap);

/* ---- 出生点编辑（MapManager.SP_BL / SP_GR） --------------------------------
 * 出生点不是场景对象：场景里只有 MapManager.pointDic，Awake 时拆成
 * SP_BL/SP_GR 两个 SpawnPoint[]（元素 16 B = Vector3 + 朝向 float）。
 * 这里改的是运行时的数组，不写原图 —— 插件不在时游戏恢复原版。
 * 每张图的改动记在 markers.txt：
 *   spawn    <team> <x> <y> <z> <yaw>   用户新增的点
 *   spawndel <team> <x> <y> <z>         用户删掉的原生点（按坐标匹配）
 * 进图后 MapManager 就绪时按「原生 - 删除 + 新增」重建数组并写回字段。 */
#define MAX_SPAWN_ORIG 128
#define MAX_SPAWN_EDIT 64
/* 三个出生点数组都要能改（2026-11-27）：
 *   0 = SP_BL（潜伏者 / 生化幽灵）、1 = SP_GR（保卫者 / 生化人类）、
 *   2 = SP_Netural（中立；个人竞技全员 = Neutral，只读这个）。
 * 只改 0/1 的话，个人竞技里"加了出生点却没人出生"——游戏根本不读那两个数组。 */
#define SPAWN_TEAMS 3
typedef struct { V3 p; float yaw; } SPT;
int  spawn_hook_install(void);    /* 取点钩子（定义在出生点段） */
void spawn_preload(void);
/* 红/蓝升级箱点位注入状态（box_apply 用；换图时 reset_markers 清零） */
#define BOX_NATIVE_MAX 96
typedef struct { SPT n[BOX_NATIVE_MAX]; int nn; P written; P captured; } BOXSTATE;

/* ---- 标记 / 出生点的撤销记录（2026-11-26）--------------------------------
 * 「撤销一步」以前只管点图（PointNode / 连边 / 跳链）：蹲守点 / 守卫区 / 守卫点 /
 * 标签 / 出生点的增删一条都不进栈。放完点按撤销，撤掉的是很早以前的一条点图编辑，
 * 或者干脆弹出「nothing to undo」——用户看到的就是「撤销没反应」。
 * 这里单独记一份（和点图共用步号 g_edStep，按步号比较先后），
 * 撤销 = 反做最近那一步；标记重建走 load_file 用的同一套 make_* 函数。 */
#define MKE_MAX 96
#define MKE_ADD 1
#define MKE_DEL 2
#define MKE_MOVE 3     /* 整体移动守卫区：p = 旧中心，b = 新中心（按 aid 找回区） */
typedef struct {
  int step;      /* 撤销步号（和 NAVED.grp 同一套） */
  int kind;      /* MKE_ADD / MKE_DEL / MKE_MOVE */
  int type;      /* MT_CROUCH / MT_TAG / MT_AREA / MT_NANOPOS / MT_JUMP / MT_SPAWN_BL / MT_SPAWN_GR */
  V3  p;         /* 标记位置（出生点 = 出生点坐标） */
  V3  b;         /* 跳链落点 / 整体移动的新中心（其它类型为 0） */
  int aid, parent, prm;   /* MK 快照 */
  float yaw;     /* 出生点朝向 */
  int always;    /* 蹲守点：普通 0 / 常驻 1 */
  float jspeed, jacc;     /* 跳链参数（重建时带回去） */
  int jdir;
  int wasAdd;    /* 出生点：删掉的是「本次新增清单」里的点（1）/ 原生点（0） */
  int spawnIdx;  /* 出生点：在 g_spawnAdd 里的下标（wasAdd 时有效） */
} MKE;
void mke_note_add(int first);
void mke_note_del(const MK* m, const NAVED* jump);
void mke_note_spawn_add(int team, const SPT* s, int idx);
void mke_note_spawn_del(int team, const SPT* s, int wasAdd, int idx);

/* --- 最近日志环形缓冲：崩溃时回显最后几行到 ucf_mod.log ---------------- */
#define LOG_RING 24

/* 2026-11-26：给 elog 加 printf 格式检查。当天在日志里抓到一条参数少一个的调用
 * （`vis: … guard=%d …`：旧守卫删掉后计数器没了、格式串没跟着改），后面所有参数整体
 * 错位，badtr 打出垃圾值、还把野指针交给 %s 打印 —— 这种错不崩在写日志上也可能崩在
 * 别处，而且写得越久越难查。加上属性后 `-Wall` 会直接把这类调用点标出来。 */
void elog(const char* fmt, ...) __attribute__((format(printf, 1, 2)));

/* ---- 蹲跳驱动（2026-11-27）-------------------------------------------------
 * 录到的蹲跳落在 jump add 第 10~12 列（ct0 / ct1 / ctb）。进图建跳链时把
 * 「起点节点 + 空中起蹲时间」记进这张小表；之后每 ~100 ms 扫一遍人机，只要它
 * 已经在空中、而且 nextJumpStartNode 正是这条链的起点，就把 Bot.crouchEndTime
 * 顶到 now+0.6。游戏自己的 Bot.TryCrouch 每帧算
 *   SetCrouchState(crouchEndTime > Time.time)
 * 所以这里不直接调 SetCrouchState —— 直接调会和游戏每帧的判定打架（蹲住不放）。
 * 关掉：ucf_mod.json 里 "bot_crouchjump": false。
 * 2026-11-27 现场：风暴那道 6.7 m 缺口，人机 5 次全跳了，但都差 10~15 cm
 * 撞在台沿下沿滑到地面；玩家同一条弧线蹲着就上去了。 */
#define CJ_MAX 128

/* ---- 蹲走驱动（2026-12-03）--------------------------------------------------
 * 录制时 Ctrl 蹲着走的那段，落盘成 node add 的第 5 列（node add x y z 1）。
 * 进图套完点后 nav_apply_crouch 按坐标把这些点找出来、记下 GraphNode 指针；
 * 之后每 ~100 ms 扫一遍人机，只要它的 gNode_Nearset@0x88 / gNode_Next@0x8C
 * 是表里的节点，就把 Bot.crouchEndTime@0xF0 顶到 now+0.5。
 * 这和游戏自己的 Bot.TryCrouch 判据（节点 Tag == 1，CrouchArea）完全一样，
 * 但**不碰节点的 Tag** —— 那 5 个 bit 是 A* 的 tag penalty 和「标签区」(tag 7)
 * 共用的字段，改了会和它们打架。关掉：ucf_mod.json 里 "bot_crouchwalk": false。 */
#define CW_MAX 512

/* 2026-12-02 21:10：跳链两端节点单独记一份。射线过滤要问「这条边是不是跳链的
 * A->B 连接」—— 是的话即使中间是空也不能删，人机就是靠这条边被 A* 排成相邻，
 * 然后由 Bot_JumpLink 插跳跃段跳过去的（见 9689 那段注释）。 */
#define JP_MAX 256


/* ---------------- GC 根：把我们长期保存的托管对象钉住 --------------------
 * 2026-11-17 10:22 / 10:23 / 10:35 三次闪退都落在 GameAssembly.dll+0x1290b1/e1
 * （il2cpp 运行时读 obj->klass，然后 klass 是 0 —— Boehm 回收后的内存是清零的）。
 * 也就是说：有代码在用**已经被 GC 收掉的托管对象**。Boehm 只扫托管堆和线程栈，
 * 不扫 DLL 的 .data，所以 g_matSlot / g_cat *
 * g_visObj / g_nmObj 这些 C 静态指针必须自己做成 GC 根。
 *
 * 第一版（10:33）用的是「object[2048] + 一个 gchandle」，但 System.Object 找不到
 * （mscorlib 在程序集数组的未初始化尾巴后面，find_cls 的循环 break 掉了），
 * 日志里刷了十几行 "roots: no System.Object class" —— **等于一个都没钉住**，
 * 10:35 照样崩。现在改成每个对象一个 il2cpp_gchandle_new：一个句柄就是一个根，
 * 不依赖任何类的查找。
 * ---------------------------------------------------------------------- */
#define ROOTS_MAX 512
P find_cls(const char* ns, const char* name);   /* 定义在后面 */



/* ---- 采样会话：录制 / 采集共用一套采样器（2026-11-27）---------------------
 * 以前 rec_tick / trace_sample 是两份几乎逐行相同的实现（hz 闸门、里程、相机兜底、
 * 按键、跳跃结算各持一份），同时开会把同一帧采两遍、写两个文件、跳结算两个状态机。
 * 现在只有一个采样会话，录制和采集只是"会话类型"：
 *
 *   cmd=rec     kind=rec     ：控制台「录制」页，结束 → 复盘成点图（要选图选包）
 *   cmd=trace   kind=trace   ：控制台「诊断工具 → 日志采集」页，结束 → 只出日志 / 跳跃报告
 *
 * 采谁由 who=player|bots|all 决定（和功能无关）。**同一时刻只有一个写入者**：
 * ss_begin() 先把上一个会话收尾，所以控制台不再需要 stopall（命令仍保留兼容旧版）。
 * 录制的文件本来就是可分析的原始轨迹（同一格式），所以「忘了开采集」不用重录。
 *
 * 文件格式 ucf-trace/3（样本行和 2 版完全一样，header 多一个 who）：
 *   {"kind":"rec","schema":"ucf-trace/3","who":"player","hz":30,
 *    "t0":"2026-11-27 12:00:00","scene":"mp_x","map":"level1","label":"运输船",
 *    "pack":"...","fp":"...","src":"player","notes":"..."（字段表也在 header 里）}
 *   样本   {"t":12.345,"dt":0.033,"x":-52.8,"y":-16.59,"z":3.63,"g":1,"vy":0.02,"sp":0,"ct":0}
 *   人机   {"t":12.4,"k":"b","id":"0a1b2c3d","x":..,"y":..,"z":..,"spd":6.2,"act":".."}
 *   跳事件 {"t":12.9,"ev":"jump","a":[..],"b":[..],"h":..,"rise":..,"air":..,"v0":..,"run":..,"kind":"mount"}
 *   分段/场景 {"t":12.3,"ev":"cam"} / {"t":12.3,"ev":"scene","n":".."}；末行 end
 *
 * 2026-12-06：人机寻路路线单独一份日志（和上面的轨迹文件同目录、同时间戳，文件名多 _botroute）。
 * 采集页勾「同时采集人机寻路路线」才写，对象固定为全部活人机，不受 who 影响：
 *   header {"kind":"botroute","schema":"ucf-botroute/1","who":"bots","hz":2,
 *           "t0":"...","scene":"..","map":"..","label":"..","pack":"..","fp":"..",
 *           "fields":["t","id","x","y","z","n","path"],"notes":".."}
 *   样本   {"t":12.500,"id":"0a1b2c3d","x":..,"y":..,"z":..,"n":18,
 *           "path":[[x,y,z],...]}       n = Bot.path.vectorPath 点数，path = 折线
 *   末行   {"end":1,"t":42.0,"lines":840,"bots":12}
 * 轨迹和路线共用同一个会话时间原点（先落盘的那个采样器定），两份日志的 t 能直接对。
 *
 * 时间用 QueryPerformanceCounter（60 Hz 下 GetTickCount64 的 1 ms 粒度太粗）。
 * 坐标是玩家脚底（Player.characterContainer）；拿不到玩家对象就退回相机 + 眼高估算，
 * header 写 src=camera，分析端一眼能看出这份数据能不能当准。
 */
#define SS_REC       1
#define SS_TRACE     2
#define SS_SCHEMA    "ucf-trace/3"
#define SS_BOT_HZ    10
#define SS_BOTPATH_HZ      2
#define SS_BOTPATH_SCHEMA  "ucf-botroute/1"
#define SS_BOTPATH_MAX     128

typedef struct { V3 pos; int grounded; double vy; int ct; } PlSt;

/* 跳跃结算状态机：录制 / 采集各持一个实例（同一套判据：起跳看竖直速度，
 * 落地看游戏自己的 isGrounded）。
 * 2026-11-27 加蹲：ct0/ct1 是「空中开始 / 结束蹲」相对起跳的秒数（-1 = 没蹲 / 蹲到落地），
 * ctb = 起跳那一帧是不是已经蹲着。事件里带出去，复盘落盘进 jump add 的第 10~12 列。 */
typedef struct {
  FILE*  fp;
  int    air;                 /* 1 = 已起跳、等落地结算 */
  V3     prev;                /* 上一帧脚底（起跳点要从这里取） */
  int    hasPrev, grounded;   /* 上一帧有没有样本 / 在不在地面 */
  V3     a;                   /* 起跳点 */
  double t0, apex, v0, run, lastT;
  int    n, mount, gap, down, hop;
  double ct0, ct1;            /* 空中蹲的起止（相对起跳秒，-1 = 没有） */
  int    ctb, ctOn, prevCt;   /* 起跳时是否蹲着 / 空中现在蹲着 / 上一帧的蹲 */
} JumpRec;

/* 采样定时器（navfix.c 的 WM_TIMER 0xF3C1）：以前只在车测自由视角启动，所以
 * 正常游戏里只有 250 ms 心跳那 4 Hz。开始采样时借一次，停止时还掉（navfix 内部
 * 引用计数；没人在用时定时器关掉，不白耗 CPU）。
 * 借还只是「有机会采样」，真正的采样时刻由下面 ss_tick() 按 hz 闸门定 ——
 * 定时器快了不会被多记，游戏卡了也不会把样本挤成一串。 */
void navfix_hires_acquire(void);
void navfix_hires_release(void);
long navfix_hires_ticks(void);       /* WM_TIMER 到过的累计次数（自检用） */

/* ---- 会话状态（唯一一份） ---- */
typedef struct {
  FILE*  fp;
  char   path[MAX_PATH];
  int    on, paused;          /* 在采 / 暂停（暂停只对录制页开放，采集页没有按钮） */
  int    kind;                /* SS_REC / SS_TRACE（只影响 header 和日志） */
  int    hz;                  /* 玩家采样档位 */
  int    who;                 /* 1=玩家 2=人机 3=全部 */
  int    hdr, srcMode;        /* header 写没写 / 坐标来源（1=player 2=camera） */
  unsigned n;                 /* 玩家样本数 */
  unsigned bn;                /* 人机样本行数（只采人机时 n=0，报表要看 bn） */
  int    missed;              /* 调度落后 >0.5 s 的次数 */
  double dist, prevT, nextT, sceneT;
  V3     prev;
  int    hasPrev;
  P      obj;                 /* 上一帧的玩家对象（换图/重生会变，写一行 ev=cam 断段） */
  char   scene[64];
  char   meta[4][192];        /* map / label / pack / fp（navcmd 的 GBK 原文） */
  LARGE_INTEGER t0q, freq;
  long   tick0;               /* 开始采样时的定时器计数（算这次采到多少机会） */
  JumpRec jump;
  unsigned long long botNext; /* 人机采样闸门（SS_BOT_HZ） */
  /* 2026-12-06：人机寻路路线日志（独立文件，采集页单独一个开关） */
  FILE*  bfp;                 /* 0 = 本次会话不采路线 */
  char   bpath[MAX_PATH];
  int    bon, bhdr;           /* 要写 / header 已写 */
  int    t0set;               /* 会话时间原点已定：轨迹和路线共用一个，谁先采样谁定 */
  unsigned bpn;               /* 路线日志写了多少行 */
  int    bpbots;              /* 最近一次采到多少只人机 */
  unsigned long long bpNext;  /* 路线采样闸门（SS_BOTPATH_HZ） */
} SampleSess;


/* ---- 玩家状态读数（拿不到就退回相机 + 眼高估算）---- */
#define R_PL_ISMY     0xB55FD0        /* Player.get_isMyPlayer() -> bool          */
#define PL_CHAR_CONT  0x58            /* Transform characterContainer             */
#define PL_GROUNDED   0x70            /* bool isGrounded                          */
#define PL_VELDATA    0x90            /* PlayerVelocity* velData                  */
#define PV_VELOCITY   0x0C            /* Vector3 velocity（每小时 1 个 Vector3）   */

void map_name_from_minimap(char* out, int cap);   /* 定义在后面 */

/* ===================== graph visualizer: layers A-E ======================
 * Reads the real runtime data on the game main thread and renders it as
 * batched meshes + UGUI labels.  Nothing here feeds back into the AI.
 *
 *   A  A* PointGraph nodes / connections, Bot_JumpLink, PointNodeTagModifier
 *   B  Bot_CrouchPos (SpareList_BL/GR), Bot_GuardPos, Bot_GuardArea
 *   C  Bot_NanoGuardArea (SpareAreaList) + Bot_NanoGuardPos
 *   D  MapManager SP_BL / GR / Netural / SupplyBox / RedBox / BlueBox
 *   E  mode state (log only)
 * ------------------------------------------------------------------------- */
P navfix_point_graph(void);
P navfix_add_point_graph(void);   /* 纯面图：现场补一张 0 节点的 PointGraph */
P navfix_add_navmesh_graph(P mesh);        /* 2026-11-28 离线可走面：把 Mesh 挂成 NavMeshGraph */
int navfix_scan_navmesh(P graph);          /* 2026-11-28 离线可走面：单独扫图（异常可捕获） */
int navfix_replace_tile(P g, P vertsArr, P trisArr);  /* 兜底：直接把三角形塞进 tile */
void navfix_navmesh_reset(void);                     /* 换图：丢掉上一张图的自建面图 */
int navfix_pg_rescan(P pg, float maxDist);           /* 用 A* 自己的 Scan 按射线重建连接 */
int navfix_attach_graph(P g);
int navfix_detach_graph(P g);
int navfix_drop_navmesh(void);    /* 纯面图：grow 时把可走面摘掉，人机才走点图 */
int navfix_our_navmesh_ready(void);                    /* 2026-12-02 面网扫出节点才算就绪 */
P navfix_navmesh_graph(void);                          /* 2026-12-02 寻路探针：拿自建面图指针 */
P navfix_nearest_navmesh_node(const V3* p, float maxDist, float* outDist);
int navfix_connect_nodes(P a, P b, unsigned cost);     /* 跨图 AddConnection，双向调用 */
void navfix_pg_reset(void);
P navfix_astar(void);

#define VIS_MAXN    6000
#define VIS_MAXE    20000
#define VIS_MAXF    1400
#define VIS_NBMAX   2048
#define MB_MAXV     20000
#define MB_MAXI     70000
/* 进图后等多少帧再读游戏自己的组件表（SpareAreaList / SpareList_BL/GR …）。
 * 2026-11-17：沙漠要塞一进图就闪退（crash dump 显示停在 comp_pos -> UnityPlayer
 * 0x755e86）。这些静态表在换图瞬间还指着上一张图正在销毁的组件，读位置就是野指针。 */
#define VIS_SCENE_WAIT 90

#define K_NAREA   1
#define K_NPOS    2
#define K_CROUCH  3
/* 4 / 5 原先是旧守卫点 / 旧守卫区（2026-11-26 删），编号留空不复用 */
#define K_SPAWN   6
#define K_JUMP    7
#define K_TAG     8

typedef struct { V3 p; int tag; int walk; unsigned int pen; } VN;
/* 反向连接查询：read_nav 扫边时要用（定义在导航段，先声明） */
int nav_conn_has(P nd, P other);

/* dir: 0 = 双向；1 = a->b 单向；2 = b->a 单向（2026-11-20 方向可视化） */
typedef struct { int a, b; unsigned char dir; } VE;
/* yaw[] = 这个点「看哪儿」（度，0=北）：蹲守点 / 守卫点从 zoomPos 读出来，最多 3 个。
 * nyaw = 0 表示读不到（原生没写 / 还没轮到读）→ 画虚线 + 菜单写「未知」。 */
typedef struct { V3 p; int kind; int aux; char name[48]; float yaw[DIR_MAXN]; unsigned char nyaw; } VF;
void overlay_refresh(void);
void overlay_reset(void);
/* 现场寻路测试：真实 ABPath 查询 + A/B 画面（ed_pathtest.c） */
void pathtest_init(void);
void pathtest_tick(void);
void pathtest_scene_reset(void);
void pathtest_set_enabled(int on);
int  pathtest_key(void);
int  pathtest_recheck_key(void);
int  pathtest_click(int btn);
void pathtest_cancel(void);
extern char g_pathLine[320];

/* 人机路线查看（F9）：只画选中那只的路径 + 轨迹（ed_vis.c） */
void botroute_tick(void);
void botroute_hires_tick(void);
void botroute_scene_reset(void);
void botroute_cancel(void);
int  botroute_key(void);
int  botroute_click(int btn);
int  botroute_wheel(int delta);
extern char g_botRouteLine[320];
void menu_refresh(void);   /* 保存后立刻刷新「未保存 / 已保存」这一行 */
void nm_tick(void);           /* A* 可走面：按需重建（定义在 nm_walk 之后） */
void nm_toggle(void);
void ghost_reset(void);       /* 预置预览：换图时清掉（定义在 wp_place 之前） */
P comp_tr(P comp);
void mk_vis_apply(void);       /* 标记球显隐 = Ctrl+V 开 且 Ctrl+0 开（定义在 add_mk 之前） */

typedef struct { P k[8192]; int v[8192]; } PMAP;

int nav_conn_get(P nd, P* out);    /* 定义在后面（跨边表校验） */

/* read_nano 这一轮真正枚举到的守卫区组件（FindObjectsOfType，列表为空时回退 SpareAreaList）。
 * pend_area_tick 用它判重：已经枚举到的区，可视化层会画绿框，我们不必再补一份
 * （否则两个网格重叠、闪 z-fighting）；没枚举到的才由我们顶上。 */
#define NANO_SEEN_MAX 128

/* ---- 守卫区自己的线框：待激活=金色，已挂点但可视化层还没重建=绿色 ----------
 * 为什么不放进 vis_rebuild：进图后前 VIS_SCENE_WAIT 个心跳（心跳 4 Hz，≈22 s）整层
 * 可视化是推迟的 —— 那段时间读游戏组件表（SpareAreaList / SpareList_BL/GR …）会撞上
 * 上一张图正在销毁的对象，2026-11-17 沙漠要塞的闪退就是这么来的。可用户偏偏最爱刚进图
 * 就改图，于是「新建守卫区」只有一颗标记球，看上去像没建出来。
 * 这段只用**我们自己的标记表**（g_mk）+ 网格构建，不读任何游戏组件表，所以可以每 tick
 * 维护，两套框各一个网格：
 *   金框 = 还没挂守卫点（未激活，人机不认）；
 *   绿框 = 已经挂上第一个守卫点，但这一轮 read_nano 还没把它读出来（重建被推迟 / 刚好
 *          没轮到）—— 先由我们顶上，否则「一点下去框就没了」，等 22 秒才冒出来更慌。
 * read_nano 一旦枚举到这个区（g_nanoSeen），我们就让位给可视化层。 */
#define PEND_MAXA 8

/* ================= 方向层：蹲守点 / 守卫点「朝哪看」 =========================
 * 2026-11-27（用户：「蹲守点、守卫点有方向，可是光显示一个球，看不出来」）
 * 只做这两类（用户指定范围）。
 *
 * 数据：MK.yaw（我们自己建的）/ VF.yaw[]（从游戏 zoomPos 读的，见 read_zoom）。
 * 显示（方案 C = 射线 + 近点度数文本，用户 2026-11-27 选定）：
 *   默认只画**准星正对着的那一个点**（仅瞄准点），避免几百个点的箭头糊成一片；
 *   射线 = 1.4 m 粗线 + 箭头尖；多方向时主方向粗、次方向细（最多 DIR_MAXN 条）；
 *   读不到方向 = 半径 0.35 m 的虚线小圈，菜单/浮字写「未知」，绝不默认成 0°。
 *   准星下方一行字：「蹲守点 · 朝向 东北 42°」/「守卫点 · 3 个方向」。
 * 变换：整个方向层是**世界坐标网格**，内容变了才重建（不每帧建）。
 * 关闭：朝向工具页「显示样式」选「关」，或 Ctrl+V 关掉可视化。
 * ------------------------------------------------------------------------- */

#define DIR_RAY_LEN  1.4f
#define DIR_RAY_W    0.06f
#define DIR_RAY_W2   0.035f
#define DIR_FAN_R    1.8f
#define DIR_FAN_HALF 30.0f

/* --- export v2: stable ids + map fingerprint -----------------------------
 * Every node gets a 64-bit id hashed from its quantised (1 cm) position, so
 * the ids survive a re-scan that renumbers the PointGraph nodes.  The hash is
 * taken over the *printed* %.2f value, which is exactly what the viewer sees,
 * so the viewer can recompute an id for any coordinate. */
#define R_OBJ_GETNAME 0x4EA1B0


void overlay_reset(void);


/* 守卫点 / 蹲守点「看哪儿」的读写（zoomPos@0x10，Vector3[]，世界目标点）
 * 写：数组只有一个元素 = p + dir(yaw)*DIR_RANGE，和点同高（只表达水平朝向）。
 * 读：原生/我们建的点都走这条。返回方向个数（可能 0 = 未知）。 */
P vec3_arr_new(const V3* v, int n);      /* 定义在 make_crouch 后面 */

int make_entrance(int aid, V3 p);

/* delete marker at idx, its children, and fix every index reference */
void del_index(int idx);
int  save_file(void);
int box_apply(void);                 /* 红蓝升级箱点位注入（定义在出生点段） */
int make_box(int isBlue, V3 p);
int editor_spawn_delete(int team);   /* 出生点：准星最近的一个（定义在 load_file 后面） */
void editor_delete_nearest(void);          /* 定义在文件末尾；菜单里的 Delete 也走它 */
/* 删跳链时把点图日志里的 jump add 一起摘掉（定义在点图编辑区，那里才有 g_ned）。 */
int nav_drop_jump(const V3* takeoff);

void make_tag(V3 p, int tag, float radius);

/* ============ 取点钩子：整函数替换 MapManager.GetSpawnPoint ============
 * 为什么必须在这一层：人机第一次出生发生在「地图加载那一帧」，任何 tick 都晚一步；
 * 写数组只是改结果，改不到「游戏向谁要这个点」。所以直接把取点函数换掉 ——
 * 游戏每次出生（首波 + 复活）都来问我们，我们直接给「新增优先 + 原生去删除」的点。
 *
 * 目标函数（反汇编核实，RVA 0xAEB6E0，开头 55 8B EC = push ebp; mov ebp,esp）：
 *   void __cdecl GetSpawnPoint(SpawnPoint* ret, int team, const MethodInfo*)
 *   ret = 16 B（Vector3 + 朝向）；team 0=BL / 1=GR / 其他=Neutral；调用方 add esp,0Ch。
 * 我们完全接管、不调用原函数；某队没有编辑时按原逻辑复刻（读游戏数组 + 自己的轮转）。
 * ucf_mod.json 里 "spawn_hook": false 就完全不碰游戏代码。 */
#define R_GET_SPAWN 0xAEB6E0

/* ============ 路点图手动编辑（游戏内） + 进图自动套用 ==================
 * 点图是运行期对象（AstarPath.active.graphs 里的 PointGraph），每次进图都会
 * 重建，所以这里三件事一起做：
 *   1) 编辑直接改活着的那张图 —— 立刻见效，人机马上能用新路线；
 *   2) 每次编辑自动写 ucf_mod\nav\<图指纹>.txt —— 一张图一个文件，互不干扰；
 *   3) 进图后等节点数稳定，自动把该图的编辑清单重新套用一遍。
 * 布局（x86，dump.cs）：PointGraph.nodes +0xE8 / nodeCount +0xEC；
 *   GraphNode: nodeIndex +0x8, flags +0xC, penalty +0x10, position +0x14；
 *   PointNode: connections +0x20, gameObject +0x24；
 *   Connection: node +0, cost +4, shapeEdge +8（步长 12）。
 * 删除节点不改数组（避免所有 nodeIndex 位移），只把它标记成不可走并断开所有边，
 * A* 的 GetNearest 用的是 NNConstraint.Default（constrainWalkability=1），
 * 不可走的节点不会被选中。
 */
#define R_PG_REBUILD   0x5F0370
/* grow 模式（真·新建节点）要用的 A* 内部入口。2026-11-19 对 GameAssembly.dll
 * 做静态核对（x86 32-bit；VA = RVA + 0x10000000）：
 *   PathProcessor.Lock(bool) -> int      0x5E9660   queue.Block() 后自旋等线程停
 *   PathProcessor.Unlock(int id)         0x5E9910
 *   PointGraph.AddNode(Int3) -> PointNode 0x5EE7D0  自己扩 nodes 数组
 * 关键：PathProcessor.InitializeNode 第一件事就是
 *     if (!queue.AllReceiversBlocked) throw ...
 * 所以建点必须整段发生在 Lock(true) … Unlock 之间，否则节点拿到 nodeIndex 却没
 * 进每一条线程的 PathHandler，第一条路径就在 GetPathNode(idx) 越界。
 * 扩容本身由引擎负责（PathHandler.InitializeNode: Max(len*2, 0x80)），
 * 这里没有 786 这类数量上限。 */
#define R_PP_LOCK      0x5E9660
#define R_PP_UNLOCK    0x5E9910
#define R_PP_GETNODEIX 0x5E93E0   /* PathProcessor.GetNewNodeIndex：全局唯一节点编号 */
#define R_PG_ADD_NODE  0x5EE7D0


/* 被禁用的点会被挪到这么深的地下：游戏用 GetNearest(pos)（NNConstraint.None，
 * 不看可走性）取人机脚下最近的节点，死点留在原地就会一直赢过真正可走的点。
 * 挪走之后按原坐标还能找回它（nav_find_any 会试着加回这个高度）。 */
#define NAV_DEAD_DY 20000.0f
/* node move 的坐标匹配半径。比 nav_find 的 0.35 m 紧，因为「移动点位」按 0.1 m 一步走：
 * 用 0.35 m 找源位置，刚挪 0.1 m 的点会被当成“还在旧位置”，每次重套再挪 0.1 m。
 * 文件里的坐标是 3 位小数，0.05 m 足够容下舍入误差。 */
#define NAV_MOVE_EPS 0.05f
int nav_conn_has(P nd, P other);
/* 清单里的改动是否还在图上（用来判断图是不是被游戏重扫掉了）。
 *
 * 关键：不能逐条独立判断。菜单切边会留下 “edge del A-B … edge add A-B”
 * 这样的历史条目；如果只看第一条，运行图里明明有 A-B，EDEL 永远认为“没删掉”，
 * 于是每 ~4 秒整图重套一次，人机刚拿到路径就被重置。
 * 这里按顺序把所有 edge 条目折叠成“每个有向 pairs 的最终期望状态”，再和运行图比。
 * 方向和先后都以文件里的最后一条为准。 */
#define NAV_EXP_MAX (NAV_ED_MAX * 2)
typedef struct { int a, b; unsigned char want; } NAVEXP;
/* 一个节点的连接数上限：超过就是数据坏了（A* 里最多几十条）。
 * 返回 -1 = 指针/长度不可信，0 = 没有连接，>0 = 连接数（*out 给出数组指针）。 */
#define NAV_CONN_MAX 2048
/* 成品档：按指纹在 <root>\<图>\<sub>\<指纹>.txt 里找（实现在 pack 段，这里先声明）。 */
int nav_find_fp_file(const char* root, const char* sub, const char* fp,
                            char* path, int cap, char* folder, int folderCap);
/* 跳链创建在菜单动作区（session-only 那条路径），这里先声明，套包时复用同一份实现。 */
int make_jump_link_ex(V3 a, V3 b, float jspeed, float jacc, int jdir);

/* ---- 2026-12-02 21:10：A* 的「连通分量」约束 -----------------------------
 * Path..ctor 给每条路径建的 nnConstraint 是 PathNNConstraint，constrainArea = 1；
 * PathNNConstraint.SetStart 把 area 写死成起点节点的 GraphNode.Area；
 * GetNearest 找终点节点时，Area 不同的节点一律不合格（IDB 0x105E82D0 / 0x105806D0）。
 * GraphNode.Area = AstarPath.hierarchicalGraph.areas[(flags>>1)&0x1FFFF]，
 * 这张表只在 AstarPath.Scan()/HierarchicalGraph.RecalculateAll() 里重算，
 * GetConnectedComponent 自己不算（0x1086E880 就是一句 areas[i]）。
 * 我们是在 Scan 之后才加点、才补跨图边的：一楼面网一个分量、二楼点图另一个分量，
 * 守卫点永远不是「合格终点」-> A* 报 Couldn't find a node close to the end point，
 * path=0，人机站桩。补完边自己跑一次 RecalculateAll()，两张图按 connections 合成一个分量。 */
#define ASTAR_HG_OFF 0x7C            /* AstarPath.hierarchicalGraph */
int pr_readable(P p, size_t n);   /* 定义在下面，这里先声明 */
/* ======================= 撤销 / 重做（2026-11-26 重写）=======================
 * 老实现是「栈顶一条 = 一步」，而且好几类动作根本没进栈：
 *   1) 加点时若已选中 A，会顺手连一条边 = 两条记录，按一次撤销只撤一半；
 *   2) 跳点一次压三条（落点 / A->B 边 / jump add），jump add 那条干脆没有可见效果，
 *      按下去像「撤销坏了」；
 *   3) 删掉「本次会话里加的点」时走 nav_drop_add 把记录直接摘掉，什么都不压 ——
 *      撤销就弹到更早的一步去撤别的，删掉的点永远回不来（用户实测就是这个）；
 *   4) 删点撤销只把点放回来，nav_kill_node 摘掉的连线不恢复（点回来、线全没了）；
 *   5) 贴地（nav_ground_here）完全不记录。
 * 现在：按「用户动作」分组（NAVED.grp），一次动作整组反做，并且每条都如实报告
 * 「到底有没有在图上生效」，不再静默出栈、不再假装成功。 */
int nav_drop_add(const V3* p);          /* 定义在下面 */
/* 2026-11-26 用户要求：菜单里的「重读并套用」整项删除（不再需要）。
 * 想重读点图 / 切包，走控制台「重新应用 / 载入到游戏」（cmd=reload → nav_cmd_set_pack），
 * 那条路径连 markers.txt 一起重读。 */
/* ---- 菜单动作：断边 / 落地 / 单向连边 / 标签区 / 放置 ---- */
void menu_refresh(void);

/* =============== 预置预览（ghost）：准星处的虚线框 ===============
 * 需求（2026-11-20 用户）：菜单里选好类型后，先在准星落点画一个虚线框，
 * 表示「如果现在按下去，东西会放在这里」；已选 A 时再从 A 拉一条虚线到准星。
 * 位置满意才按小键盘 5 / 左键实体化。
 *
 * 实现取舍：
 *   - 虚线框尺寸对每种笔刷是固定的，所以网格只建一次缓存起来，每帧只改
 *     GameObject 的 position 和显隐 —— 不重建网格、不分配托管数组，没 GC 抖动；
 *   - 虚线 = 一串薄方块拼的边（bs_dash_line），材质直接用调色板槽位。
 *     不用透明材质：URP 下改透明要动 shader 关键字/渲染队列，换图后很容易
 *     退化成洋红（见 mat_reset 那段注释），而虚线本身已经够「虚」了；
 *   - A→准星 那条虚线用一串小方块沿直线摆开，不做旋转（省掉四元数/欧拉那套）。
 * ---------------------------------------------------------------------- */
#define GHOST_MAXDOT 24

int brush_from_name(const char* name);
void set_brush(int b);
void menu_open(void);
void menu_close(void);

/* =============== 手动走图采点（walk graph sampling） ===============
 * 2026-12-08：按 docs/guide/手动走图-采点连边/README.md 实现。
 * 做法：玩家脚下每 WG_GAP 米落一个点；新点向 WG_LINK 内、按 WG_SECT 个
 * 水平扇区各取最近的候选，三根射线（0.35 / 0.95 / 1.55 m）都通才连一条
 * ray 边；走过的相邻两点直接连 walk 边。数据追加写 <图>\edit\walk_graph\walk_graph.txt，
 * 走几趟累计成一张网，离线 walkgraph.py 再导出成点图包。
 * 和已删除的面图采样（2026-12-13 删）不同：这里记稀疏三维点，同一 x、z 可以多层。
 * 游戏内：绿线 = 边，青点 = 节点，黄线 = 本次轨迹，粉十字 = 最新点；
 * 左上角一行字是计数（文本对象由 ed_hud.c 建）。
 *
 * 2026-12-10：斜坡 / 土丘也收（ny 0.96 -> 0.70，约 45°，和角色控制器上限一致）。
 *   平面（ny >= WG_FLAT_NY）：还是 2 m 落点、8 扇区三条射线连边。
 *   曲面（ny < WG_FLAT_NY，或相邻两次采样的法线跳变 > WG_NY_DELTA）：
 *   0.80 m / 0.35 m 加密；上一个节点到当前点之间按 0.30 m 高差补点，
 *   每个补点在那个 x/z 竖直打一根射线确认地面；只连 walk 链，不连射线。
 *   理由：外凸地面两点之间的直线一定钻进土里，脚踝那根 0.35 m 射线必挡，
 *   ray 边在坡和土丘上根本连不出来；走出来的点串成链才连得通。
 * ================================================================= */
#define WG_GAP       2.00f     /* 平面：相邻节点间距（米） */
#define WG_DEV       0.35f     /* 偏离走线多少米补点 */
#define WG_STEP      0.45f     /* 平面：竖直变化多少米补点 */
#define WG_STEP_SLOPE 0.35f    /* 曲面：竖直变化多少米补点 */
#define WG_GAP_SLOPE 0.80f     /* 曲面：相邻节点的水平间距（米） */
#define WG_DUP       0.35f     /* 三维判重半径（和 nav_find 吸附半径一致） */
#define WG_RISE      0.60f     /* 边两端最大高差；再大按断层处理 */
#define WG_LINK      6.00f     /* 射线连边最大长度 */
#define WG_MIN       1.00f     /* 射线连边最小长度 */
#define WG_SECT      8         /* 水平方向扇区数，每个扇区最多一条 ray 边 */
#define WG_NY        0.70f     /* 只收站得住的面：0.70 = 45° */
#define WG_FLAT_NY   0.96f     /* 平面 / 曲面分界；平面上才连射线 */
#define WG_NY_DELTA  0.08f     /* 相邻两次采样法线变化超过它，按曲面处理（土丘肩、顶） */
#define WG_FILL_STEP 0.30f     /* 补点：每段允许的高度差（米） */
#define WG_FILL_UP   1.50f     /* 补点射线起点 = 弦线 + 这个高度 */
#define WG_FILL_DOWN 4.00f     /* 补点射线长度（米） */
#define WG_FILL_BAND 1.00f     /* 补点命中的地面允许偏离弦线多少米 */
#define WG_FILL_MAX  3.00f     /* 跨度超过它不补（走太快 / 传送，宁可断） */
#define WG_FILL_MAXN 16        /* 一次最多补几个点 */
#define WG_MAX       8192      /* 节点上限（内存表；导出还受 NAV_ED_MAX 限制） */
#define WG_EMAX      32768     /* 边上限 */
#define WG_DRAW_R    40.0f     /* 画多远 */
#define WG_DRAW_E    1200      /* 最多画多少条边 */
#define WG_PERIOD_MS 250       /* 采样周期，和心跳一致 */
#define WG_TELE      15.0f     /* 单帧水平位移超过它按传送处理 */

/* 主线程 tick：等图稳定 -> 读本图的编辑文件 -> 套用 */
/* 2026-11-28：grow 重建点图后，人机手里还攥着旧 GraphNode 指针 ->
 * Bot.Update 每帧空指针（实测只加 1 个点也刷）。把 Bot 上那几个节点引用清空，
 * 让它们下一帧重新找路；开局时这些字段本来就是 null，Bot.Update 能处理。 */
P bot_type_get(void);
/* 主菜单项数（A 方案：点图 / 路线 / 标记 / 守卫区 / 可走面 / 编辑 / 关闭）。
 * 2026-12-10 A 方案迁移：页面表在 ed_menu.c，g_wpMenuSub 用 PG_*。 */
#define WP_MENU_N 7
/* 添加点位子菜单只放点位型标记；守卫点/守卫区走「守卫区工具」，
 * 标签区不再从菜单提供（控制台 brush tag 仍可用）。
 * 2026-11-25：加出生点 BL/GR；2026-11-27 加中立（SP_Netural）并把新增点排到数组最前。 */
#define WP_TYPE_N 8
/* 朝向工具页（2026-11-27）：只操作我们自己放的蹲守点 / 守卫点。
 * 方向 = 游戏 zoomPos 里的世界目标点，改成「点位 + 朝向*10 m」。
 * 「设为相机朝向」= 你站在哪、看哪，它就朝哪（和放置时同一套）。 */
#define WP_DIR_N 5
/* 删除点位：按类型定向，最后一项才是老的"准星最近"。
 * 2026-11-25 用户要求：原来的「删除标记」拆成「删除点位 / 删除区域」两页；
 * 区域单独一页，点位页的"任意"也不含守卫区，避免手滑删掉整片守卫区。 */
#define WP_DELPT_N 10

/* A 方案页面 ID（2026-12-10）。g_wpMenuSub 直接用这些常量；
 * ed_ghost.c 的守卫区预览也按 PG_GUARD 判断，不再用 0-12 魔数。 */
enum {
  PG_MAIN = 0,
  PG_POINT,
  PG_ROUTE,
  PG_MARKS,
  PG_GUARD,
  PG_NAV,
  PG_EDIT,
  PG_CROUCHDIR,
  PG_DELROUTE,
  PG_DELMARK,
  PG_CLIMB,
  PG_NAVCUT,
  PG_COUNT
};

/* 小键盘键码：mingw 的 winuser.h 一般都有；老头文件缺失时兜底。 */
#ifndef VK_NUMPAD0
#define VK_NUMPAD0 0x60
#define VK_NUMPAD1 0x61
#define VK_NUMPAD2 0x62
#define VK_NUMPAD3 0x63
#define VK_NUMPAD4 0x64
#define VK_NUMPAD5 0x65
#define VK_NUMPAD6 0x66
#define VK_NUMPAD7 0x67
#define VK_NUMPAD8 0x68
#define VK_NUMPAD9 0x69
#endif

void wp_place(void);
void nav_unlink_here(void);
void nav_ground_here(void);
void nav_link_one(void);

/* 菜单选中项的高亮：UGUI Text 的富文本（这个 Text 是我们自己 AddComponent 建的，
 * 默认 supportRichText 就是开着的）。#FFD24A 用金色：深色场景
 * 上比纯黄 #FFFF00 更清楚，也不至于和守卫区金框撞色到分不出来。 */
#define MENU_HI_ON  "<color=#FFD24A>"
#define MENU_HI_OFF "</color>"
int pr_readable(P p, size_t n);
typedef struct { P bot; V3 p; unsigned t; } BPOS;

/* ---- 车测自由视角（2026-11-18）----------------------------------------
 * 为什么需要：车测用 SceneManager.LoadScene 直接进图，没有玩家、没有玩家控制器，
 * 视角没人管。地图场景自带 Main Camera + CM FreeLook（Cinemachine 虚拟相机），
 * 所以不新建相机，只做两件事：
 *   1) 关掉 CM FreeLook，否则 CinemachineBrain 每帧把相机拽回它的机位；
 *   2) 每 10 ms（navfix 的 WM_TIMER）写一次 position / eulerAngles。
 * 操作：WASD 平移 · Space/Ctrl 升降 · Shift 加速 · 按住右键转头 · F7 开关。
 * 只在 UCF_FREECAM=1（控制台车测页的勾选）时启动，正常游戏一行都不执行。 */

HWND navfix_hwnd(void);
int autotest_in_map(void);

/* ======================= 跨文件函数原型（按定义自动生成） ======================= */
int uobj_live(P o);
/* 只在确认是“活的 GameObject”时才调 SetActive。2026-12-10：存下来的
 * GameObject 托管壳在换图/退房后可能被 GC 回收，地址被 RectTransform 等
 * 别的对象复用；uobj_live 只看 m_CachedPtr 会误判，SetActive 当 GameObject
 * 用就直接崩。go_alive 再核对一次类指针。 */
int go_alive(P o);
void go_set_active(P o, int on);
#define UCF_SET_ACTIVE(o, on, m) go_set_active((o), (on))
int mem_ok(const void* p, size_t n);
int  editor_unsaved(void);
void editor_dirty_mk(void);
void editor_dirty_nav(void);
void nav_conn_roots_release(void);
void wp_hint(const char* fmt, ...);
void ed_step(void);
float yaw_of_dir(const V3* d);
void dir_of_yaw(float yaw, V3* out);
float yaw_norm(float yaw);
const char* yaw_zh(float yaw);
void ed_history_reset(void);
void cj_remember(P startNode, const float* at, float ct0, float ct1);
int safe_rd(const void* p, void* out, unsigned n);
int looks_like_class(P k);
void probe_arr(const char* tag, P arr);
void veh_install(void);
void roots_clear(void);
void root_put(P o);
void root_drop(P o);
int ed_init(void);
P get_tr(P go);
P new_go(const char* name);
int cam_ray(V3* cpos, V3* fwd);
int cam_xray(V3* o, V3* d);
int cam_point_ray(V3* out, V3* ro, V3* rd);
int cam_point(V3* out);
int cam_point_strict(V3* out);   /* 只认准星射线，不打垂直兜底（补块用） */
/* 准星落点 + 命中面法线：梯子贴墙要用法线定朝向和离墙距离。 */
int cam_point_normal(V3* out, V3* nrm);
/* 本地玩家脚底（菜单判「站在哪个守卫区」用）：1 = 玩家，2 = 相机 - 眼高，0 = 取不到 */
int editor_player_feet(V3* out);
/* 任意 Player（含人机）的脚底坐标：characterContainer 的 Transform，
 * 比 Player 根 Transform 低约 0.9 m。梯子体积判定用它。 */
int player_feet_any(P pl, V3* out);
void hz_warn(const char* who, unsigned n, double dur, int hz, long ticks);
double ss_now(void);
const char* ss_kind_name(void);
void ss_stop(const char* why);
int ss_begin(int kind, const char* path, int hz, int who,
                    const char* map, const char* label, const char* pack, const char* fp,
                    const char* botpath);
void ss_tick(void);
void editor_rec_tick(void);
void str_ascii(P s, char* out, int cap);
int mat_setup(void);
P mat_for(int slot);
int mat_alive(P m);
void mat_drop(int slot);
void mat_reset(const char* why);
P spawn_vis(V3 p, float s, int slot);
void bs_reset(void);
void bs_face(V3 a, V3 b, V3 c, V3 d);
void bs_solid(V3 c, V3 h);
void bs_line(V3 a, V3 b, float w);
P build_mesh(void);
P static_obj(P cls, const char* field);
int list_n(P l);
P list_items(P l);
int obj_klass_ok(P o);
int field_off(P cls, const char* name);
P field_type_class(P cls, const char* name);
const char* type_name(P klass);
void editor_gc_probe(void);
void area_watch(void);
int comp_pos(P comp, V3* out);
int obj_is(P o, P cls);
void miss(const char* what);
void read_nav(void);
void read_spawns(void);
void pend_area_tick(void);
void dir_tick(void);
/* ---- 路点 / 跳跃点悬停信息（Ctrl+V 开着，准星指到点就显示） ----
 * 2026-12-06 用户要求：不打开 F2 菜单也能看到指标，鼠标（准星）移到点位就显示，
 * 指标全中文。普通路点 = 有没有设下蹲；跳跃点 = 起点/落点、方向、速度限制、
 * 精度、跳距、高差、跳法、跳蹲。实现在 ed_vis.c。 */
#define WPI_TXT_W  470.0f   /* 浮字框宽（像素） */
#define WPI_TXT_H  230.0f   /* 浮字框高：11 行 x ~19 px */
void wpinfo_tick(void);     /* 每 tick：拾取 + 更新浮字（10 ms 定时器 / 4 Hz 心跳都调） */
void wpinfo_reset(void);    /* 换图 / 重建 HUD：指针作废，下一 tick 重建 */
void vis_show(int on);
void edge_dir_sync(void);
void vis_rebuild(void);
void vis_scene_reset(void);
void vis_toggle(void);
void vis_toggle_nodes(void);
/* ---- RF035 死亡隧道：碗口径向加速道 + 竖井向下加速带（rf035_belt.c）----
 * 复刻生化酒店 LockVelocityArea 的原生速度锁实现：运行期在隧道里生成不可见触发盒，
 * 由游戏自己的 OnTriggerStay -> PlayerVelocity.SetMapDash 推人。可视化只在 Ctrl+V 开时画。 */
void rf035_belt_scene_reset(void);
void rf035_belt_tick(int map_active);
int  rf035_belt_active(void);
void rf035_belt_draw_vis(void);
int  vis_flush_tunnel_belt(int slot, int items);
unsigned long long pt_hash(const V3* p, unsigned int seed);
P mk_text_ui(P canvasTr, const char* name, float ax, float ay, float px, float py,
                    float x, float y, float w, float h, int fs);
P find_cjk_font(void);
int overlay_init(void);
void toast_ok(const char* fmt, ...);
void toast_bad(const char* fmt, ...);
void toast_tick(void);
int add_mk(int type, V3 p, int aid, int parent, int prm, P go, P comp, P vis);
int make_crouch(V3 p, float yaw, int team, int ball_slot, int always);   /* team 0/1/2 给名单；ball_slot 球色；always 常驻开关 */
int crouch_ball_slot(int team);               /* 原生 team 0/1/2 → 红/蓝/黄球槽 */
int crouch_team_of_brush(int brush);          /* 蹲守笔刷 → 原生 team 0/1/2 */
const char* crouch_ball_name(int ball_slot);  /* 红球 / 蓝球 / 黄球 */
const char* crouch_team_label(int team);      /* 红球（潜伏者）/ 蓝球（保卫者）/ 黄球（中立） */
int vec3_arr_count(P arr);
int vec3_arr_push(P comp, int off, const V3* p);
int vec3_arr_remove(P comp, int off, const V3* p);
int vec3_arr_shift(P comp, int off, const V3* d);
int list_count(P l);
int list_add_via(P madd, P l, P item, const char* tag);
int make_area_aid(int scale10, V3 p, int aid);
int make_area(int scale10, V3 p);
int  make_climb(V3 p, float yaw, float w, float h, float d, float step, int flags);
void climb_reset(void);
void climb_cancel_modes(void);
void climb_tick(void);
int  climb_menu_action(int act);
void climb_adjust(int what, float delta);
CLIMB* climb_sel_get(void);
int  climb_build_nodes(CLIMB* c);
void climb_drop_nodes(CLIMB* c);
/* 梯子底部落点修正：准星打在近处墙面上时，点常在眼睛高度；人站在底部就把底面
 * 压到脚底，否则梯子会悬在半空。按 5 建梯子和虚线预置框共用这一份，别写两处。 */
void climb_place_point(V3* p);
int  climb_move_armed(void);      /* 1 = 「移动梯子」已选中，等第二次 5 确认 */
/* 连铺：准星落在某个梯子顶端附近时返回那根梯子，并带出「接上去之后的底面中心」
 * 和沿用的朝向；返回 0 = 按普通规则放在准星处。用户要求连铺的梯子必须一条竖直线。 */
CLIMB* climb_stack_target(const V3* hit, V3* outP, float* outYaw);
/* 贴墙：命中面是竖面时按它的法线定朝向，并把底面从墙面往外让半个厚度（背面贴墙）。
 * depth 传 0 = 只改朝向不动位置。返回 1 = 按墙面对齐了。 */
int  climb_wall_fit(const V3* nrm, V3* p, float depth, float* yaw);
/* 准星射线和梯子体积求交，返回准星真正压住的那根（-1 = 没压住）。
 * 2026-12-12 用户要求：宽 / 高 / 厚 / 移动 / 删除都针对准星对准的那根，
 * 不再按「离落点 5 m 内最近的中心」猜，也不再退回上一次选中的那根。 */
int  climb_pick_crosshair(void);
/* 移动梯子时把底面对到附近梯子的顶面（和新建 climb_stack_target 同一个窗口：
 * 水平 1 m、top-1.0 ~ top+0.6 m），返回吸附到的梯子 id，0 = 没吸附。
 * self 不参与；这次跟着整列一起移动的成员也不参与。 */
int  climb_move_snap(const CLIMB* self, V3* p, float* yaw);
/* 梯子页每 3 帧跟一次准星：压住哪根就把 g_climbSel 切到哪根（金色高亮跟着走）。
 * 移动 / 删除等第二次 5 时锁定，不跟着准星换对象。 */
void climb_hover_tick(void);
/* 撤销辅助：快照只含落盘字段；恢复时按快照重建 refGo / refTr / 节点链。
 * slot 是期望槽位，被占就换一个空槽；返回实际槽位，-1 = 没有空槽。 */
void climb_snap(CLIMB_SNAP* out, const CLIMB* c);
int  climb_slot_of(const CLIMB* c);
CLIMB* climb_at(int slot);
int  climb_restore_snap(const CLIMB_SNAP* s, int slot);
void climb_apply_snap(CLIMB* c, const CLIMB_SNAP* s);
int  climb_remove_slot(int slot);
/* 撤销 / 重做、整列移动等改了梯子位置 / 高度或增删之后，重算所有梯子的节点链和接点。
 * 叠着的梯子互相拿对方的节点当接点，只重建一根会把上面那根留成断线。 */
void climb_rebuild_all(void);
/* 记一笔梯子撤销（ed_undo.c）：kind = CED_*；before 只有 CED_CHG 需要（改前快照）。
 * 调用前先 ed_step()，和点图 / 标记一样按步号分组。 */
void climb_ed_note(int kind, int slot, const CLIMB_SNAP* before);
/* 一次动作要连压 n 条（整列移动）：先腾出位置，别让中途的「满了丢最老的」
 * 把同一组里先压进去的那条挤掉，撤销时整列只回来一半。 */
void climb_ed_reserve(int n);
/* 连续按 ←/→ 调同一根同一个量：把栈顶那条的 b 刷成当前值，不再压新步（一次调整 = 一步撤销） */
void climb_ed_refresh(int slot);
void climb_ed_desc(const CED* e, char* out, int cap);
int make_nanopos(int aid, V3 p, int safety, float yaw);
int area_marker_of_aid(int aid);
int area_move_whole(int ai, const V3* to);
int make_escape(int aid, V3 p);
int area_at(const V3* p);
/* 守卫区编号（A/B/C…，按 aid 升序 = 新建顺序）与区内守卫点数：
 * 菜单「归属区」和场上头顶标签共用同一套编号。 */
int area_letter(int ai, char* out, int cap);
int area_guard_count(int ai);
int area_aid_live(int aid);
void del_index_ex(int idx, int drop_nav);
const char* mt_name(int t);
int mt_count(int t);
int delete_nearest_of(int want);
int delete_nearest(void);
int delete_marker_strict(int want);
void mk_set_path(void);
void reset_markers(void);
int spawn_parse_line(const char* line);
int load_file(void);
int ground_below(V3 p, float up, float maxd, V3* out);
int ground_below_n(V3 p, float up, float maxd, V3* out, float* normal_y);
float spawn_height_gap(void);
void spawn_fix_height(V3* p);
int spawn_count(int team);
int spawn_apply(void);
void spawn_tick(void);
void box_tick(void);
float cam_yaw(void);
float cam_dir_yaw(void);
int spawn_add_point(int team, V3 p, float yaw);
void spawn_early_tick(void);
void editor_spawn_tick(void);
void spawn_restore_orig(void);
int editor_crouch_made(void);
void editor_on_scene(void* astar);
void editor_mark_dirty(void);
int nav_count(P g);
P nav_node(P g, int i);
void nav_pos(P nd, V3* p);
int nav_node_area(P nd);   /* 节点所在的 A* 连通块编号（-1 = 读不到） */
void nav_put_pos(P nd, const V3* p);
float nav_d2(const V3* a, const V3* b);
int nav_walk(P nd);
void nav_set_walk(P nd, int on);
int nav_find(P g, const V3* p, float maxd);
int nav_find_any(P g, const V3* p, float maxd);
int nav_find_dead_at(P g, const V3* p);
int nav_conn_set(P nd, P other, int add);
int nav_add_node(P g, const V3* p);
void nav_refresh(P g);
int  nav_blank_canvas(void);   /* grow 草稿已套用：可视化只画用户自己加的点 */
void nav_kill_node(P g, P nd);
int nav_save(void);
void nav_link_manual(void);   /* F2「建立路径 → 接面网」：两步，先选路点再选面网 */
int  nav_link_cancel(void);   /* 取消只选了路点、还没选面的接面网 */
/* F2「删除连线 / 跳链 / 接面网」里的接面网：准星对准绿线或起点路点，按 5 / Delete 删。
 * 插件建的接面网连场景对象一起销毁、草稿行一起摘；原生接面网只在本会话断开（重进图恢复）。 */
void nav_nodelink_delete_here(void);
int  nav_move_pick(void);     /* F2「移动点位」：准星选一个点图节点，进入移动模式 */
int  nav_move_point(const V3* from, const V3* to); /* 移点：节点 + 清单 + 场景物体一起动（撤销复用） */
int  nav_move_active(void);
int  nav_move_key(unsigned vk); /* 移动模式按键：8/2/4/6 平移，7/9 升降，5/Esc 结束 */
/* 2026-12-14：挖面 = 直接从 navmesh.bin 里面删三角形，不再有删除区记录。 */
void nav_cut_here(float r);   /* 准星处删掉半径 r 内的底座三角形（只动 bin 的面） */
void nav_cut_set_through(int on);/* 挖穿：不限高度（地底 / 夹层的面用） */
int  nav_cut_through(void);

/* 挖面的竖直半高：普通 1.5 m；挖穿写 999，等于把这一列的面全挖掉 */
#define NAVCUT_DY_DEF  1.5f
#define NAVCUT_DY_ANY  999.0f

/* ---- 可走面补块（ed_nmrect.c，2026-12-13）---------------------------
 * 文件：<图>\<edit|final>\navedit.txt；只有 add 行 = 矩形补块 + 高度表。
 * 挖面不写记录，直接在内存面里删三角形并写回 navmesh.bin（2026-12-14 起）。 */
/* 2026-12-13 20:40：补块 / 挖洞上限 64 -> 500。一块补块带 32x32 高度表约 4 KB，
 * 500 块 ≈ 2 MB 静态；挖洞一条 16 B，可以忽略。顶点预算 NMR_VMAX 没动。 */
#define NMR_MAX 500
#define NMR_NMAX 32
int  nav_map_dir(char* out, size_t cap);         /* <图>\edit 或 <图>\final（相对 g_packRoot） */
int  nmbin_read(const char* path, float** v, unsigned** t, int* nv, int* nt);
int  nmbin_write(const char* path, const float* v, int nv, const unsigned* t, int nt,
                 int addN, int cutN);
int  nmrect_apply(const char* dir, float** v, unsigned** t, int* nv, int* nt,
                  unsigned char** flag);
void nmrect_menu(int arg);                        /* 0 画 1 移动 2 删 3 重贴 4 吸附 5 合并 */
int  nmrect_mouse(int btn);
void nmrect_tick(void);
void nmrect_scene_reset(void);
void nmrect_cancel(void);
int  nmrect_state(void);
int  nmrect_aim(V3* p);
int  nmrect_preview_rect(V3* a, V3* b, float* yaw, float* w, float* d, int* nx, int* nz);
void nmrect_basis(float yaw, V3* u, V3* v);
int  nmrect_dirty(void);
int  nmrect_save(void);
int  nmrect_live_apply(void);                    /* 合并补块并当场换 tile（不用重进图） */
int  nmrect_count(void);                         /* 当前内存里有几块补块 */
int  nmrect_ensure(const char* dir);             /* 读 navedit 进内存（空白图没有 bin 也要读） */
int  nmrect_undo_step(void);
int  nmrect_redo_step(void);
int  nmrect_undo(void);
int  nmrect_redo(void);
void nmrect_undo_reset(void);
void nmrect_rotate(int dir);
void nmrect_align_text(char* out, int cap);
int  nmrect_preview_bad(V3* pts, int maxPts);
void nmrect_preview_text(char* out, int cap);
void nmrect_stats(int* n, int* verts, int* iso, int* edges);
void nmrect_cell_step(int dir);
int  nmrect_snap(void);
float nmrect_cell(void);
int  nmrect_version(void);       /* 补块改一次 +1（待生效层用它判断要不要重画） */
int  nmrect_pending_count(void); /* 本会话改过、面网里还没有的补块数 */
int  nmrect_pending_get(int k, V3* a, float* yaw, float* w, float* d,
                        int* nx, int* nz, const float** h);
void nmrect_pending_clear(void); /* 当场生效换过 tile 之后，这些块已经在面网里了 */
void nmrect_pending_tick(void);  /* 待生效层：按高度表画实线网格（ed_ghost.c） */
/* 挖面：删三角形（ed_nmrect.c，2026-12-14） */
int  nmrect_cut_probe(const V3* p, float r, float dy, int* base, int* block);
int  nmrect_cut_anchor(const V3* from, V3* out);
int  nmrect_cut_mesh(const V3* p, float r, float dy, int* outBase, int* outBlock);
int  nmrect_write_base_bin(void);
void nmrect_cut_push_undo(const V3* p, float r, float dy);
void nmrect_mesh_take(float* v, unsigned* t, unsigned char* f, int nv, int nt);
extern float* g_nmVerts;
extern unsigned* g_nmTris;
extern unsigned char* g_nmTriFlag;   /* 每个三角形：bit0 = 底座，bit1 = 还没生效的补块 */
void editor_save_all(void);
int nav_conn_apply(P g, const NAVED* e, int on);
int nav_apply_edges(P g);
int nav_base_restore(P g);
int nav_base_restore_conns(P g, int idx);
P nav_pp(void);
int make_jump_link(V3 a, V3 b);
int jump_seen(const V3* a, const V3* b);
void jump_unsee(const V3* a, const V3* b);
int nav_apply_jumps(P g);
int cw_has(P nd);            /* 蹲走表：这个点是不是录制里蹲着走的（ed_nav.c 建表） */
int cw_near(const V3* p, float rxz, float ry);   /* 位置兜底：离蹲点多近 */
void crouch_walk_tick(void); /* 蹲走：人机路过蹲点就顶 crouchEndTime（ed_sample.c） */
int nav_add_live(P g, const V3* p);
int mk_kill_jump(const V3* takeoff, const V3* landing);
void nav_ed_desc(const NAVED* e, char* out, int cap);
void nav_undo(void);
void mke_note_area_move(int ai, const V3* oldp, const V3* newp);
void mke_desc(const MKE* e, char* out, int cap);
int ed_top_nav(void);
int ed_top_mke(void);
void ed_undo(void);
void ed_redo(void);
void nav_push(int kind, const V3* a, const V3* b);
void nav_push_dir(int kind, const V3* a, const V3* b, int dir);
int nav_pick_ray(P g, const V3* o, const V3* d, int* nearIdx, float* nearPerp);
void nav_add_here(void);
void nav_del_here(void);
void nav_set_tag(P nd, int tag);
int wp_guard_preview(void);
/* 梯子页的落点预览（2026-12-11）：0 = 不预览；1 = 「新建梯子」；
 * 2 = 「移动梯子」已选中等确认。返回非 0 时 ghost_tick 按梯子体积画虚线框。 */
int wp_climb_preview(void);
void ghost_tick(void);
void pack_stat(void);
void pack_init(void);
void wg_tick(void);
void wg_start(float gap, float link);
void wg_stop(const char* why);
void wg_scene_off(void);
void nav_cmd_tick(P g);
void bot_rebind_after_apply(void);
void nav_edit_tick(void);
void editor_map_name(char* out, int cap);
void menu_activate(void);
int editor_menu_key(unsigned vk, int ext);
void editor_on_key_plain(unsigned vk);
int  editor_on_mouse(int btn, int cx, int cy);
void editor_menu_wheel(int delta);
int editor_menu_is_open(void);
void menu_tick(void);
void bot_probe(void);
void crouch_jump_tick(void);
int arr_v3(P arr, int idx, V3* out);
void nav_diag(void);
void nav_path_probe(void);
void nav_route_probe(void);   /* 守卫点(二楼)和脚下是不是同一块图：每 5 s 一行，判出可达就停 */
void nm_load_tick(void);
void editor_tick(void);
int editor_nogen(void);
void editor_ensure_init(void);
void editor_on_key_mod(unsigned vk, int shift);
void editor_on_key(unsigned vk);
void editor_on_key_any(unsigned vk, int shift);
void editor_on_quit(void);
void editor_freecam_toggle(void);
void editor_freecam_tick(void);
void editor_start(const char* modDir);

/* ======================= 共享状态（定义在 ed_state.c） =======================
 * 只列出被两个以上文件引用的。只被一个文件用的变量定义在那个文件里，
 * 是 static，不进这里，-Werror=unused-variable 对它们继续生效。 */

extern HMODULE g_ga;
extern char g_log[MAX_PATH];
extern char g_dir[MAX_PATH];
extern char g_file[MAX_PATH];
extern char g_packRoot[MAX_PATH];
extern int g_navReadOnly;
extern int g_saveWarned;
extern int g_dirtyNav;
extern char g_navDir[MAX_PATH];
extern char g_packName[160];
extern char g_packFp[48];
extern int g_packSkip;
extern int g_navSearch;
extern char g_navSub[48];
extern char g_mapDirName[160];
extern char g_mkFp[64];
extern int g_inited, g_initFail;
extern int g_n, g_areaCount, g_curArea;
extern int g_nanoSafety;
extern int g_crouchAlways;     /* 新建蹲守点的默认模式：0 普通 / 1 常驻，存 markers.txt 的 # crouch_always */
extern P g_lastAstar;
extern P g_goCls, g_camCls, g_colCls, g_boxCls, g_crouchCls, g_areaCls, g_posCls;
extern P g_colType, g_boxType, g_crouchType, g_areaType, g_posType;
extern P g_nposListCls, g_nposListAdd, g_nareaListAdd;
extern P g_linkDicCls, g_linkDicRemove;
extern P g_rendCls, g_rendType, g_textCls, g_textType, g_canvasCls, g_canvasType, g_fontCls, g_fontType;
extern P g_matCls;
extern P g_meshCls, g_mfCls, g_mrCls, g_vec3Cls, g_i32Cls;
extern P g_jumpCls, g_tagCls, g_jumpLinkCls;
extern P g_mmCls, g_mmInstField;
extern P g_mfType, g_mrType, g_jumpType, g_tagType;
extern P g_matSlot[17];
extern int g_matReady;
extern int g_matDeadLog;
extern NAVED g_ned[NAV_ED_MAX];
extern int g_nedN;
extern int g_redoN;
extern int g_edStep;
extern NAVDROP g_drop[NAVDROP_MAX];
extern int g_dropNext;
extern NAVDROP g_lastDrop;
extern NAVED g_lastJump;
extern int g_nedBlank;
extern int g_nedGrow;
extern int g_nedKeep;
extern P g_growGraph;
extern V3 g_jumpSeenA[JSEEN_MAX];
extern V3 g_jumpSeenB[JSEEN_MAX];
extern int g_jumpSeenN;
extern int g_growBase;
extern int g_growMade;
extern char g_nedPath[MAX_PATH];
extern int g_nedExpect;
extern int g_nedApplied;
extern int g_nedForceApply;
extern int g_nedWaitN;
extern int g_freeEnv, g_freeOn, g_freeInited, g_freeVcamOff, g_freeWarned, g_freeEnvRead;
extern P g_freeCam, g_freeVcamGo, g_freeTrCls, g_freeBrain, g_freeBrainCls;
extern float g_freeYaw, g_freePitch;
extern P g_nedGraph;
extern int g_nedHasA;
extern V3 g_nedA;
extern P g_pnodeCls, g_connCls;
extern P g_menu;
extern P g_menuHint;
extern P g_hudLine, g_hudLineGo;
extern char g_hudLineText[160];
extern P g_toast, g_toastGo, g_toastSh, g_toastShGo;
extern int g_wpMenuOn;
extern int g_wpMenuOpen;
extern int g_wpMenuSub;
extern int g_wpMenuSubSel;
extern int g_areaMoveAid;
extern int g_wpBrush;
extern int g_wpPath;
extern int g_wpAutoGround;
extern int g_wpArm;
extern int g_wpLinkStep;
extern char g_wpBrushName[16];
extern P g_guiFont;
extern int g_cjk;
extern MK g_mk[MAXM];
extern CLIMB g_climb[CLIMB_MAX];
extern int g_climbN, g_climbSel, g_visClimb;
/* 梯子撤销 / 重做栈（ed_state.c 定义，ed_undo.c 读写，菜单只读条数） */
extern CED g_climbEd[CLIMB_ED_MAX];
extern int g_climbEdN;
extern CED g_climbRedo[CLIMB_ED_MAX];
extern int g_climbRedoN;
extern unsigned char g_areaLive[MAX_AID];
extern int g_spawnOrigN[SPAWN_TEAMS];
extern int g_spawnOrigOk[SPAWN_TEAMS];
extern SPT g_spawnAdd[SPAWN_TEAMS][MAX_SPAWN_EDIT];
extern int g_spawnAddN[SPAWN_TEAMS];
extern SPT g_spawnDel[SPAWN_TEAMS][MAX_SPAWN_EDIT];
extern int g_spawnDelN[SPAWN_TEAMS];
extern P g_spawnWritten[SPAWN_TEAMS];
extern P g_spawnCaptured[SPAWN_TEAMS];
extern P g_spawnCls;
extern P g_spidFld[SPAWN_TEAMS];
extern P g_boxListCls[2];
extern BOXSTATE g_box[2];
extern float g_spawnGap;
extern int g_spawnGapOk;
extern int g_spawnHeightsFixed;
extern MKE g_mke[MKE_MAX];
extern int g_mkeN;
extern int g_mkeRedoN;
extern const COL COL_CROUCH;
extern const COL COL_CROUCH_BLUE;
extern const COL COL_CROUCH_NEUTRAL;
extern const COL COL_POS;
extern const COL COL_WHITE;
extern char g_ring[LOG_RING][128];
extern int g_ringN;
/* 蹲跳录制的一条记录：起跳节点 + 起跳位置 + 两次蹲的时间点。
 * 原来写在 editor.c 里是匿名 struct，跨文件没法 extern，拆出一个类型名。 */
typedef struct { P startNode; float x, y, z; float ct0, ct1; } CJREC;
extern int g_cjN;
extern P g_jpA[JP_MAX], g_jpB[JP_MAX];
extern int g_jpN;
extern int g_rootsN, g_rootsFull;
extern float g_xrAng;
extern SampleSess g_ss;
extern P g_plCls, g_plType, g_trPlayer;
extern int g_vnN;
extern VF g_vf[VIS_MAXF];
extern int g_vfN;
extern V3 g_nA[VIS_NBMAX], g_nB[VIS_NBMAX];
extern V3 g_eA[VIS_NBMAX], g_eB[VIS_NBMAX];
extern V3 g_jA[512], g_jB[512];
extern int g_visObjN;
extern int g_visOn;
extern int g_visDirty, g_visNoMesh;
extern int g_nmShow;
extern int g_visNodes;
extern int g_visNmlink;   /* 可视化：路点与可走面的连接（NodeLink） */
extern int g_visBot;      /* 可视化：准星选中人机的路径 / 目标 / 行为 */
extern int g_visBotAll;   /* 可视化：全员状态标签（人机头顶写行为，出问题补一行原因） */
extern char g_botLine[256];
extern P g_hudCanvasTr;   /* HUD 覆盖层 Canvas 的 Transform */
void botinfo_tick(void);
void botall_tick(void);
void botall_label_tick(void);
void area_label_tick(void);
void area_label_reset(void);
void botinfo_pin_next(void);
void botinfo_draw(void);
int nav_nodelink_vis_count(void);
int nav_nodelink_vis_get(int i, V3* a, V3* b);
int nav_nodelink_vis_refresh(void);
extern int g_visNano;
extern int g_visAreaLabel;   /* 守卫区头顶编号 A/B/C + 区内守卫点数 */
extern int g_visEntry;
extern int g_visEscape;
extern int g_visELine;
extern int g_visCrouch;
extern int g_visBorn;
extern int g_visSupply;
extern int g_visBox;
extern int g_visJump;
extern int g_visTag;
extern int g_nmWireTri, g_nmWireVert;
extern int g_nmDirty;
extern int g_sceneAge;
extern P g_trKlass;
extern P g_trBaseKlass;
extern int g_badTr;
extern int g_cArea, g_cPos, g_cCrouch, g_cSpawn, g_cJump, g_cTag;
extern int g_bNV, g_bNI;
extern double g_pfSum, g_pfMax;
extern char g_miss[256];
extern int g_navBadNode, g_navBadConn;
extern int g_nativeJumpLogged;
extern P g_pendMesh[2], g_pendGo[2], g_pendMf[2], g_pendMr[2];
extern int g_dirStyle;
extern P g_dirMesh, g_dirGo, g_dirMf, g_dirMr;
extern unsigned g_dirSig;
extern P g_dirLabel, g_dirLabelGo;
extern int g_dirSrc;
extern int g_dirIdx;
extern int g_dbgInactive;
extern int g_hookCalls, g_hookLogs;
extern P g_rmA[4096], g_rmB[4096];
extern P g_ghostGo, g_ghostMf, g_ghostMr;
extern V3 g_ghostPv;
extern int g_ghostPvOk;
extern int g_ghostValid;
extern int g_ghostPrev;
extern int g_ghostPvIdx;
extern P g_aMarkMesh, g_aMarkGo;
extern P g_ghostArrowMesh, g_ghostArrowGo;
extern P g_prBotCls, g_prBotType, g_prStopFld;
extern int g_nmVN, g_nmTN;
