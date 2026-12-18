# 玩家机制与 HUD 文本规则（M-03）

本文件是反编译规格整理，供 M-08/M-09/M-10 在插件侧实现。不是已经可玩的机制或实机验证结论。精确配置见 data/challenge_rules.json 的 player_mechanics 与 hud。

## 1. 玩家机制参数

| 机制 | 源码规格 | 初始值或数值 |
| --- | --- | --- |
| 生命 | PlayerItme.Update 把 HP 上限钳到 100；满血目标 100 | 上限 100 |
| 命数与立即复活道具 | H 仅当 HP≤0 且 ResurrectionNumber>0；回 100 血、移回 PID.position、ResurrectionNumber--，若 FrontLifeNumber≥1 还再扣 1 条命 | 命数 2；立即复活 67（tz_smyd 序列化原值） |
| 自动复活 | HP≤0 后倒计时；命数>0 时 3 秒，命数=0 时 60 秒；到期回 100 血并传回 PID，命数>0 时扣 1；不消耗 ResurrectionNumber | 3 秒 / 60 秒 |
| 小药瓶 | 持有数量>0 且 HP<100 才开火；WeaponItme.isReloadFinish 时回复 MainDamage、扣 1 瓶并同步 HUD；空瓶切回普通副武器；HP 最终由 PlayerItme 钳到 100 | 库存 85；每次 +20 |
| 大药瓶 | 同上，独立库存与数值 | 库存 35；每次 +60 |
| 弹药箱 | 靠近 AddAmmo 触发器按住 E，主或副武器任一备弹未满才累计 addAmmoTime；满 1.0 秒调用 weapon.AddAmmo() 并清零；松 E 清零 | 蓄力 1.0 秒 |
| F 技能槽 | Go_ballistic 达 1.0 后按 F 激活；激活时近战 WeaponType==3 的 DamageRate=20，其余=1；每秒消耗 0.07；归零退出并还原 DamageRate=1。命中充能的武器路径系数由 WeaponFrame 处理，接入 UCF 武器事件待 M-09/M-07 | 初始 0.65，满 1.0，消耗 0.07/s，近战 ×20 |
| 补给箱 | Grenade_BOX 给 TH-Grenade；HP_BOX 随机（0/1）补小药瓶或大药瓶；两种箱 80 秒后自毁 | 80 秒 |
| 手雷 | 1.5 秒引信；命中 Hit_Body 扣 DamageInt；爆炸后 4 秒销毁；对 tz_smyd.Fractional 第 k 次命中加 500+k×500 | 引信 1.5 秒 |
| 得分 | 每轮 AddNumber 见表；普通武器命中身体 +50、爆头 +100（WeaponFrame 的 tz_smyd 路径）；手雷按上式递增加分 | 身体 50 / 爆头 100 |

## 2. HUD 文本规则

| 显示项 | 源绑定 | 格式/值 | 满值示例 |
| --- | --- | --- | --- |
| 回合 | LevelText | ROUND<FroutLevel>/30 | ROUND1/30 至 ROUND30/30 |
| 当前怪物数 | NpcNumber | AllNPC 子节点数减 1 的十进制 | 0 |
| 得分 | Text001 | Fractional 十进制 | 100 |
| 倒计时 | TimeText | <Hour>:<Time_60 整数部分>；每轮分支结束 Hour=30 | 29:59 |
| 生命数 | LifeNumber / LifeNumber_1 | 十进制 / x<FrontLifeNumber> | 2 / x2 |
| 立即复活数量 | ResurrectionNumberText | x<ResurrectionNumber> | x67 |
| 药瓶数量 | SmallDrugNumberText / BagDrugNumberText | x<数值> | x85 / x35 |
| 本轮加分数字 | AddNumberText | AddNumber 十进制 | 随轮次 |
| 回合提示 | LevelHelpUI 下 Text 子节点 | LevelHelp 传入的字符串（1..30） | 显示 7 秒 |
| 死亡倒计时 | DeadText | 还有 <uint(DeadTime)>秒复活... | 还有 3秒复活... |
| 弹药箱填充 | SpeedHelpText | 弹夹填充中.. | 进度条 fillAmount=addAmmoTime |
| 手雷已持有提示 | 场景 UI 文案 | 已持有投掷武器 | 不重复发放 |

HUD 原树是 DC uGUI，不能直接整体迁入 UCF。这里只冻结文本、绑定与显示时机规格，实际显示在 M-10 实施并实机验证。
