# 13_Desert205沙漠灰205

- 新地图：沙漠灰205（团队模式列表第 4 项，位于椰岛之巅下面）；原版椰岛之巅保留。
- 开关：ucf_mod.json features.map_mexico205（控制台「插件开关 → 地图 → 加载沙漠灰205」）。
- 部署：控制台「部署」页点击一键部署，或 deploy_mod.py；只有开关打开才部署这个包。
- 2026-12-19 A1：4 张缺失 map2 贴图由本机 RF217.rez 找回并替换占位；ALPHA 透明遮罩不渲染只留碰撞；两张广告仍隐藏。
- 2026-12-19 B1：碰撞分成 STONE/METAL/WOOD/DIRT 四个 MeshCollider，场景 GameObject tag 分别为 20002/20001/20003/20000；用于恢复 UCF 弹孔类型。
- 文件：level12（61,980 B，SHA256 1c5927f1…）、sharedassets12.assets（2,515,132 B，c591edde…）、sharedassets12.assets.resS（4,227,800 B，a833c094…）、globalgamemanagers（e319a317…，未变）。
- 直接启动 UnityCrossFire.exe 时插件不加载，看不到沙漠灰205；必须从 UCF 控制台启动。

- 2026-12-19 17:40：新增 RF205_MINIMAP 512x512 俯视小地图并修正 MapManager minimap/origin/scale；路线指纹修复由插件 fda62283… 提供，路线 JSON 未变。

- 2026-12-19 20:30：天空从 6 Sided 立方贴图改为真实椭球穹顶 + 1024x512 重投影全景 + 双面自发光；资源已更新需重新部署。
