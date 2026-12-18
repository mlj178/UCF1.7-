# M-07G DC 原版怪物动画与关卡流程还原

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-17 |
| 所属分组 | M组-地图与挑战模式逻辑机制 |
| 任务编号与名称 | M-07G-DC 原版怪物蒙皮动画/状态机、30 轮出怪节奏与关卡 HUD 动画接入 |
| 任务状态 | 已完成本阶段代码与资源接入；音效、迷雾粒子、部分 Boss 技能与完整寻路仍待续 |
| 关联文档 | [M-07F-挑战模式HUD小地图与30轮玩法接入.md](M-07F-挑战模式HUD小地图与30轮玩法接入.md)、[08-迁移任务与进度表](../../08-迁移任务与进度表.md) |

## 2. DC 原版研究结论（本轮落地依据）

1. **进入挑战后的流程（tz_smyd.cs）**：初始 `Hour=30`；`WorldTime>=5` 且 `AllNPC` 子物体数（减占位 p）为 0 时触发 `LevelHelp((FroutLevel+1).ToString())`，显示 `LevelHelpUI` 并 `Invoke("LevelHelp_delayed", 7f)`；7 秒后关闭提示、按 `FroutLevel` 分支生成当轮怪物（第 30 轮分支为 `FroutLevel==29`），`FroutLevel++`。第 30 轮分支同时 `Invoke("CreateBoss_1", 5f)` 并置 `is30npc=true`；此后每 5 秒在 `Npc_Number<25` 时从 NPCpoint01~06 随机补 3 只次级 + 3 只迅捷。
2. **怪物动画与状态（tz_NPC.cs）**：原版为旧版 `Animation` 组件，`Idle` speed=3.5（巨锤兽 1.5），`Walk`/`Walk 1` speed=RunAniSpeed 并分两层，`Combo_1` speed=AttackAniTim_，`Hit`/`Dead01`/`Dead_Head`/`Boo` speed=3.5；出生后 `WaitingTime`（多为 3 秒，Boss 1.5 秒）内 NavMeshAgent 速度为 0；攻击时停步、在 `AttackTime_` 节点结算伤害；头部击杀用 `Dead_Head`，普通死亡用 `Dead01`，自爆幽灵用 `Boo`。
3. **怪物差异逻辑**：次级/迅捷/红色/大队长/迷雾为近战追走 `Combo_1`；次级狙击手原地 `ShotIdle` 并周期射击；隐形幽灵行走时材质 alpha 80、待机/攻击时恢复 255；自爆幽灵靠近后置 HP=0、播放 `Boo` 并在 `AttackTime_` 后爆炸伤害；绿色巨人每 8~14 秒暴走 6 秒，移速 +7、`Walk` 速度改 5；巨锤兽在 `Combo_1`/`Skill_1` 间轮换且每 10 秒插入 `Skill_2`。
4. **关卡与 HUD 动画**：`LevelHelpUI`（Animator `LevelHelpStay`）回合提示 7 秒弹出；`GobAni`（GoBallistic UI）状态 `014/015/016` 表示技能蓄满/未满/激活；`MainCamera`（Animator）状态 `018/019` 表示技能开启/关闭全屏效果；F 技能激活期间 `DamageRate=1/20`、`Go_ballistic` 以 0.07/s 消耗；E 填充弹药需按住 1 秒；死亡按命数 3 秒/0 命 60 秒复活。
5. **原版资源**：用 AssetRipper 2.0 载入 DC 目录并导出 Unity 工程（`patches_src/build/dc_assetripper_export`），原怪 prefab 包含完整骨骼、SkinnedMeshRenderer、旧版 Animation 与动画片段；此前 M-03 只导出了静态度网格，导致纸片感。

## 3. 本轮实现

1. **真实动画资源包**：`M07AnimatedBundleBuild.cs` 读取导出的 11 个怪物 prefab，保留骨骼与 SkinnedMeshRenderer，赋值 M-03 预览材质，按原版 `Idle/Walk/Walk 1/Combo_1/Hit/Dead01/Dead_Head/Boo/ShotIdle/Skill_1/Skill_2` 规范化克隆 79 个动画片段，移除调试碰撞/脚本，强制 Default 层（原 DC prefab 在 Layer 9，UCF 主相机会剔除），按原尺寸归一化到 1.85m（Boss 2.8m）并足底落地。
   - 产物：`patches_src/build/m07_challenge_anim/dc_challenge_anim.unity3d`（5,285,461 B，SHA-256 `71278BAC…594FF`），场景 `DC_ChallengeAnimated`，模板 `DC_Anim_0..10` 与 `DC_Box_0/1`。
2. **运行时动画状态机**：插件载入 `DC_ChallengeAnim.unity3d`，实例化 `DC_Anim_i` 后通过 `Component.GetComponentInChildren(Type,bool)` 取 `Animation`，按 DC 速度调用 `Animation.Play(name)` 与 `AnimationState.speed`；按状态播放 Idle/Walk/Combo_1/Hit/Dead01/Dead_Head/Boo/ShotIdle/Skill_1/Skill_2，循环片段按时长重播；死亡保留尸体动画后再回收，自爆使用 Boo 蓄爆。
3. **怪物行为补全**：3 秒出生等待；近战靠近—停步—攻击前摇后结算；狙击手原地 ShotIdle 周期射击；自爆幽灵 2 秒 Boo 引爆；隐形幽灵行走压暗材质、攻击/受击恢复；绿色巨人 8~14 秒暴走加速 6 秒；巨锤兽轮换 Combo_1/Skill_1 并每 10 秒 Skill_2。
4. **回合与关卡节奏**：改为 DC `LevelHelp` 流程：每轮开始前 7 秒倒计时提示（自动验证 200ms），提示结束生成当轮 877 怪表对应动作与补给箱；第 30 轮 5 秒后 Boss 到场；存活 <25 时 5 秒补 6 只；Boss 击杀触发胜利结算与 R 重开。
5. **HUD/关卡动画**：新增入场黑屏渐隐、回合提示缩放/淡入淡出、F 技能激活全屏蓝色脉冲遮罩与底部技能槽进度条；此前的 DC 小地图、挑战 HUD、B 背包兼容保持。

## 4. 验证与产物

- 快速实机检查：出现带骨骼动画的 DC 怪物奔跑/攻击姿态（非 T 姿态纸片），玩家受击、击杀计分、F 技能槽充能同步；自动整局（`UCF_DC_AUTOPLAY=1`）30 轮 + Boss + 胜利结算跑通，无崩溃。
- 新资源包已部署到 `run/gamepatch/12_DC神秘营地挑战模式/UnityCrossFire_Data/DC/DC_ChallengeAnim.unity3d`、隔离副本与目标 `UnityCrossFire_Data/DC/`；`patch.json` 已登记并保留旧静态包作回退。
- 生产插件：`run/build/ucf_mod-20261217-2144-anim.dll`（970,606 B，SHA-256 `A3A0F94BEA8F15EB4A739FEC6DBE791D38E25830CC45511619B6DE7041C5B40B`），已同步 `run/build/ucf_mod.dll` 与 `build.json`。
- 证据：`dc/map/data/evidence/m07g_animated_monsters.png`、`dc/map/docs/evidence/m07g_anim_smoke_dc.log`。

## 5. 已知边界（下一阶段继续）

- 隐形幽灵为材质压暗近似（原版 alpha 80 半透明未接透明混合）；迷雾幽灵的 `迷雾FX` 粒子、全怪攻击/死亡/脚步音效未导入；Boss 的音效、BanMove 4 秒定身、技能独立伤害/范围未按原版完全复刻。
- 怪物移动仍为直线趋近玩家，未接 A* 寻路；攻击命中以计时结算，未逐帧对齐动作事件帧；Walk 与 Walk 1 未做双层混合，仅播 Walk。
- 关卡 HUD 动画为插件等效实现（倒计时/入场/技能脉冲/技能条），未直接复用原版 UI Animator 控制器；`SkyModel` 等场景装饰未导入。
