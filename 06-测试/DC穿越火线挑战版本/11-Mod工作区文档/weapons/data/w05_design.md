# W-05 设计登记：药瓶与英雄级 WeaponFX（不含踢腿）

> 状态：仅完成设计登记，未实现、未新增任何 UCF 字段/方法/类/程序集/元数据。拟新增成员见下，必须等用户明确批准后才能实施。上游 W-03/W-04 尚未完成。

## 1. 范围
- W-05 仅含小药瓶/大药瓶回血消耗、7 个 WeaponFX 与对应粒子/拆件/特殊音效。角色踢腿已从 W-05 挪入 C-05；kick 原始数据只作对照，不在此实现。

## 2. 药瓶行为证据（DC 只读）
- WeaponItme 原始字节：小药瓶 MainDamage=20、大药瓶 MainDamage=60，是回复量；场景原始 MaimAmmo=10、MinorAmmo=0 并非完整库存模型。
- WeaponFrame.WeaponNameHide 把两种药瓶分到 小药瓶() 模板；该模板只驱动旧动画/UI。真正的回血在战斗控制器 tz_jrcfx.Drug()/tz_smyd.Drug()：选中时把库存 SmallDrugNumber/BagDrugNumber 同步到 MaimAmmo/Hid_MaimAmmo；仅 HP<100 且库存>0 允许进入 Fire，Fire 触发 isReloadFinish 后 HP += MainDamage，库存减一并回写弹药显示；库存为 0 且未播放 Fire 时切回副武器。
- DC 直接整数相加，90 血使用大药瓶可到 150 的边界必须保留；不得默默改成封顶 100。

### 2.1 UCF 现有能力
- 已找到 HealthData.Heal(int)（dump.cs HealthData TypeDefIndex 5140，IDA 地址 0x10AE44F0），但反编译在混淆 JUMPOUT 处未还原完，是否封顶、能否越过 maxHealth 保持 DC 行为未证实。
- WeaponData_Gun.ammoDamage 是伤害字段；直接把 20/60 当 ammoDamage 会走普通枪械伤害，不能作为药瓶实现。

### 2.2 拟新增 UCF 成员（提案，待用户批准，未实施）
| 类型 | 所在类 | 名称/签名 | 用途 |
| --- | --- | --- | --- |
| 字段 | WeaponData_Gun | int dcHealValue | 药瓶专用回复量20/60，与 ammoDamage 分离，避免普通枪械逻辑当伤害 |
| 方法 | HealthData | public int DcHealExact(int value, bool allowOverflow) | 仅当实测现有 Heal 会封顶或不能保留 DC 越界回复时启用，按 DC 原语义返回实际回复量 |

插件侧库存计数（小/大药瓶分开）与输入/使用完成 Hook 属于已批准 P3 的插件新增逻辑；不新增 UCF 字段也可承载库存状态。实施前仍需确认上述 UCF 成员是否获批。

## 3. 英雄级 WeaponFX 证据（DC 只读）
原始 7 个组件逐实例见 source/catalog/dc_weaponfx_raw.json；动画事件见 data/w05_fx_animation_events.json。

| 英雄级武器 | WeaponFX pid | ParticleRate | ParticleFX 所属物体 | Fx_0 | Fx_1 | Fx_2 | Kinfe_0 | Kinfe_1 |
| --- | ---: | ---: | --- | --- | --- | --- | --- | --- |
| M4A1-死神 | 10257 | 20 | Particle System (1) | — | — | — | — | — |
| 尼泊尔-屠龙 | 10279 | 0 | — | 屠龙Fx_1 | — | — | 屠龙Fx_2 | 屠龙Fx_3 |
| 沙漠之鹰-修罗 | 10315 | 10 | Particle System (2) | 沙漠之鹰-修罗Fx_2 | — | — | — | — |
| M4A1-雷神 | 10475 | 20 | Particle System | — | — | — | — | — |
| M4A1-千变 | 10479 | 50 | Particle System (1) | — | — | — | — | — |
| AK47-无影 | 10495 | 20 | Particle System | — | — | — | — | — |
| AK47-黑武士 | 10497 | 20 | Particle System (1) | — | — | — | — | — |

WeaponFX 反编译行为：All_hide/All_Display 控制 Fx_0..2 的 SetActive；Kinfe_hide_0 / Kinfe_hide_Display_0 控制 Kinfe_0；Kinfe_hide_1 / Kinfe_hide_Display_1 控制 Kinfe_1；ParticleFXAll_hide 把 ParticleFX.emissionRate 置 0；ParticleFXAll_Display 恢复为 ParticleRate。这些方法在 C# 中无脚本调用者，由旧 Legacy AnimationClip 的动画事件触发；W1+W4 改用 UCF 原生动画后不会自然重放这些事件，因此不能假定保底原生动画已还原专属特效。

### 3.1 特殊音效与标志边界
- 8 条 SpecialClip[0] 引用同一 AudioClip M4A1-S-Beast_GasEjection，由旧动画事件 Special_0 播放：M4A1-黑龙、M4A1-死神、M4A1-黑骑士、M4A1-雷神、M4A1-千变、M4A1-玫瑰精灵、AK47-无影、AK47-黑武士。
- 其中前 7 个带 WeaponFX 的武器不含 M4A1-黑龙/M4A1-黑骑士；反过来 M4A1-玫瑰精灵有 GasEjection 引用但不在 7 个 WeaponFX 中。W-05 回归必须按两边真实名单分别覆盖。
- DC isVVIP=true 有 24 条，只是展示/击杀样式标记，不等于 7 个特效组件，不能把 24 条全当英雄级特效完成。

### 3.2 拟新增 UCF 成员（提案，待用户批准，未实施）
| 类型 | 所在类 | 名称/签名 | 用途 |
| --- | --- | --- | --- |
| 字段 | WeaponData | public float dcFxEmissionRate | 保存每把英雄级 ParticleRate（0/10/20/50），供 Hide/Display 恢复；基类同时覆盖 WeaponData_Gun 与尼泊尔-屠龙使用的 WeaponData_Knife |
| 字段 | WeaponData | public string dcFxEventProfile | 只读配置键，指向插件内置的动作阶段时序表（由旧动画事件整理）；空串表示无专属 WeaponFX，GasEjection 可另按音频表处理 |

首选尽量把节点映射、事件时序表、GasEjection 表放在插件侧（P3 已批准插件新增函数/Hook）；若纯插件 Hook 实测足以驱动全部 7 个 WeaponFX，可申请不新增上述 UCF 成员。纯插件方案目前只是设计，尚未在游戏验证。任何 UCF 新增均须先获用户明确批准，本轮未改任何 UCF 类/程序集/元数据。

## 4. 验收口径（待实现后逐项实测）
- 药瓶：小/大瓶库存分开；HP=100 不可用；HP<100 可用；使用完成才回复并扣次数；小+20、大+60；越界回复按 DC 保留；库存0不可用并切回；切枪/复活/切图后计数不丢；不发射伤害弹。
- 英雄级：7 个 WeaponFX 逐把，按表核对专属粒子初始发射率、各动作阶段节点显隐/粒子开关、旧动画事件时序还原（可先录DC对照）、GasEjection 8 把触发；不能只截图有粒子即验收。
- 部署：所有 UCF 资产改动进 run/gamepatch 经控制台部署校验卸载；本轮没有任何实现/部署/实机验收。
