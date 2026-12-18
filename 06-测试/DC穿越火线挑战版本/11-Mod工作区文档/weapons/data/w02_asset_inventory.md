# W-02 武器素材导出清单（DC → ucf_mod 工程端）

> 机器可读清单：[source/catalog/dc_weapon_assets_inventory.json](../source/catalog/dc_weapon_assets_inventory.json)，含每个导出文件的 DC 对象名、pathID、规格、SHA-256、使用武器/材质/槽位。URP 初稿摘要见 [w02_urp_summary.json](w02_urp_summary.json)。

## 1. 口径与实测数量

W-02 范围是 DC 原版 level2 场景 1PWeapon 下 70 个武器条目的可见层级（主53、副7、近战7、投掷3）。kick 的可见层级与材质不导出；它的唯一音效 VVIPHighKick_Attack 作为 94 条全记录音频清单中的 reference-only 项导出，供 C-05 参考，不算 W 组实现。DC 与 UCF 游戏目录全程只读。

| 类别 | 评估文档数字 | 本次实测导出 | 说明 |
| --- | ---: | ---: | --- |
| 材质源 | 95 | 96 个 Material 对象（95 个不同名称） | SMR+MeshRenderer 引用；同名 Object05 有 2 个不同 pathID 的对象，按对象分别导出，所以对象数 96、名称数 95 |
| 贴图 Texture2D | 99 | 101 | 96 个材质描述符 m_TexEnvs 直接引用的全部非空 Texture2D，逐 pathID 去重；含部分特效/自发光材质贴图，是完整超集 |
| Mesh（枪身/手臂等） | 28 | 197 个被引用 Mesh 对象 → 122 个 SMR 内容 + 2 个辅助 MeshRenderer Mesh = 124 个不同 OBJ | SMR 引用的 Mesh 名称去重正好 28；但对象 pathID 197 个，导出 OBJ 内容哈希去重后 122 个；另有 2 个 MeshRenderer/MeshFilter 辅助网格也导出。详见 §3 |
| 音效 AudioClip | 94 | 94 | 71 条原始记录全部槽位非空引用去重；70 条武器引用 93 条 + kick 的 SelectClip 引用 VVIPHighKick_Attack 1 条（reference-only） |
| 图标/UI Sprite | 未固定 | 186 个唯一 Sprite PNG | 70 条武器 × SelectAnimationUI/SelectDownUI/BAGWeaponUI 的非空引用；sharedassets2 125 + sharedassets1 61；覆盖 185 个不同原名（1 个同名不同对象）；同时记录每张被哪些武器槽位使用 |

所有类别 skipped=0；PNG/WAV/OBJ/JSON 全部可由 source/scripts/export_weapon_assets.py 重生成，校验脚本 verify_w02.py 逐文件核对大小/哈希/尺寸/音频参数。

## 2. 统一命名（ASCII 稳定 ID）

- 原始名保留在清单 dc_object；文件名用类别+原 pathID+ASCII slug，避免中文/空格/同名副本冲突，后续 URP 工程可据此回溯。
- 贴图：source/textures/dc_tex_<pid4>_<slug>.png；例如 pid473 Arm兰GR → dc_tex_0473_arm_gr.png。
- 材质源：source/materials/dc_mat_<pid4>.json 是 Unity 5.3 Built-in Material 的只读结构描述（shader pathID、颜色/浮点/贴图属性/使用槽位），不是可直接进 UCF 的二进制资产。
- 网格：source/meshes/dc_mesh_<pid4>_<slug>_<contenthash10>.obj；相同 OBJ 内容的重复对象只留一份，其余 pathID 记录在 duplicate_pids 与使用表。
- 音效：source/audio/dc_sfx_<pid4>_<slug>.wav（PCM WAV，原始 FSB5 偏移/大小/哈希也登记）。
- 图标：source/icons/dc_icon_<pid5>_<slug>.png（按 Sprite atlas 贴图与 m_Rect 裁切）。

## 3. Mesh 计数差异的实测解释

评估文档的「28 个 Mesh」等于 SkinnedMeshRenderer 所引用外部 Mesh 的 m_Name 去重数量：smdimport001..004、smdimport（多套）、smdimport_0..4、smdimport005 及枪身专属名称等，实为 28 个名字。
但原版每个武器并不是都引用同一个 pathID：197 个被引用的 sharedassets2 Mesh 对象中，195 个由 SMR 引用、2 个由 MeshRenderer/MeshFilter 辅助件引用；按 UnityPy Mesh.export 完整 OBJ 文本 SHA-256 去重，SMR 内有 122 份不同几何/权重导出内容，加辅助件共 124 份。
同名副本大量存在且部分内容相同（例如 smdimport004 有 19 个对象导出同一内容），因此只导出 28 份按名代表会丢失大量武器专属几何。W-02 选择保住全部 124 份内容，不把评估口径的 28 当作只有 28 份数据。来源对象、重复关系、作用武器全部在 inventory 中，未删减。

## 4. 音效与特殊素材

- 94 条 WAV 全部来自原版 AudioClip 的 FSB5 资源块，经 fmod_toolkit/pyfmodex 解码，逐条校验 WAV 格式、时长和哈希；槽位包括开火、切枪、换弹分段、近战、英雄级 GasEjection 及药瓶音效。
- SpecialClip 仅 M4A1-S-Beast_GasEjection 一条，被 8 把武器引用（含 M4A1-黑龙、M4A1-玫瑰精灵等非 7 个 WeaponFX 组件名单的武器），W-05 设计已单独登记。
- kick 的 VVIPHighKick_Attack 在 source/audio 中同名原对象导出，只供 C-05 复用参考；未实现踢腿、未写任何游戏目录。

## 5. URP 材质初稿状态

- 已将 96 个 Built-in 材质描述符转换为 unity/URP_Materials/drafts/*.urp.json：URP Lit 90、URP Unlit 1、URP Particles/Unlit 5；表面 opaque 87、transparent_fade 3、transparent_premultiply 1、transparent_additive 5。
- 这是参数/贴图绑定初稿，状态 draft_unverified_in_unity；没有在 UCF 或 Unity 引擎里导入、编译、渲染或实机预览。原版 StandardSpecular 的镜面/光滑打包图如何转 URP 金属度/光滑度通道、5 个空 Shader 名材质、2 个 DetailNormalMap 属性仍需 Unity 中人工/脚本校验。
- unity/previews/texture_sheet_01..04.png 只是已导出原贴图的软件缩略图联系表，供肉眼检查导出完整性，不是 URP 材质预览，不应当作材质验收。
- 因此 W-02 状态为进行中：导出/哈希/音效/图标/材质参数初稿完成，引擎内 URP 材质预览尚未验收。

## 6. 复现与文件性质

在 06-测试/ucf_mod/dc/weapons 下执行 python source/scripts/export_weapon_assets.py → python source/scripts/build_w02_urp_drafts.py → python source/scripts/verify_w02.py。export 脚本只读 DC 并重写 source 导出与 inventory；build_w02_urp_drafts 只写 unity 初稿和 data 摘要；verify_w02 只读校验并记录基线哈希。
source/textures、meshes、materials、audio、icons 是文字意义上的原始素材副本/结构导出（可重建）；data 中清单/摘要和 unity 中初稿是成果文档；unity/previews 是中间预览；原始导出可删除重生成但本次未删。
