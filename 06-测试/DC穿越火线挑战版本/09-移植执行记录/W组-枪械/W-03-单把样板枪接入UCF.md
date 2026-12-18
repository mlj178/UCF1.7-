> **2026-12-16 后续指示：** 用户明确指出旧样板 M4A1-Pink 在 UCF 中已有，不符合“UCF 没有而 DC 有”的目标；已按要求删除自建 `run/w_test`（223文件/1,395,391,349 B），保留本记录与`docs/evidence`作历史失败教训（仅克隆了原生底壳，未真正迁入DC独有武器）。新样板等用户从候选确定后，在 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1` 按新路线执行。
## 0. 2026-12-16 最新续做：AWM-天龙（覆盖本节以前状态）

- 用户确认做 UCF 缺失的 DC `AWM-天龙`，并指定在实际目标 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1` 测试，旧 `run\w_test` 已按指示清除。
- 完整过程、命令、失败修复、备份哈希、证据和恢复方法见 [W-03-AWM-天龙-接入过程.md](../../../../ucf_mod/dc/weapons/docs/W-03-AWM-天龙-接入过程.md)。
- 实做结果：目标三资源写入独立 `AWM-TianLong`；原生 Barrett 底座克隆114对象，data25232（index5385、clip17、ammo120候选、ammoDamage2000、range保留1722）、SO_Item_Wpn27140及 ResourceManager `items/awm-tianlong`；目标实机仓库左侧背包显示 **AWM-天龙**。未替换DC模型/图标/音效，未进战斗验证。UCF/DC原版基线未动，目标原件备份在 `dc/weapons/patches_src/awm_tianlong/orig/`。

# W-03-单把样板枪接入UCF 执行记录（历史）

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-16（续做） |
| 执行人 | lead（DSH 代理） |
| 所属分组 | W组-枪械 |
| 任务编号与名称 | W-03 单把样板枪接入 UCF |
| 关联文档 | [08-迁移任务与进度表.md](../../08-迁移任务与进度表.md)、[06-新增字段与改动清单.md](../../06-新增字段与改动清单.md)、[07-Mod落位与控制台部署.md](../../07-Mod落位与控制台部署.md) |
| 任务状态 | **进行中（AWM-天龙）**：2026-12-16 用户确定 AWM-天龙。旧 M4A1-Pink w_test 原型已清除作废。已在用户指定实际目标注册独立 AWM-TianLong/显示AWM-天龙并写 DC 部分数值，目标仓库实测左侧背包显示；外观仍为原生 Barrett 底座，战斗进图仍被基线既有 AddPlayers 缺角色键阻断，未验收开火。详见 [AWM-天龙接入过程](../../../../ucf_mod/dc/weapons/docs/W-03-AWM-天龙-接入过程.md) |
