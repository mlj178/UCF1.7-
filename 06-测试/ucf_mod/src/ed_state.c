/* ed_state.c - 所有共享状态的定义（唯一一份）
 *
 * 由 editor.c 拆分而来，2026-12-02。只放被两个以上文件引用的变量（其余已按归属挪回各自模块并恢复 static）。
 * 新增状态：定义写这里，extern 写 ucf.h，别在功能文件里再开 static。
 */
#include "ucf.h"



/* 守卫区 / 守卫点（Bot_NanoGuardArea / Bot_NanoGuardPos）现造是可以的，但
 * Awake / Init 依赖的字段必须先补齐 —— 2026-11-25 16:17 的闪退就是没补：
 *   1) Bot_NanoGuardArea.Awake()（GameAssembly 0x10B300A0）先读 this.posList，
 *      非空才用 GetComponentsInChildren 收子物体再登记 SpareAreaList；运行时
 *      AddComponent 只有 .ctor 里 new 的 posList 非空，entrancePos / neighborAreas /
 *      escapeAreas / escapePos 四个数组全是 null。
 *   2) Bot_NanoGuardPos.Init()（0x10B30E80）是
 *        this.area = area;
 *        l = new List<Vector3>(); l.AddRange(this.zoomPos);
 *        l.AddRange(area.entrancePos);  this.zoomPos = l.ToArray();
 *      两个 AddRange 碰到 null 都抛 ArgumentNullException。这个托管异常是在我们自己
 *      的 C 线程里抛的，IL2CPP 没有托管栈帧可以展开 -> std::terminate -> CRT 弹
 *      "This application has requested the Runtime to terminate it in an unusual
 *      way"（就是菜单「守卫区工具 -> 加守卫点」那一下闪退）。
 *   3) GetRandomZoomPos() 还要按随机下标取 zoomPos，所以 zoomPos 至少 1 个元素。
 * 现在 make_area / make_nanopos 的顺序是：守卫区先不激活 -> 补齐四个数组 -> 建点位并
 * 补 zoomPos -> Init -> 挂进 posList -> 最后激活守卫区，让 Awake 一次性把子点和自己
 * 登记好。改这两个函数之前先读这段。 */

HMODULE g_ga;

char g_log[MAX_PATH];

char g_dir[MAX_PATH];

char g_file[MAX_PATH];


/* ---- 三区路径（2026-11-18 建，2026-11-21 四区改三区）------------------------
 * ① 备份版 navdata\native / ② 开发版 navdata\dev / ③ 游戏目录 <ucf_mod>（运行时）。
 * ② 里 final\ 是成品（多版本，一版一整套）、packs\ 是编辑中，vis\ 收件箱，archive\ 历史。
 * 三档启动（控制台决定）：成品 = UCF_PACK_DIR=②\final + UCF_PACK=<版本名>，
 * 按「包」读 ②\final\<版本>\<指纹>.txt —— 一版一整套数据，控制台选启动哪个版本；
 * 和编辑中同一套加载逻辑（grow/keep 建点也生效），只读靠文件属性（游戏内保存失败）；
 * 编辑中 = UCF_PACK 指向 ② packs\（可写）；原版 = 总开关关，插件待机。
 * 2026-11-21 起 ③ 不再存数据（只放 dll / 配置 / markers\），游戏不读 ③\maps。
 * 测试包目录解析顺序：环境变量（控制台启动游戏时注入）> ucf_mod.json > 插件目录。 */
char g_packRoot[MAX_PATH];  /* 测试包根：UCF_PACK_DIR > cfg pack_dir > <dir>\packs */

int  g_navReadOnly;         /* UCF_NAV_READONLY=1：正式版 nav\ 不允许游戏内落盘 */

int  g_saveWarned;

int  g_dirtyNav;            /* <指纹>.txt：加点 / 删点 / 连线 / 跳链 */


/* ---- 测试包（UCF_PACK / UCF_FP）-------------------------------------------
 * 「UCF 控制台」启动游戏时递进来的环境变量，决定这次读哪套路线数据：
 *   UCF_PACK=chain_a   读 <插件目录>\packs\chain_a\<指纹>.txt
 *                      （不设 = 读 <插件目录>\nav\<指纹>.txt，即一直以来的正式版）
 *   UCF_FP=n0-...      只有当前场景指纹等于它才套用；别的图整包跳过，不动一个字节
 *   UCF_FPLABEL=...    只用于日志显示（图的中文名）
 * 包目录固定放在插件目录内：vis / markers / 日志也都挂在 g_dir 下，把 nav 单独指到
 * 工程端会让两套数据混用（导出、读数全乱），所以这里只换最后一级目录。 */
char g_navDir[MAX_PATH];   /* 路线数据目录：<dir>\nav 或 <dir>\packs\<包名> */

char g_packName[160];      /* 空 = 正式版；地图文件夹\包名，可以是中文文件夹 */

char g_packFp[48];         /* 空 = 不限图 */

int  g_packSkip;           /* 1 = 当前图不在本次测试清单里 */


/* ---- 成品档：一图一夹（2026-11-27）---------------------------------------
 * 成品在各图自己的文件夹里：<packRoot>\<图文件夹>\<sub>\<指纹>.txt
 *   UCF_PACK_DIR=<data\maps>  UCF_NAV_SEARCH=1  UCF_NAV_SUB=final
 * 成品档不设 UCF_PACK（没有“唯一一张图”），所以按当前场景指纹去各图文件夹里找；
 * 找到哪张图，markers.txt 就跟着那张图走（g_mapDirName）。 */
int  g_navSearch;          /* 1 = 按指纹搜 <packRoot>\*\<sub>\ */

char g_navSub[48];         /* 子目录名（成品 = "final"） */

char g_mapDirName[160];    /* 搜到的图文件夹名：markers\<图>\markers.txt 用它 */

char g_mkFp[64];           /* g_file 是按哪张图的指纹算出来的（防每帧重载） */


int  g_inited, g_initFail;

int  g_n, g_areaCount, g_curArea = -1;

/* 新建守卫点的默认安全等级（0~3）。菜单「守卫区工具 → 5」循环；
 * 存 markers.txt 的 # nano_safety 行，下次进图沿用。 */
int  g_nanoSafety = 3;

/* 新建蹲守点的默认模式：0 = 普通（always=false），1 = 常驻（always=true）。
 * 在标记页选中任一蹲守项后按 ← 选普通、→ 选常驻；只影响之后新放的点。
 * 存 markers.txt 的 # crouch_always 行，下次进图沿用。 */
int  g_crouchAlways = 0;

P    g_lastAstar;



















P g_goCls, g_camCls, g_colCls, g_boxCls, g_crouchCls, g_areaCls, g_posCls;

P g_colType, g_boxType, g_crouchType, g_areaType, g_posType;

/* Bot_NanoGuardArea.posList 的实际类型 List<Bot_NanoGuardPos> 和它的 Add()，
 * 以及 SpareAreaList（List<Bot_NanoGuardArea>）的 Add()：
 * 运行时新建的守卫区/守卫点必须自己挂进这两个列表（Awake 只在激活那一刻收一次）。 */
P g_nposListCls, g_nposListAdd, g_nareaListAdd;

/* Bot_JumpLink.linkDic（Dictionary<GraphNode, Bot_JumpLink>）的类型和 Remove(TKey)：
 * 删跳链时要把登记一起摘掉，否则 GetLink 一直能查到已销毁的对象。 */
P g_linkDicCls, g_linkDicRemove;

P g_rendCls, g_rendType, g_textCls, g_textType, g_canvasCls, g_canvasType, g_fontCls, g_fontType;


P g_matCls;

P g_meshCls, g_mfCls, g_mrCls, g_vec3Cls, g_i32Cls;

P g_jumpCls, g_tagCls, g_jumpLinkCls;

/* 2026-11-26 删除旧守卫（Bot_GuardArea / Bot_GuardPos）：游戏里没人用 ——
 * Bot_GuardArea 是空类、没被任何类引用；Bot_GuardPos 只当 Bot_CrouchPos 的基类。
 * 它们的类指针 / vis 开关 / 导出项一并删掉，别再去 FindObjectsOfType 白读。 */
P g_mmCls, g_mmInstField;

P g_mfType, g_mrType, g_jumpType, g_tagType;

P g_matSlot[17];  /* cached material per marker type 1..16   */

int g_matReady;

int g_matDeadLog;          /* 「材质死了」只记一次日志，免得刷屏 */

NAVED g_ned[NAV_ED_MAX];

int g_nedN;

int g_redoN;

/* 撤销步号：一次用户动作（放点 / 连边 / 贴地 / 删点）+1，同一步里的条目整组撤销。 */
int g_edStep;

NAVDROP g_drop[NAVDROP_MAX];

int g_dropNext;

NAVDROP g_lastDrop;   /* 最近一次 nav_drop_add 摘掉的条目（撤销/重做用） */

NAVED g_lastJump;     /* 最近一次 nav_drop_jump 摘掉的 jump add（撤销跳链删除用） */

int g_nedBlank;      /* 1 = 空白地图：原生点全禁；旧文件里的 blank 行也当 grow 读 */

int g_nedGrow;       /* 1 = 文件写了 grow：原生点标死 + 用 AddNode 新建节点 */

int g_nedKeep;       /* 1 = 文件写了 keep：原生点默认保留，只套 node add / del / move 增量 */

P   g_growGraph;     /* 已经 grow 过的图：同一张图只新建一次（节点没有删除 API） */

V3  g_jumpSeenA[JSEEN_MAX];

V3  g_jumpSeenB[JSEEN_MAX];

int g_jumpSeenN;

int g_growBase;      /* grow 之前的原生节点数 */

int g_growMade;      /* 上次 grow 新建的点数 */

char g_nedPath[MAX_PATH];

int g_nedExpect;     /* 进图套用后应有的节点数：只记基线，当前运行期不拿它做检测 */

int g_nedApplied;

int g_nedForceApply;   /* 控制台 apply 命令刚来：下一拍直接套用，不等零点图 / 稳定计数 */

int g_nedWaitN;

/* 车测自由视角（UCF_FREECAM=1 才启用；正常游戏完全不进这条路径） */
int g_freeEnv, g_freeOn, g_freeInited, g_freeVcamOff, g_freeWarned, g_freeEnvRead;

P g_freeCam, g_freeVcamGo, g_freeTrCls, g_freeBrain, g_freeBrainCls;

float g_freeYaw, g_freePitch;

P   g_nedGraph;

int g_nedHasA;

V3  g_nedA;

P   g_pnodeCls, g_connCls;

P g_menu;         /* UGUI Text: SyPB-style waypoint menu（左列） */
P g_menuHint;     /* UGUI Text: 菜单右列状态 / 后果（14/16px 灰） */

/* 走图采点的状态行（屏幕左上角）：只在采样开着时显示，wg_hud() 里改字 */
P g_hudLine, g_hudLineGo;

char g_hudLineText[160];

/* 屏幕中央提示（toast）：禁止操作 / 失败原因直接显示在屏幕中间（2026-11-26 用户要求）。
 * 和 F2 菜单共用一张 Canvas：黑影 + 亮红字两个 Text，锚点/轴心都在中心，
 * Y 上移 TOAST_Y 免得压住准星，TOAST_MS 之后自动隐藏。 */
P g_toast, g_toastGo, g_toastSh, g_toastShGo;

int g_wpMenuOn = 1;      /* cfg: wp_menu */

int g_wpMenuOpen;

int g_wpMenuSub;         /* 0 main 1 types 2 paths 3 areas 4 edit 5 display

                                 * 6 删路径/路点 7 删点位（按类型） 8 删区域（守卫区） */
int g_wpMenuSubSel;

/* 2026-11-28：整体移动守卫区要按两次 5（先选原区、再在新位置确认）。
 * 存 aid 而不是 g_mk 下标：中间删了别的标记，下标会左移。-1 = 没选中。 */
int g_areaMoveAid = -1;

/* 0 normal 1 jump 2 蹲守 BL 3 guard 4 area 5 tag 6 出生点 BL 7 出生点 GR 8 出生点 中立
 * 9 红箱 10 蓝箱 11 蹲守 GR（见 ucf.h 的 WP_BRUSH_*） */
int g_wpBrush;

int g_wpPath;            /* 0 both 1 A->B 2 接面网 */

int g_wpAutoGround = 1;  /* cfg: wp_autoground */

int g_wpArm;             /* next Enter/LMB places */

int g_wpLinkStep;        /* 1 need A, 2 need B */

char g_wpBrushName[16] = "normal";

P g_guiFont;      /* font borrowed from the game UI (has CJK glyphs) */

int g_cjk;        /* 1 = chosen font really has 中, hint text in Chinese */


MK g_mk[MAXM];
CLIMB g_climb[CLIMB_MAX];
int g_climbN;
int g_climbSel = -1;
int g_visClimb = 1;

/* 2026-12-12：梯子和点图 / 标记共用撤销步号，撤销永远反做最近那一步。
 * 栈放这里（不放 ed_undo.c）是因为编辑页要显示条数。 */
CED g_climbEd[CLIMB_ED_MAX];
int g_climbEdN;
CED g_climbRedo[CLIMB_ED_MAX];
int g_climbRedoN;

/* 1 = 这个 aid 的守卫区已经激活过（Awake 已跑、SpareAreaList 已登记）。
 * 守卫区建好先不激活：等第一个守卫点挂上去再激活，避免游戏拿到一个
 * "已登记但 posList 空"的守卫区（GetPos 返回 null，人机拿到后空转）。 */
unsigned char g_areaLive[MAX_AID];

int g_spawnOrigN[SPAWN_TEAMS];

int g_spawnOrigOk[SPAWN_TEAMS];

SPT g_spawnAdd[SPAWN_TEAMS][MAX_SPAWN_EDIT];

int g_spawnAddN[SPAWN_TEAMS];

SPT g_spawnDel[SPAWN_TEAMS][MAX_SPAWN_EDIT];

int g_spawnDelN[SPAWN_TEAMS];

P   g_spawnWritten[SPAWN_TEAMS];   /* 上次写回去的数组；游戏重建后指针会变 */

P   g_spawnCaptured[SPAWN_TEAMS];  /* 原生数组快照对应的那一份（重进图/重建后要重拍） */

P   g_spawnCls;                    /* SpawnPoint（值类型） */

P   g_spidFld[SPAWN_TEAMS];        /* SPID_BL / SPID_GR / SPID_Netural 静态字段 */

P   g_boxListCls[2];               /* IDList_RedBox / IDList_BlueBox 的 List<int> 类 */

BOXSTATE g_box[2];                 /* 0 = 红箱，1 = 蓝箱 */

/* 高度基准：原生出生点比"脚下地面"高多少（2026-11-27）。
 * 以前新增点 = 准星地面 + 0.05 m，比游戏自己的出生点低一截 —— 人机/玩家重生在
 * 平台面以下，CharacterController 直接穿下去（运输船上就是掉进虚空）。
 * 现在从本图原生点反推这个高度差，新增点一律按"地面 + 原生高度"摆。 */
float g_spawnGap;          /* 原生点 y - 脚下地面 y */

int   g_spawnGapOk;        /* 至少量到一个原生点 */

int   g_spawnHeightsFixed; /* 本图已经把新增点高度对齐过一次 */

MKE g_mke[MKE_MAX];

int g_mkeN;

int g_mkeRedoN;


/* marker type colours */
const COL COL_CROUCH = { 1.00f, 0.15f, 0.12f, 1.0f };  /* red：潜伏者 BL 蹲守点（槽 1） */

const COL COL_CROUCH_BLUE = { 0.15f, 0.40f, 1.00f, 1.0f };  /* blue：蹲守点蓝球项 / 朝向我蓝（槽 11） */

const COL COL_CROUCH_NEUTRAL = { 1.00f, 0.85f, 0.20f, 1.0f };  /* gold/yellow：蹲守点黄球项（中立 team=2，槽 14） */

const COL COL_POS    = { 0.10f, 1.00f, 0.25f, 1.0f };  /* green  */

const COL COL_WHITE  = { 1.00f, 1.00f, 1.00f, 1.0f };

char g_ring[LOG_RING][128];

int  g_ringN = 0;

int g_cjN;

P g_jpA[JP_MAX], g_jpB[JP_MAX];

int g_jpN;

int g_rootsN, g_rootsFull;


/* 屏幕中心射线和 transform.forward 的夹角（度）。0 = 相机投影严格居中；
 * 不是 0 说明屏幕中心那条射线和 forward 差一个角度 —— 旧实现（只认 forward）
 * 就是从这儿开始整体偏的。诊断用，不在主循环里打日志。 */
float g_xrAng = -1.0f;


SampleSess g_ss;

P      g_plCls, g_plType, g_trPlayer;

int g_vnN;

VF g_vf[VIS_MAXF];

int g_vfN;

V3 g_nA[VIS_NBMAX], g_nB[VIS_NBMAX];

V3 g_eA[VIS_NBMAX], g_eB[VIS_NBMAX];

V3 g_jA[512], g_jB[512];

int g_visObjN;


/* 2026-11-26 用户要求删除 Ctrl+E 导出与 Ctrl+Shift+X 只读采集：
 * export_* / collect_only / editor 三个开关连同全部代码一起清掉。
 * 2026-11-30 再删「NavMeshGraph 自动落盘」（nm_auto_tick / nm_dump）：
 * 原生可走面只当历史参考，工具端不再需要收件箱导出。
 * 留下的只有可视化、菜单和离线面图显示。 */
int g_visOn;

int g_visDirty, g_visNoMesh;

int g_nmShow = 1;          /* cfg: navmesh_show —— 画不画 A* 可走面线框 */

/* cfg: vis_* —— 每一类一个开关，同时决定「读不读」和「画不画」。
 * 「名单」= 游戏加载场景时登记出来、一直挂在类上的静态 List，不是实时算出来的；
 * 换图瞬间它们还指着上一张图正在销毁的组件，读位置就是野指针（2026-11-17 沙漠要塞
 * 进图闪退就是这么死的）。哪一类出问题就单独关哪一类。 */
int g_visNodes  = 1;       /* PointGraph 路点 / 连线（A* 图，不是名单） */
int g_visNmlink = 1;       /* 可视化：路点与可走面的连接（NodeLink） */
int g_visBot    = 1;       /* 可视化：准星选中人机的路径 / 目标 / 行为 */
int g_visBotAll = 1;       /* 可视化：全员状态标签（每只人机头顶写「在干什么」） */
char g_botLine[256];       /* 左上面板里那行人机信息 */
P g_hudCanvasTr;           /* HUD 覆盖层 Canvas 的 Transform（人机头顶标签挂它） */

int g_visNano   = 1;       /* 守卫区 + 守卫点（枚举场景组件） */

int g_visAreaLabel = 1;    /* 守卫区头顶编号 A/B/C + 区内守卫点数（vis_alabel） */

int g_visEntry  = 1;       /* 我们建的守卫区入口点（黄球，g_mk MT_ENTRY） */

int g_visEscape = 1;       /* 我们建的守卫区逃跑点（白球，g_mk MT_ESCAPE） */

int g_visELine  = 1;       /* 粉色入口连线：区/守卫点 -> entrancePos 的示意线 */

int g_visCrouch = 1;       /* SpareList_BL/GR：人类蹲守点（蓝/红） */

int g_visBorn   = 1;       /* MapManager：幽灵出生 / 保卫者出生 */

int g_visSupply = 1;       /* MapManager：中立点 / 补给箱（k 3） */

int g_visBox = 1;          /* MapManager：红箱 / 蓝箱（k 4-5，升级箱） */

int g_visJump   = 1;       /* Bot_JumpLink：跳点（FindObjectsOfType，不是名单） */

int g_visTag    = 1;       /* PointNodeTagModifier：标签区（同上） */

int g_nmWireTri, g_nmWireVert;  /* 可走面当前三角形/顶点数（日志显示） */

int g_nmDirty = 1;         /* 换图/开关变化后要重建 */

int g_sceneAge;            /* 进图后过了多少帧（VIS_SCENE_WAIT 之前不碰游戏组件表） */


P   g_trKlass;             /* Transform 的 il2cpp 类：comp_pos 用它挡掉「不是 Transform」的指针 */

P   g_trBaseKlass;         /* 普通 GameObject 的 Transform 类（g_trKlass 若是 RectTransform，父类就是它） */

int g_badTr;               /* comp_pos 拦下的坏指针个数（日志可看） */

int g_cArea, g_cPos, g_cCrouch, g_cSpawn, g_cJump, g_cTag;

int g_bNV, g_bNI;


/* "perf": true 时把一次体检的耗时累加，每 60 s 打一行 —— 回答「这东西吃不吃性能」，
 * 不用猜。默认关，关着时只有 2 次 QueryPerformanceCounter 之外没有额外开销。 */
double g_pfSum, g_pfMax;


char g_miss[256];

int g_navBadNode, g_navBadConn;   /* 读图时发现的坏节点/坏连接表 */


int g_nativeJumpLogged;   /* 原生跳链参数只打前 2 条 */

P g_pendMesh[2], g_pendGo[2], g_pendMf[2], g_pendMr[2];


int  g_dirStyle = 1;        /* 0=关 1=射线 2=扇形 */

P    g_dirMesh, g_dirGo, g_dirMf, g_dirMr;

unsigned g_dirSig;

P    g_dirLabel, g_dirLabelGo;

int  g_dirSrc;              /* 0=没有 1=自己的标记(g_mk) 2=游戏里的点(g_vf) */

int  g_dirIdx = -1;         /* 对应来源的下标（菜单里操作同一个点） */

int g_dbgInactive;

int g_hookCalls, g_hookLogs;

/* 2026-11-28：逐边射线过滤 —— 用游戏物理判断"这条边能不能过去"。
 * 从 A 腰高 (y+0.9) 朝 B 打一根射线，长度比两点距离短 15 cm；被挡就删掉这条边（双向）。
 * 只动边、不动点；不调用 A* 的 Scan（那会把节点清空）。 */
P g_rmA[4096], g_rmB[4096];

P g_ghostGo, g_ghostMf, g_ghostMr;   /* 准星处的虚线框 */

V3  g_ghostPv;                 /* 本帧预置点（菜单里显示坐标用） */

int g_ghostPvOk;

int g_ghostValid;              /* 0 = 这个位置按下去会被拒绝（画灰框，菜单里提示） */

int g_ghostPrev;               /* 1 = 这帧只是「守卫区工具」的落点预览：没开笔刷，按 5 才创建 */

int g_ghostPvIdx = -1;         /* 预置点吸到的路点索引；-1 = 新点 / 没吸到 */


/* 2026-11-20 用户需求：连路点时看不出谁是起点、方向朝哪。
 *   - A 起点：绿色方块 + 细竖条，换位置跟着走；
 *   - 终点 B：准星框变红；单向时在落点端画橙色箭头；
 *   - 已建成的单向边：中线画小箭头（见 edge_arrow / vis_draw）。 */
P g_aMarkMesh, g_aMarkGo;

P g_ghostArrowMesh, g_ghostArrowGo;

/* ---- 人机探针 / bot 采样共用的小工具 --------------------------------------
 * 2026-11-27 删掉了「人机巡线驱动 drive」（用户实测判定没用：空白图上没有可走点
 * 时它完全静默、对正常地图又不生效，留着只会误导）。这里保留探针与 bot 采样
 * 还要用的声明。 */
P g_prBotCls, g_prBotType, g_prStopFld;

int g_nmVN, g_nmTN;
float* g_nmVerts;      /* 进图合并后的可走面顶点（补块已经焊进来） */
unsigned* g_nmTris;
unsigned char* g_nmTriFlag;  /* 每个三角形：bit0 = 底座，bit1 = 还没进 A* 的补块 */

/* ---- 用 RESOLVE 宏间接引用的绑定（宏拼接，按名字扫不到，必须留在共享状态里）---- */
