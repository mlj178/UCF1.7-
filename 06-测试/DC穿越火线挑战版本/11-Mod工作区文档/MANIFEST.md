# DC Mod 清单

本清单登记 DC mod 各模块对应的源文件/工程、部署包和控制台开关。随着任务推进逐步填写真实路径和名称。

| 模块 | 源文件 / 工程 | 对应部署包 | 控制台开关 | 当前状态 |
| --- | --- | --- | --- | --- |
| 地图 · 神秘营地 | `dc\map\source\`、`data\`、`unity\ShenMiYingDi\`（`M06BundleBuild.cs`、`M07PlayableRuntimeBuild.cs`）、`patches_src\build\m07_bundle_staging\`；共享插件 `src\dc_challenge.c`、`navfix.c` | `run\gamepatch\12_DC神秘营地挑战模式\`（独立场景 `UnityCrossFire_Data/DC/ShenMiYingDi_Challenge.unity3d`，5,146,164 B，SHA-256 `1fea…160b`） | `UCF_DC_CHALLENGE=1` 独立实验入口（控制台底栏「DC实验·挑战模式」；默认不启用，不再无条件注入 `dc_challenge`） | M-01/M-02/M-03已完成；M-04草稿；M-05/M-06进行中（M-07D：TeamDeath 原生 Player/HUD/WeaponBag/HUD_Bag 已实机接入独立神秘营地，真实鼠标进图且 B 打开选择背包成功；M-07E：开局宿主对象提升 DontDestroyOnLoad 后 Single 切到独立场景，TransportShip/WayPoints/A* 随宿主卸载，最终只剩神秘营地与原生运行对象；M-07F：DC 小地图/挑战 HUD/点位刷怪/30 轮/怪物/Boss/玩家机制/结算原型已实机，TeamDeath 玩法 HUD 停用仅留背包/菜单；完全免宿主装配与完整怪物 AI/动画/音效待续）；M-07单怪及后续未开始；证据 `dc\map\data\evidence\m07d_real_ui_backpack.png`、记录 `M-07D-UCF原生玩家与B背包接入.md`、`M-07C-正常地图回归故障与紧急回退记录.md` |
| 人物 · 葵（已归档，2026-12-17 恢复清理） | 仅保留文档：`dc\kui\README.md`、`dc\kui\docs\` 与本记录；原 `dc\kui\source/data/unity/patches_src`、`src\dc_kick.c`、相关插件插入项、运行日志、测试副本的 UCF 资源改动均已删除或恢复为原版基线 | 未创建 `run\gamepatch\11_DC葵角色\`（C-04 未开始） | 无（已移除 `dc_kui_kick`/`kui_only` 配置） | C-01、C-02 已完成（产物随归档清理删除，文档保留）；C-03/C-05 暂缓（已归档，未完成）；C-04 未开始 |
| 枪械 | `dc\weapons\source\`（101贴图、124份Mesh OBJ、96材质描述符、94 WAV、186图标、catalog原始字段/资源清单）；`dc\weapons\data\`（W-01映射/缺口、W-02清单/URP摘要/基线哈希、W-03只读底座清单、W-05设计与旧动画事件证据）；`dc\weapons\source\scripts\`（可重跑导出/映射/校验，含verify_w03）；`dc\weapons\patches_src\build\build_w03_clone.py`；`dc\weapons\docs\evidence\`（隔离副本仓库/装备截图）；`dc\weapons\unity\URP_Materials\drafts\`（96份URP参数初稿未引擎验证）；`dc\weapons\README.md` | 尚未生成武器补丁包（W-03/W-04/W-06未开始；无最终部署包） | 尚未注册（W-06未开始；目前仅保留建议名 `dc_weapons`，未写 runtime 配置） | W-01 已完成；W-02 进行中（导出/初稿完成，Unity材质预览未验收）；W-05 阻塞（设计已登记06 §4，拟新增UCF成员待用户明确批准，未实现）；W-03 进行中（隔离副本 run/w_test/game 已注册独立 M4A1-DC01，个人仓库可见可装备、DC核心数值已写，外观/实战未验）；W-04/W-06 未开始；未改任何UCF类/元数据 |
| 挑战模式逻辑 | `dc\challenge\source\decompiled\`、`source\monsters\`、`data\`、`unity\MonsterPreviewProject\`、`source\scripts\gen_dc_challenge_data.py`、`patches_src\build\m07_challenge_assets\dc_challenge_assets.unity3d`、`patches_src\build\m07_challenge_anim\dc_challenge_anim.unity3d`；入口/加载插件 `src\dc_challenge.c`、`src\dc_challenge_mode.inc`、`src\dc_challenge_data.h`、`src\dc_minimap_pixels.h`，共享构建 `run\build\ucf_mod.dll` | 入口与静态场景在 `run\gamepatch\12_DC神秘营地挑战模式\`（含 `DC_ChallengeAssets.unity3d` 1,535,585 B） | 未注册正式开关；仅 `UCF_DC_CHALLENGE=1` 环境变量启用实验入口（控制台「DC实验·挑战模式」） | M-03 已完成；M-07G 已接入 DC 原版 11 怪蒙皮骨骼与 79 个 AnimationClip（DC_ChallengeAnim.unity3d），按 tz_NPC 播放 Idle/Walk/Combo_1/Hit/Dead01/Dead_Head/Boo/ShotIdle/Skill；7 秒 LevelHelp 回合倒计时、3 秒出生等待、狙击/自爆/隐形/绿巨人/Boss 差异行为与 HUD 动画；快速实机动画怪物可见、autoplay 30 轮+Boss+胜利通过；M-07F 原型已接入：DC 小地图/挑战 HUD/停用 TeamDeath 玩法 HUD；DC 点位 30 轮 877 怪表+30 补给箱+Boss 巨锤兽+补怪表；11 怪静态模型模板+2 补给箱模板；HP/命数/复活/大小药瓶/F 技能/补给箱/弹药箱/得分/死亡提示/胜利结算；真实 UI 进图与 autoplay 30 轮+Boss+胜利实机通过；完整 M-11 特殊 AI/动画/音效/手雷/踢腿/真实备弹与 M-12 联调待续；UCF 正式成员未新增 |
| 部署自检 | `run\gamepatch\99_DC_部署自检\UnityCrossFire_Data\dc_mod_selftest.txt` | `run\gamepatch\99_DC_部署自检\` | `dc_selftest`（默认关闭） | 已执行并验证 |

## 部署原则

- 目录按迁移对象分模块：每个模块一个文件夹（当前 `dc\kui\`），内部统一分 `source`、`data`、`unity`、`patches_src`；`dc\` 根保留总说明、总清单、`docs\` 和后续共享内容。
- 游戏目录不手工放文件；所有需要进 `UnityCrossFire_Data` 的文件都登记在 `run\gamepatch` 的 `patch.json` 里，由控制台部署。
- `patch.json` 必须写清目标相对路径、原版/补丁后哈希、是否需要备份原件（`orig`/`orig_file`）和开关。
- 新增 UCF 字段/属性/方法等改动记录在 [06-新增字段与改动清单.md](../../DC穿越火线挑战版本/06-新增字段与改动清单.md)。
