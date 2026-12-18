# M-07F 挑战模式 HUD、DC 小地图、点位刷怪、30 轮与 Boss 结算接入

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-17 |
| 所属分组 | M组-地图与挑战模式逻辑机制 |
| 任务编号与名称 | M-07F-挑战模式 HUD、DC 小地图、点位数据、30 轮、玩家机制、Boss 与结算接入（M-07~M-11 原型） |
| 任务状态 | 原型已完成并实机验证；完整 AI/动画/音效/正式联调仍待后续 |
| 关联文档 | [M-07D](M-07D-UCF原生玩家与B背包接入.md)、[M-07E](M-07E-宿主场景释放与独立神秘营地收口.md)、[08-迁移任务与进度表](../../08-迁移任务与进度表.md) |

## 2. 本轮实现

1. **DC 神秘营地小地图**：从 `dc/map/source/textures/MiniMap73 副本.png` 裁切左上 256×256 地图区域并生成 192×192 RGBA 像素表 `src/dc_minimap_pixels.h`；插件运行时创建 `Texture2D` + `RawImage`，挂在 `DC_ChallengeHUD` 左上角，替换了 TeamDeath 的 `HUD_Radar`。
2. **停止使用 TeamDeath 玩法 HUD**：通过 HUD 根对象层级停用 `HUD_Radar`、`HUD_Role`、`HUD_Weapon`、`HUD_WeaponSlot`、`HUD_Crosshair`、`HUD_KillMark*`、`HUD_KillMsg`、`HUD_DamageArrow`、`HUD_ProjectionID`、`HUD_Spectate`、`HUD_GaugeSystem`、`Mode_TeamDeath`、`HUD_ChatBox`、`TabScoreBoard_TD`、`HUD_GameResult`、`HUD_CommonMsg`、`SniperCrosshariBG`；保留 `HUD_Bag` 与 `HUD_EscMenu` 用于原生 B 背包/ESC 菜单。
3. **挑战模式 HUD**：新建 `DC_ChallengeHUD` UGUI Canvas，显示 ROUND x/30、当前怪物数、得分、倒计时、Boss 血条、生命/命数/立即复活/小药瓶/大药瓶/F 技能/弹药箱状态/击杀/爆头、回合提示、死亡倒计时、胜利结算、操作提示和自绘准星。
4. **DC 点位数据迁移**：新增 `dc/challenge/source/scripts/gen_dc_challenge_data.py`，从 M-03 `challenge_rules.json` 与 `npc_points.json` 生成 `src/dc_challenge_data.h`：30 轮 877 条怪物生成动作、30 条补给箱动作、11 类怪物属性、Boss 点、6 组补怪点/6 类补怪定义；插件刷怪、补给箱、Boss、补怪全部使用这份 DC 点位数据。`MapManager` 的 `SP_BL/SP_GR/SP_Netural` 改为 DC 出生点，`SP_SupplyBox` 改为 DC Boxpoint[0..2]，同时把 `Player.spawnPos` 指向 DC 出生点。
5. **怪物与箱体资源包**：在 M-03 Unity 工程新增 `M07ChallengeAssetsBuild.cs`，实际构建 `DC_ChallengeAssets.unity3d`（1,535,585 B，SHA-256 `304eb3f2…f50`），内含 11 个 `DC_Mon_0..10` 静态度模型模板（M-03 导入模型 + 预览材质，按足底对齐缩放）和 2 个 `DC_Box_0/1` 补给箱模板；插件用 `AssetBundle.LoadFromFile_Internal` 载入并 Additive 载入 `DC_ChallengeAssets` 取模板，缺失时回退基础几何体。
6. **30 轮挑战流程**：按 DC 轮次表开始第 1~30 轮、每轮生成表内怪物与补给箱、加轮次奖励分；清场后 3 秒（诊断自动模式 250ms）进下一轮；第 30 轮 5 秒后生成巨锤兽（600000 HP），Boss 存在时每 5 秒按 6 组补怪点补 6 只（存活 <25 时）；Boss 被击杀后进入胜利结算。
7. **玩家机制**：HP 100、命数 2、立即复活 67、小药瓶 85（+20）、大药瓶 35（+60）、F 技能槽 0.65→命中充能至 1.0→按 F 激活（持续消耗 0.07/s，激活期间伤害 ×2 原型简化）、药瓶按 `4/5` 使用、死亡后 3 秒（命数>0）/60 秒自动复活、`H` 立即复活、按 `E` 靠近补给箱交互（HP_BOX 随机加小/大药瓶，Grenade_BOX 提示已持有）或蓄力 1 秒完成弹药箱填充、`R` 胜利后重开。
8. **射击命中**：玩家左键射击时用 `Camera.main` 准星射线对怪物做胶囊近似命中判定，身体 250、爆头 500（F 激活 ×2 原型），命中身体 +50 分、爆头 +100 分并给技能槽充能；击杀/死亡清理模型与句柄。
9. **诊断/作弊开关**：`UCF_DC_AUTOPLAY=1` 自动每 350ms 全部击杀以验证 30 轮/Boss/结算；`UCF_DC_DEBUG=1` 时 `F9` 全杀；`UCF_DC_FIRELOG=1` 输出命中/未命中日志；普通启动不启用。

## 3. 验证结果（隔离副本 `run/m05_test/game`）

- **真实鼠标进图**：控制台/环境门控下真实点击挑战模式→神秘营地→开始游戏，进入后显示 DC 小地图、挑战 HUD、DC 怪物模型；玩家受击死亡/自动复活流程日志通过。
- **射击**：鼠标瞄准扫过怪物，日志 `ch: fire hit idx=6 head=1 dmg=500`，得分/技能槽/击杀计数更新。
- **死亡/复活**：日志 `player died dmg=10.0 lives=2 res=67 revive_in=3000ms` → 3 秒后 `player revived byH=0 hp=100 lives=1 res=67`；死亡遮罩与倒计时显示正常。
- **药瓶键**：`5` 键日志 `big drug used hp=100 left=34`，库存与 HP 更新。
- **背包兼容**：B 键原生选择背包界面在挑战 HUD 下仍可打开（`focusHUD='HUD_Bag'`），挑战 HUD 位于背包遮罩下方变暗，不遮挡背包操作。
- **30 轮+Boss+结算**：`UCF_DC_AUTOPLAY=1` 完整跑通，日志记录 round 1~30 生成、第 30 轮 Boss 生成（HP 600000，坐标 5.25,-53.98,-35.70）、`challenge ended win=1 score=403800 kills=878 headshots=0 time=11s`；结算界面显示挑战成功/得分/击杀/轮次/用时/按 R 重开。
- **证据**：`dc/map/data/evidence/m07f_challenge_hud_minimap.png`、`m07f_challenge_victory.png`、`m07f_backpack_overlay.png`、`m07f_real_ui_entry_death.png`；`dc/map/docs/evidence/m07f_real_ui_dc.log`、`m07f_real_ui_ucf_mod.log`、`m07f_autoplay_production_dc.log`。
- **产物**：生产插件 `run/build/ucf_mod-20261217-2038-challenge.dll`（957,664 B，SHA-256 `70F98C2A3F6F34D5E35F11BE237B03CFB29233131779C5A549E0979EC689B35E`），同步 `run/build/ucf_mod.dll` 与 `build.json`；新资源包同步 `run/gamepatch/12_DC神秘营地挑战模式/UnityCrossFire_Data/DC/DC_ChallengeAssets.unity3d`，并已复制到目标安装目录 `UnityCrossFire_Data/DC/`（仅新增 DC 内容，不改原版文件）。

## 4. 已知边界（下一阶段继续）

- 怪物目前是 M-03 静态度模型，按点生成后直线接近玩家并做距离近战；无骨骼动画、无 A* 寻路、无 11 怪各自特殊 AI/Boss 技能/音效；M-11 完整还原仍需继续。
- 轮次节奏做了原型简化：未严格按 DC 7 秒提示/5 秒等场时序；补给箱使用简化模板方块并 80 秒过期；未做手雷投掷与真实武器弹药数值同步（弹药箱只完成蓄力与状态提示）。
- 战斗伤害/射速采用原型固定值（身体 250/爆头 500、F ×2），未与 UCF 当前武器数据数值对齐；HUD 不含原生武器弹药数字。
- TeamDeath HUD 仅保留 `HUD_Bag`/`HUD_EscMenu`（背包图标仍在左侧），其余玩法 HUD 已停用；开局仍短暂加载 TransportShip 初始化宿主（M-07E 方案），彻底免宿主装配、神秘营地正式 A* 接入、M-12 全流程联调与回归待续。

## 5. 文件增删改

| 类型 | 路径 | 说明 |
| --- | --- | --- |
| 改 | `ucf_mod/src/dc_challenge.c` | 引入数据/小地图头文件、调用挑战帧、MapManager 补给点数组接入 |
| 新增 | `ucf_mod/src/dc_challenge_mode.inc` | 挑战模式 HUD/小地图/怪物/30轮/玩家机制/Boss/结算实现 |
| 新增 | `ucf_mod/src/dc_challenge_data.h`、`src/dc_minimap_pixels.h` | 由脚本生成的点位/动作/怪物配置与 DC 小地图像素 |
| 新增 | `dc/challenge/source/scripts/gen_dc_challenge_data.py` | DC 规则/点位转 C 数据生成器 |
| 新增 | `dc/challenge/unity/MonsterPreviewProject/Assets/Editor/M07ChallengeAssetsBuild.cs` | 11 怪/2 箱模板 AssetBundle 构建脚本 |
| 新增 | `dc/challenge/patches_src/build/m07_challenge_assets/dc_challenge_assets.unity3d` | 挑战模式资源包 1,535,585 B |
| 新增 | `ucf_mod/run/build/ucf_mod-20261217-2038-challenge.dll` | 本轮生产快照 |
| 改 | `ucf_mod/run/build/ucf_mod.dll`、`build.json` | 同步上述构建 |
| 改 | `ucf_mod/run/gamepatch/12_DC神秘营地挑战模式/patch.json` | 增加 DC_ChallengeAssets.unity3d 登记与说明 |
| 新增 | `dc/map/data/evidence/m07f_*.png`、`dc/map/docs/evidence/m07f_*.log` | 实机/日志证据 |
| 改 | 本记录、08 进度表、M组 README/执行记录索引、dc/MANIFEST、dc/README、12_DC 包 README | 状态同步 |
