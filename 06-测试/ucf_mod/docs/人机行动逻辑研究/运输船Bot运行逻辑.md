# 运输船 Bot 运行逻辑

> 用途：给接手运输船人机调校的人看。讲清 bot 从进图到开火的每一步在做什么，为什么在这张图上没敌人就站着，以及改造时哪些地方不能碰。
> 范围：只讲 bot 运行逻辑。地图点位、几何、坐标统计不在本文。
> 版本：UCF 1.7.1，`GameAssembly.dll` md5 `fab04426db6a014c0129ef2001530908`。文中函数地址均为 IDA 里的 VA，基址 `0x10000000`。

---

## 1. 一句话总览

Bot 每隔 0.25~0.5 秒算一次"我现在想去哪"，把目的地算成一个世界坐标，交给 A* 寻路；A* 返回一条折线，bot 把折线翻译成前、后、左、右和四个斜向的操作输入。行为层只出坐标，寻路层只出路线，两边不互相知道对方的概念。

运输船是团队模式地图，bot 的角色是普通士兵。这张图没有蹲点、没有守卫区、没有箱子，行为层能给出的目的地只剩追敌和原地。没看见敌人时站着不动，是正常结果。

---

## 2. 运行链路

```text
进图
  ↓
建图：PointGraph 收点、连边
  ↓
房间生成 bot：分配阵营、角色、武器
  ↓
出生：MapManager.GetSpawnPoint(team)
  ↓
每帧主循环
  ├─ 感知：看见谁
  ├─ 行为：各个 Action 报"想去哪"
  ├─ 竞价：价最高的目的地胜出
  ├─ 寻路：Seeker 在点图上搜最短路
  ├─ 移动：折线翻译成八方向输入
  └─ 战斗：选目标、选武器、开火
  ↓
死亡 → 重生 → 回到本方出生点 → 主循环继续
```

---

## 3. 各阶段拆解

### 3.1 进图建图

`AstarPath.Scan` 进图执行一次，`PointGraph.ScanInternal`（0x104C2040）有三条收点分支：

1. `root == null`：按 `searchTag` 调 `GameObject.FindGameObjectsWithTag`，未激活物体跳过。
2. `root != null` 且 `recursive == false`：按 `root.childCount` 收直接子物体。
3. `root != null` 且 `recursive == true`：递归收全部后代。

第 1 条分支看标签，第 2、3 条只看层级。收完点后 `PointGraph.ConnectNodes`（0x105EE8E0）按 `maxDistance`、`limits`、`raycast` 自动连边。

建图只在进图时做一次。改场景路点不重扫，图不会变。

运输船只有点图，没有可走面。bot 沿点和边行走，不踩三角网。

### 3.2 生成

`UI_GameRoom.GenerateBotClient`（0x10B25B80）负责生成人机：

1. 读房间下拉框的机器人数量，非多人终结者模式取 `Mathf.Min(15, 数量)`，单局上限 15 个。
2. 第一个 bot 分到玩家的相反队，之后 `joinTeam` 在 0 和 1 之间交替，两队人数均匀。
3. 每个 bot 随机昵称、等级 0~105、VIP 等级，再调 `ClientData.BotRandom` 随机角色与武器。
4. 生成完调 `Bot.InitHangOutCount()`。

`Bot.InitHangOutCount`（0x10B2F030）按房间总人数（玩家 + 人机）定挂机名额：

| 房间总人数 | 挂机名额 |
|---|---|
| ≤ 16 | 0 |
| 17 ~ 20 | 1 |
| 21 ~ 25 | 2 |
| > 25 | 3 |

挂机抽签在 `Bot.Awake` 里对所有模式执行，没有模式判断，但名额为 0 时会在抽签之前直接跳过。运输船满配是 1 个玩家 + 15 个人机 = 16 人，挂机名额为 0，所以团队模式常规对局里不会出现挂机人机。只有房间总人数超过 16 才会开放名额。

### 3.3 出生

人机出生走 `Player.Respawn` → 协程 → `Player.Spawn` → `MapManager.GetSpawnPoint(team)`（0xAEB6E0）。取点用静态 `SPID_*` 计数器轮转，不会连续两次用同一个点。

团队模式不是生化模式，bot 的 `nanoRole` 是 `Soldier`（枚举 0）。这个值决定了闲逛行为能不能开工，见 §3.7。

### 3.4 每帧主循环

`Bot.Update`（0x10B33370）每帧按固定顺序执行：

| 顺序 | 动作 | 作用 |
|---|---|---|
| 1 | `Bot.Move` | 沿当前路径推进，算移动方向 |
| 2 | `BotEnemyInfo.Update` | 刷新敌人坐标、距离、朝向 |
| 3 | 当前武器 `BotControl` | 武器自己的 bot 控制逻辑 |
| 4 | `UpdateNearestGraphNode` | 更新脚下最近节点 |
| 5 | `Bot.PathSetting` | 算目的地、发起寻路 |
| 6 | `Bot.CheckAttackTarget` | 检查当前目标是否还能打 |
| 7 | `Bot.CameraRotation` | 转头看敌人或移动方向 |
| 8 | 跳链检查 | 脚下是跳链起点且速度够就起跳 |
| 9 | 蹲走判定 | 踩到 tag 1 的节点蹲下走 0.5 秒 |
| 10 | `actionList` 循环 | 逐个执行 Action，跑完的移除 |
| 11 | `NanoGuard.Update` | 生化守卫逻辑，生化模式才存在 |

运输船没有跳链，第 8 步永远不触发。第 11 步在团队模式不存在。

### 3.5 感知

Bot 的"眼睛"是自己的相机射线：

1. `Bot.CheckHitBox`（0x10B2E150）从 `Player.mapCameraPos` 沿 `mapCameraForward` 构造 `Ray`。
2. 调目标对象虚表 `+0x134` 的方法，打目标自己的 hitbox。
3. 命中后写 `enemyInfo.enemy`、`hitBox`、`findTime`，下一次复查时间设为 `Time.time + Random.Range(0.1f, 0.3f)`。

选目标的协程 `Bot.FindAttackTarget` 从候选列表里挑人。候选列表由 `GetAttackTargetList`（0x10B32CD0）按自己阵营取敌方玩家列表。扫描间隔按候选人数分三档：

| 候选人数 | 扫描间隔 |
|---|---|
| ≤ 8 | 0.05 ~ 0.1 s |
| 9 ~ 16 | 0.02 ~ 0.04 s |
| > 16 | 0.015 ~ 0.03 s |

墙体遮挡在静态代码里没有找到 `Physics.Raycast` / `Physics.Linecast`。敌人站在箱子后是否会被看见，静态无法定论，需要进游戏验证。

### 3.6 行为表

`Bot.Awake`（0x10B2CEF0）先做挂机抽签，再按模式创建动作：

| 模式 | 创建的动作 | 是否进 `actionList` |
|---|---|---|
| 所有 bot（含挂机） | `Saunter`（闲逛） | 是 |
| 非生化模式 | `CrabStep`（交火碎步） | 是 |
| 生化模式（3 ~ 6） | `NanoGuard` | 否，挂在 `Bot.nanoGuard` 上单独调 |
| 生化模式（3 ~ 6） | `BA_WantInfected` | 是 |
| 多人终结者（6） | `BA_PickUpUpgradeBox` | 是 |
| 终结者系（4 / 6） | `BA_BecomeHero` | 是 |

挂机抽签只设置 `Bot.hangoutTag`，不会提前返回，后面的动作照常创建。挂机人机的实际表现由 `hangoutTag` 在运行时控制，具体消费点还没找到。

`GoCrouchPos`（去蹲点）不在 `Awake` 里，由出生延迟事件 `Bot.SpawnDelayEvent`（0x10B32550）创建。它有两个门槛：

1. `gameMode == 0`，只对团队模式生效。
2. bot 不是狙击手，且 `RandomRangeInt(0, 5) == 0`，即 20% 概率。

同一个函数里还有 1/4 概率随机换一次武器背包。

生化模式那批动作在运输船不会创建，因为模式判定进不去。

### 3.7 目标竞价

`Bot.PathSetting`（0x10B31E90）是常规寻路的唯一入口，每 0.25~0.5 秒执行一次：

1. 未到 `nextFindPathTime` 直接返回，否则把下次时间设为 `Time.time + Random.Range(0.25f, 0.5f)`。
2. 默认 `dest = 脚下`，`priority = 0`。
3. 有敌人且 `distanceControl == Close`：`priority = 5`，`dest = enemyInfo.enemyPos`。
4. 有敌人且 `distanceControl == Escape`、距离小于 10 m：`priority = 10`，目的地仍是脚下。
5. 没有正式敌人但有 `tryFindEnemy`：`priority = 5`，`dest = tryFindEnemy` 的实时坐标。
6. 调所有动作的 `Destination_Listener`，让它们改 `dest` 和 `priority`。
7. `priority == 10` 构造 `FleePath`，否则 `Seeker.StartPath(脚下, dest, OnPathComplete)`。

`distanceControl` 由 `BotEnemyInfo.CalGunDistanceControl`（0x10B2C570）按当前武器射程算。生化模式直接写 `Escape`，非生化模式按射程分档。运输船是团队模式，走射程分档。

完整价目表：

| 价 | 来源 | 运输船是否可用 |
|---|---|---|
| 999 | `BA_WantInfected` 送死 | 否，非终结者系 |
| 51 | `BA_PickUpUpgradeBox` 捡升级箱 | 否，无箱子点 |
| 50 | 补给箱 | 否，无箱子点 |
| 10 | `NanoGuard` 守卫区逃跑 | 否，无守卫区 |
| 10 | `PathSetting` 的 `FleePath` | 可，通用逻辑 |
| 7 | `Saunter` 随机闲逛 | 回合结束后人类可，回合进行中不可 |
| 6 | `GoCrouchPos` 蹲点 | 形式上有，实际抽不到点 |
| 6 | `NanoGuard` 守卫区 / 守卫点 | 否 |
| 5 | 追敌 / `tryFindEnemy` | 可 |
| 0 | 默认脚下 | 可 |

### 3.8 寻路

`Seeker.StartPath(Vector3, Vector3, OnPathDelegate)`（0x105A4260）把起点和终点吸附到最近节点，在点图上搜最短路，返回一串节点和一条世界坐标折线。

`Bot.OnPathComplete`（0x10B31950）接管结果：

1. `newPath.vectorPath` 交给 `PathInterpolator.SetPath`。
2. `nextPathVectorID` 归零，插值器把位置吸附到路径最近点。
3. 遍历路径节点查跳链，命中就记下 `nextJumpStartNode` / `nextJumpLink`。运输船没有跳链，这一步永远为空。

新路径直接覆盖旧路径。A* 不保存原计划，目的地一变就从当前位置重算，所以 bot 会回头、会看起来路线断开。

### 3.9 移动

`Bot.Move`（0x10B2FBE0）每帧取 `path.vectorPath[nextPathVectorID]` 作为下一个路径点，算方向，交给 `GetMoveStateByDir`（0x10B2E8A0）压成八方向，最后 `Player.MoveByLocalDirection(x, y)`（0x10B50A00）执行。

方向只有前、后、左、右和四个斜向。Bot 没有 Steering、没有避障，贴墙时方向被压到八向，路径点又在墙里侧，就会一直朝墙推。

到达判定有两个：

| 条件 | 阈值 |
|---|---|
| 三维距离 | < 1.5 m |
| 水平距离 + 高差 | 水平 < 1.0 m 且高差 ≤ 2.0 m |

满足就 `nextPathVectorID++`。走到数组末尾，`nextPathVectorID = -1`，`path = null`，bot 停下等下一次 `PathSetting`。

`Bot.Awake` 还会取 `AlternativePath` 组件存到 `Bot.alternative`。这个 A* 插件给上次走过的节点加 `penalty`，逼 bot 换路。预制体上的具体数值未知。

### 3.10 战斗

| 步骤 | 函数 | 做什么 |
|---|---|---|
| 找候选 | `FindAttackTarget` 协程 | 按阵营取敌方玩家列表，逐个确认 |
| 确认目标 | `TrySetAttackTarget`（0x10B32800） | 先 `CheckHitBox` 再写 `enemyInfo.enemy` |
| 周期检查 | `CheckAttackTarget`（0x10B2DD80） | `ShouldAttack` 判距离/状态，再确认命中 |
| 选武器 | `SelectWeapon`（0x10B32250） | 按目标距离切换主武器 / 副武器 / 刀 |
| 开火 | `UseWeapon`（0x10B33BD0） | 武器自己的 `BotControl` 虚方法 |
| 转头 | `CameraRotation`（0x10B2D670） | 有敌人看敌人，没敌人朝移动方向 |

`BotEnemyInfo.Update`（0x10B2C770）每帧把 `enemyPos` 刷成敌人当前 `transform.position`，同时算 `distance`、`dirToEnemy`、`dirToHitBox`。敌人一丢失，`enemy` 变空，追敌那一档不再出价。Bot 没有"去最后看见的位置搜索"这一步。

### 3.11 死亡与重生

Bot 死亡后 `Mode_TeamDeath.DeathEvent`（0x10B4A400）处理重生，走 `Player.Respawn` → 协程 → `Player.Spawn` → `MapManager.GetSpawnPoint`。重生点从本方出生点数组轮转取，所以 bot 死亡后会回到自己那一端的出生区，不会在死亡位置复活。

---

## 4. 运输船上的实际状态

把运输船的组件和模式代进行为表，回合进行中能产生目的地的来源只剩三个：

| 条件 | 价 | 行为 |
|---|---|---|
| 敌人进入武器射程（`Close`） | 5 | 追到敌人实时坐标 |
| 距离档位为 `Escape` 且敌人 < 10 m | 10 | `FleePath` 后撤 |
| 没有敌人、没有待确认目标 | 0 | 原地站着 |

`Saunter` 在这一阶段不工作。`Saunter.CanDo`（0x10B1C3E0）在回合进行中要求 `IsNormalNanoGhost(nanoRole)`，即角色枚举 1~7。团队模式 bot 是 `Soldier`（0），`IsNormalNanoGhost(0)` 返回 false。

`GoCrouchPos` 即使被 `SpawnDelayEvent` 创建（团队模式 20% 概率、非狙击手），也会因为 `Bot_CrouchPos.GetRandomPos`（0x10B2E540）取到空表返回 `null` 而不出价。运输船没有蹲点组件，`SpareList_BL` / `SpareList_GR` 都是空的。

所以运输船回合进行中的画面是：

- 没有敌人进入视野时，bot 站在出生点，不动。
- 敌人进入射程，bot 追过去打。
- 被贴脸且武器射程不匹配，bot 触发 `FleePath` 往后撤。
- 敌人丢失后回到 0 价，站在最后停下的位置。

这张图没有巡逻路线，没有蹲点架枪，没有随机闲逛。Bot"站着不动"是行为层的正常结果，路线没有断。

`NanoGuard` 的 10 价守卫区逃跑只在生化模式存在。`PathSetting` 里的 `FleePath` 是 Bot 级通用逻辑，不受模式限制，运输船也会触发。

### 4.1 回合结束

`GameManager.gameRoundOver` 为真后，`Saunter.CanDo` 走另一条分支：

- 有敌人且自己不是幽灵：不闲逛。
- 其余情况（包括人类没有敌人）：`isSaunter = 1`，开放闲逛。

闲逛的随机点由 `RandomPath.Construct(脚下, 15000, null)` 生成，`spread = 5000`，A* 在整张点图上随机取点。离目标 5 m 内算到达，然后抽下一个点。敌人进入 5 m 内不再出价。

运输船回合结束后，人类 bot 在没有敌人时会随机逛，抽到哪走哪，不按任何顺序。

### 4.2 为什么没敌人就站着

根因有三层，按影响从大到小：

1. 团队模式回合进行中，`Saunter` 对 `Soldier` 关闭，行为表里没有随机移动来源。
2. 地图没有蹲点，`GoCrouchPos` 抽不到点，6 价永远不出现。
3. 没有守卫区、箱子、跳链，其他能产生目的地的动作也不存在。

最后只剩 `PathSetting` 默认的追敌 5 价和原地 0 价。Bot 看不见敌人就站着。插件的价值在这里：给无目标的人机分配目标、蹲守点或路线，让 5 价之外多一个可执行的目的地。

---

## 5. 参数与阈值

| 项 | 值 | 说明 |
|---|---|---|
| 路径点到达 | 1.5 m | `Bot.reachDistance` |
| 水平到达兜底 | 1.0 m，高差 ≤ 2.0 m | 三维距离不满足时用 |
| 重算间隔 | 0.25 ~ 0.5 s | `Random.Range`，每次 `PathSetting` 后重掷 |
| 逃跑触发 | `Escape` 且敌人 < 10 m | `Bot.EscapeDistance = 10` |
| 逃跑路径长度 | `(10 - 距离) * 1000` | `FleePath.Construct` |
| 闲逛到达 | 5 m | `Saunter` 自己的判定 |
| 闲逛敌人抑制 | 敌人 < 5 m 不出价 | — |
| 闲逛随机路径 | 搜索长度 15000，spread 5000 | `RandomPath.Construct` |
| 视觉复查 | 0.1 ~ 0.3 s | `CheckHitBox` 命中后 |
| 蹲点创建概率 | 团队模式 20%，非狙击手 | `SpawnDelayEvent` |
| 挂机抽签 | 5%，名额为 0 时不抽 | `Bot.Awake`；运输船常规 16 人无挂机 |
| 蹲走刷新 | 0.5 s | tag 1 节点 |
| 单局 bot 上限 | 15 | 非多人终结者模式 |

---

## 6. 关键函数

| 函数 | VA | 用途 |
|---|---|---|
| `UI_GameRoom.GenerateBotClient` | 0x10B25B80 | 生成人机，上限 15，阵营交替 |
| `Bot.InitHangOutCount` | 0x10B2F030 | 按房间人数定挂机名额 |
| `Bot.Awake` | 0x10B2CEF0 | 组件获取、挂机抽签、按模式建动作 |
| `Bot.SpawnDelayEvent` | 0x10B32550 | 换背包、团队模式 20% 建 `GoCrouchPos` |
| `Bot.PathSetting` | 0x10B31E90 | 目标竞价与寻路入口 |
| `Bot.OnPathComplete` | 0x10B31950 | 接管路径、查跳链 |
| `Bot.Move` | 0x10B2FBE0 | 路径推进、八方向输入 |
| `Bot.GetMoveStateByDir` | 0x10B2E8A0 | 方向压成八向 |
| `Bot.CheckHitBox` | 0x10B2E150 | 相机射线打 hitbox |
| `Bot.CheckAttackTarget` | 0x10B2DD80 | 周期检查目标 |
| `Bot.TrySetAttackTarget` | 0x10B32800 | 确认并写入目标 |
| `Bot.FindAttackTarget` | 0x10B2E840 | 选目标协程 |
| `BotEnemyInfo.Update` | 0x10B2C770 | 刷新敌人坐标与距离 |
| `BotEnemyInfo.CalGunDistanceControl` | 0x10B2C570 | 按射程算距离档位 |
| `Saunter.CanDo` | 0x10B1C3E0 | 闲逛开放条件 |
| `Saunter.Bot_Destination_Listener` | 0x10B1C260 | 随机点报价 7 |
| `Bot_CrouchPos.GetRandomPos` | 0x10B2E540 | 按阵营随机蹲点，空表返回 null |
| `PointGraph.ScanInternal` | 0x104C2040 | 三条收点分支 |
| `PointGraph.ConnectNodes` | 0x105EE8E0 | 自动连边 |
| `Seeker.StartPath` | 0x105A4260 | 常规寻路 |
| `MapManager.GetSpawnPoint` | 0xAEB6E0 | 取出生点 |

---

## 7. 怎么观察和验证

### 7.1 看单个人机在干什么

进图按 F9 选中一只 bot，看四个字段：

| 字段 | 含义 | 运输船的预期 |
|---|---|---|
| `tsrc` | 目标来源 | `enemy` 或空；不应出现 `crouch` / `guard` / `box` |
| `goal` | 当前目标坐标 | 有敌人时等于敌人坐标；没敌人时等于脚下 |
| `path` / `pts` | 路径与路径点数 | 有目标时非空；站着时为空 |
| `ed` | 最近敌人距离，-1 表示没有 | 没敌人时 -1 |

判断规则：

- `tsrc=enemy`、`goal` 跟着敌人动：正常追击。
- `tsrc` 为空、`goal` 等于脚下：0 价原地，正常。
- `path=0`、`pts=-1`、原地不动且 `tsrc` 非空：寻路失败，查点图连通性。
- 回合结束后 `tsrc` 变 `saunter`、`goal` 几秒一变：正常随机闲逛。

### 7.2 验证寻路

按 F8 在起点和终点各点一下，看 A* 返回的路径是否贯通。返回空路径说明现场点图被改动过或两点之间断边。

### 7.3 验证视觉遮挡

让敌对玩家站在箱子后，bot 正对箱子，观察 `CheckHitBox` 是否命中、`ed` 是否从 -1 变成具体距离。这一步能判定视觉是否穿过墙体。

---

## 8. 改造注意

1. **没有蹲点时，插件必须给目标。** 原生运输船的团队模式 bot 只有追敌和原地两种状态。只铺路不给目标，bot 不会主动沿路线走。
2. **蹲守点要按阵营成对配置。** `Bot_CrouchPos` 按 `team` 拆进 `SpareList_BL` / `SpareList_GR`，同一位置只配一边，另一边的人机抽不到。
3. **蹲守点要落在可走节点 1 m 内。** Bot 寻路吸附到最近节点，点位离节点太远会走到最近节点就停。
4. **不要指望 `Saunter` 引导路线。** 回合进行中它对团队模式 bot 不开工；回合结束后的随机点也不按你摆的顺序走。
5. **加跳跃要满足跳链条件。** 起落点都要吸附到节点、两点之间要有 A→B 的边、长度 1.5~3.0 m。
6. **点图边默认不超过 2.1 m。** 手动边可以更长，但 bot 沿长边走直线，中间有障碍就会顶墙。
7. **不要修改原生节点编号或数组顺序。** 会破坏游戏自己的点图查找结构，人机大面积停走。
8. **槽位总数不能超过原图。** 借原生槽位铺点时，节点数超过原图会导致寻路线程越界、bot 停止移动。

---

## 9. 未确认项

| 项 | 现状 | 验证方法 |
|---|---|---|
| `PointGraph.root` 是否为空 | 按标签收点的数据形态推断 | 进图读 `PointGraph.root` / `searchTag` |
| 视觉是否穿墙 | 静态代码没找到墙体射线 | 箱子后站敌人，看 `CheckHitBox` |
| `AlternativePath.penalty` / `randomStep` | 预制体里，本机未读 | 运行期打印组件字段 |
| `distanceControl` 三档的精确阈值 | 非生化分支在 IDA 未分析段 | 用不同射程武器复测 `Close` / `Escape` |
| `tryFindEnemy` 的生命周期 | 只知道它以 5 价出现 | 日志打 `enemy` / `tryFindEnemy` 指针 |
| `Bot.Update` 未分析段 | 中段用原始字节补读 | 与运行时日志对照 |
| `hangoutTag` 的消费点 | 只确认 `Bot.Awake` 写入，未找到读取处 | 全局搜 0xF4 偏移的读取，或 hook 挂机 bot 看行为 |
