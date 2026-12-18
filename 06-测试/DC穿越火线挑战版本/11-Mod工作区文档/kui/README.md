# 葵模块（kui）归档文档

> 位置：`06-测试\ucf_mod\dc\kui\`。2026-12-16 用户决定归档，2026-12-17 进一步要求恢复全部 DC 葵相关代码与 UCF 文件改动、只保留文档。

## 当前状态

- 本目录只保留文档：本说明与空的 `docs\.gitkeep`；原 `source\`、`data\`、`unity\`、`patches_src\` 已全部删除，不再包含葵的素材、脚本、Unity 工程或构建脚本。
- 共享插件中的葵代码已移除：删除 `src\dc_kick.c`，并从 `src\plugin.c`、`src\navfix.c`、`src\ucf.h`、`app\tools\build.ps1` 撤回 C-05 插入项（保留其他模块 `dc_challenge` 等工作）；清理后的共享插件已重新编译部署。
- 隔离测试副本 `run\c03_test\game\UnityCrossFire_Data\` 的 5 个数据文件已恢复为 UCF 1.7.1 原版基线文件；测试副本的旧 `winhttp.dll` 引导代理已恢复，葵专属 `kick_frames.bin`、`kick_tex.rgba`、`启动葵测试版.cmd` 及 `ucf_mod.json` 中的 `dc_kui_kick`/`kui_only` 已移除，测试副本 `ucf_mod.dll` 为清理后的重新构建版本。
- `dc\runtime\` 运行日志与说明、`dc\archive\` 归档副本/压缩包、`run\c03_work\` 备份及葵专属临时构建产物已删除。
- 未解决的 C-03/C-05 问题记录仍保留在 [C-03-C-05-归档问题记录.md](../../../DC穿越火线挑战版本/09-移植执行记录/C组-人物-葵/C-03-C-05-归档问题记录.md)，C-03/C-05 执行记录与进度表也保留为文档。
- 原 UCF 1.7 只读基线和 UCF 1.7 原生安装目录没有被本次写入（详见归档问题记录中的原版核查）。

