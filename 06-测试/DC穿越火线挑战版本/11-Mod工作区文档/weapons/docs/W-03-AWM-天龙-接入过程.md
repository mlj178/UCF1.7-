# W-03 · AWM-天龙（DC → UCF 1.7.1）接入过程记录

> 执行：2026-12-16，执行代理 lead。范围：用户指定先在 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1` 实际安装目录跑通单把 UCF 缺失的 DC 武器，再评估批量。本文记录实际命令、成功和失败，不把“仓库可见”写成“战斗已可用”。

## 1. 选择依据与当前结论

- 目标 UCF 原版 `sharedassets0.assets` 实测 57 把 `WeaponData_Gun`：有 AK47/火麒麟、M4A1-Pink、雷神、黑龙、死神等，没有 AWM 系列；用户从候选中确定 **AWM-天龙**。
- DC `AWM-天龙` 原始：主武器，AWM 开镜狙击模板，`MainDamage=2000`、`MaimAmmo=17`、`MinorAmmo=120`、`Hid_MaimAmmo=17`、`Hid_MinorAmmo=120`、`ShotTime=0`、`MoveSpeed=3.5`、`Attack_Distance=100/2.5`、`WeaponFov=45`、`isVVIP=true`；无 `WeaponFX` 组件、无 `SpecialClip`，不是 7 个审批待办特效之一。
- **已做到**：目标安装目录三个游戏资源文件已写入独立 `AWM-TianLong` / 显示 `AWM-天龙` 数据与仓库条目；实际启动目标客户端打开个人仓库，左侧背包1自动显示 **AWM-天龙**（原生 Barrett 外形图标，来源已验证）。
- **未做到**：仍是原生 Barrett 的枪身/URP材质/图标/音效底壳，未替换为 DC 导出的 AWM 模型与贴图；未新增任何 UCF 类/字段/方法；未实机验证开火、开镜、换弹、命中扣血、击杀。目标安装直接点“开始游戏”仍然报与未改原版相同的 `UI_Inven.GetCharacterItem / GameManager.AddPlayers` KeyNotFoundException，玩家未生成，第一人称手臂和枪不可见。所以 W-03 仍是进行中，不能宣称流程已全部跑通。

## 2. 目标备份、基线与环境

| 项 | 值 |
| --- | --- |
| 实际游戏目录（用户指定） | `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1` |
| 原版备份（工程端） | `06-测试\ucf_mod\dc\weapons\patches_src\awm_tianlong\orig\`，含 sharedassets0.assets、resources.assets、globalgamemanagers、globalgamemanagers.assets |
| 原版核对 | 三份核心文件修改前 SHA-256 与 `00-原始UCF1.7` 基线一致；修改只发生在用户指定目录 |
| 自我清理 | 按用户 2026-12-16 指示删除旧 `run\w_test`（223 文件/约 1.39 GB），旧 M4A1-Pink 原型作废；保留文本记录和截图教训，不再引用该目录 |
| 工具 | Python 3.12、UnityPy 1.25.4、dnSpy/IDA 只读分析、`source/scripts/ui_drive.py` 对自有测试窗口截图/鼠标键盘 |

## 3. 实际执行步骤

1. 只读核对目标三文件哈希等于基线；目标原版 `WeaponData_Gun` 清单确认无 AWM-天龙。
2. 复制原版四文件到 `patches_src/awm_tianlong/orig/` 作为构建只读输入和还原备份。
3. `python source/scripts/export_dc_weapons.py` 的既有结果读取 DC AWM-天龙字段与引用：`source/catalog/dc_weaponitme_raw.json`；GameObject 在 `1PWeapon/Main/AWM-天龙`。
4. UnityPy 只读分析目标 UCF：原生 Barrett 数据 pid22414(script WeaponData_Gun，内部名 Barret，显示 Barrett M82A1)，原生 prefab 根 GameObject10770，WPN_Gun22859→data22414；`WeaponAsset` pid22392.weaponList 108项；仓库由 `resources.assets` 的 SO_Item_Wpn 与 `globalgamemanagers` ResourceManager.m_Container `items/...` 共同驱动。
5. 新建 `patches_src/build/build_awm_tianlong.py`，从工程端原版备份读入并构建写回目标安装：克隆 Barrett prefab 树114对象→新id(根25167、WPN_Gun25230)，新建独立 WeaponData_Gun25232，追加 weaponList 到109，克隆 SO_Item_Wpn（模板原生 M82A1 pid26569）为27140，ResourceManager 追加 `items/awm-tianlong`→FileID5/PathID27140。
6. 目标写入后 `verify_awm_tianlong.py` 重开文件核对哈希/引用/数值/原版Barrett未变，通过。
7. 实际启动目标 `UnityCrossFire.exe`，6秒后在游戏窗口点击顶部“个人仓库”，截图 `docs/evidence/awm_02_warehouse_top.png`：**左侧背包1显示 AWM-天龙**，副武器沙鹰-修罗；右侧仓库顶部可见普通原生武器。随后点返回及开始游戏测试战斗。

## 4. 写入的数值与语义

| UCF现有字段（原型 Barret 序列化偏移） | 写入 | 依据/状态 |
| --- | ---: | --- |
| wpnIndex | 5385 | 唯一新 id（原版最大5384；原Barret=69也保留） |
| WeaponData_Gun.clip | 17 | DC MaimAmmo=17 |
| WeaponData_Gun.ammo | 120 | 暂按 DC MinorAmmo=120 写入；UCF 原生 Barrett 该字段=2 的精确换算尚未在可运行HUD核对，需验证是否表示备用弹匣数 |
| ammoDamage | 2000.0 | DC MainDamage=2000，float32写入 |
| range | 保留原生 Barrett 1722.0 | DC Attack_Distance=100 是DC脚本判定参数，单位未知；未冒然写入100导致射程缩小，待实机标定 |
| shotSoundName/图标/模型/粒子/动画/其余后坐力 | 沿用原生 Barrett | DC `ShotClip=G_SHOOT_AWM`、UI三Sprite、DC声/模型尚未转换注册 |

实际新数据名 `AWM-TianLong`、显示名 `AWM-天龙`；新SO_Item_Wpn index=900001、itemName=`AWM-天龙`、wpnIndex=5385、wpnClass沿用原生狙击Sniper。卡片图标仍是原生 Barrett 的 Texture2D pid2632，**不是DC图标**。

## 5. 产物、哈希与校验

| 目标文件（相对目标 UnityCrossFire_Data） | 原版SHA-256 | 写入后SHA-256 |
| --- | --- | --- |
| sharedassets0.assets | 5443c8947a0aa657836e2c729c25f7ae6a0a5d4b68957e14c542b0832c21697a | 16aa733da9da683e9f3315ab5615abdb2c6997ac67e23da55da98ee360bde969 |
| resources.assets | 60142e4993698e87ce96b2c310c6ef49c4abcc73badf304ba951ade190e97966 | 6687d0444fce55dd6417ed09152571b75577d8c5527696a68e4c966a8bc19cf5 |
| globalgamemanagers | afe371a188561d1c0ba1feea6bdd8d680d854690a29c61e5bd48b1882ddaf676 | 755cee4074f5cc11385bc939fc74e04adcedc87078c98516bb9b961718e6cf6a |

- 构建摘要：`data/w03_awm_tianlong_build_summary.json`；重开校验摘要：`data/w03_awm_tianlong_verify.json`。
- 重开核对通过：新根名 AWM-TianLong；data name AWM-TianLong；wpnIndex5385、clip17、ammo120、ammoDamage2000、range原生1722；WPN_Gun只指新data25232不指原22414；原生Barrett data22414仍clip10/damage500；SO_Item_Wpn新27140 index900001/wpnIndex5385/itemName AWM-天龙；ResourceManager新路径唯一。
- 脚本：`patches_src/build/build_awm_tianlong.py`、`source/scripts/verify_awm_tianlong.py`、`source/scripts/ui_drive.py`。

## 6. 失败、修复与证据

1. 首次构建把备份目录当嵌套 Data 根，报 bad baseline；改从 `orig/sharedassets0.assets` 直接读，成功定位114个prefab对象。
2. 改名长度变化：根 GameObject Barret→AWM-TianLong 长度 +6 被同长断言拦截，改为仅对非根组件要求同长，Unity 原生序列化支持变长字符串。
3. WeaponData_Gun 改名后字段偏移：wpnIndex 从原40移+4到44；初版误在改名后向原偏移写5385覆盖了名称“Long”四字节，重开验证捕获；纠正写44后新raw名称完整恢复，clip304/ammo308/damage996经重开逐一读取通过。
4. SO_Item_Wpn 的 index/wpIndex 在字符串变长后偏移分别44/88；初版 bytearray misuse修正；重开验证itemName在长度字段后的字节解码正确。
5. 目标启动/仓库截图成功；点击开始游戏仍出现与未修改基线复现一致的异常（见 §1），属运行环境玩家生成前置失败，不是本次武器资源异常。基线未改副本也曾出现同一堆栈；尚未找到可正常生成玩家的启动方式。
6. 证据截图：`docs/evidence/awm_02_warehouse_top.png`（目标仓库/左侧背包显示AWM-天龙）、`awm_03_lobby.png`、`awm_04_ingame_attempt.png`（进图卡住现场）、`target_01_baseline_ingame.png`（基线同类失败对照）。

## 7. 使用/复现/还原

复现构建（覆盖目标前已有备份；只允许在用户指定目标）：
```powershell
cd D:\trae_project\ucf1.7-modifier\06-测试\ucf_mod\dc\weapons
python patches_src\build\build_awm_tianlong.py
python source\scripts\verify_awm_tianlong.py
```
打开目标 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1\UnityCrossFire1.7.1\UnityCrossFire.exe`→个人仓库→左侧背包1可见 AWM-天龙（当前图标底壳为原生 Barrett）。
还原目标三文件：停止自己启动的游戏进程，把 `patches_src\awm_tianlong\orig\{sharedassets0.assets,resources.assets,globalgamemanagers}` 复制回目标 `UnityCrossFire_Data\` 同名，哈希应回到 §5 原版。本轮未删除任何备份。

## 8. 当前边界与下一步

- 当前只是 **UCF原生底座的独立AWM-天龙条目+部分DC数值**，不是完整DC外观迁移，不能算 W-03 验收。
- 未写 `run/gamepatch` 最终包/未改控制台/开关/插件；按用户要求直接写指定目标，属目标内试验，后续应汇入 W-06 打包部署还原流程。
- 下一步：① 先让目标战斗能生成玩家（排查 AddPlayers 的角色字典/账户环境，或用已验证控制台链路）；② 转换 DC `AWM-天龙` 枪身 OBJ为UCF Mesh、重建URP材质/贴图、注册图标与 `G_SHOOT_AWM` 相关音效并实测伤害/射速/弹药；③ 通过再批量。
