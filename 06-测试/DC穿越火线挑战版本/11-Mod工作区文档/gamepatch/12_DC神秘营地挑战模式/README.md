# 12_DC神秘营地挑战模式 —— 可走动的地图入口原型

| 项 | 值 |
| --- | --- |
| 场景 | `ShenMiYingDi_Playable`（M-02 独立场景派生，Unity 2020.3.30f1c1 构建） |
| 下拉框 | 房间模式下拉追加「挑战模式」；该模式下地图下拉只有「神秘营地」 |
| 插件开关 | `dc_challenge`（默认开；底栏「挑战模式 · 神秘营地」按钮或「插件开关 → 地图」页开关） |
| 改名文件 | 无；不覆盖原版 `levelN`、`sharedassetsN`、`globalgamemanagers` |
| 新增文件 | `UnityCrossFire_Data/DC/ShenMiYingDi_Challenge.unity3d`，5,146,164 B |
| SHA-256 | `1feac41b1c0605c767508196de86619e6f56776ee3dbfa3663d4c6743fa5160b` |
| 当前版本 | M-07G 挑战模式动画版：DC 原版蒙皮骨骼与 AnimationClip 怪物动画（11 怪）已替换静态模型；7 秒 LevelHelp 回合倒计时、3 秒等待、狙击/自爆/隐形/绿巨人/Boss 差异行为；DC 小地图/挑战 HUD/30 轮/Boss/补给箱/玩家机制/结算 |

## 包里有什么

- 来源仍是完全独立的 M-02 工程：6 个神秘营地建筑网格、天空盒、17 个 MeshCollider、3 个 BoxCollider、原始摆放和纹理。场景实际使用 M-02 持久化的 Unlit 预览材质，URP/Lit 资产仍在工程里未启用。
- M-07 新增标准 Unity 原生组件：`DC_Player` 上的 `CharacterController`（半径 0.32、高 1.82、step 0.32、slope 48°、skin 0.04），出生点 `(0,-54.8186,0)`；原 `PreviewCamera` 改名 `DC_PlayerCamera`、tag `MainCamera`，FOV 72、近裁 0.05、远裁 2000、AudioListener。
- 准星是 `DC_PlayerCamera` 下的四个小立方体，使用已验证可渲染的 `Unlit/Texture` 白材质；不是 UCF HUD。
- 包内没有 MonoScript，没有 UCF 类、没有 DC 原版脚本，也没有复制原版地图场景对象。构建脚本 `dc/map/unity/ShenMiYingDi/Assets/Editor/M07PlayableRuntimeBuild.cs`，日志 `dc/map/patches_src/build/m07_playable_editor.log`。

## 怎么进去玩

1. 打开 UCF 控制台，点底栏「DC实验·挑战模式」（只给本次进程加 `UCF_DC_CHALLENGE=1`，普通开始游戏不受影响）。
2. 在大厅用鼠标点比赛类型下拉三角，选择「挑战模式」；地图名下拉选择「神秘营地」；点右下角「开始游戏」。
3. 约 1–2 秒后进入独立神秘营地，显示 UCF 原生 HUD/准星/武器；鼠标转视角，`W/A/S/D` 移动。
4. 按 `B` 打开「选择背包」界面；按 `Esc` 打开游戏菜单/关闭背包。当前退出方式为关闭游戏窗口。

## 运行时怎么驱动

- 入口（M-07D，仅 `UCF_DC_CHALLENGE=1` 独立实验）：`src/dc_challenge.c` 在主线程注入运行期 `MapAsset_TeamDeath`（gameMode=0、复用大厅原 TeamDeath 的 `gameModePrefab`），追加模式「挑战模式」与地图「神秘营地」，并把 botCount 置 0。
- 开始后由 UCF 原生 `UI_GameRoom.OnStartGameBtnDown → GenerateBotClient → GameManager.Awake/Start → AddPlayers` 加载 `TransportShip` 宿主并生成原生 `GameManager/MapManager/PlayerController/Mode_TeamDeath/Player/HUD_Bag`。
- 插件检测到 `GameManager.myPlayer` 后，先把 `Managers`、相机、HUD 根与 Player 根提升为 `DontDestroyOnLoad`，再用 `LoadSceneAsync("ShenMiYingDi_Playable", Single)` 卸载 TransportShip 宿主场景（原版地图几何/WayPoints/A* 一并销毁）并载入本包独立场景；停用旧原型 `DC_Player/DC_PlayerCamera/DC_Crosshair`，把 MapManager 出生点数组和 `Player.spawnPos` 改到神秘营地出生点 `(0,-54.8186,0)`，玩家由 UCF 原生 PlayerController/CharacterController/相机/HUD 驱动。
- 当前仍是中间原型：依赖 `TransportShip` 作运行时宿主并沿用 TeamDeath HUD；不新增 UCF 正式字段/方法。

## 已验证的证据（M-07A 旧原型记录，当前 M-07D/M-07E 见 dc/map/data/evidence/m07e_*.png 与 M 组记录）

- **最终插件**：`run/build/ucf_mod.dll` 与快照 `ucf_mod-20261216-2221-1e9bb0cce.dll`，780,788 B，SHA-256 `E5EC7CB649368FEB71003C0804F418471BDD82EB40E72E0B47332C408F4C4562`。
- **最终隔离实测**：完整隔离副本默认路径载入 5,146,164 B 游戏包成功；模式/地图下拉回调正确；切入 `ShenMiYingDi_Playable` 后插件取得有效 Camera 与 CharacterController；从 `(0,-54.819,0)` 落地稳定到 `(0,-54.889,0)`，`grounded=1`。
- **实际移动**：隔离运行开启仅测试用 `UCF_DC_PLAYTEST=1`，同一原生控制链路先向右转 21.4°、前进、再右移；遥测 `yaw 180.0→201.4`，位置 `(0,-54.889,0)→(-1.710,-54.889,-4.367)→(-3.832,-54.889,-3.836)`，保持 grounded=1。相机坐标每拍和玩家位置加眼高一致。最终构建摘录 `dc/map/docs/evidence/m07_runtime_final_artifact_telemetry.log`，完整早期同机制日志 `dc/map/docs/evidence/m07_runtime_movement_telemetry.log`。
- **真实画面**：隔离桌面截到 UnityCrossFire 窗口内的第一人称营地内院、贴图建筑/山岩/帐篷/海报与中央白色十字准星，截图见 `m05_probe_out/m07_final_view.png`（最终插件实拍，SHA-256 `2cd577155c8d0dd64aae8949aa699b0b749e8a73c454090978229da8ec3beed7`）。工程另存有移动后近景含准星截图 `dc/map/data/evidence/m07_runtime_firstperson_reticle_moved.png`（较早同机制构建，SHA-256 `705f4e72fdb7f96277bdda12994c8d4ff28a805ac705e789c4be53dced6da6f3`）。
- **未自动验收的输入面**：Windows 合成键鼠注入没能可靠驱动交互进程，因此物理 `GetAsyncKeyState`/光标归中的完整链路留给用户手测。自动激励直接走同一 `SimpleMove`、相机跟随和落体碰撞代码；没有把注入失败写成通过。

## 当前边界

- 当前为“原生 UCF 团队运行时 + 独立神秘营地几何 + 插件挑战模式”原型（M-07D~M-07F）：开局短暂加载 TransportShip 初始化后卸载宿主场景；原生 Player/武器/B 背包可用，TeamDeath 玩法 HUD 停用并由挑战 HUD+DC 神秘营地小地图替代；DC 点位 30 轮 877 怪表、30 个补给箱、Boss 巨锤兽、药瓶/复活/F 技能/弹药箱/得分、死亡与胜利结算已接入；怪物为静态度模型直线追击近战，无动画/寻路/完整特殊 AI/Boss 技能/音效，手雷/踢腿/真实备弹未做。
- 玩家移动、跳跃、蹲、受击、武器和背包走 UCF 原生 PlayerController/CharacterController/HUD 逻辑；没有自定义第一人称控制器了。
- 画面沿用神秘营地预览材质和独立场景清屏背景，不等于 DC 原版光影；仍沿用 TeamDeath HUD/模式提示。
- 目标工作副本 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1\UnityCrossFire_Data\DC\ShenMiYingDi_Challenge.unity3d` 已更新为本版本，hash 与包一致；原有 UCF 加载器、Storm `level9` 未覆盖。
- 标准部署器全量干跑仍会因目标旧 `winhttp_orig.dll` 与当前系统副本不同报加载器冲突；本轮只更新了新增资产包，不改加载器。控制台启动直接使用工程端最新插件。
