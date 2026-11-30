# UCF 插件 · 部署与直读总览

> 一句话：游戏目录只放"必须有的文件"（加载器 + 本体补丁），插件、配置、日志、路点、地图数据全在工程端。

---

## 一、两种目录，别搞混

| | 位置 | 放什么 | 进 git |
|---|---|---|---|
| **工程端** | `06-测试\ucf_mod` | `app/ src/ data/ run/ log/ docs/` | ✅（run/build、run/runtime、run/deploy_backup、log 除外） |
| **游戏目录** | `D:\...\UnityCrossFire1.7.1\` | `winhttp.dll`、`winhttp_orig.dll`、`UnityCrossFire_Data` 里的本体补丁 | ❌ |

2026-11-25 起**游戏目录不再有 `ucf_mod\`**：没有插件 dll、没有 `ucf_mod.json`、没有 README、没有部署清单、没有备份目录。

---

## 二、一键部署到底做什么

控制台「部署」页 / 命令行 `deploy_mod.py` 只铺两类"游戏目录必须有的文件"：

1. **加载器**：`winhttp.dll` + `winhttp_orig.dll`
   - 游戏只会从自己目录加载 `winhttp.dll`；这个 52 KB 代理只负责读 `UCF_MOD_DLL` 并把工程端的插件拉进来。
2. **游戏本体补丁**：`run\gamepatch\<包>\patch.json` 里登记的文件
   - 例如 `10_Nano30_Storm飓风危城` 的 `UnityCrossFire_Data/level9`。

### 为什么要部署

游戏启动后只认自己目录里的东西，所以有两件事只能在游戏目录完成：

1. **让插件进得来**。游戏启动时会去自己目录找 `winhttp.dll`，别处它不看。想让它顺手把插件拉进进程，加载器就得放在这里。
2. **让人机生得出来**。`level9` 是磁盘上的场景文件，游戏启动时从它读地图。那 5 个 UI 对象开还是关，得提前写进文件；进了游戏再改已经来不及。

除此之外都不用搬。插件本体、配置、路点、标记都在工程端，控制台启动时用几个环境变量告诉插件去哪里读。好处是改工程端的数据立刻生效，不用重新部署。只有两种情况才需要再点一次部署：换了游戏目录，或者游戏被重装、`level9` 被覆盖回原版。

### 具体是哪三个文件

| 文件 | 来源 | 大小 | 作用 | 不部署的后果 |
|---|---|---|---|---|
| `winhttp.dll` | `run\payload\winhttp.dll` | 50,984 B | 代理加载器。游戏自己会 `LoadLibrary("winhttp.dll")`，这个同名 DLL 抢先被加载，读 `UCF_MOD_DLL` 把工程端的 `ucf_mod.dll` 拉进进程 | 插件完全不加载，隐藏地图不出现、没有任何编辑功能 |
| `winhttp_orig.dll` | 本机 `C:\Windows\SysWOW64\winhttp.dll` 的副本 | 958,632 B（2026-11-25 那份） | 转发目标。加载器把 92 个 winhttp 导出函数原样转给它，游戏照常联网、毫无察觉 | 一开房间就崩，因为 winhttp 的所有函数都没有实现 |
| `UnityCrossFire_Data\level9` | `run\gamepatch\10_Nano30_Storm飓风危城\` | 192,144 B | 飓风危城场景文件，6 个字节被改过（见第八节） | 进图后人机数量 0（`probe: bots=0`） |

### 写到哪里

以 `D:\BaiduNetdiskDownload\UnityCrossFire1.7.1\UnityCrossFire1.7.1\` 为例：

```text
UnityCrossFire1.7.1\
├─ winhttp.dll                    ← 部署写入
├─ winhttp_orig.dll               ← 部署写入
├─ UnityCrossFire.exe
└─ UnityCrossFire_Data\
   ├─ level9                      ← 部署写入
   ├─ GameAssembly.dll            ← 不碰
   └─ globalgamemanagers          ← 不碰
```

### 部署做的和没做的（以飓风危城为例）

| 你能看到的东西 | 谁做的 | 落在哪 |
|---|---|---|
| 「多人终结者」下拉里出现飓风危城 | 插件 `plugin.c` 往 `UI_GameRoom.mapDatas` 追加一条 `{Nano30_Storm, 隐藏地图 暴风}` | 进程内存，不写盘 |
| 这张图归在「多人生化」组 | `ucf_mod.json` 的 `game_mode: 6`，插件只往 `gameMode == 6` 那个 `MapAsset` 里塞 | 进程内存 |
| 进图有人机 | `level9` 补丁，就是上面那 6 个字节 | 游戏文件 |
| 人机有路可走 | 插件 `navfix.c` 扫地面铺路点 / 挂离线烘焙的可走面 | 进程内存 + `data/maps/10_Nano30_Storm飓风危城/edit/` |
| 60 个出生点 | `level9` 场景自带，原生数据 | 游戏文件，部署不改 |
| 25 个补给箱 | `level9` 场景自带 `pointDic` 的 `SupplyBox`，原生数据 | 游戏文件，部署不改 |
| 背包（武器背包界面） | `level9` 场景里带 `HUD_Bag` / `BagID` 对象，进图后由游戏自己的 Nano HUD 显示 | 游戏文件，部署不改 |
| 地图能玩、有地形 | `level9` 场景本身，383 个 GameObject | 游戏文件，部署不改 |

一句话：部署只负责让「插件进得来」和「人机生得出」两件事。地图内容、出生点、补给箱、背包，都是 `level9` 这个场景文件自带的；模式归属和选中入口是插件运行时塞的。

### 状态

| 字样 | 意思 | 部署动作 |
|---|---|---|
| 一致 | 已经是目标文件 | 跳过 |
| 原版 | 哈希等于 patch.json 的 `orig.sha256`（或是已知旧加载器） | 备份 → 覆盖 → 写后校验 |
| 新增 | 目标不存在，且 patch.json 的 `orig` 为 null | 直接写入 |
| 缺失 | 目标不存在，但 patch.json 要求有原版 | **拒绝**（先找原版文件） |
| 冲突 | 既不是原版，也不是我们的补丁 | **拒绝**，零写入 |
| 已禁用 | 该地图开关没开 | 跳过；要铺加 `--all-packs` |

### 备份 / 清单 / 卸载

- 覆盖前备份：`run\deploy_backup\<game_id>\<时间>\<相对路径>`
- 部署清单：`run\runtime\deploy\<game_id>.json`
- 卸载：按清单还原（优先现场备份，其次 `patch.json` 的 `orig_file` 包内原件），新增文件删除；
- **都不写游戏目录**。

---

## 三、启动时从工程端直读

控制台「开始游戏」注入：

```text
UCF_MOD=1
UCF_MOD_DLL=<工程>\run\build\ucf_mod.dll
UCF_MOD_DIR=<工程>\run\runtime
UCF_LOG_DIR=<工程>\log
UCF_MARKERS_DIR=<工程>\data\navdata\dev\markers
UCF_EXPORT_DIR=<工程>\data\navdata\dev\vis
UCF_PACK_DIR=<工程>\data\navdata\dev\packs
```

插件启动日志第一行会写明：

```text
log: dir=...\log env=1 fallback=0 mod=...\run\runtime
```

- `mod=` 必须是工程端 `run\runtime`；
- 游戏目录不出现 `ucf_mod\`；
- 直接双击 `UnityCrossFire.exe`：没有 `UCF_MOD` 通行证，加载器什么都不做，等于原版；
- 加载器载入失败只写 `%TEMP%\ucf_mod_proxy.log`，不往游戏目录写日志。

---

## 四、会往游戏目录里放什么

| 文件 | 说明 |
|---|---|
| `winhttp.dll` | 代理加载器；没有它插件不会被加载 |
| `winhttp_orig.dll` | 系统自带 winhttp 的副本，从本机取 |
| `UnityCrossFire_Data\level9` 等 | `run\gamepatch` 登记的本体补丁（按开关部署） |

**不会放**：插件 dll、`ucf_mod.json`、`ucf_navcmd.txt`、README、uninstall、部署清单、日志、路点。

不碰：存档、`GameAssembly.dll`、`UnityPlayer.dll`、别的 mod 的文件（`UnityCrossFire.dll` / `InjectDll.exe` / `esp_config.ini` / `imgui.ini`）。

---

## 五、多份游戏、多个位置

一台电脑上可以有好几份 UCF。控制台「部署」页的「历史位置」记住最近 6 份，一份两行：

- 第一行：状态点、名字、备注、行尾「编辑 / 切换 / 忘记」；
- 第二行：路径；
- 名字和备注存在 `%LOCALAPPDATA%\UCFMod\deploy.json`，只影响显示；
- 当前在用的那份绿色边框 +「在用」；目录不存在标红、禁用切换；
- 换位置 = 重启控制台（一两秒），因为它启动时就把路径算成常量了。

---

## 六、命令

```powershell
# 编译（产物进 run\build\，不写游戏目录）
.\app\tools\build.ps1

# 可选：同步到 payload（防止干净检出没有 build）
.\app\tools\build.ps1 -Payload

# 一键部署（只铺加载器 + 启用的本体补丁）
python app\tabs\deploy\deploy_mod.py --game-exe "D:\...\UnityCrossFire.exe"

# 连未启用的地图补丁一起铺
python app\tabs\deploy\deploy_mod.py --game-exe "..." --all-packs

# 校验 / 卸载 / 干跑
python app\tabs\deploy\deploy_mod.py --game-exe "..." --verify
python app\tabs\deploy\deploy_mod.py --game-exe "..." --uninstall
python app\tabs\deploy\deploy_mod.py --game-exe "..." --dry-run
```

---

## 七、常见问题

### 1. 游戏目录里还有旧 `ucf_mod\` 怎么办

直读模式不需要它。确认 `ucf_mod.json` 已经搬进 `run\runtime\` 后，整个目录可以删；
`deploy_mod.py --verify` 会提示"发现旧部署目录"。不要直接删游戏本体文件。

### 2. 加载器源码 / 历史版本

加载器源码在 `src\proxy\`。每次重编后把旧的 SHA256 追加到
`run\payload\loader_history.json`，部署器就不会把旧版当成"第三方 winhttp"。

### 3. 哪些文件不是我们的

游戏根目录里的 `baselib.dll`、`InjectDll.exe`、`UnityCrossFire.dll`、`esp_config.ini`、`imgui.ini`
是另一套 ESP/ImGui mod 留下的，本工程不部署、也不清理。

---

## 八、案例：storm 的机制跟着 `level9` 走

storm（飓风危城 / `Nano30_Storm`）能不能加载人机，差别只在 `UnityCrossFire_Data\level9`：

| | 原版 | 打过补丁 |
|---|---|---|
| 大小 | 192,140 B | 192,144 B |
| SHA256 | `7d6785dc…` | `a0eeebc7…` |
| 差在哪 | — | 5 个 UI 对象 `m_IsActive` 1→0：Canvas1 / Canvas2 / Canvas3 / EventSystem / SniperCrosshariBG |

这 6 个字节落在哪：

| 偏移 | 原 → 新 | 对象 |
|---|---|---|
| `0x1F` | `8C` → `90` | 文件头 size 加 4 |
| `0xB1DE` / `0xB40A` / `0xB5FE` | `01` → `00` | `Canvas1` / `Canvas2` / `Canvas3` 的 `m_IsActive` |
| `0xB77E` | `01` → `00` | `EventSystem` |
| `0xE56A` | `01` → `00` | `SniperCrosshariBG` |

这 5 个都是 UI 对象，没有一个跟 AI 相关。机制目前仍是黑箱，只验证了结果：不改 `bots=0`，改了 `bots=8`。

旧部署直接改游戏目录，工程端没有副本，游戏一重装就丢。现在：

- 补丁后的整份文件进 `run\gamepatch\10_Nano30_Storm飓风危城\UnityCrossFire_Data\level9`；
- 原版进同包 `orig\`（`_rescue\level9.orig` 也保留）；
- 部署器校验原版哈希 → 备份 → 覆盖 → 校验新哈希；卸载按 `orig\` 还原；
- 是否部署由 `ucf_mod.json` 的 `hidden_map` 开关决定（默认开）。

> 历史细节见 `docs/record/地图工程与补丁包_2026-11-24.md`；
> 2026-11-25 的清理记录见 `docs/record/游戏目录清理_2026-11-25.md`。
