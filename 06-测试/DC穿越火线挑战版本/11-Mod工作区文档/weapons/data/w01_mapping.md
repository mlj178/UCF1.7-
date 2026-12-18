# W-01 DC → UCF 1.7 武器数值与字段映射表

> 生成时间（UTC）：2026-12-16T10:51:01Z。机器可读权威表是本目录 [w01_mapping_71.json](w01_mapping_71.json) 与 [w01_mapping_71.csv](w01_mapping_71.csv)；本页是规则和投影的人读摘要。
> 数据来源：DC 原版 level2 中 71 个 WeaponItme MonoBehaviour 原始字节（脚本 pathID 52），按反编译 WeaponItme.cs 字段顺序解析，逐条 raw_hex 存于 source/catalog/dc_weaponitme_raw.json。表内数值是 DC 原始值，不是 UCF 已实装结果。本轮 W-01 只产出映射/缺口登记，没有改任何 UCF 类字段/属性/方法，也没有把任何游戏文件写入 UCF 或 DC 目录。

## 1. 覆盖与范围口径

- 原始记录 71 条：主武器53、副武器7、近战7、投掷3，另有独立 kick；另 7 个 WeaponFX 组件实例归 W-05 缺口证据。
- 核心交付 70 条：核心枪械 58（主武器53 + 副武器手枪5）+ 近战 7 + 投掷 3。
- 特殊待批 2 条：小药瓶、大药瓶，映射表保留字段但不以普通伤害逻辑实现，W-05 设计登记后等用户明确批准。
- 范围外对照 1 条：kick。最新 [08 进度表](../../../../../DC穿越火线挑战版本/08-迁移任务与进度表.md) 与 [06 清单](../../../../../DC穿越火线挑战版本/06-新增字段与改动清单.md) 已将角色踢腿（含葵 E 键）从 W-05 挪入 C 组 C-05；前期 [03 评估](../../../../../DC穿越火线挑战版本/03-枪械评估.md) 的旧归属以最新 08/06 为准。本表仅作原始数据对照，未实现踢腿。

## 2. DC 行为模板 → UCF 现有类型/底座候选

| DC 模板 | 条数（含 kick） | UCF 目标现有类型 | 现有枚举决策 | 原生底座候选与口径 |
| --- | ---: | --- | --- | --- |
| M16 | 22 | WeaponData_Gun（现有派生类）+ WPN_Gun | Rifle, MachineGun, SubmachineGun | M4A1-Pink, M4A1, RPK, MG3-PerfectSilever, M4A1-S, MG3-Royal2, Thompson-Infernaldragon, M4A1-T |
| AWM | 14 | WeaponData_Gun（现有派生类）+ WPN_Gun | Sniper | Barret |
| AK47_A | 13 | WeaponData_Gun（现有派生类）+ WPN_Gun | Rifle | AK47 |
| KNIFE | 7 | WeaponData_Knife（现有派生类）+ WPN_Knife | Knife | KNIFE |
| M1216 | 4 | WeaponData_Gun（现有派生类）+ WPN_Gun | ShotGun | 无原生同类候选（待核） |
| 修罗 | 3 | WeaponData_Gun（现有派生类）+ WPN_Gun | Pistol | Deagle-BornBeast |
| Grenade | 3 | WD_Missile（现有派生类，字段 MissileData）+ 现有投掷组件 | Grenade | Grenade |
| 洛洛克118 | 2 | WeaponData_Gun（现有派生类）+ WPN_Gun | Pistol | Deagle |
| 小药瓶 | 2 | 待 W-05 审批：现有 WeaponData_Gun 只能作为外观/持有参数候选承载，治疗语义未被现有字段表达 | 待 W-05 设计（现有 WeaponClass 没有药品/治疗枚举） | 无原生同类候选（待核） |
| kick | 1 | 不映射到 WeaponData（C-05） | 不适用 | 无原生同类候选（待核） |

分类结果（核心枪械，现有 WeaponClass）：MachineGun 4 条、Pistol 5 条、Rifle 30 条、ShotGun 4 条、Sniper 14 条、SubmachineGun 1 条。原生底座名只来自只读盘点 UCF sharedassets0.assets 的现有资产名（WeaponData_Gun 57、WeaponData_Knife 27、WD_Missile 8），是后续接入的候选起点，不代表任何一把已接入成功。

## 3. 71 条原始关键数值与现有字段投影

MoveSpeed 列是 DC 原始实际速度值，投影列标为候选 penalty，不可当已验证倍率；shotsPerMinute 仅对非狙击且 ShotTime>0 的模板按 60/ShotTime 换算，AWM 模板 ShotTime=0 保留原生默认。药瓶的伤害/治疗数值不写入生效的 ammoDamage。

| # | 分类 | 名称 | DC 模板 | 范围 | UCF 类型 / wpnClass / 底座候选 | ammoDamage←MainDamage | clip←Maim | ammo←Minor | shotsPerMinute | range←AtkDist | 近战候选伤害/rng | 移速候选penalty | FOV候选 |
| ---: | --- | --- | --- | --- | --- | --- | ---: | ---: | --- | ---: | --- | ---: | ---: |
| 1 | 核心枪 | M4A1-Pink | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1-Pink | 80 | 35 | 350 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 2 | 核心近战 | 龙啸 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 300→knifeAttacks[]候选 | — | — | — | — | 300 / 2.5 | 4.6 → 候选 | 45 |
| 3 | 核心枪 | 破天狂龙 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 5000 | 13 | 80 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.3 → 候选 | 35 |
| 4 | 核心枪 | M4A1-黑龙 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 130 | 45 | 650 | 666.67 | 100.0 | 250 / 3.0 | 4.0 → 候选 | 45 |
| 5 | 核心枪 | M82A1-雷神 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 6000 | 20 | 120 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.0 → 候选 | 35 |
| 6 | 核心枪 | M4A1-QT | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 450 | 666.67 | 100.0 | — | 3.8 → 候选 | 45 |
| 7 | C-05范围外 | kick | kick | 独立 kick 条目（非 W 组范围） | 不映射（C-05） | —（C-05） | — | — | — | — | — | — | — |
| 8 | 核心枪 | M4A1-死神 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 130 | 50 | 750 | 666.67 | 100.0 | 250 / 3.0 | 4.3 → 候选 | 48 |
| 9 | 核心枪 | 王者之魄 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 90 | 35 | 250 | 666.67 | 100.0 | 120 / 3.0 | 4.0 → 候选 | 45 |
| 10 | 核心枪 | M82A1-战龙 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 4100 | 12 | 50 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.5 → 候选 | 35 |
| 11 | 核心枪 | AWM-黄金 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 1350 | 15 | 85 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 40 |
| 12 | 核心枪 | 沙漠之鹰 | 洛洛克118 | 副武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Pistol / Deagle | 60 | 7 | 35 | 200.0 | 100.0 | — | 4.2 → 候选 | 45 |
| 13 | 核心近战 | 尼泊尔-屠龙 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 300→knifeAttacks[]候选 | — | — | — | — | 300 / 2.5 | 4.6 → 候选 | 45 |
| 14 | 核心枪 | M1216-暗金 | M1216 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / ShotGun / 无原生同类候选 | 90 | 13 | 95 | 109.09 | 100.0 | — | 3.9 → 候选 | 45 |
| 15 | 核心枪 | M82A1 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 4000 | 10 | 50 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.0 → 候选 | 35 |
| 16 | 核心枪 | M4A1-会员 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 38 | 450 | 666.67 | 100.0 | — | 3.8 → 候选 | 45 |
| 17 | 核心枪 | M4A1-白虎 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 350 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 18 | 核心投掷 | TH-Grenade | Grenade | 投掷 | WD_Missile（现有派生类，字段 MissileData）+ 现有投掷组件 / Grenade / Grenade | 3000→missileData.damage | 1 | 0 | — | 按 DC GrenadePrefab 上 SphereCollider Damage.radius 导出后填入并标定 | — | 4.35 → 候选 | 45 |
| 19 | 核心枪 | 黄金M4A1 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 150 | 30 | 350 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 20 | 核心枪 | 沙漠之鹰-修罗 | 修罗 | 副武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Pistol / Deagle-BornBeast | 200 | 15 | 230 | 200.0 | 100.0 | 200 / 2.5 | 4.2 → 候选 | 45 |
| 21 | 核心枪 | M4A1-黑骑士 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 130 | 45 | 650 | 666.67 | 100.0 | 250 / 3.0 | 4.0 → 候选 | 45 |
| 22 | 核心枪 | M82A1-极光 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 4100 | 21 | 50 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.5 → 候选 | 35 |
| 23 | 核心枪 | RPK-盘龙 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / MachineGun / RPK | 170 | 140 | 1500 | 600.0 | 100.0 | — | 3.5 → 候选 | 45 |
| 24 | 核心枪 | M82A1-翔龙 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 5500 | 18 | 80 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.5 → 候选 | 35 |
| 25 | 核心枪 | AWM-QT | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 1100 | 15 | 85 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 40 |
| 26 | 核心枪 | 王者之魂 | 修罗 | 副武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Pistol / Deagle-BornBeast | 200 | 15 | 230 | 200.0 | 100.0 | 200 / 2.5 | 4.2 → 候选 | 45 |
| 27 | 核心枪 | AWM-天龙 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 2000 | 17 | 120 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 45 |
| 28 | 核心近战 | 麒麟刺 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 300→knifeAttacks[]候选 | — | — | — | — | 300 / 2.5 | 4.6 → 候选 | 45 |
| 29 | 核心枪 | MG3-银色杀手 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / MachineGun / MG3-PerfectSilever | 100 | 135 | 945 | 600.0 | 100.0 | — | 3.5 → 候选 | 45 |
| 30 | W-05待批 | 小药瓶 | 小药瓶 | 副武器 | 待 W-05 审批：现有 WeaponData_Gun 只能作为外观/持有参数候选承载，治疗语义未被现有字段表达 | 禁止当伤害（回血小药瓶） | 原值10仅登记 | 原值0仅登记 | — | — | — | 3.9 → 候选 | 45候选 |
| 31 | 核心枪 | M4A1-S | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1-S | 100 | 35 | 450 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 32 | 核心近战 | KNIFE | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 80→knifeAttacks[]候选 | — | — | — | — | 80 / 2.5 | 4.3 → 候选 | 45 |
| 33 | 核心枪 | 王者之怒 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 5500 | 18 | 80 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.5 → 候选 | 35 |
| 34 | 核心投掷 | 玫瑰手雷 | Grenade | 投掷 | WD_Missile（现有派生类，字段 MissileData）+ 现有投掷组件 / Grenade / Grenade | 80→missileData.damage | 1 | 0 | — | 按 DC GrenadePrefab 上 SphereCollider Damage.radius 导出后填入并标定 | — | 4.35 → 候选 | 45 |
| 35 | 核心枪 | 沙漠之鹰-水晶 | 洛洛克118 | 副武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Pistol / Deagle | 75 | 9 | 45 | 200.0 | 100.0 | — | 4.2 → 候选 | 45 |
| 36 | 核心枪 | AK47-麒麟 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 150 | 45 | 650 | 631.58 | 100.0 | 250 / 3.0 | 4.1 → 候选 | 45 |
| 37 | 核心枪 | M1216-迷彩 | M1216 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / ShotGun / 无原生同类候选 | 70 | 14 | 100 | 109.09 | 100.0 | — | 3.9 → 候选 | 45 |
| 38 | 核心枪 | AWM-迷彩 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 1500 | 17 | 100 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 40 |
| 39 | 核心枪 | AWM | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 1000 | 10 | 50 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 40 |
| 40 | 核心枪 | 天神 | 修罗 | 副武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Pistol / Deagle-BornBeast | 200 | 15 | 230 | 200.0 | 100.0 | 200 / 2.5 | 4.2 → 候选 | 45 |
| 41 | 核心枪 | 王者之心 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 100 | 35 | 450 | 631.58 | 100.0 | 120 / 3.0 | 4.1 → 候选 | 45 |
| 42 | 核心枪 | MG3-迷彩 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / MachineGun / MG3-Royal2 | 94 | 145 | 650 | 600.0 | 100.0 | — | 3.5 → 候选 | 45 |
| 43 | 核心近战 | 尼泊尔红水晶 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 150→knifeAttacks[]候选 | — | — | — | — | 150 / 2.5 | 4.3 → 候选 | 45 |
| 44 | W-05待批 | 大药瓶 | 小药瓶 | 副武器 | 待 W-05 审批：现有 WeaponData_Gun 只能作为外观/持有参数候选承载，治疗语义未被现有字段表达 | 禁止当伤害（回血大药瓶） | 原值10仅登记 | 原值0仅登记 | — | — | — | 3.9 → 候选 | 45候选 |
| 45 | 核心枪 | M1216-蓝魔 | M1216 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / ShotGun / 无原生同类候选 | 80 | 15 | 135 | 109.09 | 100.0 | — | 3.9 → 候选 | 45 |
| 46 | 核心枪 | M4A1-蓝水晶 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 350 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 47 | 核心投掷 | Grenade | Grenade | 投掷 | WD_Missile（现有派生类，字段 MissileData）+ 现有投掷组件 / Grenade / Grenade | 50→missileData.damage | 1 | 0 | — | 按 DC GrenadePrefab 上 SphereCollider Damage.radius 导出后填入并标定 | — | 4.35 → 候选 | 45 |
| 48 | 核心枪 | 汤姆逊烈龙 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / SubmachineGun / Thompson-Infernaldragon | 170 | 85 | 1200 | 857.14 | 100.0 | — | 4.5 → 候选 | 45 |
| 49 | 核心枪 | M82A1-毁灭 | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 5500 | 23 | 120 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 2.5 → 候选 | 35 |
| 50 | 核心枪 | M4A1-战龙 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 100 | 35 | 450 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 51 | 核心枪 | M4A1-T | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1-T | 80 | 35 | 450 | 666.67 | 100.0 | — | 3.8 → 候选 | 45 |
| 52 | 核心枪 | M4A1-狼牙 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 450 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 53 | 核心枪 | M4A1-纯金 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 100 | 35 | 450 | 652.17 | 100.0 | — | 4.0 → 候选 | 45 |
| 54 | 核心枪 | M4A1-武圣 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 250 | 49 | 750 | 666.67 | 100.0 | 120 / 3.0 | 4.2 → 候选 | 45 |
| 55 | 核心枪 | 仓雷 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / MachineGun / MG3-Royal2 | 300 | 99999 | 99999 | 600.0 | 100.0 | — | 10.0 → 候选 | 45 |
| 56 | 核心枪 | M4A1-火鹰 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 350 | 652.17 | 100.0 | — | 4.0 → 候选 | 45 |
| 57 | 核心枪 | M4A1-绚樱 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 90 | 35 | 250 | 652.17 | 100.0 | — | 4.0 → 候选 | 45 |
| 58 | 核心枪 | M4A1-青铜 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 450 | 666.67 | 100.0 | — | 3.8 → 候选 | 45 |
| 59 | 核心枪 | M4A1-百合 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 350 | 652.17 | 100.0 | — | 4.0 → 候选 | 45 |
| 60 | 核心枪 | AK47-火麒麟 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 150 | 45 | 650 | 631.58 | 100.0 | 250 / 3.0 | 4.1 → 候选 | 45 |
| 61 | 核心枪 | M4A1-雷神 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 130 | 45 | 650 | 666.67 | 100.0 | 250 / 3.0 | 4.0 → 候选 | 45 |
| 62 | 核心枪 | M4A1-樱 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 100 | 35 | 450 | 666.67 | 100.0 | — | 4.0 → 候选 | 45 |
| 63 | 核心枪 | AWM-Pink | AWM | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Sniper / Barret | 1100 | 12 | 85 | 保留原生狙击底座默认；DC ShotTime=0 由 Prefire/开火动画控制 | 100.0 | — | 3.5 → 候选 | 40 |
| 64 | 核心枪 | M4A1-千变 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 130 | 45 | 650 | 666.67 | 100.0 | 250 / 3.0 | 4.1 → 候选 | 45 |
| 65 | 核心枪 | M4A1-玫瑰精灵 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 90 | 45 | 650 | 666.67 | 100.0 | 250 / 3.0 | 4.0 → 候选 | 45 |
| 66 | 核心近战 | 擎天 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 300→knifeAttacks[]候选 | — | — | — | — | 300 / 2.5 | 4.6 → 候选 | 45 |
| 67 | 核心近战 | 激光短刃 | KNIFE | 近战 | WeaponData_Knife（现有派生类）+ WPN_Knife / Knife / KNIFE | 95→knifeAttacks[]候选 | — | — | — | — | 95 / 2.5 | 4.3 → 候选 | 45 |
| 68 | 核心枪 | 征服者 | M1216 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / ShotGun / 无原生同类候选 | 120 | 23 | 250 | 240.0 | 100.0 | — | 3.9 → 候选 | 45 |
| 69 | 核心枪 | AK47-无影 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 150 | 50 | 700 | 631.58 | 100.0 | 250 / 3.0 | 4.1 → 候选 | 45 |
| 70 | 核心枪 | AK47-黑武士 | AK47_A | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / AK47 | 150 | 45 | 650 | 631.58 | 100.0 | 250 / 3.0 | 4.1 → 候选 | 48 |
| 71 | 核心枪 | M4A1-水晶 | M16 | 主武器 | WeaponData_Gun（现有派生类）+ WPN_Gun / Rifle / M4A1 | 80 | 35 | 450 | 666.67 | 100.0 | — | 3.8 → 候选 | 45 |

说明：近战与投掷行的伤害目标分别是现有 WeaponData_Knife.knifeAttacks[].damage / MissileData.damage，不是 WeaponData_Gun.ammoDamage。完整命中部位、原始所有动画速度/音频引用/引用 pathID 见机器表。

## 4. 现有目标字段映射规则（人读）

状态码：mapped=映射；existing_data=现有数据条目；derived=换算；candidate=候选映射；native_default=沿用原生底座默认；gap_no_field=核心缺口；gap_w05=W-05 特殊功能缺口；out_of_scope_c05=踢腿已从 W-05 挪入 C 组 C-05；本条仅保留原始数据对照，W 组不实现；not_applicable=不适用于该武器类/该字段。每条武器的每个目标字段在 JSON 的 ucf_existing_target_fields 中带 value/status/rule；DC 每个原始字段在 dc_source_disposition 中带目标与处置。

### 4.1 核心枪械 58 个：WeaponData 基类 + WeaponData_Gun

| UCF 现有字段 | 来源 / 拟承载 | 状态 | 规则 |
| --- | --- | --- | --- |
| wpnIndex | 追加现有 WeaponAsset.weaponList / 数据查询条目时另分配下标，保留原生索引 | existing_data | 新增武器是追加现有列表数据，不是新增 UCF 字段；具体下标 W-03 实测 |
| wpnClass | Rifle | mapped | 只使用现有 WeaponClass 枚举值；见分类决策 |
| weaponName | M4A1-Pink | mapped | DC 场景 WeaponItme 所在 GameObject 名称 |
| viewData.position | 原生同类底座默认，按 DC 模型重标定第一人称位置 | native_default | PlayerViewData.position；DC 无武器挂点原始数值，ShotTransform 位置随模型导出后校准 |
| viewData.eulerAngle | 原生同类底座默认，按模型朝向重标定 | native_default | PlayerViewData.eulerAngle |
| viewData.position_W | 原生同类底座默认 | candidate | PlayerViewData.position_W；世界/第三人称展示候选 |
| viewData.eulerAngle_W | 原生同类底座默认 | native_default | PlayerViewData.eulerAngle_W |
| viewData.FOV | 45 | candidate | 候选：DC WeaponFov 字节 → 现有 PlayerViewData.FOV，需 W-03 核对 UCF 的 FOV 语义和值域 |
| spriteAsset.background | 原生 UI 底色或由 DC 图标派生待定 | native_default | WpnSpriteAsset.background；DC 无单独背景图 |
| spriteAsset.backgroundColor | 沿用原生模板 | native_default | DC 无颜色字段 |
| spriteAsset.effect | 原生特效图或由 DC 图标派生待定 | candidate | WpnSpriteAsset.effect |
| spriteAsset.line | 原生线稿或由 DC 选枪线稿重排 | candidate | WpnSpriteAsset.line；DC 三张 Sprite 中没有与 UCF 字段一一命名，需样板看图 |
| spriteAsset.select | ('M4A1-S-PinkCrystal_LINE 副本', 'DC SelectAnimationUI → 转换后 Texture') | candidate | WpnSpriteAsset.select 候选；DC 为 Sprite，UCF 字段类型为 Texture，需按 UCF 尺寸重排 |
| spriteAsset.select2 | ('M4A1-S-PinkCrystal_LINE 副本 1', 'DC SelectDownUI → 转换后 Texture') | candidate | WpnSpriteAsset.select2 候选；只做候选映射，不把两个 DC 图强行认定唯一目标 |
| spriteAsset.bagIcon | ('M4A1-Pink', 'DC BAGWeaponUI → Texture') | candidate | WpnSpriteAsset.bagIcon 候选；类型 Texture，需重排 |
| spriteAsset.killMsgIcon | 原生默认或由 DC 图标派生 | native_default | DC 无击杀提示 Sprite 原始字段 |
| spriteAsset.killMsgIcon2 | 原生默认或由 DC 图标派生 | native_default | DC 无第二个击杀图标字段 |
| isVVIP | False | candidate | DC 原始 isVVIP 布尔共 24 条 true，只影响 DC 击杀/展示样式；UCF isVVIP 可能联动权益或特效，W-03 核对语义前只作数据标记；7 个 WeaponFX 不等于 isVVIP |
| changeWeaponAnimRatio | 3.5 | candidate | 候选把 DC SelectSpeed 换速值用于 UCF 切换时长倍率；DC 旧 Clip 速度与 UCF Animator 比例不同量纲，需样板校准 |
| selectAnimName_C | 沿用原生底座默认 C 动作名 | native_default | DC 旧式 Legacy Animation 的 Select 片段不直接搬进 W-03；走 W1+W4 原生动作 |
| rapidChange | 原生底座默认 | native_default | DC 无直接字段 |
| targetSlot | 按原生步枪/手枪/近战/投掷同类底座槽位 | native_default | 现有 int 字段；W-03 实测主/副槽行为，不新增槽位字段 |
| slotType | 原生底座默认（普通武器 Normal） | native_default | 现有 Weapon.SlotType 枚举 |
| charWpnAnim | 沿用原生同类角色持枪/动作名（upper/upper_4side/lower 保持模板） | native_default | CharWpnAnimData；DC 手部/全身旧动画未在 W-01 迁移，W1+W4 先用 UCF 同类动作 |
| moveSpeedPenalty | 4.0 | candidate | 候选：DC MoveSpeed 是 Move.maxSpeed 实际值（约0.8~10），UCF moveSpeedPenalty 名为惩罚倍率，不可未验证直接等同；W-03 标定换算 |
| nanoModeLimited | 原生底座默认 false | native_default | DC 无 Nano 模式限制 |
| hitEffectName | 原生底座默认或后续替换 DC 命中特效 | native_default | DC 命中反馈由脚本与其他系统完成，非 WeaponItme 独立字段 |
| qvMdlPrefab | 原生底座默认（第三人称模型按需在 W-04 替换） | native_default | DC WeaponItme 只有第一人称 P_Model/枪身；没有 UCF 同语义 qvMdlPrefab |
| botControlData | 原生底座默认 | native_default | DC 挑战版无对应 bot 武器控制字段 |
| components | 保留原生模板 WpnComponent 集合；仅在现有列表上增删已有组件/调字段 | native_default | DC 9 种脚本行为不搬进 UCF；核心靠现有 WPN_Gun/WPN_Knife/WPN_Throw 等 |
| clip | 35 | mapped | DC MaimAmmo 场景初始弹夹值；Hid_MaimAmmo 是上限，缺额/补弹行为按 UCF 现有逻辑实测 |
| ammo | 350 | mapped | DC MinorAmmo 初始备弹；Hid_MinorAmmo 上限参考原始值 |
| clip_Nano | 原生底座默认 | native_default | DC 无 Nano 模式数值 |
| ammo_Nano | 原生底座默认 | native_default | DC 无 Nano 模式数值 |
| shotSoundName | M4A1_SHOOT_1 | candidate | 候选：DC ShotClip 的 AudioClip 名/统一命名资源；UCF 按字符串解析音频的实际注册入口待 W-03 验证，名称冲突另行映射 |
| shotsPerMinute | 666.67 | derived | shotsPerMinute = 60 / DC ShotTime（ShotTime 为秒/发）；UCF 实际帧/间隔由 get_shootIntervalTime 语义在 W-03 验证 |
| fireAnimMultiplier | 3.5 | candidate | 候选：DC FireAniSpeed（旧 Legacy Clip 播放速度）需换算到 UCF fireAnimMultiplier；保持原生默认直到动画标定 |
| reloadAnimRatio | 3.5 | candidate | 候选：DC ReloadSpeed 播放速度需换算到 UCF reloadAnimRatio，不能直接认定1:1 |
| reloadAnimName_C | 沿用原生底座默认 C 换弹动作名 | native_default | W1+W4 使用 UCF 现有动画；DC 旧 Reload Clip 不直接兼容 |
| shootBullet | 原生底座默认 | native_default | DC 实际为 Physics.Raycast 命中（脚本 HitRadial）；UCF shootBullet 是否启用实体/曳光弹需 W-03 对照，不直接当命中方式 |
| bulletFxPos_L | 按替换后模型枪口锚点标定或原生默认 | candidate | DC 只有模型下 ShotTransform；UCF 左右枪口位置需按模型重标定 |
| bulletFxPos_R | 按替换后模型枪口锚点标定或原生默认 | candidate | 同上 |
| perturbMin | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| perturbMax | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| changeMovingRealSize | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| delayOneShootTime | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| shotReactYaw | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| shotReactPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailPerturbShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailReactPitchShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailReactYawShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| fullReactYaw | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| fullReactPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| sideReactDirect | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| cameraYawAndPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| range | 100.0 | mapped | DC Attack_Distance 主射线/投掷参考射程（DC 枪械常为100） |
| ammoDamage | 80 | mapped | DC MainDamage 头部×2/身体×1；挑战版含娱乐改值，按原始值映射不擅自配平 |
| damageVariantionFactor | 原生底座默认（DC 固定基础伤害、无随机浮动字段） | native_default | 保留现有浮点默认；如原生默认非0需 W-03 对照后决定是否置0 |
| damageFactorByDistance | 原生底座默认（DC 无距离衰减） | native_default | DC 代码只分部位倍率；UCF 现有曲线/系数默认需 W-03 核对，不能新增字段 |
| wallShotDamageRatio | 原生底座默认 | native_default | DC 射线不体现穿墙伤害参数 |
| damageBodyRatio | 候选按 DC 头×2/身体×1，或沿用原生默认 | candidate | 现有 DamageBodyRatio 结构含 brain/head/neck/chest/abdomen/arm/hand/leg/foot；DC 用标签与倍率，映射需 W-03 校准；打某些 Boss 的额外倍率属 DC 脚本规则，不在 W-01 |
| knifeAttacks | 原生默认（无 DC 右键近战伤害） | native_default | DC Attack_DistanceDamage=0，模板无右键近战 |
| knifeAnimName | 原生默认 | native_default | W1+W4 不复用 DC 旧 Kinfe_Attack 片段名，改走原生动作；动作观感差异登记 |
| knifeHitSoundName | 原生默认 | native_default | 右键近战候选使用 DC Kinfe_Attack_Clip 统一名；是否由 UCF 该字符串字段解析命中音效待 W-03 |
| knifeDamageBodyRatio | 原生默认/标定 | native_default | DC 近战同样分部位；UCF 现有结构需 W-03 校准 |
| zoomAcion | 原生默认（无 DC 开镜行为） | native_default | 非 AWM 模板无 DC 狙击开镜逻辑 |
| zoomInMoveSpeedPenalty | 原生默认 | native_default | 非狙击 |
| giveUpDisable | 原生底座默认 | native_default | DC 无直接同字段；丢弃限制不等同 |
| deathDropDisable | 原生底座默认 | native_default | DC 无直接同字段；死亡掉落不等同 |

### 4.2 药瓶 2 条：待 W-05 审批的现有字段候选

| UCF 现有字段 | 来源 / 拟承载 | 状态 | 规则 |
| --- | --- | --- | --- |
| wpnIndex | 追加现有 WeaponAsset.weaponList / 数据查询条目时另分配下标，保留原生索引 | existing_data | 新增武器是追加现有列表数据，不是新增 UCF 字段；具体下标 W-03 实测 |
| wpnClass | 待 W-05 设计（现有 WeaponClass 没有药品/治疗枚举） | gap_w05 | 只使用现有 WeaponClass 枚举值；见分类决策 |
| weaponName | 小药瓶 | mapped | DC 场景 WeaponItme 所在 GameObject 名称 |
| viewData.position | 原生同类底座默认，按 DC 模型重标定第一人称位置 | native_default | PlayerViewData.position；DC 无武器挂点原始数值，ShotTransform 位置随模型导出后校准 |
| viewData.eulerAngle | 原生同类底座默认，按模型朝向重标定 | native_default | PlayerViewData.eulerAngle |
| viewData.position_W | 原生同类底座默认 | candidate | PlayerViewData.position_W；世界/第三人称展示候选 |
| viewData.eulerAngle_W | 原生同类底座默认 | native_default | PlayerViewData.eulerAngle_W |
| viewData.FOV | 45 | candidate | 候选：DC WeaponFov 字节 → 现有 PlayerViewData.FOV，需 W-03 核对 UCF 的 FOV 语义和值域 |
| spriteAsset.background | 原生 UI 底色或由 DC 图标派生待定 | native_default | WpnSpriteAsset.background；DC 无单独背景图 |
| spriteAsset.backgroundColor | 沿用原生模板 | native_default | DC 无颜色字段 |
| spriteAsset.effect | 原生特效图或由 DC 图标派生待定 | candidate | WpnSpriteAsset.effect |
| spriteAsset.line | 原生线稿或由 DC 选枪线稿重排 | candidate | WpnSpriteAsset.line；DC 三张 Sprite 中没有与 UCF 字段一一命名，需样板看图 |
| spriteAsset.select | ('药瓶_SelectAni', 'DC SelectAnimationUI → 转换后 Texture') | candidate | WpnSpriteAsset.select 候选；DC 为 Sprite，UCF 字段类型为 Texture，需按 UCF 尺寸重排 |
| spriteAsset.select2 | ('药瓶', 'DC SelectDownUI → 转换后 Texture') | candidate | WpnSpriteAsset.select2 候选；只做候选映射，不把两个 DC 图强行认定唯一目标 |
| spriteAsset.bagIcon | ('WEAPON_SELECT_DesertEagle_看图王_1', 'DC BAGWeaponUI → Texture') | candidate | WpnSpriteAsset.bagIcon 候选；类型 Texture，需重排 |
| spriteAsset.killMsgIcon | 原生默认或由 DC 图标派生 | native_default | DC 无击杀提示 Sprite 原始字段 |
| spriteAsset.killMsgIcon2 | 原生默认或由 DC 图标派生 | native_default | DC 无第二个击杀图标字段 |
| isVVIP | False | gap_w05 | DC 原始 isVVIP 布尔共 24 条 true，只影响 DC 击杀/展示样式；UCF isVVIP 可能联动权益或特效，W-03 核对语义前只作数据标记；7 个 WeaponFX 不等于 isVVIP |
| changeWeaponAnimRatio | 3.5 | candidate | 候选把 DC SelectSpeed 换速值用于 UCF 切换时长倍率；DC 旧 Clip 速度与 UCF Animator 比例不同量纲，需样板校准 |
| selectAnimName_C | 沿用原生底座默认 C 动作名 | native_default | DC 旧式 Legacy Animation 的 Select 片段不直接搬进 W-03；走 W1+W4 原生动作 |
| rapidChange | 原生底座默认 | native_default | DC 无直接字段 |
| targetSlot | 按原生步枪/手枪/近战/投掷同类底座槽位 | native_default | 现有 int 字段；W-03 实测主/副槽行为，不新增槽位字段 |
| slotType | 原生底座默认（普通武器 Normal） | native_default | 现有 Weapon.SlotType 枚举 |
| charWpnAnim | 沿用原生同类角色持枪/动作名（upper/upper_4side/lower 保持模板） | native_default | CharWpnAnimData；DC 手部/全身旧动画未在 W-01 迁移，W1+W4 先用 UCF 同类动作 |
| moveSpeedPenalty | 3.9 | candidate | 候选：DC MoveSpeed 是 Move.maxSpeed 实际值（约0.8~10），UCF moveSpeedPenalty 名为惩罚倍率，不可未验证直接等同；W-03 标定换算 |
| nanoModeLimited | 原生底座默认 false | native_default | DC 无 Nano 模式限制 |
| hitEffectName | 原生底座默认或后续替换 DC 命中特效 | native_default | DC 命中反馈由脚本与其他系统完成，非 WeaponItme 独立字段 |
| qvMdlPrefab | 原生底座默认（第三人称模型按需在 W-04 替换） | native_default | DC WeaponItme 只有第一人称 P_Model/枪身；没有 UCF 同语义 qvMdlPrefab |
| botControlData | 原生底座默认 | native_default | DC 挑战版无对应 bot 武器控制字段 |
| components | 保留原生模板 WpnComponent 集合；仅在现有列表上增删已有组件/调字段 | native_default | DC 9 种脚本行为不搬进 UCF；核心靠现有 WPN_Gun/WPN_Knife/WPN_Throw 等 |
| clip | 10 | gap_w05 | DC 场景 MaimAmmo=10 仅是原始值；药瓶真实持有数由 DC 场景控制器 SmallDrugNumber/BagDrugNumber 同步，UCF clip 不支持回血库存语义 |
| ammo | 0 | gap_w05 | DC 场景 MinorAmmo=0；无真实治疗备弹语义 |
| clip_Nano | 原生底座默认 | native_default | DC 无 Nano 模式数值 |
| ammo_Nano | 原生底座默认 | native_default | DC 无 Nano 模式数值 |
| shotSoundName | MedicalGun_Shoot_1 | gap_w05 | 特效音候选：DC ShotClip 实际为 MedicalGun_Shoot_1；使用/消耗触发时序属于 W-05 |
| shotsPerMinute | 不映射 DC ShotTime=0.55（该值不是药品射速） | gap_w05 | DC ShotTime=0.55 只是药瓶旧动画模板遗留数值，不代表药品使用间隔 |
| fireAnimMultiplier | 3.5 | candidate | 候选：DC FireAniSpeed（旧 Legacy Clip 播放速度）需换算到 UCF fireAnimMultiplier；保持原生默认直到动画标定 |
| reloadAnimRatio | 3.5 | candidate | 候选：DC ReloadSpeed 播放速度需换算到 UCF reloadAnimRatio，不能直接认定1:1 |
| reloadAnimName_C | 沿用原生底座默认 C 换弹动作名 | gap_w05 | DC 药瓶使用以 Fire 动作完成后的 isReloadFinish 触发回复，并非普通换弹；W-05 需还原使用/消耗触发 |
| shootBullet | 原生底座默认 | native_default | DC 实际为 Physics.Raycast 命中（脚本 HitRadial）；UCF shootBullet 是否启用实体/曳光弹需 W-03 对照，不直接当命中方式 |
| bulletFxPos_L | 按替换后模型枪口锚点标定或原生默认 | candidate | DC 只有模型下 ShotTransform；UCF 左右枪口位置需按模型重标定 |
| bulletFxPos_R | 按替换后模型枪口锚点标定或原生默认 | candidate | 同上 |
| perturbMin | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| perturbMax | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| changeMovingRealSize | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| delayOneShootTime | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| shotReactYaw | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| shotReactPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailPerturbShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailReactPitchShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| detailReactYawShot | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| fullReactYaw | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| fullReactPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| sideReactDirect | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据 |
| cameraYawAndPitch | 原生底座默认 | native_default | 现有数组/结构字段保留原生值；DC 无 UCF 这套姿态散布/后坐力完整数据；DC Ballistic_X/Y 仅作镜头抬升标定参考，结构不等同 |
| range | 不得作为伤害射程：药品射程见 W-05 | gap_w05 | DC Attack_Distance=100 无治疗距离语义 |
| ammoDamage | 禁止按伤害启用：MainDamage=20 是回血量 | gap_w05 | 药瓶 MainDamage=20/60 在原版表示回复量，不是弹药伤害；UCF ammoDamage 无治疗语义 |
| damageVariantionFactor | 原生底座默认（DC 固定基础伤害、无随机浮动字段） | native_default | 保留现有浮点默认；如原生默认非0需 W-03 对照后决定是否置0 |
| damageFactorByDistance | 原生底座默认（DC 无距离衰减） | native_default | DC 代码只分部位倍率；UCF 现有曲线/系数默认需 W-03 核对，不能新增字段 |
| wallShotDamageRatio | 原生底座默认 | native_default | DC 射线不体现穿墙伤害参数 |
| damageBodyRatio | 候选按 DC 头×2/身体×1，或沿用原生默认 | candidate | 现有 DamageBodyRatio 结构含 brain/head/neck/chest/abdomen/arm/hand/leg/foot；DC 用标签与倍率，映射需 W-03 校准；打某些 Boss 的额外倍率属 DC 脚本规则，不在 W-01 |
| knifeAttacks | 原生默认（无 DC 右键近战伤害） | native_default | DC Attack_DistanceDamage=0，模板无右键近战 |
| knifeAnimName | 原生默认 | not_applicable | W1+W4 不复用 DC 旧 Kinfe_Attack 片段名，改走原生动作；动作观感差异登记 |
| knifeHitSoundName | 原生默认 | native_default | 右键近战候选使用 DC Kinfe_Attack_Clip 统一名；是否由 UCF 该字符串字段解析命中音效待 W-03 |
| knifeDamageBodyRatio | 原生默认/标定 | native_default | DC 近战同样分部位；UCF 现有结构需 W-03 校准 |
| zoomAcion | 原生默认（无 DC 开镜行为） | native_default | 非 AWM 模板无 DC 狙击开镜逻辑 |
| zoomInMoveSpeedPenalty | 原生默认 | native_default | 非狙击 |
| giveUpDisable | 原生底座默认 | native_default | DC 无直接同字段；丢弃限制不等同 |
| deathDropDisable | 原生底座默认 | native_default | DC 无直接同字段；死亡掉落不等同 |

### 4.3 近战 7 条：WeaponData 基类 + WeaponData_Knife

| UCF 现有字段 | 来源 / 拟承载 | 状态 | 规则 |
| --- | --- | --- | --- |
| wpnIndex | 追加现有 WeaponAsset.weaponList / 数据查询条目时另分配下标，保留原生索引 | existing_data | 新增武器是追加现有列表数据，不是新增 UCF 字段；具体下标 W-03 实测 |
| wpnClass | Knife | mapped | 只使用现有 WeaponClass 枚举值；见分类决策 |
| weaponName | 龙啸 | mapped | DC 场景 WeaponItme 所在 GameObject 名称 |
| viewData.position | 原生同类底座默认，按 DC 模型重标定第一人称位置 | native_default | PlayerViewData.position；DC 无武器挂点原始数值，ShotTransform 位置随模型导出后校准 |
| viewData.eulerAngle | 原生同类底座默认，按模型朝向重标定 | native_default | PlayerViewData.eulerAngle |
| viewData.position_W | 原生同类底座默认 | candidate | PlayerViewData.position_W；世界/第三人称展示候选 |
| viewData.eulerAngle_W | 原生同类底座默认 | native_default | PlayerViewData.eulerAngle_W |
| viewData.FOV | 45 | candidate | 候选：DC WeaponFov 字节 → 现有 PlayerViewData.FOV，需 W-03 核对 UCF 的 FOV 语义和值域 |
| spriteAsset.background | 原生 UI 底色或由 DC 图标派生待定 | native_default | WpnSpriteAsset.background；DC 无单独背景图 |
| spriteAsset.backgroundColor | 沿用原生模板 | native_default | DC 无颜色字段 |
| spriteAsset.effect | 原生特效图或由 DC 图标派生待定 | candidate | WpnSpriteAsset.effect |
| spriteAsset.line | 原生线稿或由 DC 选枪线稿重排 | candidate | WpnSpriteAsset.line；DC 三张 Sprite 中没有与 UCF 字段一一命名，需样板看图 |
| spriteAsset.select | ('BCAxe_Beast_LINE 副本', 'DC SelectAnimationUI → 转换后 Texture') | candidate | WpnSpriteAsset.select 候选；DC 为 Sprite，UCF 字段类型为 Texture，需按 UCF 尺寸重排 |
| spriteAsset.select2 | ('BCAxe_Beast_LINE 副本 1', 'DC SelectDownUI → 转换后 Texture') | candidate | WpnSpriteAsset.select2 候选；只做候选映射，不把两个 DC 图强行认定唯一目标 |
| spriteAsset.bagIcon | ('龙啸', 'DC BAGWeaponUI → Texture') | candidate | WpnSpriteAsset.bagIcon 候选；类型 Texture，需重排 |
| spriteAsset.killMsgIcon | 原生默认或由 DC 图标派生 | native_default | DC 无击杀提示 Sprite 原始字段 |
| spriteAsset.killMsgIcon2 | 原生默认或由 DC 图标派生 | native_default | DC 无第二个击杀图标字段 |
| isVVIP | True | candidate | DC 原始 isVVIP 布尔共 24 条 true，只影响 DC 击杀/展示样式；UCF isVVIP 可能联动权益或特效，W-03 核对语义前只作数据标记；7 个 WeaponFX 不等于 isVVIP |
| changeWeaponAnimRatio | 3.5 | candidate | 候选把 DC SelectSpeed 换速值用于 UCF 切换时长倍率；DC 旧 Clip 速度与 UCF Animator 比例不同量纲，需样板校准 |
| selectAnimName_C | 沿用原生底座默认 C 动作名 | native_default | DC 旧式 Legacy Animation 的 Select 片段不直接搬进 W-03；走 W1+W4 原生动作 |
| rapidChange | 原生底座默认 | native_default | DC 无直接字段 |
| targetSlot | 按原生步枪/手枪/近战/投掷同类底座槽位 | native_default | 现有 int 字段；W-03 实测主/副槽行为，不新增槽位字段 |
| slotType | 原生底座默认（普通武器 Normal） | native_default | 现有 Weapon.SlotType 枚举 |
| charWpnAnim | 沿用原生同类角色持枪/动作名（upper/upper_4side/lower 保持模板） | native_default | CharWpnAnimData；DC 手部/全身旧动画未在 W-01 迁移，W1+W4 先用 UCF 同类动作 |
| moveSpeedPenalty | 4.6 | candidate | 候选：DC MoveSpeed 是 Move.maxSpeed 实际值（约0.8~10），UCF moveSpeedPenalty 名为惩罚倍率，不可未验证直接等同；W-03 标定换算 |
| nanoModeLimited | 原生底座默认 false | native_default | DC 无 Nano 模式限制 |
| hitEffectName | 原生底座默认或后续替换 DC 命中特效 | native_default | DC 命中反馈由脚本与其他系统完成，非 WeaponItme 独立字段 |
| qvMdlPrefab | 原生底座默认（第三人称模型按需在 W-04 替换） | native_default | DC WeaponItme 只有第一人称 P_Model/枪身；没有 UCF 同语义 qvMdlPrefab |
| botControlData | 原生底座默认 | native_default | DC 挑战版无对应 bot 武器控制字段 |
| components | 保留原生模板 WpnComponent 集合；仅在现有列表上增删已有组件/调字段 | native_default | DC 9 种脚本行为不搬进 UCF；核心靠现有 WPN_Gun/WPN_Knife/WPN_Throw 等 |
| knifeAttackAnimName | 沿用原生 KNIFE 近战动作名（Combo/Bigshot 观感 W1+W4 不复用 DC 旧 Clip） | native_default | 现有 WeaponData_Knife.knifeAttackAnimName（原字段拼写）；DC 旧动画后续 W3 另评 |
| knifeHitSoundName | 原生默认或 DC Kinfe_Attack_Clip 统一名候选 | candidate | DC 近战音效经旧 Animation 事件分阶段播放；UCF 现有单一字符串字段不能完整表达轻重击序列，W-03 验证/插件补播 |
| knifeAttacks | [{'damage': 300, 'range': 2.5, 'angle': '原生默认/标定', 'note': 'DC 重击倍率由脚本 | candidate | KnifeAttackData 现有数组：MainDamage→基础伤害候选、Attack_Distance_1→近战距离；需要按原生 KNIFE 条目数补全轻/重击结构与倍率，不在 W-01 编造 |
| damageBodyRatio | 原生默认/按 DC 部位倍率标定 | candidate | WeaponData_Knife 自带现有 DamageBodyRatio 结构 |
| attackSpeed | {'x_Melee_Combo1_Speed': 3.5, 'y_Melee_Combo2_Speed': 3.5, 'z_Melee_Bi | candidate | 现有 Vector3 attackSpeed；DC 三段旧动画换速与 UCF 攻击阶段顺序未必相同 |
| KnifeAttackData.angle / hitStun / damageTag / decal / decalSndName | 原生默认/按原生条目对齐 | candidate | 这些属于现有 knifeAttacks 数组元素；DC 无对应独立原始字段，不新增结构字段 |
| WeaponData_Gun.* / WD_Missile.MissileData.* | 不适用：近战走 WeaponData_Knife/WPN_Knife | not_applicable | 枪械弹药、射速、后坐力、投掷导弹字段不用于近战；DC 原始弹药/ShotTime 在该模板下是遗留 HUD 数值 |

### 4.4 投掷 3 条：WeaponData 基类 + WD_Missile.MissileData

| UCF 现有字段 | 来源 / 拟承载 | 状态 | 规则 |
| --- | --- | --- | --- |
| wpnIndex | 追加现有 WeaponAsset.weaponList / 数据查询条目时另分配下标，保留原生索引 | existing_data | 新增武器是追加现有列表数据，不是新增 UCF 字段；具体下标 W-03 实测 |
| wpnClass | Grenade | mapped | 只使用现有 WeaponClass 枚举值；见分类决策 |
| weaponName | TH-Grenade | mapped | DC 场景 WeaponItme 所在 GameObject 名称 |
| viewData.position | 原生同类底座默认，按 DC 模型重标定第一人称位置 | native_default | PlayerViewData.position；DC 无武器挂点原始数值，ShotTransform 位置随模型导出后校准 |
| viewData.eulerAngle | 原生同类底座默认，按模型朝向重标定 | native_default | PlayerViewData.eulerAngle |
| viewData.position_W | 原生同类底座默认 | candidate | PlayerViewData.position_W；世界/第三人称展示候选 |
| viewData.eulerAngle_W | 原生同类底座默认 | native_default | PlayerViewData.eulerAngle_W |
| viewData.FOV | 45 | candidate | 候选：DC WeaponFov 字节 → 现有 PlayerViewData.FOV，需 W-03 核对 UCF 的 FOV 语义和值域 |
| spriteAsset.background | 原生 UI 底色或由 DC 图标派生待定 | native_default | WpnSpriteAsset.background；DC 无单独背景图 |
| spriteAsset.backgroundColor | 沿用原生模板 | native_default | DC 无颜色字段 |
| spriteAsset.effect | 原生特效图或由 DC 图标派生待定 | candidate | WpnSpriteAsset.effect |
| spriteAsset.line | 原生线稿或由 DC 选枪线稿重排 | candidate | WpnSpriteAsset.line；DC 三张 Sprite 中没有与 UCF 字段一一命名，需样板看图 |
| spriteAsset.select | ('HEGRNAN_SelectAni', 'DC SelectAnimationUI → 转换后 Texture') | candidate | WpnSpriteAsset.select 候选；DC 为 Sprite，UCF 字段类型为 Texture，需按 UCF 尺寸重排 |
| spriteAsset.select2 | ('WEAPON_SELECT_HEGRENADE', 'DC SelectDownUI → 转换后 Texture') | candidate | WpnSpriteAsset.select2 候选；只做候选映射，不把两个 DC 图强行认定唯一目标 |
| spriteAsset.bagIcon | ('Grenade', 'DC BAGWeaponUI → Texture') | candidate | WpnSpriteAsset.bagIcon 候选；类型 Texture，需重排 |
| spriteAsset.killMsgIcon | 原生默认或由 DC 图标派生 | native_default | DC 无击杀提示 Sprite 原始字段 |
| spriteAsset.killMsgIcon2 | 原生默认或由 DC 图标派生 | native_default | DC 无第二个击杀图标字段 |
| isVVIP | False | candidate | DC 原始 isVVIP 布尔共 24 条 true，只影响 DC 击杀/展示样式；UCF isVVIP 可能联动权益或特效，W-03 核对语义前只作数据标记；7 个 WeaponFX 不等于 isVVIP |
| changeWeaponAnimRatio | 3.5 | candidate | 候选把 DC SelectSpeed 换速值用于 UCF 切换时长倍率；DC 旧 Clip 速度与 UCF Animator 比例不同量纲，需样板校准 |
| selectAnimName_C | 沿用原生底座默认 C 动作名 | native_default | DC 旧式 Legacy Animation 的 Select 片段不直接搬进 W-03；走 W1+W4 原生动作 |
| rapidChange | 原生底座默认 | native_default | DC 无直接字段 |
| targetSlot | 按原生步枪/手枪/近战/投掷同类底座槽位 | native_default | 现有 int 字段；W-03 实测主/副槽行为，不新增槽位字段 |
| slotType | 原生底座默认（普通武器 Normal） | native_default | 现有 Weapon.SlotType 枚举 |
| charWpnAnim | 沿用原生同类角色持枪/动作名（upper/upper_4side/lower 保持模板） | native_default | CharWpnAnimData；DC 手部/全身旧动画未在 W-01 迁移，W1+W4 先用 UCF 同类动作 |
| moveSpeedPenalty | 4.35 | candidate | 候选：DC MoveSpeed 是 Move.maxSpeed 实际值（约0.8~10），UCF moveSpeedPenalty 名为惩罚倍率，不可未验证直接等同；W-03 标定换算 |
| nanoModeLimited | 原生底座默认 false | native_default | DC 无 Nano 模式限制 |
| hitEffectName | 原生底座默认或后续替换 DC 命中特效 | native_default | DC 命中反馈由脚本与其他系统完成，非 WeaponItme 独立字段 |
| qvMdlPrefab | 原生底座默认（第三人称模型按需在 W-04 替换） | native_default | DC WeaponItme 只有第一人称 P_Model/枪身；没有 UCF 同语义 qvMdlPrefab |
| botControlData | 原生底座默认 | native_default | DC 挑战版无对应 bot 武器控制字段 |
| components | 保留原生模板 WpnComponent 集合；仅在现有列表上增删已有组件/调字段 | native_default | DC 9 种脚本行为不搬进 UCF；核心靠现有 WPN_Gun/WPN_Knife/WPN_Throw 等 |
| missileData.clip | 1 | mapped | MissileData.clip 现有 int ← DC MaimAmmo（三种手雷均为1） |
| missileData.ammo | 0 | mapped | MissileData.ammo ← DC MinorAmmo=0 |
| missileData.prefab | 现有 WD_Missile/missileData.prefab 改为承载转换后的 DC 投掷物 prefab（GrenadePrefab） | candidate | DC WeaponItme.P_Model 指向 GrenadePrefab（Grenade/TH-Grenade/玫瑰手雷均同引用）；转换模型/粒子/爆炸碰撞体属 W-02/W-04，不新增字段 |
| missileData.damage | 3000 | mapped | DC MainDamage 在 WeaponFrame.Grenade 写入 Grenade.DamageInt；TH-Grenade=3000 等娱乐改值按原值映射 |
| missileData.range | 按 DC GrenadePrefab 上 SphereCollider Damage.radius 导出后填入并标定 | candidate | 不是 DC Attack_Distance=100；DC 爆炸命中由预制体球形触发器半径决定，W-02 导出时记录 radius |
| missileData.damageFactorByDistance | 原生默认（DC 固定 DamageInt，无距离衰减） | native_default | 每个进入触发体的 Hit_Body 扣同一伤害 |
| missileData.velocity | 由 DC 代码 AddForce(muzzle.forward*5500) 与刚体质量换算/标定为原生速度 | candidate | WeaponFrame.Grenade 对实例 Rigidbody.AddForce(5500*forward)；DC 初速度取决于 Rigidbody.mass/阻力，需读 GrenadePrefab 后标定 |
| missileData.extraGravity | 原生默认（DC 用普通刚体物理） | native_default | DC GrenadePrefab Rigidbody 的重力由物理系统，MissileData.extraGravity 为额外项 |
| missileData.throwAngle | 原生同类底座默认/投掷动画标定 | native_default | DC 沿 Muzzle.forward 投掷，无独立角度原始字段 |
| missileData.expTime | 1.5 | candidate | DC Grenade.Update: BooTime>=1.5秒触发爆炸伤害、销毁4秒；现有 expTime 字段候选承载1.5，W-03/W-04 实测单位秒 |
| missileData.ignoreWall | 原生默认 false | native_default | DC 爆炸为物理 Trigger，未在 WeaponItme 给出穿墙参数 |
| WeaponData_Gun.* / WeaponData_Knife.* | 不适用：投掷走 WD_Missile | not_applicable | 枪械/近战专属字段不适用；DC ShotTime=0.55、弹药等是手雷条目遗留数值 |

以上为按 UCF 反编译 dump.cs 的现有类核对结果。WeaponData_Gun.knifeAttacks[] 是现有数组；WeaponData_Knife.attackSpeed、MissileData.* 是现有派生类/结构字段，不新增任何成员。候选映射需要在 W-03/W-04 用实机结果定稿数值。

## 5. 缺口与待确认项

机器可读明细见 [w01_gaps.json](w01_gaps.json)；下列每项同时写入对应记录的 gap_ids。

| 编号 | 主题 | 涉及武器 | 状态 | 事实/证据 | 下一步 |
| --- | --- | --- | --- | --- | --- |
| W05-POTION | W-05 药瓶回血与消耗 | 小药瓶、大药瓶 | 缺口（需设计登记审批） | DC WeaponFrame/tz_jrcfx/tz_smyd：药瓶使用 Fire 完成后 isReloadFinish 触发 playerHP.HP += MainDamage(20/60)，库存 SmallDrugNumber/BagDrugNumber 减一并同步 MaimAmmo/Hid_MaimAmmo；HP<100 才能使用，切出/耗尽切回。现有 UCF WeaponData_Gun.ammoDamage 是伤害不是治疗，无药品库存同步字段。 | 在 06 §4 登记最小必要设计并等用户明确批准后再实现；本轮不改 UCF 元数据/程序集，不实现回血。 |
| W05-WEAPONFX | W-05 7 个英雄级 WeaponFX 及拆件/粒子 | M4A1-死神、尼泊尔-屠龙、沙漠之鹰-修罗、M4A1-雷神、M4A1-千变、AK47-无影、AK47-黑武士 | 缺口（需设计登记审批） | DC level2 实测 7 个 WeaponFX 组件（脚本ID93），每实例108字节：ParticleRate + ParticleFX + Fx_0~2 + Kinfe_0~1。WeaponFX 的 All_hide/All_Display/Kinfe_hide_Display_0/1/ParticleFXAll_hide/Display 方法在反编译 C# 中无脚本调用者，由旧 AnimationClip 动画事件驱动。W1+W4 不复用这些旧 Clip，因此不能假定原生粒子自动还原全部时序。 | 逐实例参照 dc_weaponfx_raw.json 真实引用导出粒子/挂件/模型拆件与音效；最小新增字段/方法与插件/Hook分工在06登记待批，不擅自实现。 |
| W05-SPECIALCLIP-AUDIO | W-05 英雄级特殊音效/枪身粒子音 | M4A1-黑龙、M4A1-死神、M4A1-黑骑士、M4A1-雷神、M4A1-千变、M4A1-玫瑰精灵、AK47-无影、AK47-黑武士 | 缺口（W-05范围） | 8 条 SpecialClip[0] 引用同一 AudioClip M4A1-S-Beast_GasEjection，由 WeaponItme.Special_0() 旧动画事件播放；其中7把有 WeaponFX，M4A1-玫瑰精灵不在7个WeaponFX列表但同样有特殊音效引用。 | W-02导出并校验该音；W-05登记播放时机（现有WPN_Gun字段无SpecialClip数组），不把它遗漏在核心接入。 |
| W05-VVIP-FLAG-SEMANTIC | isVVIP 数据标记语义 | 24 条原始 isVVIP=true（含非WeaponFX英雄枪） | 候选，需样板核对 | DC isVVIP=true共24条，影响 HeadUIImage 样式；WeaponFX组件只有7个。UCF WeaponData.isVVIP 可能关联不同权益或特效，不能在W-04直接把24条true当7个特效实现。 | W-03先验证布尔在UCF的效果；仅作原始数据标记，W-05特效按实际7个组件和拆件清单验收。 |
| G-SHOTGUN-BASE | 霰弹枪原生同类底座缺失 | M1216-暗金/蓝魔/迷彩、征服者 | 高风险前置，待W-03/W-04确认 | 只读盘点UCF sharedassets0.assets：57个WeaponData_Gun名称中无霰弹枪资产；现有WeaponClass.ShotGun与WPN_Gun枚举/组件存在，但未找到可直接借用的同类prefab+WeaponData_Gun底座。DC M1216模板每次开火连调6次HitRadial，每击取MainDamage。 | 遵守核心不新增UCF字段；后续核实现有WPN_Gun是否可用通用枪底座配置6弹丸/现有字段，若必须改UCF代码则登记06 N4等批，不擅自处理。 |
| G-THOMPSON-SECONDARY | 汤姆逊烈龙二等伤害字段与活动模板不一致 | 汤姆逊烈龙 | 核心差异，登记待实机 | 原始 Attack_DistanceDamage=120，但 WeaponFrame.WeaponNameHide 将汤姆逊烈龙分派到 M16 模板，未走 AK47_A/修罗的右键近战分支；W-01只映射活动行为，不擅自开启右键近战。 | 保留原值；W-03/W-04以DC实机或进一步IL2CPP运行时证据确认是否另有分支，不擅改UCF。 |
| G-CANGLEI-CLASS | 仓雷分类与娱乐数值 | 仓雷 | 候选待模型复核 | 仓雷原始伤害300、弹夹=备弹=99999、移速10、ShotTime0.1、M16模板；W-01暂归现有MachineGun并建议MG3系底座候选，需W-02看模型/W-03看实际表现确认。 | 按DC原始娱乐数值映射，不擅自配平；类语义经模型确认可调整候选值，不改枚举。 |
| G-NO-ANIM-REDIRECT | 旧式手臂动画未迁移 | 70 条武器（kick归C-05） | 核心设计范围：先用UCF原生动作 | DC 187个Legacy AnimationClip与四套手臂变体不符合UCF Animator；按已确认W1+W4先用UCF同类手臂/动作，只在W-02导出原始动画元数据备查，W-01不把这些旧速度当UCF倍率。 | W-03/W-04用原生动作；W3重定向或W2接管渲染仅作后续提升，若需新增UCF字段/方法先登记等批。 |
| G-AUDIO-STAGES | 非开火阶段音效的一对一字段缺口 | 核心枪/近战/投掷 | 候选：现有事件/音频名或已批准插件播放 | WeaponData_Gun 明确现有字段含 shotSoundName、knifeHitSoundName 等，但没有 SelectClip/Reload_1/2/3/Kinfe_Attack_Clip/SpecialClip[] 一一对应数组；DC这些音效由Legacy动画事件Select/Shot/Reload_1..3/Kinfe_Attack_Sound/Special_0触发。W-02全部导出，W-03验证UCF现有音效解析/动画事件。 | 优先现有字段/事件/名称；确实需运行期补播时只走已批准插件新增函数/Hook（P3），核心58把不新增UCF类字段。 |
| G-RECOIL-STATIC | 后坐力、散布、跳高、脚步速度未逐项还原 | 核心武器 | 候选/默认，W-03实测登记差异 | DC只有Ballistic_X/Y镜头抬升、PaceSoundSpeed、JumpHight等少量原始值；UCF现有复杂后坐力数组、姿态散布、脚步/跳跃由原生模板默认。JumpHight/PaceSoundSpeed在现有WeaponData未见直接对应字段。W-01以原生默认保底，不伪造参数。 | W-03样板能开火、换弹、命中、切枪后，再以现有字段逐项标定；核心不新增字段，无法承载处如实登记偏差。 |
| G-NO-NEW-UCF-CLASS | 不新增 UCF 字段/属性/方法/类 | 全部核心/特殊 | 硬约束 | 本轮未改任何 UCF 类、程序集、元数据；药瓶/英雄级特效需要新增时只登记设计待批。 | 任何新增先写入06 §4待用户明确批准。 |
| OUT-C05-KICK | 踢腿不属于 W 组 | kick | 范围澄清 | 最新08/06及2026-12-16范围调整把角色踢腿（含葵E键）从W-05挪入C组C-05；03为前期评估，旧W-05归属以最新08/06为准。本表仅保留kick原始对照，不实现。 | 见C组C-05记录；W组不重复实现。 |

### 5.1 W-05 审批边界

W-05 只负责小药瓶/大药瓶 100% 回血与消耗、7 个 WeaponFX 及对应粒子/拆件/特殊音效；角色踢腿已归 C-05，不在 W-05 重复实现。药瓶和英雄级特效的具体 UCF 新增字段/方法设计登记在 06-新增字段与改动清单.md §4，状态为待用户明确批准；W-01 不实现这些功能，不修改任何 UCF 类/程序集/元数据。

## 6. 复现与校验

在 06-测试/ucf_mod/dc/weapons 下运行：

~~~powershell
python source/scripts/export_dc_weapons.py
python source/scripts/build_w01_mapping.py
python source/scripts/verify_w01.py
~~~

export_dc_weapons.py 只读 DC level2 与外部 assets，重写 source/catalog/dc_weaponitme_raw.json、dc_weaponfx_raw.json；build_w01_mapping.py 只写 data/w01_*；verify_w01.py 只读校验 71 条计数/状态/关键值和哈希基线。原始反编译 C# 参考在 data/reference_dc_decompiled/（dnSpy.Console 输出，供追溯字段顺序与行为，不是 UCF 源）。
