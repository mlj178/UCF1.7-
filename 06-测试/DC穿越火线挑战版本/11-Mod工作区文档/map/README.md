# 神秘营地地图模块（map）

> 位置：`06-测试\ucf_mod\dc\map\`。本模块只保存神秘营地独立新场景的工程资料；迁移规划与全局执行记录在 `06-测试\DC穿越火线挑战版本\`。

## 1. 当前状态

- **M-01 神秘营地地图资产导出与坐标表：已完成（2026-12-16）。** 从只读 DC 原版导出 7 个原始网格（6 个静态建筑网格加 1 个天空盒网格）、42 张材质引用贴图、8 张光照贴图、材质/碰撞体/层级数据，以及 70 行 NPCpoint 坐标朝向表。只读校验通过，详见 [执行记录](../../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-01-神秘营地地图资产导出与坐标表.md)。
- **M-02 神秘营地独立新场景 Unity 资源重建：已完成（2026-12-16 续作）。** 在隔离工程 `dc\map\unity\ShenMiYingDi` 用 Unity 2020.3.30f1c1 实际重建独立静态场景：7 个原始网格（6 静态建筑+天空盒）生成真实 Mesh 资产，45 个实际 URP/Lit 材质资产（43 张有主贴图）、45 个持久化 Unlit 预览材质；场景仅含原生几何/相机/灯/碰撞体，无 DC 脚本或 MonoBehaviour。YAML 实测 MeshRenderer=7、MeshCollider=17、BoxCollider=3；节点 world 变换、碰撞 enabled/trigger/原激活态来自 M-01。实际渲出 overview/two angles/top/sky exterior 4 张1600×900截图，均无粉色、有真实纹理。详见 [data/m02_unity_build.json](data/m02_unity_build.json)、[执行记录](../../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-02-神秘营地独立新场景Unity资源重建.md)。预览使用内建 Unlit 材质验证贴图，45个URP材质为真实保存资产；未在URP管线实拍、未做角色行走物理测试、未装UCF运行时（后续M-04/M-05/M-06）。
- **M-04 出生点与 A* 数据：进行中（工程草稿阶段）。** Unity物理探测得到出生草稿[0,-54.8186,0]、3363采样/3159可走/172本地可达节点/297边、69/70点位落地命中；见 [data/m04_nav_preparation.md](data/m04_nav_preparation.md)。尚未写入 UCF MapManager.pointDic/AstarPath，未实机行走或寻路，M-04未完成。
- **M-05 路线 A 最小启动原型：进行中（独立静态场景已由纯插件载入 UCF，运行时管理器未装配）。** 已盘点 UCF 原版 level11 的 478 对象、52 个 MonoBehaviour，见 [data/m05_ucf_runtime_inventory.json](data/m05_ucf_runtime_inventory.json)。用户批准纯插件专项后，隔离进程实测 `il2cpp_resolve_icall` 可取得 `AssetBundle.LoadFromFile_Internal`，最终插件把 M-02 独立场景包实际载入 UCF，实拍见 [m06_runtime_challenge_static_scene.png](data/evidence/m06_runtime_challenge_static_scene.png)。目前没有 GameManager/MapManager/玩家/HUD/寻路，不能操控角色，仍不宣称可玩。
- **M-06 挑战模式入口与独立地图包：进行中（入口原型与静态场景加载实际跑通）。** 共享插件新模块 `src/dc_challenge.c` 往 `UI_GameRoom.mapDatas` 和模式下拉追加运行期「挑战模式」，地图下拉只有「神秘营地」；控制台两种身份底栏都有「挑战模式 · 神秘营地」入口，开关 `dc_challenge` 默认开。外部 Unity 构建的独立场景包在 `run/gamepatch/12_DC神秘营地挑战模式/`，已定向新增到用户指定的工作副本，不改原版 level/sharedassets/globalgamemanagers。详见 [执行记录](../../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-06-挑战模式入口与静态场景加载原型.md)。
- 当前手测可看到「挑战模式 → 神秘营地」并进入带贴图的静态总览场景；角色移动、UCF 运行时管理器、HUD、挑战规则、刷怪与结算仍未实现，设计验收仍以 M-04/M-05/M-06 完整可玩标准为准。

## 2. 已有成果

| 成果 | 位置 | 数量或规模 |
| --- | --- | --- |
| 机器可读总清单（含输入/输出哈希） | [data/map_assets_inventory.json](data/map_assets_inventory.json) | 7 个网格、42 张贴图、8 张光照贴图、65 个来源导出文件哈希 |
| 人读资产清单 | [data/map_assets_inventory.md](data/map_assets_inventory.md) | 数量核对、网格/材质/贴图/光照/碰撞体表 |
| 原始网格 OBJ | `source/meshes/*.obj` | 6 个静态建筑加天空盒 `Box001`；合计 18,428 顶点、10,567 三角面 |
| 网格原始通道/子网格/材质槽元数据 | `source/meshes/*.mesh.json` | 每个网格一份，含顶点、法线、UV0、UV1、切线、索引 |
| 原始贴图 PNG | `source/textures/` | 42 张，去重后全部被 MeshRenderer 材质引用 |
| 原始光照贴图 PNG | `source/lightmaps/` | 4 组共 8 张，每组 light 与 dir |
| 渲染设置快照 | [source/lighting/render_settings.json](source/lighting/render_settings.json) | 雾、环境色、反射等原值，供 M-02 重建参考 |
| 材质表 | [data/materials.json](data/materials.json)、[data/materials.csv](data/materials.csv) | 渲染器引用去重后 46 份，其中 MeshRenderer 45 份，另 1 份 `Sprites-Default` 仅由 SpriteRenderer 使用 |
| 碰撞体表 | [data/colliders.json](data/colliders.json)、[data/colliders.csv](data/colliders.csv) | 17 个 MeshCollider 加 3 个 BoxCollider，含 enabled、trigger、激活层级、世界变换与本地尺寸 |
| 层级表 | [data/camp_hierarchy.json](data/camp_hierarchy.json)、[data/camp_hierarchy.csv](data/camp_hierarchy.csv) | 神秘营地根下 27 个 GameObject、22 MeshFilter、19 MeshRenderer 原状 |
| NPCpoint 坐标表 | [data/npc_points.json](data/npc_points.json)、[data/npc_points.csv](data/npc_points.csv)、[data/npc_points.md](data/npc_points.md) | 70 行：1 个根容器、10 个组锚点、48 个常规刷怪标记、3 个箱子点、1 个 Boss 点、7 个 NPCpointShot 标记 |
| 导出脚本 | [source/scripts/export_map_assets.py](source/scripts/export_map_assets.py) | 需 UnityPy 1.25.4、Pillow；只读 DC 原版并重写本模块 source/data |
| 只读校验脚本 | [source/scripts/verify_map_assets.py](source/scripts/verify_map_assets.py) | 核对数量、SHA-256、PNG 签名、OBJ 结构、法线单位长、坐标/四元数有限与归一、CSV 行数 |

口径说明：评估文档的「45 个材质」对应 MeshRenderer 引用去重；把 SpriteRenderer 的 `Sprites-Default` 也算入时为 46。贴图去重后两种口径都是 42 张。`Default-Material` 是内建默认材质，其 shader 在 DC 资产中没有可读名称，清单记为 `null`。

## 3. 目录与文件分类

```text
dc\map\
├─ README.md                         本说明（成果/入口）
├─ source\
│  ├─ meshes\                       原始素材：7 个 OBJ 与 7 个 .mesh.json
│  ├─ textures\                     原始素材：42 张材质贴图 PNG
│  ├─ lightmaps\                    原始素材：8 张 DC 烘焙光照贴图 PNG
│  ├─ lighting\render_settings.json  原始参数快照
│  └─ scripts\                      源文件：导出/校验脚本；probe_dc.py 是探查中间脚本
├─ data\                            成果：机器/人读数据表、校验基线
├─ unity\                           中间工程预留目录，M-02 使用；当前无 Unity 工程
├─ patches_src\build\               打包源预留目录，M-06 使用；当前无补丁包
└─ docs\                            m01_export.log 导出日志等检查记录
```

| 类别 | 文件 | 说明 |
| --- | --- | --- |
| 原始素材副本 | `source/meshes/`、`source/textures/`、`source/lightmaps/`、`source/lighting/` | 从 DC 只读解出，PNG/OBJ 为解码后的标准交换格式，重跑导出脚本可重建 |
| 源文件/代码 | `source/scripts/export_map_assets.py`、`verify_map_assets.py` | 必须保留；删除后需从版本控制恢复，否则不能一键重导和校验 |
| 成果 | `data/` 全部表、哈希基线与 `README.md`、执行记录 | 必须保留；导出脚本可重建数据表，手写文档需从版本控制恢复 |
| 中间/可重建 | `source/scripts/probe_dc.py`、`docs/m01_export.log`、`docs/evidence/` 写入探针 | 不参与部署；日志/探针可删但不建议在未确认前清理，本次未删 |
| 当前可删除但本次未删 | `probe_dc.py`、`docs/m01_export.log` | 可由最终导出脚本/校验重新生成证据；删除后从 git 或重跑恢复 |

DC 原版与 UCF 原版目录均未被修改。本次未创建或修改任何游戏目录文件。

## 4. 复现与校验

在 `06-测试\ucf_mod\dc\map` 目录运行：

```powershell
python source\scripts\export_map_assets.py
python source\scripts\verify_map_assets.py
```

预期校验输出：`OK: M-01 verified: 7 meshes (6 buildings + skybox), 42 textures, 46 materials (45 MeshRenderer + 1 SpriteRenderer), 8 lightmaps, 17 MeshCollider + 3 BoxCollider, 70 NPCpoint nodes; all hashes and table checks pass`。

坐标系为 Unity 世界坐标（左手系，Y 向上）。`npc_points.json` 同时给出局部/世界位置、局部/世界四元数 (x,y,z,w)、Unity ZXY 欧拉角、世界 forward/up/right 基向量与角色分类。源码仅适用于 DC 的 Unity 5.3 单流 float32 顶点通道；遇到不支持通道会报错停止，不会静默写错数据。M-01 原始导出经 M-02 实际导入 Unity 并渲染验证；UCF 游戏内渲染/行走/UCF 管线属于后续 M-05/M-06。

## 5. M-02 独立场景重建成果（2026-12-16 续作）

- 工程：`dc\map\unity\ShenMiYingDi`（Unity 2020.3.30f1c1，URP 10.8.1 从本机缓存解析）。只从 M-01 导出/表生成，不复制任何原版 UCF 地图对象，不加载 DC Mono 脚本；模板自带未执行的 `UcfBuild.cs` 仅为参考脚手架。
- 输入预处理：`patches_src\build\prepare_m02_unity.py` 从 M-01 `.mesh.json` 生成 `Assets/M02Input/Meshes/*.m02mesh` 与简化 JSON，保留原始顶点/展开UV/切线，不经过 OBJ 轴变换。
- 编辑器重建脚本：`unity/ShenMiYingDi/Assets/Editor/M02MapRebuild.cs`。构建7个真实 Mesh 资产：polySurface52/161/171/172/175/176与Box001，保留原 world pos/quat/scale 与多材质子网格；原内置 Quad 仅用于碰撞的重建为自有单位 Quad 资产，不冒充 DC 原网格。
- 材质：45个 MeshRenderer 材质各生成 `Assets/M02Generated/Materials/M02_*.mat`（真实 URP/Lit，`_BaseColor`/`_BaseMap`/透明初步配置）及 `PreviewMaterials/M02P_*.mat` 内建 Unlit 持久预览材质；43个主贴图有编号引用，2个无主贴图材质用纯色预览（含 Default-Material）。天空盒外部预览显示西部荒野橙色天空纹理。
- 碰撞：`MeshColliders=17`（6建筑用对应自重建Mesh，11个原Quad碰撞用生成Quad）、`BoxColliders=3`（两个 AddAmmo trigger 和一个隐藏挡板原非trigger）；保留原激活状态与原 enabled/trigger。未做角色/物理行走实拍，留待M-04/M-05/M-06。
- 证据：`data\m02_unity_build.json`、`data\evidence\m02_unity_overview.png`、`m02_unity_overview_b.png`、`m02_unity_top.png`、`m02_unity_sky_exterior.png`、`patches_src\build\m02_unity_editor.log`与`m02_unity_player.log`。复验运行 `python source\scripts\verify_unity_map.py`，检查45 URP材质GUID、场景YAML组件数、4图1600×900/品红比例0/非背景与颜色丰富度。
- 文件分类：`M02Generated`（Mats45/Meshes8/PreviewMaterials45/Scene1）与截图是成果需保留；`M02Input`是可由源生成的中间输入；`Library/Temp/Logs/UserSettings/obj`为可重建缓存本次未删；`prepare_m02_unity.py`、`M02MapRebuild.cs`、`verify_unity_map.py`为必须保留源码。
- 边界：这是独立静态地图资源/场景重建，不含 UCF运行时、A*、出生点、HUD、控制台或部署包。URP材质已实际保存但预览截图用内建Unlit；真正URP管线渲染/游戏内行走/部署还原属于后续任务，未写 UCF 游戏目录。

## 6. M-04 当前草稿（2026-12-16 续作，进行中）

- 源脚本：`source/scripts/probe_player_spawn_dc.py`、`unity/ShenMiYingDi/Assets/Editor/M04Probe.cs`、`patches_src/build/{finalize_m04.py,verify_m04_draft.py}`；输出 `data/m04_*`、`data/nav/m04_walkable_grid.json`。
- 已实测：原DC Player出生参照[0,-53.78,0]及朝向；M-02地面射线在y=-55.8386，建议落地草稿根y=-54.8186（胶囊半高1m+0.02间隙），胶囊无重叠。可走面高程图/可达连通分量和70点落地映射已输出并独立重算校验。
- 局限：高程图仅取最上表面、0.45m邻接阈值偏保守，只得到172节点局部连通草稿，不是全图最终A*；未写UCF现有MapManager/AstarPath，未做角色行走/寻路实机测试，M-04保持进行中，后续随M-05/UCF运行时集成。

## 7. M-05 只读调研（进行中，未完成）

- 探针 `source/scripts/probe_ucf_runtime_inventory.py` 仅只读UCF原版level11并写本模块inventory；不运行游戏、不改原版。盘点关键MB宿主及原始大小见JSON。
- 当前路线A仍未打通：静态工程缺少UCF运行时管理器/相机臂/已有A*图，M-04在UCF内定稿与M-06入口均不能以静态场景替代；下一步需要真实UCF装配原型，若触及新增UCF类/字段/方法先登记06等用户批准。

## 8. M-04 图路径草稿补充（2026-12-16，仍进行中）

- `patches_src/build/analyze_m04_graph.py` 从172个草稿节点建立对称邻接：297条无向边、单连通分量；草稿图上Dijkstra从出生到最远节点19边/代价57.003，所有边界测试点可达。
- 59个实战叶标记距最近草稿可达节点 ≤4.5m仅15个、≤6m仅25个，明确说明局部连通草稿不覆盖全图；没有转成UCF AstarPath格式或实机寻路。结果见 `data/nav/m04_nav_graph_checked.json`，`verify_m04_draft.py`已扩展但仍只证明工程草稿。

## 9. M-04 1m 精细草稿（2026-12-16续作，仍进行中）

- `M04Refine.cs` Unity实测29575采样/27795可走点；`analyze_m04_fine.py` 选定相邻|Δy|≤0.6m的工程连通草稿：3140节点、5749条无向边、从出生格单连通；Dijkstra最远138跳/代价138.0001；59叶标记最近草稿点≤4.5m为52个、≤6m为58个，最远离群约6.59m。
- 数据：`data/nav/m04_fine_walkable_raw.json`、`m04_fine_graph_checked.json`、`m04_fine_analysis.json`；独立校验 `patches_src/build/verify_m04_fine.py`通过。该草稿比3m初稿覆盖显著提升，但仍只是高程图工程底稿，阈值0.6m属草稿选择，未转成UCF AstarPath、未做运行时坡道/行走/寻路验收。旧M04Probe源码保留为.reference.txt不参与编译。

## 10. M-05 脚本类解析补充（仍只读调研）

- `source/scripts/probe_ucf_runtime_scripts.py` 解析原版 level11 的52/52 MonoBehaviour脚本PPtr到MonoScript类名；结果 `data/m05_ucf_runtime_scripts.json`。
- 关键类：A*→AstarPath(AstarPathfindingProject.dll)；GameManager宿主还含PlayerController；各UCF管理器在Assembly-CSharp；相机臂跨Cinemachine.dll(CinemachineFreeLook/VirtualCamera/Composer等)；主相机还有URP附加数据/Volume；泛名节点为LockVelocityArea/TriggerEnterSound等。仍未运行/装配原型。

## 11. M-05阻塞与目标状态（2026-12-16收口）

- 52/52 MonoBehaviour脚本PPtr解析到5个程序集；独立Unity工程不包含也不可编译UCF IL2CPP运行时管理器/AstarPath/Cinemachine组件，未得到合法装配路线。已将M-05标为阻塞并登记06 §6（仅未决集成方向，无具体新增UCF类/字段/方法提案，不是批准请求清单）。
- M-04保持进行中：最终MapManager/AstarPath写入依赖运行时；M-06～M-12未启动。不得改用复制原版骨架绕过约束。
