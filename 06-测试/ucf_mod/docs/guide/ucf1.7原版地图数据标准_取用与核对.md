# UCF 1.7 原版地图数据标准 · 取用与核对

> **类型**：写（规范）+ 查（数据）——以后任何程序要「地图点位 / 坐标 / 可走面」，一律从这里取数、按这里核对。
> **给谁看**：写工具的、做对接的、要拿点位做二次开发的，也包括以后忘了细节的自己。
> **怎么来的**：2026-11-23 把现有几路数据源做了一次全量交叉验证（原版场景 ↔ 运行时点图 ↔ 可走面 ↔ 离线网格 ↔ 第三方 AssetRipper），把结论固化成标准。
> **一句话**：**点位/坐标以 `data/maps/<图>/native/`（备份）为准；坐标的终极裁判是原版场景文件；`data/maps/<图>/edit/` 和 `geo/` 都是可改或派生的，不是标准。**
> **不回答什么**：每张图的点/边明细（[07-地图对照表.md](07-地图对照表.md)）、点与面为什么混用（[04-点图与可走面_为什么每张图不一样.md](04-点图与可走面_为什么每张图不一样.md)）、游戏里怎么改点（[09-人机与路线设计.md](09-人机与路线设计.md)）。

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
| 特征点 | 出生点、入口、跳点、蹲守点、守卫区 | 游戏内 F2 菜单、人机行为分配 |
| 3D 灰模 | 静态网格（无 UV） | 工作台 3D 预览，纯展示用 |

实际目标是这条链：**原版底账 → 编辑中改点 → 发布成品 → 部署进游戏 → 人机按新路线跑**。分级保证这条链每一步读的都是该读的那份，出问题能退到上一步。

### 1.4 分级表

| 级别 | 位置 | 状态 | 能核什么 |
|---|---|---|---|
| **S0 唯一真源** | 游戏 1.7.1 原版 `UnityCrossFire_Data\`（level0–11、`resources.assets`、`sharedassets*`） | 出厂字节，永不改 | 场景物体、网格、贴图、烘焙 navmesh 网格 |
| **S1 冻结快照** | `data/maps/<图>/native/` | 2026-11-17 冻结、只读、带 SHA256 | **点图（节点/边/特征点）+ 可走面** 的核对基准 |
| **S1′ 场景副本** | `docs/guide/原始地图标准数据/maps/levelN-*/levelN` | 原文件拷贝、MD5 已核 | 路点物体坐标、区域、NodeLink |
| **S2 派生文档** | `点位与区域标准.md` + 每图 md | 由 S0 解析 | 人读、查表；**不当裁判** |
| **S3 运行时采集** | `data/maps/_inbox/`（`rec/*.jsonl`、`navmesh_*.bin`） | 可增 | 新采集，用来和 S1 比指纹 / diff |
| **S4 第三方** | AssetRipper（本机 60840，已加载全量） | 独立读取器 | 网格 / 贴图争议裁决 |
| **非标准** | `data/maps/<图>/edit/`、`data/maps/<图>/final/`、`data/maps/_archive/`、`data/geo/*.npz`、`data/geo/web/*.bin` | 可编辑 / 派生 | 只能由 S0/S1 重算，不给下游当输入 |

凭据位置：

- 冻结清单：`data/maps/00_公共/.frozen.json`（每图 nodes / edges / fp）
- 校验和：`data/maps/00_公共/SHA256SUMS.txt`（18 个文件）
- 场景 MD5：`docs/guide/原始地图标准数据/点位与区域标准.md` §1

---

## 2. 每张图有什么（快查）

| level | 场景 | 中文 | 节点 | 边 | 特征点 | 指纹 | 可走面（顶点/三角） |
|---|---|---|---|---|---|---|---|
| level0 | GameStart | 大厅 | — | — | — | — | — |
| level1 | TransportShip | 运输船 | 786 | 1391 | 16 | n786-57a46e3465c847cb | — |
| level2 | Factory | 小型工厂 | 12 | 6 | 35 | n12-0e2829fa03c469e3 | nm840（840 / 1139） |
| level3 | Cebu_City | 椰岛之巅 | 2 | 0 | 43 | n2-24a647eff15d6ca4 | nm532（532 / 725） |
| level4 | NY_TM | 胜利广场 | — | — | — | — | nm716（716 / 976） |
| level5 | Arena | 竞技场 | 17 | 24 | 48 | n17-f352f68820fae99c | nm683（683 / 1221） |
| level6 | GrimReaperKM | 刀锋寨 | 18 | 9 | 34 | n18-1976c65d7f7ef2db | nm559（559 / 846） |
| level7 | DesertFort | 沙漠要塞 | 12 | 7 | 46 | n12-17a93cfb246913e1 | nm919（919 / 1259） |
| level8 | NanoResort | 生化酒店 | 3063 | 5584 | 118 | n3063-b04b59b2593bfae4 | — |
| level9 | Nano30_Storm | 飓风危城 | 0 | 0 | 0 | 空档（原生为空） | — |
| level10 | Nano_DawnVillage | 新寂静村 | 180 | 98 | 105 | n180-03b43b7ee737fcdc | nm944（944 / 1236） |
| level11 | DeathRing | 死亡擂台 | — | — | — | — | nm60（60 / 94） |

- level4 / level11：原生**只有面没有点**，没有 map.json 是正常的。
- level9：原生 0 点 0 面，人机靠插件铺点。
- level0：没有导航数据。
- 「—」= 这张图原本就没有这类数据，不是缺失。

---

## 3. 取数接口

### 3.1 目录

```text
06-测试/ucf_mod/
├─ data/maps/<序号_场景中文>/
│  ├─ native/map.json           ① 备份（只读，核对基准）
│  ├─ native/navmesh.bin        备份可走面（只读）
│  ├─ edit/map.json             ② 编辑中：底图（可编辑）
│  ├─ edit/navmesh.bin          编辑中：可走面
│  ├─ edit/markers.txt          编辑中：蹲守点 / 守卫区 / 标签 / 出生点
│  ├─ edit/manifest.json        编辑中：草稿元信息（名称/关卡/指纹/来源/备注）
│  ├─ edit/nogen.txt            编辑中：空图标记
│  ├─ edit/<指纹>.txt           编辑中：路线草稿
│  ├─ edit/导出/                编辑中：导出证据（tidy_vis 归位）
│  └─ final/<指纹>.txt          ③ 成品（只读，游戏读这份）
├─ data/maps/00_公共/           冻结清单 .frozen.json、SHA256SUMS、names、索引
├─ data/maps/_inbox/            插件导出收件箱（rec/*.jsonl、navmesh_*.bin）
├─ data/maps/_archive/          回收站（删草稿、清标记、发布前快照）
├─ data/geo/<level>.npz         离线几何缓存（内部，v7）
├─ data/geo/web/<level>.bin     3D 显示用（派生）
└─ docs/guide/原始地图标准数据/maps/  场景标准副本
```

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

### 3.4 data/geo/web/<level>.bin（3D 灰模，UCFG v1）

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
| 贴图 | — | **当前未落盘** | `data/geo/tex/` 为空 |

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
| `app/tools/geo/geo2web.py` | `python geo2web.py [level] --force` | npz → `data/geo/web/*.bin`（分块取舍 + 路点当尺子） |
| `app/tools/geo/extract_geo.py` | 库 | 资源包 → npz（UnityPy），带 UV / 材质 / 贴图元信息 |
| `app/workbench/navserver.py` + `app/workbench/web/navview.html` | 控制台「路点工作台（查看）」 | 2D / 3D 浏览、`/api/geo`、`/api/navmesh` |
| `app/tools/data/check_jumps.py` | `python check_jumps.py` | 跳链体检（两端都要是图上的点且连着） |
| `app/tools/data/tidy_vis.py` | `python tidy_vis.py` | 整理 `_inbox/` 收件箱，归到 `<图>/edit/导出/` |
| `app/tests/test_mapfolders.py` | `python test_mapfolders.py` | 目录规范自检 |
| `app/core/map_table.py` | 库 | 地图对照表（序号 / 关卡 / 中文 / 场景）唯一来源 |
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

## 8. 变更记录

```text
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
```
