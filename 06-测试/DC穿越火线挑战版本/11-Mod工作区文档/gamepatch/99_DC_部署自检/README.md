# 99_DC_部署自检

DC mod 部署链路自检包。

- 目的：验证控制台「部署」页同一套 `deploy_mod.py` + `gamepatch` 机制可以识别补丁包、部署新增文件、校验哈希并卸载还原。
- 目标文件：`UnityCrossFire_Data/dc_mod_selftest.txt`，是新增文件（`orig: null`），不覆盖任何 UCF 原版文件。
- 开关：`dc_selftest`，默认关闭；需要单独启用（或 `--all-packs`）才会部署。
- 该文件是测试标记，可安全删除；正式 mod 内容不使用这个文件。
