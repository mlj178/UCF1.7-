# 枪械模块（weapons）· W 组工程端

> 位置：06-测试/ucf_mod/dc/weapons/。本模块只放 DC 武器迁移的工程资料、导出素材、数据/脚本、URP初稿、打包源。最终可部署包尚未生成，未来必须留在 run/gamepatch 并由控制台部署。UCF/DC原版目录未被本模块写入。

## 1. 当前状态（2026-12-16）

| 任务 | 状态 | 已做成什么 | 还缺什么/边界 |
| --- | --- | --- | --- |
| W-01 映射 | **已完成** | DC level2 的71条WeaponItme原始字节、7个WeaponFX引用已完整提取；71条映射与12类缺口已生成并通过verify_w01。 | 映射只是设计数据，不等于实装。核心候选需W-03/W-04校准。 |
| W-02 导出与URP初稿 | **进行中** | 70条1PWeapon武器资源已批量导出：101贴图、96材质描述符(95不同名)、124份不同Mesh OBJ(197对象/28 SMR名+2辅助)、94 WAV(含kick 1条仅参考)、186图标与完整哈希清单；96份URP参数初稿和4张软件贴图联系表。 | 未在Unity建实际URP材质资产，未引擎预览/实机显示；核验中的计数口径差异见data/w02_asset_inventory.md。 |
| W-03 单枪样板 | **进行中** | 用户已选 **AWM-天龙**（UCF 无 AWM 型号）。旧 M4A1-Pink/`run/w_test` 原型已按用户要求清除作废。当前在用户指定实际目标 `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1` 写入独立 `AWM-TianLong`/显示 `AWM-天龙`：克隆原生 Barrett 底座、data25232（wpnIndex5385, clip17, ammo120候选, ammoDamage2000, range保留1722），注册 SO_Item_Wpn27140 + ResourceManager `items/awm-tianlong`；目标实机仓库左侧背包显示AWM-天龙。详见 docs/W-03-AWM-天龙-接入过程.md。 | 外观/图标/音效仍是原生Barrett底座，未替换DC AWM模型/URP；目标直接进战斗仍报与基线相同的 AddPlayers 缺键，第一人称/开火/换弹/命中未验证；未生成 W-06 补丁包。 |
| W-04 批量接入 | **未开始** | 无批量接入 | 单枪仅完成仓库注册/装备链路，战斗与DC外观未跑通，因此按用户先跑通再批量暂不开始。 |
| W-05 药瓶与英雄级特效 | **阻塞** | 设计已登记data/w05_design.md/.json与06 §4；旧动画事件时序证据data/w05_fx_animation_events.json。仅药瓶+7个WeaponFX；踢腿已归C-05不是W组。 | 拟新增4个UCF成员全部是提案，未写入任何UCF类/元数据/程序集；待用户明确批准，且W-03/W-04未完成；未实现100%还原。 |
| W-06 打包部署验收 | **未开始** | 原型仅在 run/w_test/game，未发布 | 无run/gamepatch武器包、无dc_weapons开关注册，控制台看不到本组新条目；隔离副本个人仓库已可见/可装备M4A1-DC01，但完整战斗未验。 |

## 2. 目录与文件分类

| 目录/文件 | 分类 | 内容与来源 | 是否必须保留/如何恢复 |
| --- | --- | --- | --- |
| source/textures/dc_tex_*.png | 原始素材的导出副本（可重建） | DC共享资产Texture2D按材质实际引用导出，101张，原名→英文ID见inventory。 | 可重生成；属于本任务交付源素材，建议保留导出副本及inventory。 |
| source/meshes/dc_mesh_*.obj | 原始素材的导出副本（可重建） | UnityPy从DC Mesh.export得OBJ，124个不同内容；不是Unity可编译资产，不含骨骼/动画/蒙皮重定向。 | 可重生成；建议保留以复现与后续建模。 |
| source/materials/dc_mat_*.json | 原始素材结构的导出副本（可重建） | DC Built-in材质属性/贴图引用/使用槽位，96个对象；不是可直接用的UCF材质二进制。 | 可重生成；建议保留。 |
| source/audio/dc_sfx_*.wav | 原始素材的导出副本（可重建） | DC AudioClip解码PCM WAV94条，含kick VVIPHighKick_Attack1条仅C-05参考。 | 可重生成；建议保留。 |
| source/icons/dc_icon_*.png | 原始素材的导出副本（可重建） | DC UI Sprite裁切186张，供后续UCF图尺寸重排，未写UCF图标。 | 可重生成；建议保留。 |
| source/catalog/dc_weaponitme_raw.json、dc_weaponfx_raw.json | 原始导出/数据基线 | 71条WeaponItme完整原始字段/PPtr摘要/raw_hex；7个WeaponFX原始引用。 | 校验与复现基线，必须保留。 |
| source/catalog/dc_weapon_assets_inventory.json | 数据/清单/哈希基线 | W-02所有导出文件的来源、规格、SHA-256、引用关系。 | 必须保留；由export_weapon_assets.py重写。 |
| source/scripts/*.py | 源文件/工具脚本（源码） | 导出、映射、URP初稿、校验、W-05事件证据等可重跑脚本。 | 必须保留，否则无法复现/校验。 |
| data/w01_mapping_71.json/.csv、w01_mapping.md、w01_gaps.json | 数据/成果文档 | W-01人读与机读映射及缺口（12类）。 | 文档为成果；json/csv/md可重生成但不要删。 |
| data/w02_asset_inventory.md、w02_urp_summary.json、w02_baseline_hashes.json | 数据/成果报告/基线 | W-02清单说明、URP初稿摘要、原版只读哈希。 | 建议保留；摘要可重生成，基线首次生成后保留。 |
| unity/URP_Materials/drafts/*.urp.json | 源数据/初稿（可重建） | 96份URP Lit/Unlit/Particles参数与贴图绑定初稿，draft_unverified_in_unity。 | 是初稿不是最终资产；可重建但保留以续做。 |
| unity/previews/texture_sheet_01..04.png | 中间检查预览（可重建） | Pillow联系表仅验证导出贴图能读，不是URP渲染/验收图。 | 可删除重生成；本次未删，非必须保留。 |
| data/reference_dc_decompiled/** | 参考副本（可重建） | dnSpy.Console反编译DC Assembly-CSharp的只读参考，供字段/行为取证；不是UCF源码，不编译进UCF。 | 可重新反编译；建议留存取证。 |
| data/_probe_dc.py、data/_probe_ucf.py | 中间/临时探针（可重建） | 开发时被多次覆盖的UnityPy探索脚本，不是正式工具。 | 可以删除但本次未删；不需恢复，正式逻辑在source/scripts。 |
| data/w05_design.md/.json、w05_fx_animation_events.json | 设计/取证数据 | W-05拟新增成员提案、药瓶/WeaponFX事实与旧动画事件。 | 必须保留供审批/后续实现；均未实施。 |
| patches_src/build/build_w03_clone.py | 源脚本 | 从只读基线构建隔离副本原型（sharedassets0/resources.assets/globalgamemanagers），可重跑 | 必须保留；只写自建w_test输出；不是最终包 |
| data/w03_build_summary.json、w03_ucf_inventory.json、docs/evidence/*.png | 数据/证据 | W-03克隆ID/哈希/数值；仓库/装备/对照截图 | 建议保留；截图可重截 |
| run/w_test/** | 中间隔离测试文件/对照 | 自建测试副本、截图、驱动脚本、基线对照 | 可重建，未删除；最终包不得放这里 |
| docs/ | 预留模块补充检查记录 | 本次详细报告已放data/*.md与执行记录；docs可留给后续Unity预览验收。 | 可保留空占位。 |

另：本次只在 06-测试/DC穿越火线挑战版本/09-移植执行记录/W组-枪械/ 更新6份任务记录、README和索引；同步06/08及dc/MANIFEST、dc/README。未删除任何文件（含临时探针）。

## 3. 复现与校验

在 06-测试/ucf_mod/dc/weapons 目录下使用Python3.12（已装UnityPy1.25.4、Pillow、numpy、etcpak、texture2ddecoder、fmod_toolkit/pyfmodex）：

~~~powershell
python source/scripts/export_dc_weapons.py
python source/scripts/build_w01_mapping.py
python source/scripts/verify_w01.py
python source/scripts/export_weapon_assets.py
python source/scripts/build_w02_urp_drafts.py
python source/scripts/verify_w02.py
python source/scripts/probe_w05_fx_events.py
python source/scripts/probe_ucf_readonly.py
~~~

- export_dc_weapons.py：只读DC，通过globalgamemanagers.assets脚本映射找WeaponItme(52)/WeaponFX(93)，解析原始字节写source/catalog两JSON。
- build_w01_mapping.py：读raw JSON和反编译WeaponFrame switch，写data/w01_*；verify_w01.py只读断言71条/模板分布/关键值/状态/缺口。
- export_weapon_assets.py：只读DC level2/sharedassets1/2，写source导出和inventory；build_w02_urp_drafts.py写unity初稿/软件预览；verify_w02.py逐文件校验哈希/规格并（首次）写基线哈希。
- probe_w05_fx_events.py、probe_ucf_readonly.py：只读取证，分别写data/w05_fx_animation_events.json、data/w03_ucf_inventory.json。
- 权威状态仍看 06-测试/DC穿越火线挑战版本/08-迁移任务与进度表.md；本模块及执行记录同步当前状态。

## 4. 成果数字与评估口径差异

- W-01：71原始=70武器+1kick；核心70=58核心枪械+7近战+3投掷；特殊药瓶2待W-05；kick1不算W组交付。核心枪械现有枚举候选 Rifle30/Sniper14/Pistol5/ShotGun4/MachineGun4/SubmachineGun1。
- W-02实测导出材质对象96（名称95，Object05两名两对象）、贴图101、音效94（其中kick的VVIPHighKick_Attack仅参考）、图标186。
- Mesh评估称28个，实为28个SMR引用名称；原版197个被引用对象导出内容去重后122份SMR OBJ+2份辅助MeshRenderer几何=124份全部导出，避免按名只留28份丢数据。
- URP初稿不是已导入材质：5个源Shader名为空、2个DetailNormalMap未映射到URP Lit，StandardSpecular→URP近似需在Unity视觉校准；原贴图软件预览正常仅说明导出可读。

## 5. 控制台/游戏现状与下一步

- 控制台：本组未改app、src、插件配置或部署包，现有控制台页面不含本组新武器/新开关/新包；已有其他组功能照旧。隔离副本的仓库/背包是游戏本体UI，不是控制台部署成果。
- 游戏（隔离副本run/w_test/game直启）：个人仓库武器页出现新增M4A1-DC01粉色卡片，可双击装入背包1并在大厅保留；但外观仍是原生粉枪，尚未观察到第一人称手持新枪/开火/换弹/击杀/回血/WeaponFX。直启进图异常在洁净基线同样复现，需先解决测试启动链路。
- 下一步顺序：①用可用启动链路（控制台正常启动/加载器）在隔离副本实机拿到M4A1-DC01第一人称画面，核对开火/换弹/命中/伤害80/备弹350；②用DC导出模型/URP材质/贴图/图标/音效替换原型外观；③单枪全流程跑通后再按映射批量W-04；④等待用户批准W-05拟新增UCF成员后实现药瓶/特效；⑤最终按07构建run/gamepatch包并控制台部署/校验/卸载验收。
