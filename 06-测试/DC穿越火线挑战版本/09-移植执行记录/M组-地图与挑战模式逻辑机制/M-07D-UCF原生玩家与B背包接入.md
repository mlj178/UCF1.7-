# M-07D UCF 原生玩家加载与神秘营地 B 键背包接入

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-17 |
| 所属分组 | M组-地图与挑战模式逻辑机制 |
| 任务编号与名称 | M-07D-UCF 原生玩家加载与神秘营地 B 键背包接入（M-05/M-06 续作，M-07 前置） |
| 用户要求 | 研究 UCF 1.7 团队模式如何加载玩家，把该玩家加载到神秘营地，并按 B 能打开背包 |
| 任务状态 | 已完成本轮原型验证（原生 Player/HUD/WeaponBag/HUD_Bag 已在独立神秘营地场景内实机可用；仍沿用 TeamDeath HUD 与宿主机理，见 §5） |
| 关联文档 | [08-迁移任务与进度表.md](../../08-迁移任务与进度表.md)、[M-07C-正常地图回归故障与紧急回退记录.md](M-07C-正常地图回归故障与紧急回退记录.md)、[M-07A-第一人称自由活动原型.md](M-07A-第一人称自由活动原型.md) |

## 2. 目标与前置

- 目标：不新增 UCF 类/字段/方法，不手改游戏目录；沿用现有 `UCF_DC_CHALLENGE=1` 独立实验入口，把 UCF 团队模式原生玩家加载链路接进神秘营地，并让 B 键打开原生 `HUD_Bag` 背包界面。
- 前置：M-02 独立场景资源与独立 AssetBundle `ShenMiYingDi_Challenge.unity3d`；M-07C 回退后的环境变量门控实验入口；隔离副本 `run/m05_test/game`。
- 实测版本：UCF 1.7.1，GameAssembly md5 `fab04426db6a014c0129ef2001530908`。

## 3. UCF 团队模式玩家加载调研（反编译/静态证据）

1. **选图与开始**：`UI_GameRoom.OnStartGameBtnDown`（RVA `0xB25F40`）先保存背包数据，再调用当前 `MapAsset.ApplyGameSetting(mapID, gameSettingDropdowns)`（虚调用），把 `MapAsset.gameMode` 写入 `GameManager.gameMode`（静态 +0x04）、把 `gameModePrefab`（或单图 override）写入 `GameManager.gameModePrefab`（静态 +0x10）、把 `weaponLimited` 写入静态 +0x08；随后调用 `UI_GameRoom.GenerateBotClient`（RVA `0xB25B80`）生成 Bot ClientData，并启动 `LoadGameScene` 协程加载场景。
2. **入场建局**：`GameManager.Start`（RVA `0xAFC160`）先 `ResetRound(0)`，再尾跳 `GameManager.AddPlayers`（RVA `0xAF9DE0`）。`GameManager.Awake`（RVA `0xAFA250`）调用 `Singleton/AssetManager.Awake`、`GameManager.LoadWeapon(weaponAsset)`、建立角色/武器 `NameKeyPool`，并从静态字段读取 `gameModePrefab` 实例化模式预制体（`TeamDeath`，内含 `Mode_TeamDeath`、`Canvas/HUD_Bag`、`HUD_Weapon`、`HUD_Role`、`EventSystem` 等）。
3. **玩家生成**：`GameManager.AddPlayers` 遍历 `UI_GameRoom.players`（`ClientData` 列表），逐条调用 `GameManager.AddPlayer`（RVA `0xAF9A90`）生成玩家；随后写 `player.clientData`（+0x94）、`WeaponBag.LoadData`（RVA `0xB78BA0`）、设置 `GameManager.myPlayer`（静态 +0x00）、`CameraManager.SetFocusPlayer`（RVA `0xB364D0`）、`UI_Inven.GetCharacterItem`（RVA `0xB26B40`）→ `GameManager.SetCharacter`（RVA `0xAFBFD0`），并触发 `NewPlayerJoinEvent` / `MyPlayerJoinEvent`。
4. **Player prefab**：`level1` 的 `GameManager.playerPrefab` 指向 `sharedassets1.assets` GameObject#454 `Player`，根上有 `CharacterController` + `Player`，子节点包含 `MapCamera`（`PlayerCameraManager`/`Recoil`/`CinemachineVirtualCamera`/`PlayerViewCamera`）与 `Characters`。
5. **B 键背包**：`HUD_Bag.Update`（RVA `0xB00360`）要求 `HUD_Bag.bag` 非空（由 `MyPlayerJoin` 从 `player.weaponBag` 赋值，字段 +0x2C）、`bag.disabled`/`bag.tooFarFromSpawnPos` 为假、`PlayerController.FocusHUD == ""`，然后 `Input.GetKeyDown(0x62)`（B）触发打开背包界面。TeamDeath 预制体自带 `HUD_Bag`，不需要额外写 UI。
6. **出生点**：`MapManager.GetSpawnPoint` 被本插件 `ed_spawn.c` 的 hook 接管，使用 MapManager 的 `SP_BL`（+0x10）/`SP_GR`（+0x14）/`SP_Netural`（+0x18）数组；`Player.spawnPos` 字段在 +0xBC。原版 `TransportShip` 场景有 8+8 个出生点，必须改为神秘营地出生点，否则初始 round reset 会把玩家送回运输船出生坐标。

## 4. 本轮实现

改动集中在 `06-测试/ucf_mod/src/dc_challenge.c`（仅 `UCF_DC_CHALLENGE=1` 时启用；普通启动完全不进入）：

1. **按 TeamDeath 选图运行**：大厅注入的 `MapAsset` 改为 `MapAsset_TeamDeath` 运行期实例（`ScriptableObject.CreateInstance`），`gameMode=0`，`gameModePrefab` 取大厅原 TeamDeath `MapAsset` 的预制体指针；后续仍追加模式下拉「挑战模式」和地图「神秘营地」。`MapAsset_TeamDeath.ApplyGameSetting` 正常设置 `GameManager.gameMode=0 / gameModePrefab / weaponLimited` 与 ModeBase 时间/比分静态配置。
2. **强制 0 Bot**：`dc_after_inject` 在挑战模式被选中后将 `UI_GameRoom.botCountDropDown.value` 写 0；防止 UCF 人机在神秘营地出生并攻击玩家。
3. **原生团队玩家宿主**：地图入口场景先按原生 TeamDeath 流程加载 `TransportShip`（宿主），让 `GameManager.Awake/Start`、`MapManager.Awake`、`PlayerController`、`Mode_TeamDeath`、TeamDeath HUD 与原生 `Player` 全部按原生顺序初始化；插件在 `dc_challenge_frame` 轮询 `GameManager.myPlayer`，拿到玩家后调用 `SceneManager.LoadSceneAsync("ShenMiYingDi_Playable", 1 /* Additive */)` 载入独立神秘营地场景。
4. **场景切换**：通过 `Object.FindObjectsOfType(GameObject, true)` + `Object.get_name` 找到并停用临时原型物体 `DC_Player`/`DC_PlayerCamera`/`DC_Crosshair`，停用宿主原版地图几何根 `TransportShip` 与 `WayPoints`（保留 Managers/Main Camera/Manager rigs 与原生玩家/HUD）；删除旧 M-07A 自写控制器/相机/准星逻辑，不再自绘准星或拦截键鼠。
5. **出生点落到神秘营地**：把 `MapManager.SP_BL/SP_GR/SP_Netural` 替换为 1 个神秘营地出生点 `(0,-54.8186,0, yaw=180)` 并清零 `SPID_*` 静态计数器；同时把 `Player.spawnPos`（+0xBC）写为同一坐标，避免初始回合重置把玩家送回运输船出生点。8 秒保护窗口内若玩家仍被重置到宿主旧区域，会自动重新传送到营地出生点并记录日志。
6. **定位/日志**：不新增 UCF 字段/方法；插件只读取 `GameManager.myPlayer`、`MapManager` 单例与 `HUD_Bag` 单例作诊断，日志写 `dc_challenge.log`。

## 5. 实测与验证（隔离副本 `run/m05_test/game`）

- **构建**：gcc 按 `app/tools/build.ps1` 同组参数编译，产出 `run/build/ucf_mod-20261217-1939-teamhost.dll`（762,925 B，SHA-256 `76D968564E36C1A0A4CCDF70FBDF854BEC5F94F191254E1F3647252D0FFB40FE`），并复制为 `run/build/ucf_mod.dll`，同步 `build.json`。`build.ps1` 直接调用时在 pwsh 下出现脚本编码解析错误，未修改该脚本。
- **诊断入口实测**（`UCF_DC_UI_AUTOTEST=1`，仅用于诊断，不算玩家进图验收）：日志确认注入 MapAsset TeamDeath（gameMode=0）、生成原生 myPlayer、Additive 加载 `ShenMiYingDi_Playable`、停用宿主地图、替换出生点并传送；玩家稳定站在神秘营地地面 `(0.000,-54.489,0.000)`；HUD_Bag 单例与 `bag` 指针非空；W 键移动使玩家坐标由 `z=0` 到 `z=-1.105`→`-4.740`。
- **真实鼠标进图验收（按 M-00）**：在隔离副本中用真实鼠标依次点击比赛类型三角→「挑战模式」→ 房间显示「比赛类型 挑战模式 / 地图名 神秘营地」→ 点击「开始游戏」；日志记录 `after start: UI_GameRoom no longer live`、原生 `myPlayer` 生成，最终玩家在神秘营地内、原生 UCF HUD/准星/武器正常显示。证据 `dc/map/data/evidence/m07d_real_ui_backpack.png`、`dc/map/docs/evidence/m07d_real_ui_dc.log`。
- **B 背包实测**：真实 UI 进图后发送 B 键，截图可见「选择背包 1~7」原生界面，日志 `host[status]: ... focusHUD='HUD_Bag'`，证明 `HUD_Bag.Update` 的 B 分支已走通。证据 `m07d_real_ui_backpack.png`；另一张 `m07d_ingame_native_hud.png` 为诊断入口的原生 HUD 画面。
- **未破坏普通启动**：`dc_challenge_tick` 无 `UCF_DC_CHALLENGE=1` 时直接返回；`dc_challenge_frame` 无 host 请求时直接返回；不改共享普通配置/不向正常大厅注入运行期 MapAsset。

## 6. 已知边界与未完成

- 当前为让 UCF 原生运行时代码可执行，仍以原版 `TransportShip` 场景作临时宿主（运行时停用它的地图根和 WayPoints），不是路线 A 的最终“干净独立运行时宿主”；后续应把运行时管理器/预制体挂载从原版场景加载中剥离，做到完全不加载原版地图场景。
- 仍使用 TeamDeath 的 HUD/模式提示与原生 `GameMode=0`（界面模式文字仍是「团队模式/普通赛」提示）；「挑战模式」是下拉显示名与插件行为，不是 UCF 正式 GameMode，后续 M-10 再做神秘营地挑战 HUD。
- 未接入神秘营地自己的 A*（当前场景仍带宿主 A* 图），未实现怪物、30 轮、玩家挑战机制、结算；M-07 单怪闭环仍未开始。
- 未验收 B 背包关闭键与换包行为（本次只验证 B 打开界面）；UCF 人机已通过把 botCount 置 0 禁用，后续挑战怪物由 M-07/M-08 插件接管。
- 目标安装目录本轮未改；控制台「DC实验·挑战模式」按钮沿用已有环境变量入口，启动目标目录前需确认目标 `UnityCrossFire_Data/DC/ShenMiYingDi_Challenge.unity3d` 仍是当前 hash。

## 7. 文件增删改

| 类型 | 路径 | 说明 |
| --- | --- | --- |
| 改 | `ucf_mod/src/dc_challenge.c` | MapAsset 改 TeamDeath；0 bot；TeamDeath 宿主 + Additive 独立场景切换；原生 myPlayer 传送；出生点/Player.spawnPos 覆盖；FocusHUD/Bag 诊断 |
| 新增 | `ucf_mod/run/build/ucf_mod-20261217-1939-teamhost.dll` | 本轮生产快照 |
| 改 | `ucf_mod/run/build/ucf_mod.dll`、`build.json` | 同步为上述构建 |
| 新增 | `dc/map/data/evidence/m07d_real_ui_backpack.png`、`m07d_ingame_native_hud.png` | 实机画面证据 |
| 新增 | `dc/map/docs/evidence/m07d_real_ui_dc.log`、`m07d_real_ui_ucf_mod.log` | 真实 UI 测试日志 |
| 改 | 本记录、M组 README/执行记录索引、08 进度表、dc/MANIFEST、dc/README、12_DC 包 README | 状态与文档同步 |

## 8. 下一步

1. 把 TeamDeath 宿主剥离为独立运行时装配或复制管理器/预制体到独立场景，去掉对 `TransportShip` 场景文件加载的依赖（满足路线 A 最终形态）。
2. 用 M-04 的精细可走面/A* 数据替换宿主 A* 与 MapManager 点数据；接入 DC 怪物单怪原型（M-07）。
3. 用神秘营地自己的图标/加载底图替换 lobby 中继承自 TeamDeath 模板的缩略图与加载图。
