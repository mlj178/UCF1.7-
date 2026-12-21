RF205 沙漠灰迁移 · 成果文件说明（新架构）

保留原版 UCF1.7 全部地图；新增地图经 ucf_mod 控制台插件注入并部署：
1. 工作区游戏端备份母本：output\game\UnityCrossFire_Data\{level12, sharedassets12.assets, sharedassets12.assets.resS, globalgamemanagers}
2. ucf_mod 部署包：06-测试\ucf_mod\run\gamepatch\13_Desert205沙漠灰205\（patch.json + 上述 4 个文件 + orig 原版 globalgamemanagers）
3. 首次/更新使用：在 ucf_mod 控制台「部署与测试 → 部署」点击一键部署（本次更新会写 level12、sharedassets12.assets、sharedassets12.assets.resS 三个文件；globalgamemanagers 不变）。
4. 部署后从控制台“开始游戏”；团队模式地图下拉第 4 项“沙漠灰205”，位于椰岛之巅下面。
5. 本次 A1 找回 4 张 map2 贴图（italy_obj_box_001-1, sbox_01, sbox_02, tboxtop），替换紫色占位；ALPHA 为透明遮罩，改为不渲染只留碰撞；两张广告仍隐藏。
6. 本次 B1 将碰撞拆成 STONE/METAL/WOOD/DIRT 四个带正确 tag 的 MeshCollider；进入游戏后请重点检查弹痕类型/是否出现，以及紫色占位是否消失。
6b. 2026-12-19 17:40 修正：新增 512x512 RF205_MINIMAP 俯视小地图并改 MapManager.minimap/origin(0,0,0)/2.30px/m（替换继承的死亡擂台图）。新 level12 SHA ba21d6de…、assets 3fe90453…、resS e239d64f…；需重新点一键部署写三份资源。插件更新为 fda62283…（修复路线指纹识别、避免重复加人机）。
7. 直接双击 UnityCrossFire.exe 不会出现沙漠灰205；详细见项目文档 04-进度与测试.md、07-问题记录.md。

8. 2026-12-19 20:30 天空罩修正：改用真实椭球穹顶网格（Rx440/Ry260/Rz380, 中心Y=8）+ 六面 EagleSky 重投影的 1024x512 全景 + 双面自发光材质，替代六面立方天空观感。新 level12 SHA 1c5927f1…、sharedassets12.assets 2,515,132 B/c591edde…、resS 4,227,800 B/a833c094…；请再次一键部署写三份文件。
