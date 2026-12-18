# 神秘营地地图资产导出清单（M-01）

生成时间：2026-12-16T18:33:01+08:00。来源：DC 原版只读 `level2`、`sharedassets2.assets`。所有哈希为 SHA-256。

## 1. 核对结果

| 项目 | 实测 | 说明 |
| --- | ---: | --- |
| 场景根节点下 GameObject | 27 | 含神秘营地根 |
| MeshFilter | 22 | 含内建/共用网格引用 |
| MeshRenderer | 19 | 含 inactive 对象原状 |
| 原始静态建筑网格导出 | 6 | 6 个 polySurface |
| 天空盒网格导出 | 1 | SkyModel 的 Box001 |
| 渲染器引用材质（去重） | 46 | 含 SpriteRenderer 的 Sprites-Default |
| 其中 MeshRenderer 材质 | 45 | 评估文档 45 个材质的口径 |
| 材质引用贴图（去重） | 42 | 导出为 PNG |
| 其中仅 MeshRenderer 材质引用 | 42 | 口径对照 |
| 光照贴图 | 8 | 4 组 light+dir |
| MeshCollider | 17 | 含未激活对象原状 |
| BoxCollider | 3 | 含 AddAmmo 触发器与隐藏挡板 |
| NPCpoint 子树节点 | 70 | 根+组+实际点位全列 |

输入基线：

| 文件 | 字节 | SHA-256 |
| --- | ---: | --- |
| `level2` | 1435356 | `52653642eaeb860a54cc907355099dfb853494bef43f05ec73bfc813a88881c2` |
| `sharedassets2.assets` | 71471000 | `6c7a743b2c7527c87b7441a425901fcd842c1449ce22b713d1aa14a659277a62` |

## 2. 原始网格

| 网格 | 类别 | 顶点 | 三角面 | 子网格/材质槽 | 导出文件 | 字节 | SHA-256 |
| --- | --- | ---: | ---: | ---: | --- | ---: | --- |
| `polySurface52` | static_building_mesh | 112 | 60 | 1 | `source/meshes/polySurface52.obj` | 10280 | `ce2dcc78e707d2120afa16fff25a0b9e79e6cc1a6e75838b32dd263a17d6dcf6` |
| `polySurface161` | static_building_mesh | 226 | 112 | 2 | `source/meshes/polySurface161.obj` | 27710 | `c6bf3b566800833fc2bd8ce5188c8f2d44b7d0ed41d230d12ec0dbf12022fcc6` |
| `polySurface171` | static_building_mesh | 72 | 60 | 1 | `source/meshes/polySurface171.obj` | 9282 | `28159124d2df96321f0ae3918054523ae224ea256f6596a587b984fb314fde63` |
| `polySurface172` | static_building_mesh | 16624 | 9591 | 37 | `source/meshes/polySurface172.obj` | 1983924 | `6300a344da71b0381e03eb8baa5e4fa10a9b4c4ad52b5e48e1f2f6b52c4bdb42` |
| `polySurface175` | static_building_mesh | 1016 | 576 | 5 | `source/meshes/polySurface175.obj` | 108791 | `6107759734ea55c3cef32bea24e104417e70e4d45b2a19841ce847d1da90825c` |
| `polySurface176` | static_building_mesh | 360 | 156 | 1 | `source/meshes/polySurface176.obj` | 33001 | `869cbef74d8de4a24c0c67d62b896309296e7d9cdfcad00badeddc51fbe6a29c` |
| `Box001` | skybox_mesh | 18 | 12 | 1 | `source/meshes/Box001.obj` | 2314 | `cd32f6be61ec2d3b38841814d11c4d506320f648ab40ecf136bf416f2612192a` |

每个网格的 `.mesh.json` 保留源 pathID、通道布局、子网格索引、材质槽、UV1/切线等原始数值；OBJ 的 `usemtl` 与清单记录材质槽名。

## 3. 材质与贴图

材质共 46 条（MeshRenderer 45，SpriteRenderer 额外 1）。Shader/颜色/浮点/贴图属性完整值见 `materials.json` 与 `materials.csv`。

| 材质 | PathID | Shader | 渲染器 | 引用贴图属性 |
| --- | ---: | --- | --- | --- |
| `AI_ATT_BL_Camp_4x1_3` | 138 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_ATT_BL_Camp_4x1_3 |
| `AI_att_Bare_01` | 139 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Bare_01 |
| `AI_att_Cliffs` | 140 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Cliffs |
| `AI_att_Ground_01` | 141 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Ground_01 |
| `AI_att_Ground_Basic_01` | 142 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Ground_Basic_01 |
| `AI_att_Ground_Basic_02` | 143 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Ground_Basic_02 |
| `AI_att_Scrap` | 144 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_Scrap |
| `AI_att_Various_02` | 145 | `Particle Alpha Blend` | MeshRenderer | _MainTex=ai_att_various_02out |
| `AI_att_add_02` | 146 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_add_02 |
| `AI_att_barn_2` | 147 | `Particle Alpha Blend` | MeshRenderer | _MainTex=AI_att_barn_2 |
| `AI_att_box_01` | 148 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_box_01 |
| `AI_att_capsule_01` | 149 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_capsule_01 |
| `AI_att_capsule_03` | 150 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_capsule_03 |
| `AI_att_floor` | 151 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_floor |
| `AI_att_light_01` | 152 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_light_01 |
| `AI_att_light_02` | 153 | `Mobile-Lightmap-Unlit` | MeshRenderer | _MainTex=AI_att_light_02 |
| `AI_att_tent_01` | 154 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_tent_01 |
| `AI_att_tent_02` | 155 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_tent_02 |
| `AI_att_tent_03` | 156 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_tent_03 |
| `AI_att_wall_01` | 157 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_01 |
| `AI_att_wall_04` | 158 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_04 |
| `AI_att_wall_05` | 159 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_05 |
| `AI_att_wall_08` | 160 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_08 |
| `AI_att_wall_09` | 161 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_09 |
| `AI_att_wall_10` | 162 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_10 |
| `AI_att_wall_11` | 163 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_11 |
| `AI_att_wall_12` | 164 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_12 |
| `AI_att_wall_14` | 165 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_14 |
| `AI_att_wall_16` | 166 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_16 |
| `AI_att_wall_17` | 167 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wall_17 |
| `AI_att_window_02` | 168 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_window_02 |
| `AI_att_window_03` | 169 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_window_03 |
| `AI_att_wood_01` | 170 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_01 |
| `AI_att_wood_02` | 171 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_02 |
| `AI_att_wood_03` | 172 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_03 |
| `AI_att_wood_04` | 173 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_04 |
| `AI_att_wood_05` | 174 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_05 |
| `AI_att_wood_06` | 175 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_wood_06 |
| `Default-Material` | 3 | `` | MeshRenderer | — |
| `Item_Supplybox_Ammo` | 176 | `Mobile-Diffuse` | MeshRenderer | _MainTex=Item_Supplybox_Ammo |
| `Material` | 181 | `Mobile-Lightmap-Unlit` | MeshRenderer | _MainTex=MiniMapDown |
| `MiniMap73 副本` | 177 | `Mobile-Lightmap-Unlit` | MeshRenderer | _MainTex=MiniMap73 副本 |
| `Sprites-Default` | 10754 | `Sprites-Default` | SpriteRenderer | — |
| `WaterMaterial` | 183 | `StandardSpecular` | MeshRenderer | — |
| `lambert2` | 178 | `Mobile-Diffuse` | MeshRenderer | _MainTex=AI_att_tent_02 |
| `毁灭都市sky` | 37 | `Mobile-Lightmap-Unlit` | MeshRenderer | _MainTex=西部荒野sky |

### 贴图 42 张

| 原名 | 尺寸 | 来源格式 | 导出文件 | 字节 | SHA-256 |
| --- | --- | ---: | --- | ---: | --- |
| `AI_ATT_BL_Camp_4x1_3` | 1024×256 | 12 | `source/textures/AI_ATT_BL_Camp_4x1_3.png` | 215001 | `2e6950886583ea4b6b7910707e81501d79260f797d1379a6d4ea601af53066c5` |
| `AI_att_Bare_01` | 512×512 | 12 | `source/textures/AI_att_Bare_01.png` | 348487 | `3be96f4c9e554f4d485e888ff577fe398b867c056b21399dc951204e8858f4b9` |
| `AI_att_Cliffs` | 512×512 | 12 | `source/textures/AI_att_Cliffs.png` | 425990 | `289923ae3e72d2ce0fff8dc0a43198bc309edd43515eea326121b849eb747e9b` |
| `AI_att_Ground_01` | 256×256 | 12 | `source/textures/AI_att_Ground_01.png` | 101010 | `f456d8d6a4783f23f26d096b2276e34830498efab09de9290132fea464b9640f` |
| `AI_att_Ground_Basic_01` | 256×256 | 12 | `source/textures/AI_att_Ground_Basic_01.png` | 102992 | `f3b0f466d9719803ec3b4d25039fb5c904755d7e19292c5813bb5f86cf257d2a` |
| `AI_att_Ground_Basic_02` | 256×256 | 12 | `source/textures/AI_att_Ground_Basic_02.png` | 100871 | `d85a9389bff20f9f95ce935d797ba97d6446c2f501dc52eddd78091e58b3130e` |
| `AI_att_Scrap` | 512×512 | 12 | `source/textures/AI_att_Scrap.png` | 405376 | `b9d0e66bc8b0ee43a1281e69bb64fc9550a88f9f7278df07f5a47f12200099f5` |
| `AI_att_add_02` | 512×512 | 12 | `source/textures/AI_att_add_02.png` | 288892 | `bfc637e882241e1dcdc949c95c9ce7a98a17e62921844835abf676f974c5d1b0` |
| `AI_att_barn_2` | 128×64 | 12 | `source/textures/AI_att_barn_2.png` | 4134 | `249ce4039f605a54871b689eb2a449c3edd7d1dbff4ff1b5c8b26598cb76c41d` |
| `AI_att_box_01` | 512×512 | 12 | `source/textures/AI_att_box_01.png` | 325374 | `cb657a0cf4a52ad55e5177031cdb0a004b51e3857bb2dba9124b1e8eddb892a4` |
| `AI_att_capsule_01` | 256×256 | 12 | `source/textures/AI_att_capsule_01.png` | 73440 | `de95fa8f873aa09e9d5c367e54bc0ffe3b09f6890888c3dbaa5d44b4e4da286f` |
| `AI_att_capsule_03` | 512×512 | 12 | `source/textures/AI_att_capsule_03.png` | 326709 | `cf72239fbf58d78d625e74f293e5d4f6f02c8f025f4572c117b6a3dd91fe5bd4` |
| `AI_att_floor` | 512×512 | 12 | `source/textures/AI_att_floor.png` | 368573 | `3ea0ed83e5d4ccae89dfdb554abd648c399ce0ea3ac96852f7690e6039ee349f` |
| `AI_att_light_01` | 128×128 | 12 | `source/textures/AI_att_light_01.png` | 20832 | `c2373d60b2dd032cb7fc7be7434e3a6609db0adcecdbe6b3075e9080bf5ded5a` |
| `AI_att_light_02` | 64×64 | 12 | `source/textures/AI_att_light_02.png` | 2629 | `40cd3347cfaed39a77e93a3438b4d6e1d18bb882f365825d4a9bb50c6730913b` |
| `AI_att_tent_01` | 256×256 | 12 | `source/textures/AI_att_tent_01.png` | 86472 | `415ff4f17677ad3e5cd94626f042bca73c641905f428fc6c17483cbeee5f245e` |
| `AI_att_tent_02` | 512×512 | 12 | `source/textures/AI_att_tent_02.png` | 293201 | `ce8f75e2c959d78054c24c6b3be0b9ff0babcfa70221cde2b45a83a60e97b11a` |
| `AI_att_tent_03` | 512×512 | 12 | `source/textures/AI_att_tent_03.png` | 304529 | `86ff21690ff46b9beb2ce5f6ab532a5099b532f13e8e27fbe261fe38b41ec99e` |
| `AI_att_wall_01` | 512×512 | 12 | `source/textures/AI_att_wall_01.png` | 367737 | `18caf89e7fbd53fd6241b0e370e8fbe5127426cdcc0e1b041fe18764e0295ca1` |
| `AI_att_wall_04` | 512×512 | 12 | `source/textures/AI_att_wall_04.png` | 330862 | `542b0298dd8453d4d579dfd2b9dab8692138f943a49aa27fc6031cffa805967d` |
| `AI_att_wall_05` | 512×512 | 12 | `source/textures/AI_att_wall_05.png` | 326360 | `5dcf3e0cdb07fbe9b4f880f56307e7befead8ac4e70559c459046953d642fa19` |
| `AI_att_wall_08` | 512×512 | 12 | `source/textures/AI_att_wall_08.png` | 348587 | `d685e853125f3d25b0419d0a58bfc4b87ca0d7474bb58015f675fd297bda5fbd` |
| `AI_att_wall_09` | 512×512 | 12 | `source/textures/AI_att_wall_09.png` | 360858 | `47bc88b143f33f2a950e36af96bed724ffeb75f47b386a2a19260803d9a728bd` |
| `AI_att_wall_10` | 512×512 | 12 | `source/textures/AI_att_wall_10.png` | 299174 | `a892640739274d627f867ef9344a3ca2802aea410aa690da0fcfc2d368ecd4a0` |
| `AI_att_wall_11` | 512×512 | 12 | `source/textures/AI_att_wall_11.png` | 312529 | `21257b7ef8b1da461ac8ce64abe34076d0d464985ccd073df31e8ee8e5100de7` |
| `AI_att_wall_12` | 512×512 | 12 | `source/textures/AI_att_wall_12.png` | 332955 | `7e27d01b005285f222c3e5361441c24128c97b03ae74f81c64560e0b7654723c` |
| `AI_att_wall_14` | 512×512 | 12 | `source/textures/AI_att_wall_14.png` | 356994 | `73728ddbfa9436aa9145b51945c5dd34008f2b5c9ee391bb39ee9d8767375d2d` |
| `AI_att_wall_16` | 512×512 | 12 | `source/textures/AI_att_wall_16.png` | 349351 | `4edb30eef5dfa28146218d1b22822d1437e6a6e6b98a8cee4df7be8f7521e4ce` |
| `AI_att_wall_17` | 512×512 | 12 | `source/textures/AI_att_wall_17.png` | 365608 | `4dd1f0cd0a27c761eed63a0d97369feb5dec4546d1bd6df9bbb949d0a5e91634` |
| `AI_att_window_02` | 128×64 | 12 | `source/textures/AI_att_window_02.png` | 10634 | `961054ce7befe8f51818d58176151a86d47346bc5d8df965dd4799505288843c` |
| `AI_att_window_03` | 256×256 | 12 | `source/textures/AI_att_window_03.png` | 66485 | `cda1ca92da271011029368bb181f65677ecf2efce22552128af61af663ae689c` |
| `AI_att_wood_01` | 512×512 | 12 | `source/textures/AI_att_wood_01.png` | 298091 | `df67d6b3397409dd66f95c0f4010e7024d3a287a9780bc7f199fad2e5e612ca6` |
| `AI_att_wood_02` | 512×512 | 12 | `source/textures/AI_att_wood_02.png` | 316071 | `fece0dfbf76bc2b1a3210d1271f137d11b5def92a3dacea85d52c036ce6a0de9` |
| `AI_att_wood_03` | 512×512 | 12 | `source/textures/AI_att_wood_03.png` | 268718 | `5d184d5f82ec5414cd7d31dd9668911d34387634e0ae717e51eb29d348e617a0` |
| `AI_att_wood_04` | 512×512 | 12 | `source/textures/AI_att_wood_04.png` | 351875 | `8f22b135755366bed5f97eb5eaabf08d31ba4c129f275e6b1d70f6c43ddb9f6d` |
| `AI_att_wood_05` | 512×512 | 12 | `source/textures/AI_att_wood_05.png` | 318751 | `9138549178282997bf625ea4732f7ee380c47dbf2fc8cd9599f5e30f80ea95a4` |
| `AI_att_wood_06` | 512×512 | 12 | `source/textures/AI_att_wood_06.png` | 324978 | `687135c97bdf2099fad26576d65671ef3099071d4904aab7d9651341e537febc` |
| `Item_Supplybox_Ammo` | 128×128 | 10 | `source/textures/Item_Supplybox_Ammo.png` | 18240 | `f1424653f774f4ed55e8daaa54da142982b5a790b167e6960ccf8b0e66262735` |
| `MiniMap73 副本` | 512×512 | 10 | `source/textures/MiniMap73 副本.png` | 130266 | `8873dc67735f291cd9e1ccb1b3d60405a2cb446762f96bf157dca16dafa916a4` |
| `MiniMapDown` | 256×256 | 10 | `source/textures/MiniMapDown.png` | 60236 | `fd9ab3df6e031656c4e214f948a5407f8f68ca884d5b2f23d4ed507dd80eaf1f` |
| `ai_att_various_02out` | 128×128 | 12 | `source/textures/ai_att_various_02out.png` | 17805 | `22763d66f19312cb6d529026aa3593967fefedc551ca735779c85430be1e787b` |
| `西部荒野sky` | 2048×256 | 10 | `source/textures/西部荒野sky.png` | 277991 | `158cfeb78c44796f4358d9e16f0c9961b4fa127804419a742652394b59bd2ef7` |

`SpriteRenderer` 的 `Sprites-Default` 额外引用 `MiniMapDown`，因此全渲染器材质口径为 42；仅统计 `MeshRenderer` 时为 45 个材质、42 张贴图。水/小地图等是否进最终新场景由 M-02 取舍。

## 4. 光照贴图

DC 5.3 烘焙贴图仅作原始素材与外观参考，不直接作为 Unity 2020 URP 运行时格式。

| 组 | 角色 | 原 Texture2D 名 | 尺寸 | 导出文件 | SHA-256 |
| ---: | --- | --- | --- | --- | --- |
| 0 | light | `Lightmap-0_comp_light` | 512×512 | `source/lightmaps/Lightmap-0_comp_light.png` | `f287c33e9c47e0ecd82cfd9cdf112baf7204841f09494da0eac288d2ac31cb89` |
| 0 | dir | `Lightmap-0_comp_dir` | 512×512 | `source/lightmaps/Lightmap-0_comp_dir.png` | `3c0243680690835355c0888f7d9e8a9f41f5e6bb7e6b1d4ff337f74d96f7dbe8` |
| 1 | light | `Lightmap-1_comp_light` | 512×512 | `source/lightmaps/Lightmap-1_comp_light.png` | `f3ad5f9bd911866a1b262c5ee0e14296f70d5603452424378393d3b0df44a85a` |
| 1 | dir | `Lightmap-1_comp_dir` | 512×512 | `source/lightmaps/Lightmap-1_comp_dir.png` | `989dc512a466c0a9bd8edd1724bdae8ae6862fd1aef5b19bcbdff7e020cda7df` |
| 2 | light | `Lightmap-2_comp_light` | 512×512 | `source/lightmaps/Lightmap-2_comp_light.png` | `d78957105a2bd5d2cad3dabc5109bcca8450b78c81d2bc88f27948802028a7b5` |
| 2 | dir | `Lightmap-2_comp_dir` | 512×512 | `source/lightmaps/Lightmap-2_comp_dir.png` | `c575a857f782549aae238eeff368bdb1eb3bcc8ab2abed437bed367705a5c87e` |
| 3 | light | `Lightmap-3_comp_light` | 512×512 | `source/lightmaps/Lightmap-3_comp_light.png` | `6b661d60268798917c3ec5d19bf3fe54a2958dbc5f8777bd68622b01af2ff69b` |
| 3 | dir | `Lightmap-3_comp_dir` | 512×512 | `source/lightmaps/Lightmap-3_comp_dir.png` | `0f2b3eda5638251ec56d755ab0d8e312aa080ff7ad2970b71da35b8c38c1c626` |

## 5. 碰撞体

完整变换和本地/世界数值见 `colliders.json`、`colliders.csv`。

| # | 节点 | 类型 | Enabled | Trigger | 层级激活 | 网格或本地尺寸 |
| ---: | --- | --- | --- | --- | --- | --- |
| 0 | `神秘营地/polySurface52` | MeshCollider | True | False | True | polySurface52 |
| 1 | `神秘营地/polySurface52/Quad` | MeshCollider | True | False | False | Quad |
| 2 | `神秘营地/polySurface52/Quad (1)` | MeshCollider | True | False | False | Quad |
| 3 | `神秘营地/polySurface161` | MeshCollider | True | False | True | polySurface161 |
| 4 | `神秘营地/polySurface171` | MeshCollider | True | False | True | polySurface171 |
| 5 | `神秘营地/polySurface172` | MeshCollider | True | False | True | polySurface172 |
| 6 | `神秘营地/polySurface175` | MeshCollider | True | False | True | polySurface175 |
| 7 | `神秘营地/polySurface176` | MeshCollider | True | False | True | polySurface176 |
| 8 | `神秘营地/AddAmmo` | BoxCollider | True | True | True | center=[0.0, 0.0, 0.0] size=[1.0, 1.0, 1.0] |
| 9 | `神秘营地/AddAmmo (1)` | BoxCollider | True | True | True | center=[0.0, 0.0, 0.0] size=[1.0, 1.0, 1.0] |
| 10 | `神秘营地/MinRadarQuadDown` | MeshCollider | True | False | True | Quad |
| 11 | `神秘营地/MinRadarQuadUp` | MeshCollider | True | False | True | Quad |
| 12 | `神秘营地/Quad` | MeshCollider | True | False | False | Quad |
| 13 | `神秘营地/Quad (1)` | MeshCollider | True | False | False | Quad |
| 14 | `神秘营地/Quad (2)` | MeshCollider | True | False | False | Quad |
| 15 | `神秘营地/Quad (3)` | MeshCollider | True | False | False | Quad |
| 16 | `神秘营地/Quad (4)` | MeshCollider | True | False | True | Quad |
| 17 | `神秘营地/Quad (5)` | MeshCollider | True | False | True | Quad |
| 18 | `神秘营地/Quad (6)` | MeshCollider | True | False | True | Quad |
| 19 | `神秘营地/Quad (7)` | BoxCollider | True | False | True | center=[0.0, 0.0, 0.0] size=[0.30000001, 1.0, 1.0] |

## 6. 坐标表

`npc_points.json`（精确机器可读）、`npc_points.csv`（Excel 可读）、`npc_points.md`（70 行人读表）。角色计数：`{"root_container": 1, "group_anchor": 10, "spawn_marker": 48, "supply_box_point": 3, "boss_point": 1, "shot_marker": 7}`。

## 7. 文件分类

- 原始素材导出副本：`dc/map/source/meshes/`、`source/textures/`、`source/lightmaps/`、`source/lighting/`，可由 `source/scripts/export_map_assets.py` 重建。
- 源文件/脚本：`source/scripts/export_map_assets.py`、`source/scripts/verify_map_assets.py`。
- 成果数据表：`dc/map/data/` 下 JSON/CSV/MD 与 `map_assets_inventory.json`。
- 中间产物：`source/scripts/probe_dc.py` 为导出前探查脚本，可保留供复盘；不参与运行与部署。
- 本次未删除任何文件；未写 UCF 原版或 DC 原版目录。
