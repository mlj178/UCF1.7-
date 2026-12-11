# Storm（飓风危城）原生与补充对比

> 对象：UnityCrossFire 1.7.1 隐藏图 `level9`，场景 `Nano30_Storm`，游戏里叫「飓风危城」，旧文档和旧文件名还留着「暴风」。
> 对比基准：原版游戏文件，不装加载器，也不装插件和修改器。
> 路点和可走面、守卫区这些数字跟着编辑变，文中标了日期的按当天文件算。

## 1. 四个问题的答案

| 问题 | 起作用的位置 | 形态 |
| --- | --- | --- |
| 暴风怎么进了房间下拉 | `06-测试/ucf_mod/src/plugin.c` 的 `plugin_tick()` → `inject_one()` | 运行期改内存，往 `UI_GameRoom.mapDatas` 追加一条 |
| 人机哪来的 | `06-测试/ucf_mod/run/gamepatch/10_Nano30_Storm飓风危城/UnityCrossFire_Data/level9` | 部署时替换场景文件，改 6 个字节 |
| 背包怎么打开的 | `06-测试/ucf_mod/run/gamepatch/10_Nano30_Storm飓风危城/UnityCrossFire_Data/level9` | 部署期替换场景文件，关掉场景自带的 `Canvas1` |
| 多人生化怎么套上的 | `06-测试/ucf_mod/src/navfix.c` 的 `nano4t_patch()` | 运行期补挂控制器 |

第 3 节按这四条展开，每条都写清楚原版是什么样、现在靠哪个文件、副作用和边界在哪。路和面单独写在 3.3。

## 2. 原生 storm 的事实

| 项 | 原生值 | 出处 |
| --- | --- | --- |
| 关卡 / 场景 | `level9` / `Nano30_Storm` | 选图表 |
| 选图入口 | 无，注册表未登记 | [原版地图数据标准](../00-游戏事实与标准-ucf1.7原版地图数据标准.md) §2.3 |
| 场景文件 | 192,140 B，sha256 `7d6785dc…` | `run/gamepatch/10_Nano30_Storm飓风危城/patch.json` |
| GameObject | 383 个 | [部署总览](../01-流程说明-部署总览.md) |
| 出生点 | 60 个（BL/GR），中立 0 | 原版地图数据标准 表 1 |
| 补给箱 | 25 个 | 原版地图数据标准 表 1 |
| 红箱 / 蓝箱 | 0 / 0 | 原版地图数据标准 表 1 |
| 路点 / 连线 | 0 / 0 | 原版地图数据标准 表 1 |
| 蹲点 / 守卫区 / 守卫点 / 入口 / 逃跑 | 全 0 | 原版地图数据标准 表 2 |
| 攀爬区 / 跳跃 / 标签区 | 全 0 | 原版地图数据标准 表 3 |
| 点图对象 | `PointGraph` 在，节点 0 | [纯面图可选](../../record/纯面图可选_2026-11-27.md) |
| 可走面 | 无 `NavMeshGraph` | `data/maps/10_Nano30_Storm飓风危城/edit/map.json` |
| 模式控制器 | 场景里只有 `Mode_Nano4` | level9 字符串 |
| 背包界面 | `HUD_Bag`、`BagID`、`BTN1`～`BTN7`、`VVIPBG_*` 全在；`HUD_Bag` 挂在 `Canvas1` 下 | level9 场景层级 |
| 属性 / 决斗 / 红蓝箱逻辑 | 在子类 `Mode_Nano4_Terminator`，场景里没有这个串 | level9 字符串 + `nano4t_patch` 注释 |

原生 storm 有地形，有 60 个出生点，有 25 个补给箱，还有整套 HUD（含背包）。这张图没有路，没有面，也没有红蓝箱。控制器是终结者的基类。

## 3. 补了什么

### 3.1 选图入口：plugin.c 把场景名塞进下拉

原版选图表里没有 `Nano30_Storm`，正常玩选不到这张图。插件不做文件改动，只在进程里往 `UI_GameRoom` 的 `mapDatas` 数组追加一条。

注入分四步。

1. `DllMain` 先看环境变量 `UCF_MOD=1`。直接双击游戏 exe 时这里就返回，插件不动作。
2. `worker` 等 `Assembly-CSharp.dll` 和 `UI_GameRoom` 类，再取单例字段。字段名按 `<instance>k__BackingField`、`instance`、`_instance`、`m_Instance` 顺序找。
3. 主线程每秒调一次 `plugin_tick()`。它从单例 `+0x2C` 取 `mapDatas`，遍历每个 `MapAsset`，只处理 `gameMode == gGameMode` 的那个，默认 6（多人终结者）。
4. `inject_one()` 先按场景名查重，再新建 `n+1` 长度的数组，复制原来的 `n` 条（每条 `0x1C` 字节），最后一条写 `Nano30_Storm` 和显示名，用写屏障换掉原数组。

配置在 `run/runtime/ucf_mod.json`，用到四个键。

| 键 | 当前值 | 作用 |
| --- | --- | --- |
| `scene` | `Nano30_Storm` | 追加的场景名 |
| `label` | `隐藏地图 飓风危城` | 下拉里显示的文字 |
| `game_mode` | `6` | 只追加到多人终结者那一组 |
| `features.hidden_map` | `true` | 总开关，关掉后连注入都不做 |

开关链从控制台的 `app/ui/consts.py` 开始，其中的 `("hidden_map", "加载暴风地图", ...)` 写进 `ucf_mod.json`，插件启动时读 `cfg_bool("hidden_map", 1)`。部署包 `patch.json` 的 `switch` 也是 `hidden_map`，同一个开关顺带决定 `level9` 补丁铺不铺。

日志里能对上这一行。

```text
[nav] injected into MapAsset 23c6b940 (mode=6) -> 2 entries
```

`-> 2 entries` 是原来 1 条加新 1 条。重复进大厅不会重复追加，`inject_one` 按场景名挡了。

它只进「多人终结者（6）」的下拉。把 `game_mode` 改成别的值，它会出现在那一组；改成 `-1` 才会扫所有组。

### 3.2 人机：level9 的 6 个字节

原版进这张图，`probe: bots=0`，房间里只有玩家。补丁后的文件进图 `bots=8`。

补丁在部署期替换整份场景文件，运行期不改。

| 偏移 | 原 → 新 | 对象 | 字段 |
| --- | --- | --- | --- |
| `0x1F` | `8C` → `90` | 文件头 | size `0x2EE8C` → `0x2EE90`（文件 +4 字节） |
| `0xB1DE` | `01` → `00` | `Canvas2` | `m_IsActive` |
| `0xB40A` | `01` → `00` | `Canvas1` | `m_IsActive` |
| `0xB5FE` | `01` → `00` | `EventSystem` | `m_IsActive` |
| `0xB77E` | `01` → `00` | `Canvas3` | `m_IsActive` |
| `0xE56A` | `01` → `00` | `SniperCrosshariBG` | `m_IsActive` |

按 UnityPy 读出的对象字节边界核对：`0xB1DE` 落在 `Canvas2` 的数据段，`0xB40A` 落在 `Canvas1`，`0xB5FE` 落在 `EventSystem`，`0xB77E` 落在 `Canvas3`。此前的 README 和部署总览把前四行顺序写错了，两份文档已经按这张表改正，五个对象的集合没变。

补丁后 192,144 B，sha256 `a0eeebc7…`；原版 192,140 B，sha256 `7d6785dc…`。5 个对象全是 UI，没有一个跟 AI 有关。机制目前还是黑箱，只验证了结果。不改 `bots=0`，改了 `bots=8`。

整份文件替换是因为补丁后多 4 个字节，没法等长原地改。部署器 `app/tabs/deploy/deploy_mod.py` 先校验原版哈希，备份，覆盖，再校验新哈希；卸载按包内 `orig/` 还原。遇到第三方 storm 补丁导致哈希对不上时，部署器拒绝写入，不盲打。

补丁只管「生得出」。人机能不能走是另一件事，见 3.3。

### 3.3 路：原生 0 点 0 面，插件铺

原生点图对象在，节点是 0；没有 `NavMeshGraph`。人机生出来后没有目的地，表现是站着不动。

现在这张图的数据在 `data/maps/10_Nano30_Storm飓风危城/edit/`。2026-12-08 的文件状态如下。

| 文件 | 内容 | 数量 |
| --- | --- | --- |
| `n0-0000000000000000.txt` | `node add` / `edge add` / `jump` / `nodelink` | 14 点、18 边、5 跳、3 条面连接 |
| `markers.txt` | `area` / `nanopos` / `entrance` / `escape` | 4 个守卫区、16 个守卫点、8 个入口、0 个逃跑点 |
| `navmesh.bin` | `grid-strict`，格 2.5 m | 887 顶点、1292 三角 |
| `map.json` | `origin: native-empty` | 标注「原生没有导航数据」 |

运行期由 `src/navfix.c` 接进去。场景切换时找 `AstarData`，把 `navmesh.bin` 造成 `NavMeshGraph` 挂上并 `Scan`；点图走游戏自己的 `PointGraph`。开关 `nm_path` 控制离线面是否真参与寻路（关掉只显示），`wp_menu` 控制游戏内 F2 路点菜单。

原版这张图就是空档，0 点属于原生状态。编辑数据是后来铺的，所以「原生与现在」在这一项上差距最大。

### 3.4 背包：场景自带 HUD 关掉，B 键才通

原生 storm 的背包界面对象在 `level9` 里，位置在 `Canvas1` 下面：`Canvas1/HUD_Bag`，`BagID` 在 `Canvas1/HUD_Bag/Icon/BagID`。普通地图的场景没有这套东西：`level1` / `level4` / `level8` / `level10` 的 `HUD_Bag` 和 `Canvas1/2/3`、`EventSystem` 数量都是 0。正常对局的 HUD 在游戏目录的 `UnityCrossFire_Data\sharedassets0.assets` 里按模式做成预制体，`HUD_Bag` 在 `<模式>/Canvas/HUD_Bag`，例如 `Nano4_Terminator/Canvas/HUD_Bag`、`Nano4T/Canvas/HUD_Bag`。storm 这套是战役场景自己烘进去的。

B 键的处理在游戏自己的 `HUD_Bag.Update`（RVA `0xB00360`）。B 是 `KeyCode 0x62`（98），要同时满足两条才动作：

| 条件 | 读哪里 | 不满足时 |
| --- | --- | --- |
| 背包指针非空 | `HUD_Bag.bag`（+0x2C），`MyPlayerJoin` 里从 `player.weaponBag` 赋值 | 走 `bag == null` 分支，B 不响应 |
| 没有别的 HUD 占焦点 | `PlayerController.FocusHUD == String.Empty` | B 不响应 |

`FocusHUD` 由各 HUD 每帧协商：可见的那个会把自己的 GameObject 名写进去。场景自带的背包 HUD 只要显示着，焦点就落在它身上，B 分支进不去。

原生 storm 挡在前面的就是这套场景 HUD。`level9` 的 6 字节补丁把 `Canvas1`/`Canvas2`/`Canvas3`、`EventSystem`、`SniperCrosshariBG` 的 `m_IsActive` 改成 0，`HUD_Bag` 随 `Canvas1` 一起停掉。游戏预制体那套 HUD 顶上（普通图场景里没有 HUD，说明对局 HUD 本来就来自预制体），`bag` 接的是对局玩家，焦点也空出来，B 才能打开。

所以打开背包的是 `level9` 补丁，不在修改器里。修改器的 `22_unlimited_bag` 不负责打开：它 Hook `Player.SelectWeaponBag`（`0xB52830`）和 `HUD_Bag.Update`（`0xB00360`），清的是 `WeaponBag.disabled`（+0x8）和 `tooFarFromSpawnPos`（+0x14）两个 `ObscuredBool`。这两个是背包已经能开之后拦换包的距离限制。`bag` 和 `FocusHUD` 它都没碰，B 打不开时它救不了。

补丁前后：

| 状态 | 场景 HUD（Canvas1） | 预制体 HUD | B 键 |
| --- | --- | --- | --- |
| 原生 | 激活，`HUD_Bag` 在它下面 | 跟场景 HUD 重复 | 打不开 |
| 打过 6 字节补丁 | 关闭 | 接管 | 能打开 |

具体卡在 `bag` 为空还是 `FocusHUD` 被占，没有单独抓日志；两条都在场景 HUD 上，补丁把整个 HUD 停掉，两条一起消失。

核对办法：用 UnityPy 读 `level9`，`HUD_Bag` 的父链是 `Canvas1/HUD_Bag`；打过补丁的文件里 `Canvas1.m_IsActive` 是 `False`，原版是 `True`。普通图 `level10` 场景里 `HUD_Bag` 数量是 0。

### 3.5 多人生化：navfix.c 补挂 Terminator 控制器

原生 storm 场景里挂的控制器是 `Mode_Nano4`，终结者的基类。属性抽取、每 5 回合的决斗，还有红蓝箱，这些逻辑写在子类 `Mode_Nano4_Terminator` 里，基类不执行。场景字符串里搜不到 `Mode_Nano4_Terminator` 和 `Nano4_Terminator`，也搜不到 `HUD_Nano4T_Attribute` 与 `RedBox` / `BlueBox`。

`src/navfix.c` 的 `nano4t_patch()`（2026-12-01）在进图后补一个子类组件，分六步。

1. 取 `Mode_Nano4_TypeInfo`（`0xE2CC94`）和 `Mode_Nano4_Terminator_TypeInfo`（`0xE2CCB4`）。
2. 从 `static_fields`（`+0x5C`）读 `Mode_Nano4.instance3`。空就退出；已经是 Terminator 就跳过；不是 `Mode_Nano4` 也跳过。
3. 先加载三个资源：`Data/ModeAsset/Nano`、`Data/ModeAsset/Nano4_Terminator`、`Data/ModeAsset/Nano4T_AttributeAsset`。任一失败就退出，不动场景。
4. 关掉控制器所在 GameObject，`AddComponent` 挂 Terminator，再把基类字段从 `+0x0C` 起整段复制 `0xC0` 字节。
5. 写资源指针：`+0x74` 是 `ModeBase_Nano.asset`，`+0xCC` 是 `Terminator.realAsset`，`+0xD8` 是 `Terminator.attributeAsset`。
6. 重新激活 GameObject，让 `Awake` 覆盖单例，最后把旧的 `Mode_Nano4` 停 Update。

调用点在 `nav_tick()`，场景切换时跟 `editor_on_scene` 一起跑。它在时序、模式判断和场景资源上各有一处边界。

- `static int tried` 让它在每个进程只跑一次，作用在注入后第一次进到的有 Astar 的场景。同一进程里换图或重进 storm，不会再补。
- 它不判断当前模式。日志里在 `09_NanoResort` 的编辑/车测出现过 `nano4t: asset load failed`，加载失败会安全返回；在别的 Nano4 图上看到补挂，先看这条。
- 属性 HUD `HUD_Nano4T_Attribute` 在 storm 场景里没有，`NewRoundReset` 会抛一次空引用。属性值和决斗标记在那之前已经写入，逻辑仍然生效。

补上之后，幽灵出现倒计时、每回合随机属性、每 5 回合决斗都能跑，终结者 1/2 个和补给箱护盾也在。红蓝箱点位已补 8 红 + 8 蓝（edit/final 的 `markers.txt`），62 秒 / 91 秒是否真出箱还要实测；逃跑点仍缺，升级层数起不起得来取决于红蓝箱实测。

## 4. 原生保留与补充清单

| 内容 | 原生 | 现在 | 谁做的 |
| --- | --- | --- | --- |
| 地形、383 个 GameObject | 有 | 有 | 游戏文件 |
| 60 个出生点 | 有 | 有 | 游戏文件 |
| 25 个补给箱 | 有 | 有 | 游戏文件 |
| 背包 HUD、背包界面对象 | 有（场景自带） | 有（预制体 HUD） | `level9` 补丁关 `Canvas1` |
| 选图下拉 | 无 | 有（多人终结者组） | `plugin.c` 注入 |
| 人机生成 | 0 | 8 | `level9` 6 字节补丁 |
| 路点 / 可走面 | 0 / 0 | 编辑中 | `navfix.c` + `edit/` |
| 守卫区 / 守卫点 | 0 / 0 | 插件补 | `markers.txt` |
| 红箱 / 蓝箱 | 0 / 0 | 8 / 8（点位，掉落待实测） | `markers.txt` + `box_apply` |
| 逃跑点 | 0 | 0 | 仍缺 |
| 模式控制器 | `Mode_Nano4` | `Mode_Nano4_Terminator` | `nano4t_patch()` |
| 背包 B 键打开 | 打不开 | 能打开 | `level9` 6 字节补丁 |
| 背包换包距离限制 | 受距离拦 | 已清 | 修改器 `22_unlimited_bag` |

## 5. 怎么判断当前是原生还是补充

按顺序查，不用进游戏也能查完前三项。

1. 看 `UnityCrossFire_Data/level9` 大小。192,140 B 是原版，192,144 B 是补丁版；哈希对 `patch.json` 里的 `orig` / `sha256`。
2. 看 `run/runtime/ucf_mod.json` 的 `hidden_map` 和 `scene`。关掉 `hidden_map` 后，下拉里不会出现这张图。
3. 看 `log/ucf_mod.log`。有 `injected into MapAsset ... (mode=6)` 说明注入成功；有 `config: scene=Nano30_Storm ... hidden_map=1` 说明配置读到了。
4. 进图看 `probe: bots=0` 还是 `bots=8`，能区分补丁铺没铺。
5. 看 `nano4t:` 那行。`patched` 是补挂成功，`already Terminator` 是原本就是子类，`asset load failed` 是资源没加载到、场景没动。

## 6. 文件索引

| 文件 | 作用 |
| --- | --- |
| `src/plugin.c` | 下拉注入、配置读取、单例定位 |
| `src/navfix.c` | 场景切换、可走面接入、`nano4t_patch()` |
| `run/runtime/ucf_mod.json` | `scene` / `label` / `game_mode` / `hidden_map` |
| `run/gamepatch/10_Nano30_Storm飓风危城/patch.json` | 补丁清单、原版/补丁哈希、开关 |
| `run/gamepatch/10_Nano30_Storm飓风危城/UnityCrossFire_Data/level9` | 补丁后的场景文件 |
| `run/gamepatch/10_Nano30_Storm飓风危城/orig/UnityCrossFire_Data/level9` | 原版副本，卸载还原用 |
| `app/tabs/deploy/deploy_mod.py` | 部署、校验、备份、卸载 |
| `app/ui/consts.py` | 控制台「加载暴风地图」开关 |
| `data/maps/10_Nano30_Storm飓风危城/edit/` | 路点、守卫区、可走面、`navmesh.bin` |
| `04-正式发行版/全功能整合包2.9/game_modifier/features/22_unlimited_bag/script.js` | 背包换包距离限制清理（不负责 B 键打开） |
| `02-开发规范/各个功能/22-无限背包.md` | 背包 Hook 的原理与踩坑 |

## 7. 时间线

| 日期 | 事件 | 记录 |
| --- | --- | --- |
| 2026-11-17 | `edit/map.json` 生成，标 `native-empty` | 文件头 |
| 2026-11-19 | 支持 0 点图，storm 靠插件铺点给人机走 | [grow_2026-11-19](../../record/grow_2026-11-19.md) |
| 2026-11-24 | `level9` 6 字节补丁收进 gamepatch 包 | [地图工程与补丁包_2026-11-24](../../record/地图工程与补丁包_2026-11-24.md) |
| 2026-12-01 | `nano4t_patch()` 补 Terminator 控制器 | `navfix.c` 注释 |
| 2026-12-03 | storm 可走面重烘、守卫平台补面 | [Storm墙面排除_2026-12-03](../../record/Storm墙面排除_2026-12-03.md)、[Storm守卫平台补面_2026-12-03](../../record/Storm守卫平台补面_2026-12-03.md) |
| 2026-12-08 | 当前 edit 数据与运行日志 | `edit/`、`log/ucf_mod.log` |

## 8. 还缺的

| 缺项 | 影响 | 补在哪 |
| --- | --- | --- |
| 红箱 / 蓝箱掉落实测 | 点位已补 8 / 8；62 s / 91 s 是否真出箱、能否捡起待验证 | `markers.txt` 已写，实测后收尾 |
| 逃跑点 | 守卫区被压时人机没有撤退落点 | `markers.txt` 的 `escape` |
| 守卫区 / 守卫点数量 | 少于新寂静村，部分区域没人驻守 | `markers.txt` 的 `area` / `nanopos` |
| 属性 HUD `HUD_Nano4T_Attribute` | `NewRoundReset` 抛一次空引用，功能不中断 | 场景文件，未补 |
| 攀爬区 | storm 没有垂直通路设计，属于地图差异 | 场景文件 |
