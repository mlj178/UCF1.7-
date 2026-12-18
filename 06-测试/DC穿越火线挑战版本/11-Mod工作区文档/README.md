# DC Mod 工作区

本目录是 DC 穿越火线挑战版本迁移到 UCF 1.7 的 mod 工程端工作区。

> **葵项目归档（2026-12-16 18:14）：** C-03/C-05 已按用户要求归档、停止继续处理（仅在文档记录，不做归档压缩包）。未解决项和 UCF 1.7 原版影响核查见 [C-03-C-05-归档问题记录.md](../../DC穿越火线挑战版本/09-移植执行记录/C组-人物-葵/C-03-C-05-归档问题记录.md)。

## 规则

- 所有 DC 源文件、配置、Unity 工程、提取脚本、构建产物和文档都放在本目录，不手工往 UCF 1.7 游戏目录放文件。
- UCF 1.7 原版目录保持不碰；需要进游戏目录的文件，统一打包到 `06-测试\ucf_mod\run\gamepatch\<包名>\`，由控制台「部署」页部署到指定位置，支持校验、备份和卸载还原。
- 部署包格式与机制见 `run\gamepatch\README.md`，DC 整体部署约定见 [07-Mod落位与控制台部署.md](../../DC穿越火线挑战版本/07-Mod落位与控制台部署.md)。
- 需要新增 UCF 字段、属性或方法时，先登记到 [06-新增字段与改动清单.md](../../DC穿越火线挑战版本/06-新增字段与改动清单.md)，经确认后再实现。

## 目录

| 目录 | 放什么 |
| --- | --- |
| `docs\` | DC mod 文档、设计说明、维护入口（当前评估文档入口见 `docs\README.md`） |
| `kui\` | 葵模块归档文档（2026-12-17 起仅保留 `README.md` 与空 `docs\`）；原 `source\`/`data\`/`unity\`/`patches_src\` 代码、素材、脚本已按用户要求删除，未解决问题见 [C-03-C-05-归档问题记录.md](../../DC穿越火线挑战版本/09-移植执行记录/C组-人物-葵/C-03-C-05-归档问题记录.md) |
| `map\` | 神秘营地地图模块（已建）：原始网格/贴图/光照导出、坐标/碰撞/材质表、导出与校验脚本；详见 [map/README.md](map/README.md) |
| `challenge\` | 挑战模式模块（已建，M-03 进行中）：规则配置与怪物资源整理、插件逻辑工作区；详见 [challenge/README.md](challenge/README.md) |
| `weapons\` | 枪械模块 W 组（已建）：`source` 导出副本与脚本、`data` 映射/清单/设计、`unity` URP参数初稿、`patches_src` 预留打包源；详见 [weapons/README.md](weapons/README.md)。W-01已完成、W-02/W-03进行中、W-05设计待批阻塞；M4A1-DC01仅隔离副本仓库/装备实测通过，未生成武器补丁包 |

工程端采用按迁移对象分模块的结构：以后武器、地图、挑战模式等各自建一个模块文件夹，内部同样分 `source`、`data`、`unity`、`patches_src`；`dc\` 根只保留总说明、总清单和文档入口。最终部署包不放在模块目录里，仍由 C-04 生成到 `run\gamepatch\11_DC葵角色\`。

## 当前状态

- B-01 已执行：工作区目录、说明和清单元文件已建立。
- B-02 已执行：`run\gamepatch\99_DC_部署自检\` 样包已建立在控制台部署/校验/卸载流程中验证通过。
- 工程目录已按模块调整：启用 `dc\kui\` 作为葵模块目录，旧根目录空占位（`source`、`data`、`unity`、`patches_src`）已删除。
- C-01 已执行：葵的 6 张贴图、2 个 Sprite、2 条语音已导出到 `dc\kui\source\`，清单和校验结果在 `dc\kui\data\`，详见 [kui/README.md](kui/README.md)。
- C-02 已执行：UCF 手臂 UV/尺寸、角色 HUD 图、角色列表图标、语音字段挂载点已核对；10 个 UCF 准备文件在 `dc\kui\data\to_ucf\`，对应表见 `dc\kui\data\kui_ucf_mapping.md`。
- C-03 进行中：构建脚本已把葵角色资源写入隔离测试副本 `run\c03_test\game`，角色列表显示葵并可选中，实机截图的 BL 第一人称手臂/手部和 HUD 剪影已经是葵；还待确认 GR 手臂/手部、两条语音和移动/受击/死亡/复活/切图；尚未打包进控制台补丁包。
- C-05 进行中（由 W-05 挪入）：插件新增 `src/dc_kick.c`（E 键、`dc_kui_kick` 开关）与踢腿音效 `VVIPHighKick_Attack`（资源路径 `audio/kui_kick`）；测试副本已部署新插件 DLL，待实机验证动作/音效/伤害/恢复；C-03 投雷语音映射已修正待复测。
- 2026-12-16 18:14 更新：C-03/C-05 均为**暂缓（已归档，未完成）**；详见归档说明。
- 2026-12-17 12:4x 恢复更新：按用户要求撤回全部 DC 葵相关代码（删除 `src\dc_kick.c`，移除 `plugin.c`/`navfix.c`/`ucf.h`/`build.ps1` 中 C-05 插入项），删除 `dc\kui\` 的 `source/data/unity/patches_src` 与 `dc\runtime\`，测试副本 `UnityCrossFire_Data` 5 个数据文件已从 UCF 原版基线恢复并核对哈希；测试副本旧 `winhttp.dll` 引导代理已恢复、清理后的共享插件已重新编译部署（759251 B，SHA256 `6D29B6E0706CB72103BFF433A7DFE3671734E9D33AE8592EC808AF4A57BDD0E3`）。`dc\kui\` 仅保留文档。
- M组 M-01 已完成：从 DC 导出并校验 7 个原始网格、42 张贴图、8 张光照贴图、17+3 碰撞体、70 行 NPCpoint 坐标朝向表，详见 [map/README.md](map/README.md)。M-03 进行中；其余 M 任务未开始，尚未改动 UCF 原版或游戏目录。
- M-03 已完成（2026-12-16 续作）：30 轮规则/12 个怪物实测参数/玩家与 HUD 规格通过校验；在隔离 Unity 2020.3.30f1c1 工程 `dc\challenge\unity\MonsterPreviewProject` 实际导入11个实战怪的静态原始模型并渲出贴图预览，生成15个实际 URP/Lit 材质资产与15个预览材质；原始动画/音效已导出，蒙皮/可播放动画保留到 M-11。详见 [challenge/README.md](challenge/README.md)。
- W组枪械（2026-12-16）：W-01映射表已完成（71条原始记录，核心70映射+2药瓶待批+1踢腿范围外对照，12类缺口）；W-02素材导出/清单/哈希/URP参数初稿完成但Unity引擎内材质预览未验收（进行中）；W-03/W-04/W-06未开始，尚无武器包/开关/实机成果；W-05仅完成设计登记并写入06 §4，拟新增UCF成员待用户批准、未实现，不含踢腿。详见 [weapons/README.md](weapons/README.md)。
 - 2026-12-16续做 W组枪械：W-03选DC M4A1-Pink，在自建隔离副本 run/w_test/game 新增独立 M4A1-DC01 prefab/WeaponData_Gun并注册 SO_Item_Wpn 27140 + ResourceManager items/m4a1-dc01；真实UI实测个人仓库显示、可装备、大厅背包1显示。仍为原生粉枪外观，DC图标/音频/URP未换，开火换弹命中击杀未验证（直接启动基线与副本同样进图卡住），未打包/未改控制台。详见 [weapons/README.md](weapons/README.md)。
- M-02 已完成（2026-12-16续作）：`dc\map\unity\ShenMiYingDi` 实际用Unity 2020.3.30f1c1重建独立静态场景：7原始网格、45实际URP/Lit材质资产、17 MeshCollider+3 BoxCollider；纹理性截图无粉色，详见 [map/README.md](map/README.md)。未装UCF运行时/A*，不是可玩地图。
- M-05/M-06 入口原型进展（2026-12-16 晚，按用户新指令续作）：共享插件新增 `src\dc_challenge.c` 并在 `plugin_tick()` 主线程接入；独立AssetBundle `dc_shenmiyingdi_challenge.unity3d` 经用户指定游戏副本实际载入，房间模式下拉新增「挑战模式」（末尾第7项），地图下拉只填「神秘营地」；控制台底栏两种身份均新增「挑战模式 · 神秘营地」按钮及 `dc_challenge` 开关。隔离完整流程实拍见 [m06_runtime_challenge_static_scene.png](map/data/evidence/m06_runtime_challenge_static_scene.png)，详见 [M-06记录](../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-06-挑战模式入口与静态场景加载原型.md)。当前仅静态总览场景，不含UCF管理器、玩家、HUD、怪物或挑战规则；不是可玩挑战模式。M-04仍为草稿。
- **2026-12-17 进图流程纠偏：** 之前隔离自动测试用程序化下拉值/直接按钮函数，不是真实玩家进图；以后必须鼠标点比赛类型三角、地图名三角选条目，再点开始游戏。见 [M-00-进图操作规范与进入方式纠偏.md](../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-00-进图操作规范与进入方式纠偏.md)。
- M-07A 第一人称自由活动原型（2026-12-16 晚续作，隔离自动测试仅算原型诊断）：独立包更新为 `m07_bundle_staging`（5,146,164 B，SHA-256 `1fea…160b`），包含原生 CharacterController、MainCamera 与 Unlit 贴图准星；插件在切入独立场景后以高精度主线程定时器驱动移动/重力/静态碰撞/鼠标视角。最终 `run/build/ucf_mod.dll`（SHA-256 `E5EC7CB6…4562`）隔离实测站立、转向、前进、右移并实拍带准星的第一人称内院；目标工作副本资产包已更新。现可从控制台按钮进入自由走动，仍无武器、怪物、HUD或挑战规则，M-07单怪及之后未完成，详见 [M-07A记录](../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-07A-第一人称自由活动原型.md)。
- M-07D 原生玩家与 B 背包接入（2026-12-17）：`src/dc_challenge.c` 改为运行期创建 `MapAsset_TeamDeath`（gameMode=0）并复用原生 TeamDeath `gameModePrefab`，由 UCF 原生 `UI_GameRoom.OnStartGameBtnDown → GameManager.Awake/Start → AddPlayers` 生成 `GameManager/MapManager/PlayerController/Mode_TeamDeath/Player/HUD_Bag`；玩家就绪后 Additive 载入独立神秘营地场景，停用 `TransportShip/WayPoints` 与旧原型 `DC_Player/DC_PlayerCamera/DC_Crosshair`，把 MapManager 出生点数组与 `Player.spawnPos` 改到 `(0,-54.8186,0)`，并把 botCount 置 0。隔离副本真实鼠标进图成功，原生 HUD/武器显示，B 打开「选择背包」界面（focusHUD=HUD_Bag）；仍以 TransportShip 作宿主并沿用 TeamDeath HUD，尚无神秘营地 A*/怪物/挑战规则，详见 [M-07D记录](../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-07D-UCF原生玩家与B背包接入.md)。构建 `run/build/ucf_mod.dll` SHA-256 `76D96856…0FE`（快照 `ucf_mod-20261217-1939-teamhost.dll`）。
- M-07E 宿主场景释放（2026-12-17）：拿到原生 `GameManager.myPlayer` 后把 `Managers`/`Main Camera`/HUD 根/Player 根提升为 `DontDestroyOnLoad`，改用 `SceneManager.LoadSceneAsync("ShenMiYingDi_Playable", Single)` 卸载 TransportShip 宿主场景（`TransportShip/WayPoints/A*/Directional Light` 一并销毁），最终场景只保留独立神秘营地与原生运行对象；继续替换 MapManager 出生点与 `Player.spawnPos`、停用旧原型三件套。隔离副本真实鼠标进图与 B 背包通过，详见 [M-07E记录](../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-07E-宿主场景释放与独立神秘营地收口.md)；构建 `run/build/ucf_mod.dll` SHA-256 `F1870FA7…4F46`（快照 `ucf_mod-20261217-2001-teamhost-clean.dll`）。开局仍短暂加载 TransportShip 初始化，完全免宿主场景装配待下一步。
- M-07F 挑战模式原型（2026-12-17）：`src/dc_challenge_mode.inc` 新增 DC 神秘营地小地图（`dc_minimap_pixels.h` 192×192 生成 Texture2D/RawImage）、挑战 HUD（Round/怪物/得分/时间/Boss 血条/HP/命数/复活/药瓶/F 技能/弹药箱/击杀/死亡/提示/结算）、DC 点位刷怪（`dc_challenge_data.h` 30 轮 877 怪+30 箱+Boss+补怪）、11 怪模型资源包 `DC_ChallengeAssets.unity3d`、生命/命数/复活/药瓶/F 技能/补给箱/弹药箱/得分及 Boss 巨锤兽与结算；TeamDeath 玩法 HUD 停用仅保留 `HUD_Bag`/`HUD_EscMenu`。真实 UI 进图、鼠标射击命中、死亡复活、药瓶、B 背包和 autoplay 30 轮+Boss+胜利结算已实机验证，详见记录；生产 DLL SHA-256 `70F98C2A…B35E`。完整怪物 AI/动画/音效/手雷/真实备弹与 M-12 联调待续。
- M-07G 原版怪物动画与关卡流程还原（2026-12-17）：用 AssetRipper 导出 DC 原版 11 怪蒙皮骨骼与 79 个 AnimationClip，生成 `DC_ChallengeAnim.unity3d`（5,285,461 B，SHA-256 `71278BAC…594FF`）替换静态纸片模型；插件按 DC tz_NPC 播放 Idle/Walk/Walk 1/Combo_1/Hit/Dead01/Dead_Head/Boo/ShotIdle/Skill_1/Skill_2，接入 3 秒出生等待、7 秒 LevelHelp 回合倒计时、狙击/自爆/隐形/绿巨人/Boss 差异行为与 HUD 入场/提示/技能动画；快速实机确认动画怪物可见，autoplay 30 轮+Boss+胜利通过。生产 DLL SHA-256 `A3A0F94B…C5B40B`，详见 M-07G 记录。
