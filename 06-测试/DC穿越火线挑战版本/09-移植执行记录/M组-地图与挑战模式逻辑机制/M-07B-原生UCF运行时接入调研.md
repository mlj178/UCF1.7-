# M-07B 原生 UCF 运行时接入调研（未交付实验）

> **2026-12-17 用户纠偏：** 本轮实验用程序化回调、直接场景加载绕过真实玩家 UI，不能作为正常进图或原生对局验收。正确流程与以后纪律见 [M-00-进图操作规范与进入方式纠偏.md](M-00-进图操作规范与进入方式纠偏.md)。以下内容只保留为底层探针记录。

日期：2026-12-17。目标：按用户要求放弃临时自写准星/控制器的最终路线，核实如何让神秘营地复用 UCF 原生玩家、武器、HUD。

## 1. 结论

- 已交付目标目录仍是上一轮自由活动原型，未改。此文件只记录隔离实验，实验开关已从 `src/dc_challenge.c` 撤回，最终插件/包哈希未变。
- UCF 的玩家、武器、准星/HUD 不是可单独加载的静态资源，依赖 GameMode、GameManager、UI_GameRoom、UI_Inven、原始 MapAsset.ApplyGameSetting 等对局初始化状态。仅把大厅下拉追加的 MapAsset 场景名换成原版场景不足以得到原生玩家。
- 原生对局运行时在原版场景里存在且可加载，但迁移到独立新场景仍是未完成的关键工程，不可把管理器场景加载当作玩家/HUD已打通。

## 2. 隔离实验记录（仅 m05_test/game，不部署）

1. 在隔离插件中临时让 `SceneManager.LoadSceneAsync` 直接载入原版 `TransportShip`。主日志出现 `[nav] scene astar=...`、`[edit] scene: enter ...` 和原版出生点快照，证明原始场景的管理器和 A* 确实加载。
2. 等待后枚举 UnityEngine.Renderer，共140个：0..137为原版运输船贴图网格（如 `tship_026.bmp (1)`、`Water`），138..139为两个直升机螺旋桨 ParticleSystemRenderer；没有出现原生玩家/武器渲染器。说明直接切场景没有完成对局生成链。
3. 进一步临时调用原版 `Dropdown.set_value(1)`→`set_value(0)` 触发原版 `OnMatchTypeChange`，读得原生 `currentMapAsset` 的 `datas[0].sceneName="TransportShip"`，调用原版 `UI_GameRoom.GenerateBotClient`（返回），再调用原生 `LoadSceneAsync("TransportShip")`。返回有效 AsyncOperation，下一拍大厅实例销毁，14秒后进程仍 Responding。日志存 `m05_probe_out/dc_host_flow.log`（暂存根）。
4. 该实验用低权限隔离进程绕过 `OnStartGameBtnDown` 的 `UI_Inven.SaveData`，因为后者在低权限进程报 `PlayerPrefsException`。所以第3项只证明原版设置回调和生成 Bot 列表可调用，不证明原生玩家已生成、可控制、武器能射击或 HUD 出现。

## 3. DC Bot 帮手线索

- `dc/challenge/source/decompiled/Assembly-CSharp/TZ_AI.cs` 是 DC 独立友军 AI：初始化取 NavMeshAgent、Animator(ling)、ShotPoint、AudioSource，并寻找 `BAGTesting` 集结点；无目标时向集结移动；有 `NPC_Hit_Head`/`NPC_Hit_Body` 目标时转向并开火，约每0.1秒射线判定，命中 `tz_HitBox.MainNPC` 扣150（公开字段 SearchRange/RotateSpeed/MarkPrefabs/MarkRadial_Mask，具体实例参数仍需从 DC 原资源提取）。
- 尚未导出该帮手模型/动画/音效，也未在 UCF 实装召唤键、跟随、目标选择、伤害和清理。不能宣称 DC Bot 已加载。

## 4. 继续所需

- 首选获得可控的正常完整性对局验证条件，确认原版 UI 开始流程生成的 Player/HUD/武器对象与初始化顺序，再决定以运行时移植原生组件到独立场景为主路线；若使用原版场景仅作瞬态 donor，必须只搬运行时管理器并移除原版几何/渲染/碰撞，不保留原版底图。
- 当前交付物：`run/build/ucf_mod.dll` SHA-256 `E5EC7CB6…4562`，目标目录独立包 SHA-256 `1FEAC41B…160B`，均为上轮自由活动原型，未包含本轮实验。
