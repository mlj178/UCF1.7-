# W-02-武器素材批量导出与URP材质初建 执行记录

## 1. 基本信息

| 项 | 内容 |
| --- | --- |
| 日期 | 2026-12-16 |
| 执行人 | lead（DSH 代理） |
| 所属分组 | W组-枪械 |
| 任务编号与名称 | W-02 武器素材批量导出与 URP 材质初建 |
| 关联文档 | [08-迁移任务与进度表.md](../../08-迁移任务与进度表.md)、[07-Mod落位与控制台部署.md](../../07-Mod落位与控制台部署.md)、[w01_mapping.md](../../../../ucf_mod/dc/weapons/data/w01_mapping.md) |
| 任务状态 | **进行中**：素材导出/清单/哈希/音效/图标/URP参数初稿完成；Unity引擎内材质重建与预览未验收 |

## 2. 目标与前置检查

- 目标：从DC只读导出70条1PWeapon武器可见层级关联的模型/贴图/材质描述/音效/图标，统一英文ID命名，留清单与校验；生成URP材质初稿。
- W-01 已完成，源素材范围和字段已知。DC原版、UCF原版均只读；只在dc/weapons/source、data、unity写工程端文件，不写游戏目录。
- 工具：Python3.12.5、UnityPy1.25.4、Pillow12.1.1、fmod_toolkit/pyfmodex（解码DC FSB5成PCM WAV）。未启动Unity编辑器或游戏客户端。

## 3. 执行步骤

| 步骤 | 操作 | 命令 | 输入 | 输出 | 结果 |
| ---: | --- | --- | --- | --- | --- |
| 1 | 遍历70条武器根节点子树组件/引用，解析外部 sharedassets2/sharedassets1对象 | 临时探针 data/_probe_dc.py（只读，保留） | DC level2、sharedassets1/2.assets/resource | 实测材质/Mesh/贴图/音频/图标计数口径 | 成功，发现评估数字口径差异 |
| 2 | 批量导出材质描述、贴图PNG、Mesh OBJ、音效WAV、图标PNG并写清单 | `python source/scripts/export_weapon_assets.py` | 上项只读DC + W-01 raw JSON | source/textures 101、meshes124、materials96、audio94、icons186、source/catalog/dc_weapon_assets_inventory.json | 成功，skipped=0，约6秒 |
| 3 | Built-in描述符转URP参数/贴图绑定初稿与软件缩略图联系表 | `python source/scripts/build_w02_urp_drafts.py` | inventory/materials/textures | unity/URP_Materials/drafts/*.urp.json 96份、data/w02_urp_summary.json、unity/previews/texture_sheet_01..04.png | 参数初稿完成；未引擎导入 |
| 4 | 逐文件只读校验，登记DC/UCF基线哈希 | `python source/scripts/verify_w02.py` | 上述导出/初稿 | data/w02_baseline_hashes.json；OK输出 | 通过 |
| 5 | 人读清单与口径说明 | 写 data/w02_asset_inventory.md | inventory | 报告 | 完成 |

失败与修正：①首次Mesh内容去重按哈希找记录时索引错误（IndexError），改为哈希→记录对象映射后重跑成功；②初始音效只统计70条武器为93，读kick引用确认其SelectClip非空是VVIPHighKick_Attack，按评估94口径加入reference-only导出后94；③Python探针多次覆盖同一data/_probe_dc.py只是临时分析，最终实现以source/scripts为准。

## 4. 执行结果

| 类别 | 评估数字 | 本次实测 | 口径 |
| --- | ---: | ---: | --- |
| 材质源 | 95 | 96个Material对象/95个名称 | SMR+MeshRenderer引用；同名Object05存在2个不同pathID对象，均导出 |
| 贴图 | 99 | 101 | 材质 m_TexEnvs 直接引用的非空Texture2D按pathID去重，全部保存PNG |
| Mesh | 28 | 197个被引用对象→122份SMR内容+2份辅助件=124份不同OBJ；SMR名称去重28 | 评估为名字数，不等于数据份数；保全全部不同内容 |
| 音效 | 94 | 94 | 70武器引用93 + kick SelectClip VVIPHighKick_Attack 1条仅参考C-05，不算W组实现 |
| 图标Sprite | 未固定 | 186 | 70武器×3槽非空引用；sharedassets2 125、sharedassets1 61；覆盖185个不同名称 |

- 导出实际文件数：101 PNG贴图（23,989,936 B）、124 OBJ（31,551,739 B）、96 材质JSON、94 WAV、186图标PNG；inventory含每项来源、规格、SHA-256、使用武器/材质槽位。
- Mesh 28个名称对应SMR引用但每个武器常带独立pathID副本；相同OBJ内容已去重，重复pathID留在duplicate_pids和used_by；另导出2个MeshRenderer/MeshFilter辅助几何。详见 data/w02_asset_inventory.md §3。
- 音效、贴图、图标均实际打开校验：verify_w02逐项核对PNG尺寸、WAV channels/rate/frames/duration>0、OBJ有g/v/f、哈希一致；抽查texture_sheet_01缩略图正常（含武器皮肤贴图、光效、手雷等）。
- URP初稿：Lit 90、Unlit 1、Particles/Unlit 5；surface opaque87、transparent_fade3、transparent_premultiply1、transparent_additive5；警告 source_shader_name_empty 5、unmapped_texture_property:_DetailNormalMap 2。StandardSpecular的镜面/光滑通道到URP工作流只做初稿近似，未在Unity验证颜色/金属度/法线/透明效果。

### 未完成/遗留
- W-02尚未完成的验收项：未建立Unity 2020.3 URP中间工程、未把JSON初稿实际生成Unity材质资产、未在引擎预览或实机看枪模，材质正确性/光照/朝向/骨骼待W-03标定。
- 原始动画片段(187旧Legacy片段)只保留W-05事件证据，不在W-02导出主体范围；W1+W4用UCF原生动作。
- 评估中未跑通整枪接入；此任务只做导出与初稿，无任何武器已在游戏可用的声明。

## 5. 文件增删改记录

### 5.1 新增文件

| 路径（相对 dc/weapons） | 性质 | 数量/大小/校验 |
| --- | --- | --- |
| source/scripts/export_weapon_assets.py | 可重跑源脚本 | 只读DC，写source导出与inventory |
| source/scripts/build_w02_urp_drafts.py | 可重跑源脚本 | 写URP初稿、摘要、贴图联系表 |
| source/scripts/verify_w02.py | 只读验证脚本 | 通过；首次生成基线哈希 |
| source/textures/dc_tex_*.png | 原始贴图导出副本 | 101文件，SHA见inventory |
| source/meshes/dc_mesh_*.obj | DC Mesh导出副本 | 124文件，内容SHA/使用表见inventory |
| source/materials/dc_mat_*.json | Built-in材质源结构导出 | 96文件，SHA见inventory |
| source/audio/dc_sfx_*.wav | DC AudioClip PCM导出副本 | 94文件，来源偏移/SHA见inventory |
| source/icons/dc_icon_*.png | DC UI Sprite裁切导出副本 | 186文件，SHA见inventory |
| source/catalog/dc_weapon_assets_inventory.json | 总清单/校验基线 | 每项元数据/哈希 |
| data/w02_asset_inventory.md、w02_urp_summary.json | 人读清单/URP摘要 | 成果报告 |
| data/w02_baseline_hashes.json | DC/UCF关键原版文件只读基线 | 用于后续验证未改原版 |
| unity/URP_Materials/drafts/*.urp.json | URP材质初稿参数 | 96份，draft_unverified_in_unity |
| unity/previews/texture_sheet_01..04.png | 原贴图软件缩略联系表 | 4张，仅导出检查，非URP渲染 |

### 5.2 修改文件

| 路径 | 修改前 | 修改后 | 还原 |
| --- | --- | --- | --- |
| 08 W-02行及总览 | 未开始 | 进行中；总览按现状计进行中2 | 文本可还原 |
| 本组README、执行记录索引、dc/weapons/README.md、dc/MANIFEST.md、dc/README.md | 未写枪械状态 | 补枪械模块状态与W-02记录 | 文本可还原，不覆盖其他组行 |

### 5.3 删除文件
无。未删除任何文件；原始导出可重建，本次全部保留。

### 5.4 UCF 1.7 原版目录影响
无。只读基线哈希登记在data/w02_baseline_hashes.json；未写任何UCF/DC文件。

## 6. 验证
- `python source/scripts/verify_w02.py` 输出：OK: W-02 verified: materials 96 objects/95 names, textures 101, mesh contents124 from197 referenced objects/28 SMR names (+1 aux name), audio94 incl 1 kick reference-only, icons186, URP drafts96 software contact sheets4。
- 只读本模块脚本和源导出，不启动游戏，不代表游戏内显示或材质正常。

## 7. 复刻要点
- 在 dc/weapons 下依次运行：`python source/scripts/export_weapon_assets.py`、`python source/scripts/build_w02_urp_drafts.py`、`python source/scripts/verify_w02.py`。前置需Python依赖UnityPy/Pillow/pyfmodex已装。
- 大对象解析要用正确外部文件映射：raw fileID2→sharedassets2.assets，fileID4→sharedassets1.assets；不要把pathID当成本地对象。
- 下一步W-03：建立隔离测试副本（自建run/w_test，不用其他组run/c03_test），先真正生成URP材质并标定模型，再做样板枪。

## 8. 文档同步
- [x] 08 W-02标为进行中（未虚报验收）
- [ ] 06 未新增UCF成员，无需为W-02改字段清单；W-05设计另行登记
- [x] 本组执行记录索引已登记
