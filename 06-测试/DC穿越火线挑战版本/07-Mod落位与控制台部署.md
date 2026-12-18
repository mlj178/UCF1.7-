# DC Mod 落位与控制台部署

> **用途：** 明确 DC 内容作为一个 UCF mod 放在哪里、怎么通过控制台管理、哪些文件必须进 UCF 1.7 目录、怎么部署和还原。
> **核心要求：** DC 相关内容全部放在 `06-测试\ucf_mod` 工程端，作为一个 mod 管理；UCF 1.7 原版尽量不碰，最好全部留在 mod 中；确实必须放进 UCF 1.7 目录的文件，只能通过控制台的部署功能部署到指定位置。控制台要能看清启用了什么、装了什么、怎么还原，避免在文件管理器里手工加文件后不知道增加了什么。

---

## 0. 需求理解

1. **工程端统一归集**：DC 的源码、插件功能、原始素材、反编译资料、坐标/数值表、Unity 工程、构建脚本、文档、补丁包全部放在 `06-测试\ucf_mod`，不散落在工作区别处，也不手工拷进游戏目录。
2. **原版尽量不碰**：`UCF1.7` 原版目录作为只读基线，不手工覆盖、不直接改文件、不往里面丢散文件。未启用 mod 或卸载后，原版文件保持原样（哈希可校验）。
3. **必须进游戏目录的走控制台部署**：如果 UCF 引擎要求某些文件必须在 `UnityCrossFire_Data` 里才能加载（例如新地图的 `levelN`、`sharedassetsN`，或者必须修改的 `globalgamemanagers`、角色/武器共享资源），就把它们打成 mod 的 `gamepatch` 补丁包，由控制台「部署」页部署到指定的 UCF 1.7 路径；控制台负责登记、开关、校验、备份和卸载还原。
4. **控制台可管可控**：在控制台里能看到 DC mod 有哪些功能开关、哪些地图入口、每个补丁包装了哪些文件、部署到哪、当前状态和哈希；不需要去文件管理器里猜自己加了什么。

---

## 1. 现有 ucf_mod 工程端和部署机制

这套做法已经存在于 `06-测试\ucf_mod`，DC mod 直接沿用，不另起一套：

| 机制 | 现状 | DC mod 怎么用 |
| --- | --- | --- |
| 工程端 | `06-测试\ucf_mod` 放 `app\`（控制台）、`src\`（原生插件 C 源码）、`data\`、`docs\`、`run\`、`unity-map-project\` 等 | DC 的源码/配置/资源/Unity 工程/文档/补丁源全部放在 ucf_mod 内；建议新增 DC 专属工作区统一归档（见 §2） |
| 部署端 | 游戏目录只放 `winhttp.dll`、`winhttp_orig.dll` 和 `run\gamepatch` 里登记的本体补丁；不建 `ucf_mod\` 目录，不往游戏目录写配置/日志/清单 | DC mod 的运行时文件也遵守这条，不把 mod 工作目录搬进游戏目录 |
| 补丁包格式 | `run\gamepatch\<序号>_<场景名><中文名>\`：`patch.json`、`README.md`、按游戏内相对路径摆放的 `UnityCrossFire_Data\...`、可选的 `orig\` 原版副本 | DC 的部署包沿用同样结构，每个包一个目录、一份 `patch.json` |
| `patch.json` | 记录 `schema`、`id`、`no`、`level`、`scene`、`label`、`kind`、`switch`、`default_enabled`、`inject`、`requires`、`files[]`（相对路径、字节数、补丁后 sha256、`orig` 原版哈希、`orig_file`、`role`）、`notes` 等 | DC 包同样写清目标文件、原版哈希、补丁后哈希、是否新增文件、开关名和说明 |
| 部署语义 | 文件不存在且 `orig` 为 null 则新增；当前哈希等于原版哈希则备份→覆盖→校验；已经是补丁版本则跳过；哈希既不是原版也不是补丁版本则拒绝并说明 | DC 补丁部署时同样按原版哈希严格校验，绝不盲打；不匹配就拒绝 |
| 部署备份与清单 | 覆盖前备份在 `run\deploy_backup`，部署清单在 `run\runtime\deploy`；卸载按清单和包内 `orig\` 还原，新增文件直接删除 | DC mod 的部署、还原和状态查看都走这套机制 |
| 卸载/还原 | 只还原有 `orig` 且当前仍是我们那份哈希的文件；新增文件直接删除 | DC mod 关闭或卸载后，UCF 原版文件回到部署前状态 |
| 开关 | `patch.json` 的 `switch` 对应控制台「插件开关」里的功能开关，存在 `run\runtime\ucf_mod.json` 的 `features`；未启用的包默认不铺 | DC mod 每个功能（地图/葵/武器/挑战模式/特效等）注册对应开关，在控制台里可开关、能看清启用了什么 |
| 控制台部署入口 | 控制台「部署」页一键部署；或命令行 `python app\tabs\deploy\deploy_mod.py --game-exe ...`；控制台显示部署状态、校验和卸载 | DC mod 的部署目标由控制台「部署」页选择/指定，不手工复制 |
| 地图运行时入口 | 地图页/插件开关有 `hidden_map` 类注入先例（运行时向选图列表注入地图项）；已有 map 补丁包示例 | DC 的「神秘营地」入口由控制台管理：控制台地图页/插件开关选择，由插件注入/启动进入新图 |
| 资产台账 | `run\gamepatch` 与各游戏副本有 `ledger.py` 对账（scan/verify），`_index.json` 是包总表 | DC 包也登记进 `_index.json`/台账，控制台能看到对应关系和文件清单 |

参考现有文件：

- `06-测试\ucf_mod\README.md`（工程端/部署端/构建部署语义）
- `06-测试\ucf_mod\run\gamepatch\README.md`（补丁包目录规则与部署三态）
- `06-测试\ucf_mod\run\gamepatch\10_Nano30_Storm飓风危城\patch.json`（现有游戏本体补丁包示例）
- `06-测试\ucf_mod\run\gamepatch\_archive\12_TestMap12龙城\patch.json`（新地图补丁包示例，含新增文件和 `globalgamemanagers` 场景名册修改）
- `06-测试\ucf_mod\docs\guide\01-流程说明-部署总览.md`（部署总览）

---

## 2. DC Mod 在 ucf_mod 里的落位建议

原则：**所有 DC 源内容都在 `06-测试\ucf_mod` 内，能留在工程端/插件侧的不进游戏目录；只有 UCF 引擎强依赖的文件才打成部署包。** 工程端采用「按迁移对象分模块」的结构：每个模块一个文件夹，模块内部再分 `source`、`data`、`unity`、`patches_src`。第一个模块是葵（`dc\kui\`），已建立目录并完成 C-01。

```text
06-测试\ucf_mod\
├─ dc\                          DC mod 总工作区（全部留在工程端）
│  ├─ README.md                 DC mod 总说明
│  ├─ MANIFEST.md               所有模块的总清单
│  ├─ docs\                     DC 文档入口（链接规划、评估和执行记录）
│  ├─ kui\                      葵模块（已建，C-01 已完成）
│  │  ├─ README.md              葵模块说明（目录、用法、校验命令、状态）
│  │  ├─ source\                从 DC 导出的原始素材副本和导出/校验脚本
│  │  │  ├─ textures\           6 张 PNG（手臂/手部 4 张、头像 2 张）
│  │  │  ├─ sprites\            2 个 Sprite PNG
│  │  │  ├─ audio\              2 个 WAV
│  │  │  └─ scripts\            export_kui.py、verify_kui.py
│  │  ├─ data\                  素材清单和对应表（kui_assets_inventory.json/.md）
│  │  ├─ unity\                 URP 材质或预览用 Unity 中间工程（待用）
│  │  ├─ patches_src\           打包前中间文件和构建脚本（待用）
│  │  └─ docs\                  葵模块补充检查记录（待用）
│  └─ <后续模块>\               武器、地图、挑战模式各建独立模块文件夹，内部同样分 source/data/unity/patches_src
├─ src\                         现有原生插件源码；DC 功能按现有方式增加模块/Hook
├─ app\                         现有控制台；增加 DC 开关、地图入口、部署联动
├─ unity-map-project\           现有地图工程区；新地图模块的中间工程按约定放 dc\<地图模块>\unity 或这里
├─ run\gamepatch\<编号>_ShenMiYingDi神秘营地\
│  ├─ patch.json                唯一权威：目标文件、原版哈希、补丁后哈希、开关
│  ├─ README.md                 人读说明
│  ├─ UnityCrossFire_Data\...   需要部署到游戏目录的文件（levelN、sharedassetsN 等）
│  └─ orig\...                  原版副本（部署覆盖/卸载还原用）
├─ run\gamepatch\11_DC葵角色\  葵的最终补丁包（C-04 生成；控制台部署页只扫描 run\gamepatch）
└─ run\runtime\ / run\deploy_backup\   控制台运行时状态与部署备份（已有机制）
```

说明：

- 模块文件夹里放该迁移对象自己的源素材、数据、中间工程和打包源；`dc\` 根下只保留跨模块的总说明、总清单和文档入口。`dc\` 根下旧的空 `source\`、`data\`、`unity\`、`patches_src\` 占位目录已由模块目录取代，并于 2026-12-16 删除。
- 当前评估文档在 `06-测试\DC穿越火线挑战版本\`，属于规划阶段资料；DC 文档入口已放在 `06-测试\ucf_mod\dc\docs\README.md` 并链接这些评估文档，后续维护说明直接写在 `06-测试\ucf_mod\dc\docs\`。
- 最终补丁包必须留在 `run\gamepatch\`，不能搬进模块目录；`dc\kui\patches_src\` 是打包前的工作区，C-04 时从它生成到 `run\gamepatch\11_DC葵角色\`，最终包不手工修改。

---

## 3. 哪些内容留在 mod，哪些必须通过控制台部署

| 内容 | 放在哪里 | 是否进游戏目录 | 说明 |
| --- | --- | --- | --- |
| DC 原始素材、反编译代码、提取脚本、数值/坐标表 | `ucf_mod\dc\<模块>\source`、`dc\<模块>\data` 等 | 否 | 只在工程端，供构建/配置使用 |
| 神秘营地 Unity 工程、角色/武器本地化工程与中间产物 | `ucf_mod\dc\<模块>\unity` 或 `unity-map-project\...` | 否 | 中间结果留工程端；最终需要的资源打进部署包 |
| 原生插件代码、挑战模式/控制台逻辑、配置 | `ucf_mod\src`、`ucf_mod\app`、`ucf_mod\run\runtime` | 只有加载器 `winhttp*.dll` 和登记补丁进游戏目录 | 插件通过现有代理加载器加载；游戏目录不建 `ucf_mod\` |
| 新地图场景 `levelN`、`sharedassetsN(.resS)` | `run\gamepatch\<DC地图包>\UnityCrossFire_Data\...` | **是**，由控制台部署 | UCF 引擎按文件名从 `UnityCrossFire_Data` 加载；属于新增文件（`orig: null`） |
| 场景名册 `globalgamemanagers` | `run\gamepatch\<DC地图包>\` 内，`patch.json` 写原版哈希与 `orig_file` | **是**，仅当必须追加场景名册时由控制台部署 | UCF 引擎只允许加载名册内的场景；这是对现有文件的补丁，部署器会先备份、替换、校验、可还原 |
| 控制台地图入口/开关配置 | `ucf_mod` 控制台开关页面 + 插件注入逻辑；`run\runtime\ucf_mod.json` 的 `features` | 否 | 由控制台启动时注入/选择地图，不手工改原版下拉注册表 |
| 武器、女性角色（葵）等需要挂到 UCF 现有共享资产的数据/资源 | 源材料/Unity 工程在 `ucf_mod\dc`；最终 UCF 兼容资源与现有共享资产补丁打进 `run\gamepatch\<对应包>\` | **仅必需的最终文件**由控制台部署 | 需要改 `sharedassets1.assets` / `resources.assets` / `sharedassets0.assets` 等 UCF 原版文件时，必须作为带 `orig` 哈希的补丁包部署并支持还原 |
| 挑战模式怪物/图标/音频等资源 | 源资源/规则在 `ucf_mod\dc` 与插件代码；若 UCF 必须从 `UnityCrossFire_Data` 读取，则打进补丁包 | 视加载方式定 | 优先由插件/工程端外部加载，减少对游戏目录的改动；必须进游戏目录的走部署包 |

---

## 4. 控制台里的 DC Mod 管理设计

| 控制台位置 | 要看到/控制什么 | 对应实现 |
| --- | --- | --- |
| 插件开关（地图/功能） | DC mod 的开关，例如「神秘营地地图」「DC 武器」「葵角色」「挑战模式」「英雄级特效」等；开关状态持久化，能一键启用/关闭 | 复用现有 `features` 开关机制，`patch.json` 的 `switch` 与功能开关对应 |
| 地图页/启动条 | 「神秘营地（DC Mod）」地图入口；点击/启动时由插件注入选图或携带启动参数进入新地图 | 复用现有地图注入（如 `hidden_map` 运行时机注入）和控制台「开始游戏」流程；插件新增逻辑已获准 |
| 部署页 | DC 补丁包列表、每个包包含哪些文件、原版/补丁哈希、当前是否已部署、校验结果、部署目标 UCF 1.7 位置、一键部署/校验/卸载 | 沿用现有 `run\gamepatch` + `patch.json` + `deploy_mod.py` 机制，DC 包按同一规范登记 |
| 数据/台账 | 工程端源文件、构建产物、gamepatch 包与游戏副本对账 | 沿用 `ledger.py` / `_index.json` / 部署备份清单 |

说明：控制台是查看和管理 DC mod 的唯一入口。所有对游戏目录的改动都必须能在控制台部署页对应到一个 `patch.json` 包或加载器文件；不在控制台清单里的东西不放进游戏目录。

---

## 5. 部署目标与安全边界

1. 部署目标由控制台指定（`%LOCALAPPDATA%\UCFMod\deploy.json` 或开发机 `app\tools\deploy.json`，控制台「部署」页选择），不使用手工复制的固定路径。
2. 原版 UCF1.7 目录作为基线只读；测试/部署时按现有控制台流程选择副本或指定目标；部署前核对 `requires`（游戏版本 1.7.1、`GameAssembly` md5）和每个文件的原版哈希。
3. 任何已有 UCF 文件的修改必须在 `patch.json` 的 `files[]` 里带 `orig` 哈希和 `orig_file`；新增文件写 `orig: null`；哈希不匹配就拒绝部署并提示。
4. 部署后控制台校验补丁后哈希；卸载时只还原属于本 mod 且当前哈希仍匹配的文件，新增文件直接删除；原版文件恢复基线。
5. 插件/控制台新增功能不写游戏目录内清单/配置/日志；运行状态继续放在工程端 `run\runtime`。

---

## 6. 与现有决策的关系

- 地图路线 A：新场景内容完全重做，不复制原版地图几何和渲染位；UCF 运行时管理器组件复用；最终需要进游戏目录的新地图文件和场景名册补丁都按本文件走 `run\gamepatch` + 控制台部署。
- 地图启动入口从控制台进入：控制台地图页/插件开关负责选图/启动，不手工改原版下拉注册表。
- 女性角色葵、枪械与挑战模式：源文件/工程/配置全在 `ucf_mod`；需要改 UCF 现有共享资产或加游戏目录文件时，逐项打进 `run\gamepatch` 包并按原版哈希校验；新增 UCF 字段/方法仍按 [06-新增字段与改动清单.md](06-新增字段与改动清单.md) 登记。
