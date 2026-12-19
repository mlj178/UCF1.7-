# UCF 1.7 原版地图数据标准

> **类型**：写（规范）+ 查（数据）——以后任何程序要「地图点位 / 坐标 / 可走面」，一律从这里取数、按这里核对。
> **给谁看**：写工具的、做对接的、要拿点位做二次开发的，也包括以后忘了细节的自己。
> **怎么来的**：2026-11-23 把现有几路数据源做了一次全量交叉验证（原版场景 ↔ 运行时点图 ↔ 可走面 ↔ 离线网格 ↔ 第三方 AssetRipper），把结论固化成标准。
> **一句话**：**点位/坐标以 `data/maps/<图>/native/`（备份）为准；坐标的终极裁判是原版场景文件；`data/maps/<图>/edit/` 和 `geo/` 都是可改或派生的，不是标准。**
> **本文也是地图对照表**：§2.1「地图总表」是序号 / 关卡 / 中文名 / 场景名的唯一权威来源，`app/core/map_table.py`、`app/core/navdata.py`、`app/workbench/navserver.py` 启动时都读它。改这里的名字，`packs\` 的文件夹名、编辑器显示、游戏导出自动命名会跟着变；脚本不会覆盖本文件，它是手写的。
> **不回答什么**：点与面为什么混用（[02-答疑-点图与可走面.md](02-答疑-点图与可走面.md)）、游戏里怎么改点（[01-流程说明-人机与路线设计.md](01-流程说明-人机与路线设计.md)）。

---

## 0. 三条硬规则

1. **只读 + 有哈希 + 能重算**，三条都满足才能叫标准；缺一条只能当参考。
2. **程序先读 `<图>/native/`，再读 `<图>/edit/`**；edit 里是「我们改过的」，不是原版。
3. **坐标一律是 Unity 世界坐标**（左手系、Y 向上、单位米），**不要自己加偏移**；显示需要抬升时在渲染层做，别写回数据。

---

## 1. 数据分级

### 1.1 这是什么分析

这是数据对账。同一张地图的点位和可走面，项目里存在多份副本，来源不同、时期不同、能否修改也不同。分级就是把这些副本按可信度、可改性、裁判资格排成顺序，再逐份比对字节和坐标，定出哪份为准。

### 1.2 为什么要做

**改坏了要能重来。** 编辑档里改节点、加守卫区、画蹲守点，试错是常态。`native/` 提供底账：只读、带 SHA256、冻结在 2026-11-17，随时能从它抄一份重新开始。

**数字对不上要有裁判。** 控制台读 `edit/`、游戏读 `final/`、工作台读 `map.json`、插件采集写 `_inbox/`。读数不一致时，按分级顺序判定谁对，排查才有结论。

### 1.3 这批数据干什么用

| 数据 | 内容 | 用途 |
|---|---|---|
| 点图 | 节点世界坐标 + 节点之间的边 | 人机寻路主干；控制台编辑、插件铺点 |
| 可走面 | 三角形网格（顶点 + 索引） | 插件显示、工作台 2D/3D 浏览 |
| 特征点 | 出生点、跳跃、蹲守、守卫点、守卫区、标签区、入口、逃跑 | 游戏内 F2 菜单、人机行为分配 |
| 3D 灰模 | 静态网格（无 UV） | 工作台 3D 预览，纯展示用 |

实际目标是这条链：**原版底账 → 编辑中改点 → 发布成品 → 部署进游戏 → 人机按新路线跑**。分级保证这条链每一步读的都是该读的那份，出问题能退到上一步。

### 1.4 分级表

| 级别 | 位置 | 状态 | 能核什么 |
|---|---|---|---|
| **S0 唯一真源** | 游戏 1.7.1 原版 `UnityCrossFire_Data\`（level0–11、`resources.assets`、`sharedassets*`） | 出厂字节，永不改 | 场景物体、网格、贴图、烘焙 navmesh 网格 |
| **S1 冻结快照** | `data/maps/<图>/native/` | 2026-11-17 冻结、只读、带 SHA256 | **点图（节点/边/特征点）+ 可走面** 的核对基准 |
| **S2 派生文档** | `docs/guide/00-游戏事实与标准-点位与区域标准.md` | 由 S0 解析 | 人读、查表；**不当裁判** |
| **S3 运行时采集** | `data/maps/_inbox/`（`rec/<图>/*.jsonl`、`trace/`） | 可增 | 新采集，用来和 S1 比指纹 / diff |
| **S4 第三方** | AssetRipper（本机 60840，已加载全量） | 独立读取器 | 网格 / 贴图争议裁决 |
| **非标准** | `data/maps/<图>/edit/`、`data/maps/<图>/final/`、`data/maps/_archive/`、`workbench-data/geo/*.npz`、`workbench-data/geo/web/*.bin` | 可编辑 / 派生 | 只能由 S0/S1 重算，不给下游当输入 |

凭据位置：

- 冻结清单：`data/maps/00_公共/.frozen.json`（每图 nodes / edges / fp）
- 校验和：`data/maps/00_公共/SHA256SUMS.txt`（18 个文件）

---

## 2. 每张图有什么（快查）

### 2.1 地图总表（点图与可走面）

前五列是机器读的格式，`map_table.py`、`navdata.py`、`navserver.py` 都按「序号 / 关卡 / 中文名 / 场景名 / 备注」解析，列序不能动。

| 序号 | 关卡 | 中文名 | 场景名 | 备注 | 有路点 | 有可走面 | 节点 | 边 | 指纹 | 可走面（顶点/三角） |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | level1 | 运输船 | TransportShip | | ✅ | — | 786 | 1391 | n786-57a46e3465c847cb | — |
| 2 | level2 | 小型工厂 | Factory | | — | ✅ | 12 | 6 | n12-0e2829fa03c469e3 | nm840（840 / 1139） |
| 3 | level3 | 椰岛之巅 | Cebu_City | | ✅ | ✅ | 2 | 0 | n2-24a647eff15d6ca4 | nm532（532 / 725） |
| 4 | level4 | 胜利广场 | NY_TM | | — | ✅ | — | — | — | nm716（716 / 976） |
| 5 | level5 | 竞技场 | Arena | | ✅ | ✅ | 17 | 24 | n17-f352f68820fae99c | nm683（683 / 1221） |
| 6 | level6 | 刀锋寨 | GrimReaperKM | | — | ✅ | 18 | 9 | n18-1976c65d7f7ef2db | nm559（559 / 846） |
| 7 | level11 | 死亡擂台 | DeathRing | | — | ✅ | — | — | — | nm60（60 / 94） |
| 8 | level7 | 沙漠要塞 | DesertFort | | ✅ | ✅ | 12 | 7 | n12-17a93cfb246913e1 | nm919（919 / 1259） |
| 9 | level8 | 生化酒店 | NanoResort | | ✅ | — | 3063 | 5584 | n3063-b04b59b2593bfae4 | — |
| 10 | level9 | 飓风危城 | Nano30_Storm | 隐藏地图，插件注入选图列表 | — | — | 0 | 0 | 空档（原生为空） | — |
| 11 | level10 | 新寂静村 | Nano_DawnVillage | | ✅ | ✅ | 180 | 98 | n180-03b43b7ee737fcdc | nm944（944 / 1236） |
| 12 | level12 | 沙漠灰205 | Desert205 | 新增地图，插件注入团队模式第 4 项（椰岛之巅下面） | — | — | — | — | — | — |

- `level0`（`GameStart`，大厅）非对战场景，无点图、无可走面，不参与模式分组和打包，所以不进表。
- 序号 07 起与关卡号不同：07 = level11、08 = level7，这是既有编号。`packs\` 的文件夹名按序号走，改序号会连带改文件夹名。
- level12 龙城是自建图，没有原版数据，列出来只为让 `packs\` 的编号有出处。

**路点和节点**

| 词 | 游戏里的名字 | 是什么 |
|---|---|---|
| 路点 | `WayPoint`（tag = 20022） | 关卡里摆的路网节点 |
| 端点 | `NodeLink` / `NodeLink2` 自动补的落点 | 连线两端的补齐节点 |
| 节点 | `PointNode` | 点图里的全部位置 = 路点 + 端点 |

路点计入的部分：关卡里摆的 `WayPoint` 物体，且 `m_IsActive = true`。运输船 786、竞技场 17、椰岛之巅 2、沙漠要塞 8、新寂静村 180、生化酒店 3063（场景摆了 3070，7 个挂在 `Pool` 下被禁用，Scan 跳过）。

路点不计入的部分：`NodeLink` 端点（小型工厂 12、刀锋寨 18、沙漠要塞 4）、`NodeLink2` 补点，以及跳跃 `Bot_JumpLink`、蹲守 `Bot_CrouchPos`、守卫点、守卫区、出生点、箱子点这些行为点位。插件不再自动铺点。

节点 = 路点 + 端点，所以小型工厂 0 + 12 = 12、刀锋寨 0 + 18 = 18、沙漠要塞 8 + 4 = 12。节点里也不含边，边是节点之间的连线，单独记在「边」列。

### 2.2 点位与组件数量（原生）

按类别拆成三张表，地图列写成「L1 运输船」，避免 20 列横向滚动。列名中英对照：

- 点位与箱子：出生点 SpawnPoint、蹲点 Bot_CrouchPos、守卫点·旧 Bot_GuardPos、守卫区·旧 Bot_GuardArea、守卫点·生化 Bot_NanoGuardPos、守卫区·生化 Bot_NanoGuardArea、入口 entrancePos、逃跑 escapePos、补给箱 SupplyBox、红箱 RedBox、蓝箱 BlueBox
- 连线与区域：攀爬区 ClimbArea、速度锁区 LockVelocityArea、跳跃 Bot_JumpLink、连线 NodeLink、端点连线 NodeLink2、标签区 PointNodeTagModifier

**表 1 · 出生点与箱子**

| 地图 | 出生点 BL/GR | 出生点 Neutral | 补给箱 | 红箱 | 蓝箱 |
|---|---|---|---|---|---|
| L0 大厅 | — | — | — | — | — |
| L1 运输船 | 16 | 0 | 0 | 0 | 0 |
| L2 小型工厂 | 16 | 0 | 0 | 0 | 0 |
| L3 椰岛之巅 | 16 | 0 | 0 | 0 | 0 |
| L4 胜利广场 | 0 | 21 | 0 | 0 | 0 |
| L5 竞技场 | 16 | 0 | 0 | 0 | 0 |
| L6 刀锋寨 | 16 | 0 | 0 | 0 | 0 |
| L7 沙漠要塞 | 32 | 0 | 13 | 0 | 0 |
| L8 生化酒店 | 32 | 0 | 15 | 0 | 0 |
| L9 飓风危城 | 60 | 0 | 25 | 0 | 0 |
| L10 新寂静村 | 60 | 0 | 29 | 8 | 8 |
| L11 死亡擂台 | 16 | 0 | 0 | 0 | 0 |

**表 2 · 行为点位**

| 地图 | 蹲点 | 守卫点·旧 | 守卫区·旧 | 守卫点·生化 | 守卫区·生化 | 入口 | 逃跑 |
|---|---|---|---|---|---|---|---|
| L0 大厅 | — | — | — | — | — | — | — |
| L1 运输船 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| L2 小型工厂 | 8 | 0 | 0 | 0 | 0 | 0 | 0 |
| L3 椰岛之巅 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| L4 胜利广场 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| L5 竞技场 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| L6 刀锋寨 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| L7 沙漠要塞 | 0 | 0 | 0 | 51 | 3 | 5 | 1 |
| L8 生化酒店 | 0 | 25 | 2 | 0 | 0 | 0 | 0 |
| L9 飓风危城 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| L10 新寂静村 | 0 | 0 | 0 | 55 | 10 | 15 | 6 |
| L11 死亡擂台 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

**表 3 · 连线与区域**

| 地图 | 攀爬区 | 速度锁区 | 跳跃 | 连线 | 端点连线 | 标签区 |
|---|---|---|---|---|---|---|
| L0 大厅 | — | — | — | — | — | — |
| L1 运输船 | 0 | 0 | 0 | 22 | 0 | 0 |
| L2 小型工厂 | 0 | 0 | 0 | 0 | 6 | 0 |
| L3 椰岛之巅 | 0 | 0 | 2 | 4 | 0 | 0 |
| L4 胜利广场 | 0 | 0 | 0 | 0 | 0 | 0 |
| L5 竞技场 | 0 | 0 | 21 | 22 | 0 | 0 |
| L6 刀锋寨 | 0 | 0 | 18 | 12 | 9 | 0 |
| L7 沙漠要塞 | 1 | 0 | 5 | 9 | 2 | 1 |
| L8 生化酒店 | 0 | 16 | 33 | 447 | 0 | 0 |
| L9 飓风危城 | 0 | 0 | 0 | 0 | 0 | 0 |
| L10 新寂静村 | 1 | 0 | 58 | 262 | 0 | 0 |
| L11 死亡擂台 | 0 | 14 | 0 | 0 | 0 | 0 |

- 数据源：原版场景 `levelN.unity`（AssetRipper 导出）。出生点、箱子点的坐标在 `pointDic` 的 `position` / `rotaion` 字段里，需要时按 key 导出。
- 本节三张表是点位 / 组件的唯一数量表：每种点位是什么、干什么用、场景里长什么样，见 [00-游戏事实与标准-点位与区域标准.md](00-游戏事实与标准-点位与区域标准.md) §2.5；路点、节点、边见 §2.1，本节不重复。
- **守卫点和守卫区各有两套**。旧 `Bot_GuardPos` / `Bot_GuardArea` 只在生化酒店，游戏 1.7 已经停用（`Bot_GuardArea` 是空类，改了没有反应）；生化 `Bot_NanoGuardPos` / `Bot_NanoGuardArea` 在沙漠要塞和新寂静村，游戏实际调用的是这一套。
- 入口 = `Bot_NanoGuardArea.entrancePos` 元素数，决定守卫点站定后的张望方向，人机进区走 A* 路线；逃跑 = `escapePos` 元素数，守卫区被压时随机取的撤退落点。
- 出生点：BL / GR 合计一列；只有胜利广场的 21 个全是 `Neutral`，其余图没有 `Neutral` key。补给箱 / 红箱 / 蓝箱对应 `pointDic` 的 `SupplyBox` / `RedBox` / `BlueBox` 三个 key，红箱蓝箱只在多人终结者模式的新寂静村出现。
- 标签区 = `PointNodeTagModifier` 组件数，只有沙漠要塞 1 个。速度锁区只锁玩家，不影响人机。
- 连线 `NodeLink` / `NodeLink2` 是场景组件数，不是点图边数；点图边见 §2.1。
- 这套数字和 `native/map.json` 的 `features` 对不上，原因是运行时导出漏了组件：`Bot_NanoGuardPos` / `Bot_NanoGuardArea` 全部为 0（沙漠要塞 51 / 3、新寂静村 55 / 10 缺失），生化图的 `Bot_JumpLink` 也没采到（沙漠要塞 5、新寂静村 58），蹲点口径更宽（小型工厂 19、椰岛之巅 25，场景组件是 8 / 10）。数量核对以本表为准。

### 2.3 模式与地图归属

`GameMode` 的中文名取自 `GameModeExpand::ToChinese`（游戏自己的枚举转字符串函数，地址见 [record 速查](../record/逆向速查_版本偏移与地址.md)）；枚举值与字符串字面量的对照见 §8 附录证据 C。

工作台下拉按「一张图只进一个主模式」分组（组之间可以重叠）：

| 模式 | 枚举 | 地图 | 依据 |
| --- | --- | --- | --- |
| 团队模式（0） | `TeamDeath` | 运输船 · 小型工厂 · 椰岛之巅 | `sharedassets0.assets` 选图表 TeamDeath 组（3 条） |
| 个人竞技（1） | `DeathMatch` | 胜利广场 | 选图表 DeathMatch 组（1 条） |
| 特殊战（2） | `Special` | 竞技场 · 刀锋寨 · 死亡擂台 | 选图表 Special 组（3 条） |
| 救世主模式（3） | `Nano3` | —（本包无场景） | 选图表没有 Nano3 组 |
| 终结者模式（4） | `Nano4` | 生化酒店 · 沙漠要塞 | 选图表 Nano4 组（2 条） |
| 生化剑客模式（5） | `Nano6` | 沙漠要塞 · 生化酒店 | 选图表 Nano6 组（2 条） |
| 多人终结者模式（6，社区叫「多人生化」） | `Nano4_Terminator` | 新寂静村（+ 隐藏图 飓风危城） | 选图表 Nano4_Terminator 组（1 条）；隐藏图默认只注入这一组 |

- **不能按「组」反推模式归属**：`Nano4`（终结者）和 `Nano6`（生化剑客）两组都同时列了「生化酒店 · 沙漠要塞」，这两张图对两个模式都成立。旧版把「生化模式 = 生化酒店 / 生化剑客 = 沙漠要塞」拆开是错的（游戏里也没有叫「生化模式」的 `GameMode`，生化系是 3 救世主 / 4 终结者 / 5 生化剑客 / 6 多人终结者）。
- **「多人生化」不是 `Nano6`**：`IsMultiPlayerMode` 只有 `gameMode == 6` 为真；`IsTerminatorMode` = `4 或 6`；`IsNanoMode` = `3..6`。所以 `Nano6` 的中文是**生化剑客模式**，`Nano4_Terminator` 才是**多人终结者模式**。
- 隐藏图 `level9`（场景名 `Nano30_Storm`，中文 **飓风危城**）**不在游戏自带选图表里**：插件按 `ucf_mod.json` 的 `scene` / `label` 把它追加进 `MapAsset`，`plugin.c` 的 `gGameMode = 6` 默认只注入多人终结者（6）那一组，所以它出现在「多人生化」下拉里。`maps\10_暴风.json` 的「暴风」是旧称呼，文件名暂不改。

同一份模式归属按地图反查（✅ 的判定依据同上一张表的「依据」列；救世主模式 `Nano3`（3）本包没有场景，不列）：

| level | 地图 | 团队模式（0） | 个人竞技（1） | 特殊战（2） | 终结者模式（4） | 生化剑客模式（5） | 多人终结者模式（6） | 备注 |
|---|---|---|---|---|---|---|---|---|
| 0 | 大厅 | - | - | - | - | - | - | 非对战 |
| 1 | 运输船 | ✅ | - | - | - | - | - | |
| 2 | 小型工厂 | ✅ | - | - | - | - | - | |
| 3 | 椰岛之巅 | ✅ | - | - | - | - | - | |
| 4 | 胜利广场 | - | ✅ | - | - | - | - | 无路点 |
| 5 | 竞技场 | - | - | ✅ | - | - | - | |
| 6 | 刀锋寨 | - | - | ✅ | - | - | - | |
| 7 | 沙漠要塞 | - | - | - | ✅ | ✅ | - | 双模式共用同一场景 |
| 8 | 生化酒店 | - | - | - | ✅ | ✅ | - | 双模式共用同一场景 |
| 9 | 飓风危城 | - | - | - | - | - | ✅（隐藏图） | **注册表未登记**，靠插件注入 |
| 10 | 新寂静村 | - | - | - | - | - | ✅ | |
| 11 | 死亡擂台 | - | - | ✅ | - | - | - | |

- 场景路径里的 `BlastingMode/` 只是工程目录名，与游戏模式无关；`NY_TM` 归属个人竞技（DeathMatch 1）。

---

## 3. 取数接口

### 3.2 map.json（点图）

格式：`format: "ucf-navgraph"`、`version: 1`。

| 字段 | 说明 |
|---|---|
| `map.name` | 场景名相关（如 `level1_TransportShip`） |
| `map.level` | `level1`…`level11` |
| `map.fingerprint` | `n<节点数>-<哈希>`，判定「是不是同一张图」的唯一凭据 |
| `map.source` | `game` = 游戏自己 Scan；`native` = 原生为空；`ours`/`practice` = 我们造的 |
| `map.original` | `true` = 未被编辑过 |
| `map.bbox` | 节点包围盒（米，2 位小数） |
| `counts` | nodes / edges / features / spawn / jump … |
| `nodes[]` | `{id, p:[x,y,z], tag, walk, pen}`，`p` 是**世界坐标，米** |
| `edges[]` | `["<id>","<id>"]`，无向边两端 id（id 由位置哈希得到，可反查 nodes） |
| `features[]` | `{id, kind, name, aux, p}`，kind 如 `spawn` |
| `lines` | `nano_neighbor` / `entrance_escape` / `jump`，坐标对数组 |

精度：游戏内部 Int3 = 1/1000 m；JSON 按 `%.2f` 落盘 → **1 cm 量化，误差 ≤ 5 mm**。

### 3.3 navmesh.bin（可走面，UCFNM3）

| 偏移 | 类型 | 内容 |
|---|---|---|
| 0 | 7 字节 | `UCFNM3\0` |
| 7 | int32 | nv 顶点数 |
| 11 | int32 | nt **索引数**（= 三角形数 × 3） |
| 15 | int32 | ntile |
| 19 | uint8[4] | GraphTransform 标志（identity / onlyTranslational / isXY / isXZ） |
| 23 | float[16] | GraphTransform.matrix |
| 87 | float[3] | translation |
| 99 | int32[nv*3] | 世界坐标，**1/1000 m** |
| 99 + nv*12 | int32[nv*3] | 图空间坐标（同上，备用） |
| 99 + nv*24 | int32[nt*3] | 索引：**只有前 nt 个有效**，后 2·nt 个是未初始化内存（历史 bug） |

文件长度恒等于 `99 + 24·nv + 12·nt`（8 个文件全部实测通过）。

读取建议：只取前 nt 个索引；三角形 = `(idx[3i], idx[3i+1], idx[3i+2])`；顶点 ÷ 1000 = 米。

```python
import struct
b = open(p, "rb").read()
assert b[:7] == b"UCFNM3\x00"
nv, nt, ntile = struct.unpack_from("<iii", b, 7)
vert = struct.unpack_from("<%di" % (nv * 3), b, 99)           # 毫米
idx  = struct.unpack_from("<%di" % nt, b, 99 + nv * 24)        # 只要前 nt 个
```

### 3.4 workbench-data/geo/web/<level>.bin（3D 灰模，UCFG v1）

**派生数据，只给显示用，不要进业务逻辑。**

| 偏移 | 类型 | 内容 |
|---|---|---|
| 0 | 4 字节 | `UCFG` |
| 4 | u32 | version = 1 |
| 8 | u32 | jsonLen |
| 12 | utf-8 json | `{level, nverts, ntris, bbox, ambient, chunks[]}` |
| 12 + jsonLen + pad | f32[n*3] | 顶点（米） |
| … | i8[n*3] | 法线 ×127 |
| … | u32[t*3] | 三角形索引（4 字节对齐） |

`chunks[] = {name, start, count, color}`，`start/count` 是**三角形**区间。**没有 UV**，所以现在贴不了图。

### 3.5 geo/<level>.npz（内部缓存，别给下游）

键：`p, n, uv, c, i, g, b, meta`（v7）。`meta` 里有 `chunks`（含 shadow / card / blocker / water 标记、材质号）和 `mats`（贴图名 / 尺寸 / 格式）。**格式会变，只在本仓库内部用。**

---

## 4. 精度与误差

| 数据 | 存储 | 实测 | 依据 |
|---|---|---|---|
| 路点坐标 | Int3 1 mm → JSON 1 cm | 场景 ↔ 运行时，6 张有双方的图逐点 **0.000 m** | 2026-11-23 比对 |
| 边 | 节点 id 引用 | 依赖运行时 `Scan()`（距离 ≤ maxDistance + 射线） | **不可离线复现** |
| 特征点 | 1 cm | 与游戏组件一致 | — |
| 可走面 | Int3 1 mm | 与 `resources.assets` 的 `*_NavMesh` 同源 | nm840… |
| 静态网格 | f32 | 无缩放 / 无拟合，误差 0 | UnityPy 世界矩阵 |
| 贴图 | — | **当前未落盘** | `workbench-data/geo/tex/` 为空 |

---

## 5. 交叉验证 SOP

### 第 1 步：验基线

```text
cd 06-测试/ucf_mod/app/core
python navdata.py verify
```

通过 = 18 个文件 SHA256 全绿。不通过先查谁动了 native，别继续。

### 第 2 步：比指纹

新采集的 `map.fingerprint` 必须等于 `.frozen.json` 里的 `fp`。不同 = 游戏版本、扫描条件或数据来源变了。

### 第 3 步：场景扫描（离线，不碰游戏）

```text
python scan_native_nav.py --json out.json
```

输出每张图的原生 PointGraph（区分 WayPoint 物体总数 / 激活数）、NavMeshGraph 网格名 / 顶点 / 三角。

判据：**激活 WayPoint 数 + 运行时端点 = `.frozen.json` 的 nodes**。
纯点图端点为 0（运输船 786、生化酒店 3063、新寂静村 180、竞技场 17、椰岛之巅 2）；带端点图的差值 = 小型工厂 +12、刀锋寨 +18、沙漠要塞 +4。

### 第 4 步：场景 ↔ 点图 逐点比对

UnityPy 读场景 → 取 `m_Tag == 20022` 的 GameObject → 沿 Transform 父链乘矩阵得世界坐标 → 与 `nodes[].p` 求最近距离。

通过：**每点 < 0.05 m**；数量差 = 场景里 `m_IsActive = false` 的 WayPoint 数（生化酒店正好 7）。

### 第 5 步：网格 ↔ 路点

用 `geo2web.py` 的 `_pass_cover()`（1 m 栅格，统计路点落在几何上的比例）。参考：运输船 ≥ 0.99；低于 0.8 且集中在一小片 → 查分块取舍或导出缺失。

### 第 6 步：争议裁决

AssetRipper 导出同名 mesh / 贴图，比顶点数、三角数、bbox、像素。两套读取器一致 = 数据没问题，差异出在派生环节。

---

## 6. 工具索引

| 工具 | 命令 | 作用 |
|---|---|---|
| `app/core/navdata.py` | `status` / `verify` / `restore` / `diff` / `import` / `freeze` / `pack …` | 一图一夹管理：冻结副本、工作版、成品、收件箱、回收站 |
| `app/tools/data/scan_native_nav.py` | `python scan_native_nav.py --json out.json` | **离线**读场景：原生点图、navmesh 网格统计 |
| `app/tools/geo/geo2web.py` | `python geo2web.py [level] --force` | npz → `workbench-data/geo/web/*.bin`（分块取舍 + 路点当尺子） |
| `app/tools/geo/extract_geo.py` | 库 | 资源包 → npz（UnityPy），带 UV / 材质 / 贴图元信息 |
| `app/workbench/navserver.py` + `app/workbench/web/navview.html` | 控制台「路点工作台（查看）」 | 2D / 3D 浏览、`/api/geo`、`/api/navmesh` |
| `app/tools/data/check_jumps.py` | `python check_jumps.py` | 跳链体检（两端都要是图上的点且连着） |
| `app/tools/data/tidy_vis.py` | `python tidy_vis.py` | 整理 `_inbox/` 收件箱，归到 `<图>/edit/导出/` |
| `app/tests/test_mapfolders.py` | `python test_mapfolders.py` | 目录规范自检 |
| `app/core/map_table.py` | 库 | 读 §2.1 地图总表（序号 / 关卡 / 中文 / 场景），文件夹命名的唯一来源 |
| `app/core/ucf_paths.py` | 库 | 全局路径常量 |
| AssetRipper GUI | `127.0.0.1:60840` | 第三方读取器，导出网格 / 贴图 / 场景 |

---

## 7. 已知陷阱

1. **生化酒店 3070 vs 3063**：少的是 7 个 `m_IsActive = false` 的 WayPoint（父物体 `Pool`），A* `Scan()` 跳过 —— 数据是完整的。
2. **小型工厂 12 / 刀锋寨 18 个点**：场景里 0 个 WayPoint，这些是 `NodeLink` 端点图，不是路网；改了不起作用。
3. **沙漠要塞 12 = 8 + 4**：8 个真路点 + 4 个端点。
4. **胜利广场 / 死亡擂台没有 map.json**：原生纯面图，正常。
5. **飓风危城 0 / 0**：原生没点没面，靠插件铺。
6. **路点比静态地板高约 1.14 m**（运输船 99% 吻合）：这是游戏 A* 节点的真实高度，**显示时别减**；只有做「落地」功能才用中位数。
7. **运输船船头（x 51…70）没有点**：原生如此，不是错位。
8. **3D 灰模只含场景静态网格**：运行时道具 / 可破坏物不在，点看起来悬空 ≠ 坐标错。
9. **navmesh.bin 索引段写了 3 倍长**：只有前 `nt` 个有效，后 2/3 是未初始化内存，读取必须截断。
10. **`<图>/edit/` 里的 map.json 可能被编辑过**：要原版去 `native/`；edit 那份只给控制台和工作台用。

---

## 8. 附录：表格证据

> 正文 §2.1 和 §2.3 就是靠下面三段原始记录对出来的，留着以便将来复核（换游戏版本先对这三段，再看正文）。

**证据 A · 游戏自己的选图表**（`UnityCrossFire_Data\sharedassets0.assets` 里一段连续的字符串表，每条是「模式名 / 场景名 / 中文名」）：

```text
TeamDeath            TransportShip        运输船
Factory              Factory              小型工厂
Cebu_City            Cebu_City            椰岛之巅
DeathMatch           NY_TM                胜利广场
Special              Arena                竞技场
GrimReaperKM         GrimReaperKM         刀锋寨
Nano6/…              DesertFort           沙漠要塞
Nano4                NanoResort           生化酒店
Nano4_Terminator     Nano_DawnVillage     新寂静村
DeathRing            DeathRing            死亡擂台
```

**证据 B · 每个场景文件里写着哪个场景名**（直接在 `UnityCrossFire_Data\levelN` 里搜到）：

```text
level1  -> TransportShip      level7  -> DesertFort
level2  -> Factory            level8  -> NanoResort
level3  -> Cebu_City          level9  -> Nano4 / Nano30_Storm（隐藏图）
level4  -> NY_TM              level10 -> Nano_DawnVillage
level5  -> Arena              level11 -> DeathRing
level6  -> GrimReaperKM
```

两边一对就是 §2.1 的表。`level9` 的官方名在选图表里没有单独一项（它是插件注进列表的隐藏图，游戏里显示为 `隐藏地图 飓风危城`，配置在 `ucf_mod\ucf_mod.json` 的 `label`），这里写 **飓风危城**。

**证据 C · GameMode 字符串字面量**（jump table 按枚举返回字符串字面量；IDA 的 `StringLiteral_N` = `stringliteral.json` 第 N-1 条）：

| GameMode | 字面量 |
| --- | --- |
| 0 | `StringLiteral_3220` |
| 1 | `StringLiteral_3154` |
| 2 | `StringLiteral_3445` |
| 3 | `StringLiteral_3340` |
| 4 | `StringLiteral_3493` |
| 5 | `StringLiteral_3451` |
| 6 | `StringLiteral_3244` |

## 9. 变更记录

```text
2026-12-02  合并《地图对照表》：序号 / 关卡 / 中文名 / 场景名 / 备注、模式与地图归属、
            选图表与场景名证据并入本文（§2.1、§2.3、§8）；对照表.md 删除；
            map_table.py / navdata.py / navserver.py 改为读本文的 §2.1 地图总表。

2026-11-23  建立：数据分级、每图清单、map.json / UCFNM3 / UCFG 格式、精度表、
            6 步交叉验证 SOP、工具索引、10 条已知陷阱。
            依据：11 张图逐一核对；6 张有场景路点的图逐点 0.000 m（其余差异 = inactive）、
            8 个 navmesh.bin 长度公式实测、AssetRipper 独立复读。

2026-11-29  「三档各一个子目录」：编辑中数据从图文件夹根下收进 <图>/edit/，
            根下只剩 native/（备份）、edit/（编辑中）、final/（成品）三个文件夹；
            插件编辑中档改用 UCF_PACK=<图>\edit 读写草稿和 markers；
            地图总览「备份」列改为读 native/（此前误读编辑中那份底图）。

2026-11-29  同步「一图一夹」结构：data/navdata/native|dev 已并进 data/maps/<图>/，
            冻结副本在 native/、工作版在根下、成品在 final/、导出收件箱 _inbox/、
            回收站 _archive/；凭据、分级表、目录树、陷阱 10 一并更新；
            目录自检脚本改到 app/tests/test_mapfolders.py。

2026-11-29  第 1 节补写三小节：1.1 这是什么分析（数据对账）、1.2 为什么要做
            （改坏了能重来 / 数字对不上有裁判）、1.3 这批数据干什么用（四类数据
            用途表 + 原版底账到部署的链条）；分级表顺延为 1.4，
            同时修复 S1 / S1′ 两行粘连导致的表格渲染错位。

2026-11-30  第 2 节拆成 2.1 点图与可走面（新增「有路点」「有可走面」两列状态，
            附路点 / 端点 / 节点的术语说明）、2.2 出生点与行为点位：按原版场景
            levelN.unity 统计出生点 / 跳跃 / 蹲守 / 守卫点 / 守卫区 / 补给箱 /
            红箱 / 蓝箱 / 标签区 / 入口 / 逃跑共 11 类数量；标注旧
            Bot_GuardPos/Area（停用）与
            Bot_NanoGuardPos/Area（在用）两套守卫；记录 map.json features 漏采
            nano 守卫点/区和生化图跳跃链接的问题。
```
