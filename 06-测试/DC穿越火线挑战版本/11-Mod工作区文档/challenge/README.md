# 挑战模式模块（challenge）

> 位置：`06-测试\ucf_mod\dc\challenge\`。本模块保存挑战模式的 DC 反编译规格、规则配置、怪物原始资源导出、Unity 导入预览工程与后续插件资源工作区。插件原生代码在 `06-测试\ucf_mod\src\`；全局评估和执行记录在 `06-测试\DC穿越火线挑战版本\`。

## 1. 当前状态（2026-12-16）

- **M-03 规则配置与怪物资源整理：已完成。** 规则、实测参数、原始资源静态校验通过；随后在隔离的 Unity 2020.3.30f1c1 工程中实际导入 11 个实战怪的 rest-pose 模型与 15 张贴图，生成 15 个实际 URP/Lit 材质资产并渲出无粉色的贴图图库截图。证据见 [data/monster_unity_preview.json](data/monster_unity_preview.json)、[data/evidence/monster_gallery_unity.png](data/evidence/monster_gallery_unity.png) 与 [docs/unity_m03_editor.log](docs/unity_m03_editor.log)。
- **M-03 的边界：** 模型是从旧蒙皮网格解出的静态 rest-pose，未包含骨骼权重；53 条旧 AnimationClip 是保真的原始 JSON，未转换为可播放的 2020.3 Animator。可动骨骼、AI 行为、Boss 技能与动画播放留待 M-11。图库预览用 built-in 管线与内建 Unlit 预览材质显示贴图；15 个 URP/Lit 材质是实际创建并可加载的资产，但尚未配置 URP Renderer 资产或在 URP 管线下实拍，不能把静态度预览当作 URP 最终美术验收。
- **M-07F（2026-12-17）原型：** 插件侧已接入 DC 神秘营地小地图（192×192 像素表生成 Texture2D/RawImage）、挑战 HUD、DC 点位数据（877 怪 30 轮表+30 补给箱+补怪表）、11 怪静态度模型资源包 `dc_challenge_assets.unity3d`、30 轮/Boss（巨锤兽）/药瓶/F 技能/复活/补给箱/弹药箱/得分/结算原型；真实 UI 进图与 autoplay 30 轮+Boss+胜利已实机验证。**完整 M-11 怪物 AI/动画/音效、手雷/踢腿、真实备弹与 M-12 联调仍未完成。** 详见 [M-07F 记录](../../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-07F-挑战模式HUD小地图与30轮玩法接入.md)。
- **M-07G（2026-12-17）：** 通过 AssetRipper 导出 DC 原版 11 怪蒙皮骨骼/网格/AnimationClip（79 个旧版动画片段），构建 `DC_ChallengeAnim.unity3d`（5,285,461 B，SHA-256 `71278BAC…594FF`）；插件按 tz_NPC 播放 Idle/Walk/Walk 1/Combo_1/Hit/Dead01/Dead_Head/Boo/ShotIdle/Skill_1/Skill_2，接入 3 秒出生等待、7 秒 LevelHelp 倒计时、狙击/自爆/隐形/绿巨人/Boss 行为与 HUD 入场/提示/技能动画；快速实机确认动画怪物可见，autoplay 30 轮+Boss+胜利通过。详见 [M-07G 记录](../../../DC穿越火线挑战版本/09-移植执行记录/M组-地图与挑战模式逻辑机制/M-07G-DC原版怪物动画与关卡流程还原.md)。
- 当前控制台没有挑战模式开关或页面，游戏里还不能进入挑战模式；未新增插件函数/Hook，未改 UCF 游戏类字段/方法/类，未写游戏目录。

## 2. 已有成果与入口

| 成果 | 路径 | 说明 |
| --- | --- | --- |
| 规则总配置（机器可读） | [data/challenge_rules.json](data/challenge_rules.json) | 30 轮全部动作、奖励、补给箱、Boss、补怪、玩家机制、HUD 文本规则、怪物绑定/参数 |
| 30 轮人读表 | [data/round_rules.md](data/round_rules.md) | 节奏、30 行总表、补怪表、映射说明 |
| 30 轮摘要/动作 CSV | [data/round_summary.csv](data/round_summary.csv)、[data/round_spawns.csv](data/round_spawns.csv) | 摘要 30 行；动作 907 行（877 怪物 + 30 补给箱），附源码行号 |
| 怪物参数表 | [data/monster_rules.md](data/monster_rules.md)、[data/monster_base_stats.json](data/monster_base_stats.json) | 12 个 tz_NPC prefab 的实测血/攻/速等；其中 1 个未绑定 |
| 玩家机制/HUD 表 | [data/player_mechanics_and_hud.md](data/player_mechanics_and_hud.md) | 只读规格，尚未实现 |
| tz_smyd 原始序列化状态 | [data/tzsmyd_serialized_state.json](data/tzsmyd_serialized_state.json) | 初值、prefab 引用、10 个点数组逐项解析 |
| 规则与配置哈希基线 | [data/challenge_rules_manifest.json](data/challenge_rules_manifest.json) | 规则生成物和关键反编译源文件 SHA-256 |
| 怪物资源清单 | [data/monster_resource_inventory.json](data/monster_resource_inventory.json) | 11 个 prefab 到 SMR、OBJ、材质槽、动画、音效、哈希的对应 |
| Unity 实际预览记录/截图 | [data/monster_unity_preview.json](data/monster_unity_preview.json)、[data/evidence/monster_gallery_unity.png](data/evidence/monster_gallery_unity.png) | 2020.3.30f1c1，11 模型/22 网格组/15 质感材质；1600×900，SHA-256 `2c4be0701be3cac93c9485856840033acaa7703364b5d9e84a9de17241591687` |
| 实际 URP/Lit 材质资产 | `unity/MonsterPreviewProject/Assets/M03Generated/Materials/M03_*.mat` | 15 个真实保存的 Unity Material，YAML shader GUID `933532a4fcc9baf4fa0491de14d08ed7`；透明/不透明初建；未在 URP 管线实拍 |
| 预览材质与图库场景 | `unity/MonsterPreviewProject/Assets/M03Generated/PreviewMaterials/`、`Scenes/MonsterGallery.unity` | 15 个持久化的 Unlit/Texture 或 Unlit/Transparent built-in 预览材质；场景真实引用，11 怪全部可见、各自贴图显示正常 |
| Unity 导入素材 | `unity/MonsterPreviewProject/Assets/M03Import/Models/`、`Textures/` | per-prefab OBJ 被 Unity 拆成 22 个材质组部件，贴图 15 张；中间导入副本可由源重建 |
| URP 参数初稿 | [unity/urp_material_initial.json](unity/urp_material_initial.json) | 15 条 URP/Lit 参数映射规格，保留为实际材质资产之前的可机读初稿 |
| 反编译源 | `source/decompiled/Assembly-CSharp/` | dnSpy.Console 对 DC Assembly-CSharp.dll 原始输出（31 类及工程文件），只读规格证据 |
| 脚本 | `source/scripts/` | extract/export/verify 及探查中间脚本；见复现命令 |
| 怪物原始资源 | `source/monsters/` | 11 套 `model.obj`/`model_manifest.json`；`_shared/` 唯一网格、材质、贴图、动画 JSON、WAV |

### 2.1 30 轮口径

`tz_smyd.FroutLevel` 的 DC 序列化初值是 **0**。玩家实际经历的 30 波从开场 `FroutLevel==0` 立即生成的 10 只次级生化幽灵起算；脚本分支 `FroutLevel==k`（1..29）生成界面的第 `k+1` 轮。配置用 `display_round=1..30` 和 `source_branch_FroutLevel=0..29` 同时保留，不将分支号当显示轮次。

30 轮直接排入 877 只怪物，另有第 30 轮 5 秒后的巨锤兽 Boss（+1）与每次补怪 6 只。10 个显示轮次各放 3 个补给箱（共 30 次：Grenade_BOX、HP_BOX、Grenade_BOX）；分支 21 与 26（显示第 22、27 轮）源码没有 `AddNumber`/`Fractional` 加分，按原码保留。

`NPCpoint01` 序列化数组为 7 项：`_1,_2,_3,_4,_4,_5,_6`；源码只用 0..5，所以 `NPCpoint01[4]` 重复指向 `_4`，`_5` 在索引 5，`_6` 未被刷怪引用。`RandePoint` 与 `Ninjapoint[0]` 是同一个 `NPCpointShot/NPCpoint01_1` Transform。规则引用 DC 数组及下标，坐标用 `data/tzsmyd_serialized_state.json` 映射到 [map 的 70 点坐标表](../map/data/npc_points.json)。

### 2.2 怪物资源明细与限制

- 11 个实战 prefab 各有 1 个实际 `SkinnedMeshRenderer`（`smdimport`），根节点 Capsule 只是碰撞占位。源用到 8 个唯一蒙皮网格、15 个材质（按 pathID 去重，名称有重复）、15 张贴图。材质 `Body`（pathID 31）的 DC shader 名不可读，源记录为空字符串，透明参数与 `GHOST_BODYout` 已保留。
- OBJ 解码了多顶点流（位置/法线/切线在 stream0，UV0 在 stream1），是静态 rest-pose。每个 prefab 顶点数 1,918（巨锤兽）到 2,882（大型迷雾幽灵），Unity 按 OBJ `g`/`usemtl` 拆为 22 个部件；图库联合各部件渲染出完整外观。
- **限制：** 源 OBJ 未导出骨骼权重，旧 53 条 AnimationClip JSON 未转成 2020.3 Animator；可播放的蒙皮动画尚未实现，留待 M-11。原始 Animation JSON 和 WAV 是素材证据，尚未挂入 UCF 运行时。
- 8 条 FSB5 音效由工程端解成 WAV，格式/时长与 DC 元数据核对：巨锤兽 Idle/Combo/Down/Skill#1/Skill#2/BGM，自爆幽灵 Alarm/Boom。
- Unity 预览阶段实际生成了 15 个 URP/Lit `.mat` 并校验 shader GUID；早期试渲品红色版本是失败的临时材质，最终截图已全部正常贴图显示。预览使用 loaded persistent Unlit builtin materials；工程模板中保留的 `UcfBuild.cs` 是未执行的参考脚手架，与本模块预览无关。

## 3. 目录与文件分类

```text
dc\challenge\
├─ README.md                         本说明
├─ source\decompiled\               原始反编译证据
├─ source\monsters\                  11套静态模型导出 + _shared 网格/材质/贴图/动画/音效
├─ source\scripts\                   extract_*、export_*、verify_* 与 probe_* 探查中间件
├─ data\                            规则/参数/基线/Unity预览记录与 evidence 截图
├─ unity\urp_material_initial.json   URP 参数初稿（映射规格）
├─ unity\MonsterPreviewProject\      Unity 2020.3.30f1c1 隔离预览工程（中间工程+初建资产）
├─ patches_src\build\               后续打包预留，目前仅占位
└─ docs\                            decompile/导出/Unity运行日志，evidence\m_tools 取证助手
```

| 类别 | 内容 | 删除/恢复与保留 |
| --- | --- | --- |
| 原始素材副本 | `source/decompiled/`、`source/monsters/_shared/{models,textures,audio,animations}`、11 套 `model.obj` | UnityPy/dnSpy 脚本可从只读 DC 重建；建议保留基线 |
| 源文件/代码 | `source/scripts/{extract_*,export_monster_assets,verify_*}.py`、工程内 `Assets/Editor/M03MonsterPreview.cs`、`Packages/manifest.json` | 必须保留；删后需版本控制恢复，否则无法复现 |
| 成果 | `data/`规则/参数/表/预览记录、`unity/urp_material_initial.json`、工程内 `Assets/M03Generated/{Materials,PreviewMaterials,Scenes}`、本 README、执行记录 | 必须保留；生成脚本可重建规则与工程资产，手写文档需版本控制 |
| 中间/可重建 | `source/scripts/probe_*.py`、`docs/*.log`、`docs/evidence/m_tools`、工程内 `Assets/M03Import`、`Library`、`Temp`、`Logs`、`UserSettings`、`obj`、参考用 `UcfBuild.cs` | 可重建/可清缓存，但本次未删，清理前需确认；缓存删除后用 Unity 重跑可重建，不影响 DC/UCF |
| 当前可删除但本次未删 | 探查脚本、调试日志、Unity Library/Temp/Logs 缓存、未执行的模板脚手架 | 非部署物；保留作为证据/可重建工程，未执行删除 |

DC 与原版 UCF 只读；未向游戏目录写文件。工作区根临时 `m_tools` 已移入本模块 `docs/evidence/m_tools`，未删除。

## 4. 复现、Unity 预览与校验

在 `06-测试\ucf_mod\dc\challenge` 目录运行：

```powershell
python source\scripts\extract_tzsmyd_state.py
python source\scripts\extract_monster_stats.py
python source\scripts\extract_challenge_rules.py
python source\scripts\export_monster_assets.py
python source\scripts\verify_challenge_rules.py
python source\scripts\verify_monster_assets.py
python source\scripts\verify_unity_preview.py
```

预期校验：
- `OK: M-03 rules verified: 30 rounds, 877 scheduled spawns + 30 boxes, boss delayed +1, exact count/reward/box rounds, 11 used +1 unused tz_NPC stats, refill order, bindings, source/data SHA-256, CSV row counts`。
- `OK: M-03 monster raw resources verified: ...`（raw OBJ/材质/贴图/53动画JSON/8 WAV）。
- `OK: M-03 Unity preview verified: Unity 2020.3.30f1c1 imported 11 OBJ models as 22 material-group meshes, created 15 actual URP/Lit material assets ...`；截图自动检查品红像素比例 0.0、非背景可见、40,000+ 种颜色。

Unity 工程重建/重跑（须保持不加 `-batchmode`）：

```powershell
$unity = 'D:\Program Files\Unity 2020.3.30f1c1\Editor\Unity.exe'
$proj = (Resolve-Path '.\unity\MonsterPreviewProject').Path
Start-Process -FilePath $unity -ArgumentList @('-projectPath',$proj,'-executeMethod','M03MonsterPreview.Run','-logFile',(Join-Path (Get-Location) 'docs\unity_m03_player.log'),'-quit')
```

脚本从本工程向上定位 challenge，读取 `source\monsters`，复制导入到 `Assets\M03Import`，更新/生成 `Assets\M03Generated` 并重写 `data\monster_unity_preview.json` 与截图。工程缓存与日志可重建。

下一阶段：M-03 已收口。地图线先做 M-02（独立新场景/URP/碰撞），再到 M-04/M-05/M-06；挑战逻辑线 M-07 仍依赖 M-05/M-06，当前没有可用插件闭环或游戏内挑战模式。

## 5. 参考状态机模拟补验

- `patches_src/build/simulate_round_rules.py` 是纯Python测试模型，直接读取规则JSON，60Hz模拟确认30波顺序、排程877只+Boss、30补给箱顺序、最终分数359900、无奖励分支、首次补怪6只；输出 `data/round_simulation_report.json`。
- 仅验证规则解释，不是UCF插件或M-08完成证据；M-08仍依赖尚未完成的M-07与地图运行时。
