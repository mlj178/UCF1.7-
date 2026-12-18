# C-02-葵素材 UCF 本地化准备 执行记录

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-16 |
| 执行人 | lead（DSH 代理） |
| 所属分组 | C组-人物-葵 |
| 任务编号与名称 | C-02 葵素材 UCF 本地化准备 |
| 关联文档 | [10-葵迁移规划.md](../../10-葵迁移规划.md)、[05-女性角色评估.md](../../05-女性角色评估.md)、[08-迁移任务与进度表.md](../../08-迁移任务与进度表.md)、[kui_ucf_mapping.md](../../../ucf_mod/dc/kui/data/kui_ucf_mapping.md) |
| 任务状态 | 已完成 |

## 2. 目标与前置检查

- 本次目标：对照 UCF 1.7 女性手臂网格检查贴图 UV 和尺寸，核对角色 HUD 图、角色列表图标和语音的现有挂载点，准备可直接写入 UCF 的替换文件；同时清理已确认可删的旧根目录空占位。
- 前置任务完成情况：C-01 已完成（10 个 DC 导出文件及清单）；B-02 已验证控制台部署引擎。
- 环境与版本：UCF 原版 `D:\BaiduNetdiskDownload\UCF1.7\00-原始UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1\UnityCrossFire_Data\`；DC 原版 `D:\BaiduNetdiskDownload\DC穿越火线挑战版本1\DC穿越火线挑战版本\`；Python 3.12；UnityPy 1.25.4；etcpak；texture2ddecoder；fmod_toolkit / pyfmodex；Pillow。
- 执行前检查结果：DC 与 UCF 原版目录保持只读；UCF 的 `sharedassets1.assets`、`resources.assets`、`globalgamemanagers` 和两个流资源文件均可读。

## 3. 执行步骤

| 步骤 | 操作 | 命令或工具 | 输入 | 输出 | 结果 |
| ---: | --- | --- | --- | --- | --- |
| 1 | 核对旧根目录占位只含 `.gitkeep` 后删除 | PowerShell `Get-ChildItem` / `Remove-Item` | `06-测试\ucf_mod\dc\source`、`data`、`unity`、`patches_src` | 4 个旧空目录已删除 | 成功（删除前逐项确认只有 `.gitkeep`） |
| 2 | 只读解析 UCF 角色底座、手臂/手部网格、材质、贴图和 CharacterModel 字段 | UnityPy + 原始字节解析 | UCF `sharedassets1.assets`、`resources.assets`、`globalgamemanagers` | 找到 `Woman-BL/GR`、材质与贴图编号、UV 数据、角色 HUD 与角色条目字段 | 成功 |
| 3 | 只读解析 UCF `SO_Item_Character`、CharacterVoice、HUD_RoleAsset、AudioClip 和资源路径表 | UnityPy + 原始字节解析 + `dump.cs` 对照 | UCF 原版资源 | 11 个角色条目、完整语音字段表、HUD 三字段、资源路径 `items/woman` 等 | 成功 |
| 4 | 检查 DC 贴图与 UCF 网格 UV 并做软件渲染对照 | 临时 Python 脚本 + Pillow | UCF 4 个手臂/手部网格与 4 张 UCF/DC 贴图 | 4 张 `compare_*.png` UV 对照图；判断 4 张 DC 贴图可直接套用 | 成功 |
| 5 | 编写并运行 C-02 准备脚本 | `python source\scripts\prepare_c02.py` | C-01 导出文件、DC FSB5 块、UCF `ItemIcon_004` 参照 | `data\to_ucf\` 下 10 个准备文件、8 张预览和 `manifest.json`；`kui_ucf_mapping.md` | 成功 |
| 6 | 编写并运行 C-02 只读校验脚本 | `python source\scripts\verify_c02.py` | `data\to_ucf\manifest.json` 与 10 个准备文件 | 全部通过，`OK: 10 prepared files verified` | 成功 |
| 7 | 同步目录与规划/进度文档 | 文本编辑 | 现有文档 | `dc\README.md`、`dc\MANIFEST.md`、`07`、`10`、`05`、`08`、`09` 组内页更新 | 成功 |

过程中遇到的问题与处理：

- UnityPy 默认 `Texture2D.read()` 对这台 UCF 2020.3 构建报 `Expected to read 176 bytes, but only read 152 bytes`（Typetree 字段比 UnityPy 自带少 24 字节）。改用现有工具同款做法 `read_typetree(check_read=False)` + 直接解码 `.resS` 原始字节（`texture2ddecoder`）成功读取全部贴图。
- UCF 贴图原始字节是上下颠倒存储的：直接解出的 `HP_FLINE_WOMAN`、`ItemIcon_004` 画面倒置，读不出正向文字；发现后统一按「编码前先上下翻转、预览时再翻回来」处理，解出的 `HP_FLINE_KUI` 名字框与 `ItemIcon_KUI` 预览均正向。
- `etcpak` 的 `compress_bc3` / `compress_bc1` 接收 RGBA 原始字节并输出对应压缩块；512×512 BC3 为 262144 字节，128×128 BC1 为 8192 字节，128×128 BC3 为 16384 字节，已用解码器回读校验。
- 旧文档初判「HUD_RoleAsset 是头像」不准确。实测 `HUD_RoleAsset` 是 `background` / `effect` / `line` 三张角色 HUD 剪影图；真正的角色列表图标是 `SO_Item_Character.itemIcon`（113×58 RGBA32），已在 C-02 对应表中改正，并更新了 05、10 文档。
- 原计划预计只改 `sharedassets1.assets` 和 `resources.assets`。C-02 实测确认还需要在 `globalgamemanagers` 增加资源路径 `items/kui`；新贴图/语音可能还要改 `resources.assets.resS`（约 165.2 MB）和 `resources.resource`（约 38.0 MB）。这一点已写入对应表与 10 文档，C-03 会先验证能否避免改大文件。

## 4. 执行结果

- 成功项：
  - 确认 UCF 手臂/手部底座为 `Woman-BL`/`Woman-GR`；4 张 DC 贴图（512×512 DXT1）的 UV 与尺寸和 UCF 4 个网格匹配，软件渲染对照正常，可准备为 512×512 DXT5/BC3 替换文件。
  - 找到角色列表图标挂载点 `SO_Item_Character.itemIcon`、对局 HUD 挂载点 `CharacterModel.roleAsset` → `HUD_RoleAsset`（`background`/`effect`/`line`），并准备对应的 4 张 UI 替换图（3 张 HUD + 1 张角色列表图标候选）。
  - 找到语音挂载点 `CharacterModel.voiceAsset` → `CharacterVoice`；确认 `Woman_BL`/`Woman_GR` 的 23 个语音引用布局，确定新语音只替换 `headShot` 与 `grenade`，其余沿用 UCF 现有女性语音；取出 2 条 DC FSB5 原始块。
  - `data/to_ucf/` 下 10 个文件校验通过；`kui_ucf_mapping.md` 已写出完整对应关系。
- 失败项与处理：见上节，最终无遗留失败。
- 未完成或遗留：C-03、C-04 未开始；实际写入 UCF 共享资产、克隆 prefab、追加资源路径、决定是否改大资源文件都在 C-03/C-04。

## 5. 文件增删改记录

### 5.1 新增文件

| 路径 | 用途 | 大小或哈希 |
| --- | --- | --- |
| `06-测试\ucf_mod\dc\kui\source\scripts\prepare_c02.py` | C-02 准备脚本 | 约 8 KB（见文件） |
| `06-测试\ucf_mod\dc\kui\source\scripts\verify_c02.py` | C-02 只读校验脚本 | 约 4 KB（见文件） |
| `06-测试\ucf_mod\dc\kui\data\kui_ucf_mapping.md` | C-02 对应表与核对结论 | 约 8 KB（见文件） |
| `06-测试\ucf_mod\dc\kui\data\to_ucf\manifest.json` | 10 个准备文件的清单 | 6058 字节 |
| `...\data\to_ucf\textures\FVIEW_ARM_KUI_BL.bc3` / `FVIEW_HAND_KUI_BL.bc3` / `FVIEW_ARM_KUI_GR.bc3` / `FVIEW_HAND_KUI_GR.bc3` | 512×512 DXT5 手臂/手部替换贴图 | 各 262144 字节 |
| `...\data\to_ucf\textures\HP_FLINE_KUI.bc1` | 128×128 DXT1 HUD 线稿图 | 8192 字节 |
| `...\data\to_ucf\textures\HP_FBG_KUI.bc3`、`HP_FBGEFFECT_KUI.bc3` | 128×128 DXT5 HUD 背景/效果图 | 各 16384 字节 |
| `...\data\to_ucf\textures\ItemIcon_KUI.rgba` | 113×58 RGBA32 角色列表图标（候选） | 26216 字节 |
| `...\data\to_ucf\audio\Kui_Head.fsb5`、`Kui_Grenade.fsb5` | DC 原版 FSB5 语音块（UCF 可用的 AudioClip 外部资源块） | 22240 / 16320 字节 |
| `...\data\to_ucf\previews\*.png` | 8 张准备文件正常方向预览图 | 8 个文件 |
| `...\data\c02_probe\` | 37 个分析/对照图文件（UCF 参照图、放大图、UV 渲染对照图等） | 37 个文件 |
| `06-测试\DC穿越火线挑战版本\09-移植执行记录\C组-人物-葵\C-02-葵素材UCF本地化准备.md` | 本执行记录 | — |

### 5.2 修改文件

| 路径 | 修改前 | 修改后 | 备份或还原方式 |
| --- | --- | --- | --- |
| `06-测试\ucf_mod\dc\kui\README.md` | 只有 C-01 状态和两个脚本 | 增加 C-02 状态、目录、脚本、`to_ucf`/`c02_probe` 说明和校验命令 | 文本改动，可参照本记录恢复 |
| `06-测试\ucf_mod\dc\README.md` | 旧根目录行标为保留未删 | 删除旧目录行，增加 C-02 状态 | 同上 |
| `06-测试\ucf_mod\dc\MANIFEST.md` | 葵状态 C-01 已完成 | 葵状态更新为 C-01、C-02 已完成，补 `kui_ucf_mapping.md`/`to_ucf`，删除旧占位保留说明 | 同上 |
| `06-测试\DC穿越火线挑战版本\07-Mod落位与控制台部署.md` | 旧占位保留未删说明 | 改为已于 2026-12-16 删除 | 同上 |
| `06-测试\DC穿越火线挑战版本\10-葵迁移规划.md` | 状态 C-01 完成；§3.2 只写两个文件；C-02 未开始 | 状态 C-02 完成；§3.2 按实测列出 5 个候选目标文件及大小；C-02 行标完成；更新风险项和大文件风险 | 同上 |
| `06-测试\DC穿越火线挑战版本\05-女性角色评估.md` | 无 C-02 实测说明 | 增加 C-02 实测结果段落，指向 `kui_ucf_mapping.md` | 同上 |
| `06-测试\DC穿越火线挑战版本\08-迁移任务与进度表.md` | C-02 未开始，已完成 5、未开始 22 | C-02 已完成，已完成 6、未开始 21；C-03 描述同步实测字段 | 同上 |
| `06-测试\DC穿越火线挑战版本\09-移植执行记录\C组-人物-葵\README.md` | C-02 未开始 | C-02 已完成并增加索引行 | 同上 |
| `06-测试\DC穿越火线挑战版本\09-移植执行记录\C组-人物-葵\执行记录.md` | 只有 C-01 行 | 增加 C-02 行 | 同上 |

### 5.3 删除文件

| 路径 | 删除原因 | 备份或还原方式 |
| --- | --- | --- |
| `06-测试\ucf_mod\dc\source\`（含 `.gitkeep`） | 旧根目录空占位，已被 `dc\kui\source\` 取代；用户确认删除 | 仅空占位，无数据；需要时用 `New-Item` 重建即可 |
| `06-测试\ucf_mod\dc\data\`（含 `.gitkeep`） | 同上 | 同上 |
| `06-测试\ucf_mod\dc\unity\`（含 `.gitkeep`） | 同上 | 同上 |
| `06-测试\ucf_mod\dc\patches_src\`（含 `.gitkeep`） | 同上 | 同上 |

### 5.4 UCF 1.7 原版目录影响

无。C-02 只读取 UCF 原版文件做核对；没有修改任何 UCF 文件，也没有创建 `run\gamepatch\11_DC葵角色`。DC 原版目录保持只读。

## 6. 验证

- 验证项与结果：
  - `python source\scripts\verify_c02.py`：10 个准备文件存在，大小和 SHA-256 与 `manifest.json` 一致；4 个 BC3 512×512 文件各 262144 字节且可解码；BC1/BC3 UI 文件可解码；RGBA32 文件大小正确；2 个 FSB5 文件头正确且可解为预期时长音频。输出 `OK: 10 prepared files verified`。
  - UV 软件渲染：`c02_probe\compare_ARM_WOMAN_BL.png`、`compare_HAND_WOMAN_BL.png`、`compare_ARM_WOMAN_GR.png`、`compare_HAND_WOMAN_GR.png` 左半为 UCF 原贴图、右半为 DC 葵贴图，4 个网格上贴图连贯、无错位。
  - 预览图：`to_ucf\previews\HP_FLINE_KUI.png` 正向显示「葵」线稿；`HP_FBG_KUI.png`/`HP_FBGEFFECT_KUI.png` 为 128×128 透明底角色剪影；`ItemIcon_KUI.png` 为 113×58 透明底角色图标候选；`FVIEW_*_KUI_*.png` 为编码后回读的 512×512 贴图。
- 未覆盖范围或已知风险：C-02 没有在游戏里加载测试；`ItemIcon_KUI` 是用 UCF 徽章 + DC 线稿合成的候选图，C-03 需要在角色选择界面确认视觉效果；UCF 的 `HUD_RoleAsset` 三个槽位语义是按图形和现有字段推断的，C-03 实机若相反只需交换引用；`resources.assets.resS` 与 `resources.resource` 是否必须修改留到 C-03 验证。

## 7. 复刻要点与复盘

- 可复用的命令或脚本：
  - 校验 C-02：在 `06-测试\ucf_mod\dc\kui` 下运行 `python source\scripts\verify_c02.py`。
  - 重新准备：`python source\scripts\prepare_c02.py`（依赖 C-01 导出、DC 原版 FSB5 块、UCF 原版 `ItemIcon_004` 参照）。
- 踩坑与注意：
  - 读 UCF 贴图要用 `read_typetree(check_read=False)` 或业务专用解析，不能直接依赖 UnityPy 新版生成的 Texture2D 结构。
  - UCF 贴图原始字节上下颠倒；写 BC3/BC1/RGBA32 前先翻转，预览时再翻回来。
  - `SO_Item_Character` 是 ScriptableObject，经 `globalgamemanagers` 的 `items/<name>` 资源路径加载；`itemIcon` 才是 113×58 的列表图标，不要把 128×128 的 `HUD_RoleAsset` 当头像。
  - 不覆盖 `Woman`/猎狐者的材质和贴图，C-03 应新增 `Kui` 系列独立对象。
- 下次改进：C-03 先在隔离 UCF 副本验证读取顺序和最小写入，再决定是否避免改 `resources.assets.resS` / `resources.resource` 两个大文件；必要时回来更新 `kui_ucf_mapping.md` 和 `manifest.json`。

## 8. 文档同步

- [x] 08 进度表状态已更新
- [x] 06 新增字段清单已更新（本轮没有新增 UCF 字段/方法）
- [x] 组内 执行记录.md 索引已登记
