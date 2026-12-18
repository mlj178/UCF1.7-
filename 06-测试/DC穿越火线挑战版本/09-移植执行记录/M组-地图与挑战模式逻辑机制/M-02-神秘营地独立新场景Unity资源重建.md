# M-02-神秘营地独立新场景Unity资源重建 执行记录

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-16 |
| 执行人 | M组执行代理 |
| 所属分组 | M组-地图与挑战模式逻辑机制 |
| 任务编号与名称 | M-02-神秘营地独立新场景Unity资源重建（不含UCF启动） |
| 关联文档 | 08-迁移任务与进度表.md、06-新增字段与改动清单.md、07-Mod落位与控制台部署.md |
| 任务状态 | 已完成（静态独立场景/材质初建/碰撞数据重建通过 Unity 2020.3 实际渲染与结构校验；不含 UCF 运行时，不宣称 URP 管线渲染或角色行走已验收） |

## 2. 目标与前置

- 目标：把 M-01 的原始网格/贴图/材质参数/碰撞数据在 Unity 2020.3.30f1c1 中重建成独立新场景，路线 A 的纯场景内容层，不复制原版地图骨架、不依赖 DC 脚本、不包含 UCF 启动。
- 前置：M-01 已完成并校验通过；B-01 完成。隔离工程 `06-测试\ucf_mod\dc\map\unity\ShenMiYingDi`，从既有模板复制骨架但只在本模块工程内开发，未改模板或他组工程。

## 3. 执行步骤

| 步骤 | 操作 | 工具/命令 | 输入 | 输出 | 结果 |
| ---: | --- | --- | --- | --- | --- |
| 1 | 起项记录、更新08/索引 | tools.write/edit | 最新08、MANIFEST | 本记录、M-02进行中 | 成功 |
| 2 | 复制隔离Unity工程并加URP包依赖 | 桌面PowerShell、tools.edit | 00_模板\unity、本机URP缓存 | dc\map\unity\ShenMiYingDi Packages\manifest.json | 成功 |
| 3 | 从M-01数据生成Unity输入 | `python patches_src\build\prepare_m02_unity.py`（桌面PowerShell） | inventory、materials.json、camp_hierarchy.json、colliders.json、source/meshes/*.mesh.json | Assets/M02Input/Meshes/*.m02mesh、materials_m02.json、scene_m02.json | 修正脚本父目录层级与缺失UV1通道填充后成功；7网格、45材质、20碰撞 |
| 4 | Unity编辑器重建静态资源/场景/预览 | `Unity.exe -projectPath ... -executeMethod M02MapRebuild.Run -logFile ...\m02_unity_player.log -quit` | M02Input | Mesh资产8、URP材质45、预览材质45、场景1、4张截图、data\m02_unity_build.json | 经字段名/路径层级修正后成功，退出并写 DONE_M02 |
| 5 | 独立只读校验 | `python source\scripts\verify_unity_map.py` | m02_unity_build.json、M02Generated、场景YAML、截图 | OK摘要与各图统计 | 通过 |
| 6 | 同步README、执行记录、08、MANIFEST | tools.write/edit | 结果 | 模块文档与共享状态 | 已完成 |

### 3.1 失败与修正

- 首次运行编译错误 `RNode` 无 `node`：行为使用 `nodePath`，补 RNode.nodePath 字段并统一引用。
- 之后两次因编辑器脚本计算模块目录父级层数错误，日志写向不存在路径或DC目录而报 DirectoryNotFoundException，未生成场景或写到原版；改成从 `Application.dataPath` 上溯3级到 `map` 后正常运行。
- prepare 初版脚本解析父目录多算一级，导致数据路径重复 dc\dc；修正 parents[4] 后读到 M-01 数据。Box001 没有 UV1 通道，preview packer 初版索引越界，改为缺省通道填0后成功。
- Unity控制台管道中文日志出现乱码（只影响显示/日志名显示，场景节点与文件正常）；最终以m02_unity_build.json、场景YAML和独立PBG校验为准。

## 4. 执行结果

- **独立场景构建成功**：`Assets/M02Generated/Scenes/ShenMiYingDi_Static.unity`，根 `ShenMiYingDi_Independent` 仅由新生成的原生 MeshRenderer/MeshCollider/BoxCollider/相机等构成，无任何MonoBehaviour/DC脚本、无复制UCF原版对象。重建7个可见原始网格：六个polySurface建筑加Box001天空盒，数据来自M-01解包顶点（不通过有轴向转换的OBJ导入）。
- **材质**：45个MeshRenderer引用材质逐个生成真实 `.mat`，YAML shader均指向 URP/Lit GUID `933532a4fcc9baf4fa0491de14d08ed7`，有 `_BaseColor`/`_BaseMap`及透明/不透明初设；43张主贴图被引用（2个无主贴图材质如Default-Material使用纯色预览）。45个持久化内建Unlit预览材质用于实际截图。身体与材质资产初建完成，未做最终美术调参或URP管线实拍。
- **碰撞重建**：场景YAML实测 MeshCollider 17（`--- !u!64`），BoxCollider 3（`--- !u!65`），MeshRenderer7（`--- !u!23`）。六建筑MeshCollider共用自重建对应几何（convex=false）；其余11个原Quad碰撞用新生成单位Quad，仅作碰撞辅助，不声称为原DC自定义网格。3个BoxCollider包括2个AddAmmo isTrigger=true与1个隐藏挡板isTrigger=false。保留原active/enabled/trigger；未激活的原辅助碰撞在场景中仍存在但保持inactive。未做CharacterController行走/物理射线实测，M-04/M-05/M-06继续验收。
- **Unity实际渲染证据**：Unity 2020.3.30f1c1真实启动运行，最终日志尾部 `DONE_M02`、计数 `meshColliders=17 boxColliders=3 urp=45 preview=45 textures=43`。视角实际渲出4张1600×900 PNG：`data/evidence/m02_unity_overview.png`（470,982B，SHA256 f8023702...6114bf2a）、`m02_unity_overview_b.png`、`m02_unity_top.png`、`m02_unity_sky_exterior.png`。独立校验各图品红像素比例0、非背景比例分别约15.77%/13.64%/28.51%/51.69%、不同颜色数26362/22867/21404/3853，实际目视屋顶、岩壁、帐篷、围栏、地面、天空纹理均显示正常，无粉色/丢贴图。
- **边界**：天空盒保存在场景及材质资产中，预览截图隐藏了从内部可能遮挡/背面剔除的天空并在外部单独展示其纹理；最终场景默认sky关闭以便编辑器直接查看建筑，天空资产/材质保留可恢复。本次没接UCF运行时、没装GameManager/MapManager/Astar/相机臂、没写出生点/A*，所以不是可玩地图、Console无新入口；这些属于M-04/M-05/M-06。
- **文件/原版影响**：仅工程端map模块/共享记录变更，未写DC或UCF原版，未新增UCF类/字段/方法，未生成gamepatch。未删除既有文件；Unity重跑对本组生成材质执行更新。Library/Temp/Logs等中间缓存保留未删，可重建。

## 5. 文件增删改记录

### 5.1 新增文件/目录（主要）

| 路径 | 用途 | 说明 |
| --- | --- | --- |
| `dc\map\unity\ShenMiYingDi\` | Unity 2020.3.30f1c1独立场景工程 | Assets/ProjectSettings/Packages/生成资产+缓存 |
| `Assets\Editor\M02MapRebuild.cs` | 重建Mesh/Material/Scene/碰撞/截图 | 源文件必须保留 |
| `Assets\M02Generated\Meshes\M02_*.asset` | 7原始网格+1单位Quad | 成果 |
| `Assets\M02Generated\Materials\M02_*.mat` | 45实际URP/Lit资产 | 成果 |
| `Assets\M02Generated\PreviewMaterials\M02P_*.mat` | 45内建Unlit预览资产 | 成果/预览辅助 |
| `Assets\M02Generated\Scenes\ShenMiYingDi_Static.unity` | 独立静态场景 | 成果 |
| `Assets\M02Input\Meshes\*.m02mesh` 等 | pack后的Unity输入 | 中间可由脚本重建 |
| `dc\map\patches_src\build\prepare_m02_unity.py`、`m02_unity_editor.log`、`m02_unity_player.log` | 预处理脚本与运行证据 | 脚本保留，日志保留未删 |
| `dc\map\data\m02_unity_build.json`、`data\evidence\m02_unity_*.png`（4） | 结果记录与截图 | 保留 |
| `dc\map\source\scripts\verify_unity_map.py` | 独立只读校验 | 保留 |

### 5.2 修改文件

| 路径 | 修改前 | 修改后 | 还原 |
| --- | --- | --- | --- |
| M-02记录（本文件）、M组README/执行记录索引 | M-02未开始/起项 | M-02进行中再已完成与证据 | git按M-02行 |
| 08迁移任务与进度表 | M-02未开始，总览进行中1/未开始15 | M-02已完成，总览已完成10、进行中1（W-02）、未开始14；保留暂缓2/阻塞1与其他组状态 | 仅M-02行与总览 |
| dc\MANIFEST.md、dc\README.md、dc\map\README.md | 地图M-02未开始 | M-02已完成；登记工程/产物与边界 | 仅地图相关行 |

### 5.3 删除文件

无。未删除既有文件、未清理Unity缓存；本次未删任何文件。

### 5.4 UCF 1.7 原版目录影响

无。全程仅只读DC/M-01导出和本组模块写入；未改UCF游戏目录、src、app或其他组副本。

## 6. 验证与复验

- 通过：`python dc\map\source\scripts\verify_unity_map.py`（从ucf_mod运行相对路径按实际），结果 `OK: M-02 static Unity scene verified: 7 raw meshes + unit quad assets, 45 saved URP/Lit material assets, 45 persistent preview materials, scene YAML has 7 MeshRenderer / 17 MeshCollider / 3 BoxCollider and no MonoBehaviours; 43 textures mapped; 4 textured screenshots visible without pink.`。
- 复现顺序：桌面运行prepare脚本→Unity M02MapRebuild.Run（不加-batchmode）→verify_unity_map.py。Unity日志见patches_src\build；M-01的verify_map_assets.py复跑仍通过。未覆盖：URP pipeline实际渲染、物理行走匹配、A*/出生点/UCF启动、控制台入口与部署包。

## 7. 复盘

- Unity 2020.3 对 OBJ 会做轴/分组拆分，M-02改用原始数组二进制输入以保持路线A源数据坐标；M-03的静态OBJ预览只用于外形，不等同M-02精确场景输入。
- 预览材质必须保存为工程资产并被场景引用，临时Material保存场景会成fileID0导致粉红；最终PreviewMaterials全持久化，场景YAML引用GUID。
- 下次M-04/M-05直接在本工程/场景扩展时：先配置URP Renderer资产再进行真实URP截图；使用原始collider记录做角色物理测试，不要修改受保护原版场景。

## 8. 文档同步

- [x] 08 M-02 已完成，总览计数同步
- [x] 组内README、执行记录索引同步
- [x] MANIFEST、dc/README、map/README同步
- [x] 06新增字段清单无需新增（本任务未改UCF游戏类）
