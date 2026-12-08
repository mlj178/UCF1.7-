# NavMesh 烘焙：从游戏资源到 Unity

> 日期：2026-12-04\
> 范围：飓风危城（level9 / Nano30_Storm）第一张用 Unity 烘焙的可走面；方法适用于任何原生没有可走面的地图\
> 关联：[点图与可走面](../../02-答疑-点图与可走面.md)、[人机寻路全流程](../../02-答疑-人机寻路全流程.md)、[地图 3D 贴图导出](../../工作台3D灰模和贴图-地图3D资源导出/需求与执行记录.md)
> **2026-12-08**：低层烘焙文件已删除；需要时按 §7 重烘。全量烘焙在 `数据/Unity全量烘焙-含屋顶-3695顶点-3454三角.navmesh` 有备份。下文旧路径是历史复刻写法。

## 0. 一页看懂

**需求**：storm 原生没有点图，也没有可走面。跟随采样烘出来的面只记录玩家脚下的地面，墙不挡向下的采样射线，相邻格跨墙缝成一片。人机在 A* 里看到穿墙直线，实际被墙挡住，只会顶着墙走。

**做法**：把 level9 场景从游戏导进 Unity，按场景自带的 113 个 MeshCollider 烘焙 NavMesh，再把三角形转成插件能读的 UCFN v2，装进 `edit/navmesh.bin`。

**结果**：1,320 个三角形、7,647 m² 可走面；主连通块 4,943 m²；覆盖跟随采样走到的 88.4% 地面。墙、箱子、栏杆在面网里是断开的，人机会沿可走区域绕行。

**最短复刻**：AssetRipper 导出 Unity 工程（只留 level9 依赖）→ Unity 2020.3.30f1c1 跑 `StormBaker.Bake` → 切掉 y>16.5 m 的屋顶/塔顶 → 复制成 `edit/navmesh.bin`。

**在 Unity 里看**：`Window > AI > Navigation`，点底部 `Show NavMesh`，Scene 视图出现蓝色覆盖；也可以点顶部菜单 `Storm > Show NavMesh`。

本文记录一条完整链路：从游戏安装目录里的 level9 场景，经 AssetRipper 导出 Unity 工程，在 Unity 2020.3.30f1c1 里按碰撞体烘焙 NavMesh，导出成插件能读的 UCFN v2，装进 storm 的 `edit/navmesh.bin`。

背景问题：storm 原生 0 点、无面；跟随采样烘出来的面是"地面高度图"，墙和箱子不挡向下射线，相邻采样格跨墙缝合，人机在 A* 里看到的是穿墙直线，实际撞墙不绕。Unity 的 NavMesh 按碰撞体烘焙，墙、箱子、栏杆天然被剔除，人机会沿真实可走区域绕路。

## 1. 工具与文件清单

| 项 | 路径 | 用途 |
| --- | --- | --- |
| 游戏目录 | `D:\BaiduNetdiskDownload\UCF1.7\UnityCrossFire1.7.1` | 提供 `UnityCrossFire_Data` 原始资源 |
| AssetRipper.GUI | `D:\BaiduNetdiskDownload\AssetRipper_win_x64\AssetRipper.GUI.Free.exe` | 把游戏资源导出成 Unity 工程格式 |
| Unity 编辑器 | `D:\Program Files\Unity 2020.3.30f1c1\Editor\Unity.exe` | 打开导出的工程，烘焙 NavMesh |
| Unity Hub | `D:\Program Files\Unity Hub\Unity Hub.exe` | 许可证激活与刷新 |
| Python 3 + Pillow | 系统 Python | 依赖裁剪、UCFN 过滤、俯视图 |
| AssetRipper 工程 | `00-游戏逆向分析-相关信息\地图3D资源导出\AssetRipper工程\ExportedProject`（2026-12-04 已清理） | Unity 工程，烘焙数据源；复刻时用 AssetRipper 重新导出 |
| 烘焙脚本 | [代码/StormBaker.cs](代码/StormBaker.cs) | 标记、烘焙、导出 UCFN；含默认参数版和放宽参数版 |
| 显示脚本 | [代码/StormShowNavMesh.cs](代码/StormShowNavMesh.cs) | 打开 Scene 视图、Navigation 窗口、NavMesh 蓝色显示 |
| 自动打开脚本 | [代码/StormShow.cs](代码/StormShow.cs) | 打开 level9、检测/烘焙、保存场景 |
| 探针脚本 | [代码/StormProbe216.cs](代码/StormProbe216.cs) | 定位 nano30_quake_216，输出坐标、包围盒、NavMesh 采样 |
| 最终烘焙产物 | 低层烘焙（已删除；需要时按 §7 重烘） | 第二版参数 + 过滤高层，2,002 三角 / 8,531 m²；旧 `navmesh.bin` 的来源 |
| 游戏内数据 | `data\maps\10_Nano30_Storm飓风危城\edit\navmesh.bin` | 插件 `nm_load_tick()` 读取；2026-12-06 后为 2.5 m 网格，887 / 1292，26,248 字节 |

## 2. 数据链总览

```text
游戏目录 UnityCrossFire1.7.1（内含 UnityCrossFire_Data）
  │ AssetRipper.GUI：Export → Unity Project（HTTP POST /Export/UnityProject）
  ▼
00-游戏逆向分析-相关信息\地图3D资源导出\AssetRipper工程\ExportedProject
  Assets\Scenes\level9.unity            场景：383 GameObject / 113 MeshCollider
  Assets\Resources\*.asset              112 个碰撞网格（MeshCollider 的 m_Mesh 引用）
  Assets\Material\*.mat                 材质
  Assets\Shader\*.shader                着色器
  │ 依赖闭包裁剪：只留 level9 引用到的 345 个文件
  ▼
ExportedProject（Assets 剩 692 个文件，含 .meta）
  │ Unity 2020.3.30f1c1 + StormBaker.cs
  │ 1. 113 个 MeshCollider 打 Navigation Static
  │ 2. NavMeshBuilder.BuildNavMesh()
  │ 3. NavMesh.CalculateTriangulation() → 合并顶点 → UCFN v2
  ▼
edit\bake\unity_level9.navmesh           4,610 顶点 / 2,146 三角（全量）
  │ 过滤重心 y <= 16.5 m
  ▼
低层烘焙（已删除；需要时重烘）
  │ 复制
  ▼
data\maps\10_Nano30_Storm飓风危城\edit\navmesh.bin
  │ 插件 nm_load_tick()：读 UCFN → 建 Mesh → 建 NavMeshGraph → Scan → InitializeNode
  ▼
人机按面网寻路
```

## 3. AssetRipper 导出 Unity 工程

AssetRipper 启动后会在本地 `127.0.0.1:37222` 提供 Web 界面。加载游戏数据目录后，导出接口是 `POST /Export/UnityProject`，form 参数只有一个 `path`，值是目标目录。

```powershell
$body = "path=" + [uri]::EscapeDataString("D:\trae_project\ucf1.7-modifier\00-游戏逆向分析-相关信息\地图3D资源导出\AssetRipper工程\ExportedProject")
curl.exe -X POST -H "Content-Type: application/x-www-form-urlencoded" --data $body "http://127.0.0.1:37222/Export/UnityProject"
```

三个实际约束：

1. 导出是整包的。AssetRipper 没有"只导某个场景"的参数，level0~level11、sharedassets、resources 会全部导出，本次 25,453 个文件、约 1.3 GB。Unity 里只打开 level9，其他场景不参与烘焙。
2. 请求会同步阻塞到导出结束，用 curl 时容易超时；导出线程在服务端继续跑。看 `D:\BaiduNetdiskDownload\AssetRipper_win_x64\AssetRipper_日期_时间.log` 的进度，出现 `Finished post-export` 就是完成。
3. 导出器会在目标路径下再套一层 `ExportedProject`。完成后把内层的 `Assets`、`Packages`、`ProjectSettings` 上移一层，`AuxiliaryFiles` 留在 `AssetRipper工程\` 下。

导出完成后，`Assets\Scenes\level9.unity` 约 742 KB，场景统计：

| 项 | 数量 |
| --- | --- |
| GameObject | 383（331 激活 / 52 未激活） |
| MeshFilter / MeshRenderer | 113 / 113 |
| MeshCollider | 113 |
| 碰撞网格资源 | 112 个在 `Assets\Resources\` 下，1 个是 Unity 内置资源 |
| 原生 NavMesh | 无（`m_NavMeshData: {fileID: 0}`） |

## 4. 裁剪到 level9 依赖

全量工程直接导入 Unity 会在导入 `Assets/GameObject/Stray_Exp.prefab` 一类的 VFX 预制体时闪退。日志栈：

```text
Received signal SIGSEGV
VFXManager::ZeroInitializeBuffer
VFXParticleSystem::InitBuffers
VisualEffect::SetVisualEffectAsset
PrefabImporter::GenerateAssetData
```

这些特效和 level9 的碰撞体无关。处理办法是先算依赖闭包，只留场景实际引用的资源。

闭包算法：

1. 读 `level9.unity`，用正则 `guid: ([0-9a-f]{32})` 提取所有引用。
2. 遍历 `Assets` 下所有 `.meta`，建 `guid → 资源文件` 映射。
3. 从场景开始 BFS：每遇到一个资源文件（`.mat` / `.asset` / `.prefab` / `.shader` / `.png` 等），继续提取它内部的 GUID 引用。
4. 闭包外的文件移到工程外的 `UnusedAssets`，`.meta` 跟资源一起移动。

本次结果：

| 项 | 数值 |
| --- | --- |
| 闭包文件 | 345（Resources 230 / Material 111 / Shader 1 / Scenes 3） |
| 移走文件 | 25,131 |
| 删除空目录 | 598 |
| 裁剪后 Assets 文件 | 692（含 .meta） |

裁剪后保留 `Assets/Editor/StormBaker.cs` 和 `StormShowNavMesh.cs`。闭包外的资源放在 `ExportedProject\UnusedAssets`，需要时能找回；不要直接删。

## 5. Unity 打开工程

命令行不能加 `-batchmode`。Unity 中国版 2020.3 + Hub 3.x 的许可证客户端在批处理模式下会报：

```text
BatchMode: Unity has not been activated with a valid License.
```

去掉 `-batchmode`，只留 `-quit` 和 `-executeMethod`，编辑器会闪一个窗口，脚本跑完自己关。

```powershell
$unity = "D:\Program Files\Unity 2020.3.30f1c1\Editor\Unity.exe"
$proj  = "D:\trae_project\ucf1.7-modifier\00-游戏逆向分析-相关信息\地图3D资源导出\AssetRipper工程\ExportedProject"
$log   = "D:\trae_project\ucf1.7-modifier\00-游戏逆向分析-相关信息\地图3D资源导出\unity_bake.log"

& $unity -quit -projectPath $proj -executeMethod StormBaker.Bake -logFile $log
```

许可证自检：`%LOCALAPPDATA%\Unity\licenses\UnityEntitlementLicense.xml` 存在，且 `StartDate` / `UpdateDate` 覆盖当前日期。如果编辑器报 `Failed to activate/update license`，启动一次 Unity Hub 让它刷新许可证，然后关掉 Hub 再跑编辑器。Hub 和编辑器同时运行时，可能出现 `Code 10 while verifying Licensing Client signature`，关 Hub 即可。

首次导入约几十秒到几分钟，取决于 Assets 大小。裁剪前 1.3 GB 会在导入阶段卡很久并崩溃；裁剪后 692 个文件，导入很快。

## 6. 烘焙脚本做什么

`Assets\Editor\StormBaker.cs` 只做四件事：

1. `EditorSceneManager.OpenScene("Assets/Scenes/level9.unity")`。
2. 遍历 `MeshCollider`，给物体加 `StaticEditorFlags.NavigationStatic`。AssetRipper 导出的场景没有这个标记，不加的话 Navigation 窗口不会收集几何。
3. `UnityEditor.AI.NavMeshBuilder.BuildNavMesh()`。
4. `NavMesh.CalculateTriangulation()` 拿顶点和索引，按 1 mm 精度合并重复顶点，写成 UCFN v2。

Agent 参数在这一版没有生效。`NavMeshBuilder.navMeshSettingsObject` 的静态类型是 `UnityEngine.Object`，反射 `agentRadius` / `agentHeight` / `agentSlope` / `agentClimb` 都返回 -1，实际用的是 Unity 默认值：

| 参数 | 默认值 |
| --- | --- |
| 半径 | 0.5 m |
| 高度 | 2.0 m |
| 最大坡度 | 45° |
| 台阶高度 | 0.4 m |

默认半径比人机碰撞体略保守，墙边留空更多，对"不撞墙"有利。要改参数，用 `SerializedObject` 操作 `NavMeshSettings` 的 `m_AgentRadius` 等字段，或者直接在 Navigation 窗口的 Agents 页改。

UCFN v2 格式（和 `sweep2navmesh.py` 输出一致）：

```text
"UCFN"            4 字节
version           uint32 = 2
jsonLen           uint32
nv                uint32
nt                uint32
json              jsonLen 字节
verts             float32[nv * 3]
tris              uint32[nt * 3]
```

合并顶点是必要步骤。A* 的 `NavMeshGraph` 扫描时按"共享边"建立节点邻接，两个三角形必须引用同一组顶点索引才会连起来。Unity 三角化返回的顶点可能按三角形复用，也可能完全重复，统一按坐标去重后写，能保证邻接正确。

本次输出：4,610 顶点 / 2,146 三角形 / bbox `x -63..46.7, y -0.3..57.5, z -141.7..102`。

## 7. 切掉屋顶和塔顶

Unity 会把所有 Navigation Static 几何的水平面都烘成可走面，包括屋顶、塔顶、装饰平台。全量 bbox 的 y 到 57.5 m，而 storm 的守卫区最高只有 15.5 m。

这些高层面对寻路有两个问题：

1. 它们大多是孤岛，A* 走不到，只是白占节点。
2. 更麻烦的是 `GetNearest`。一楼人机找起点时，正上方屋顶节点的 3D 距离可能只有几米，比楼梯口的面网节点还近，起点会吸附到屋顶，路径直接失败或从"天上"开始。

处理：按三角形重心过滤，只保留 `y <= 16.5`（守卫区 15.5 m 加 1 m 余量）。

本次过滤结果：

| 项 | 全量 | y <= 16.5 |
| --- | --- | --- |
| 顶点 | 2,332（合并后） | 1,385 |
| 三角形 | 2,146 | 1,320 |
| 面积（3D） | 16,630 m² | 7,647 m² |
| 主连通块 | 684 三角 / 4,943 m² | 684 三角 / 4,943 m² |
| 连通块数 | 123 | 56 |
| 对跟随采样覆盖 | — | 88.4%（4,342 / 4,912 个采样点） |

主块 4,943 m² 是地图中心的地面网络。其余 55 块是箱子顶、平台、建筑边缘的小面。覆盖率 88.4% 说明玩家走过的地面基本都被 Unity 面网覆盖，剩下 11.6% 多落在墙边、格缝和采样点贴墙的位置。

## 8. 在 Unity 里看 NavMesh

1. 打开工程后进入 `Assets/Scenes/level9.unity`。
2. 顶部菜单 `Window > AI > Navigation` 打开 Navigation 窗口。右侧停靠区会出现 `Navigation` 标签，内含 Agents / Areas / Bake / Object 四个子页。
3. Navigation 窗口底部有 `Show NavMesh` 按钮，点一下，Scene 视图里出现蓝色覆盖。也可以看 Scene 视图右下角的 `Navmesh Display` 面板，勾选 `Show NavMesh`。
4. Scene 视图被 Game 视图挡住时，用 `Window > General > Scene` 切回来。

为了让工程每次打开都自动就位，加了 `Assets\Editor\StormShowNavMesh.cs`。它在编辑器加载后延迟执行，打开 Scene 视图、打开 Navigation 窗口、把 `SceneView.showNavMesh` 设为 true。也可以手动点顶部菜单 `Storm > Show NavMesh`。

烘焙数据要保存进场景才会持久化。`StormShow.cs` 首次运行时会烘焙一次并 `EditorSceneManager.SaveScene`，之后打开工程直接能看。

## 9. 装进游戏

```powershell
$edit = "D:\trae_project\ucf1.7-modifier\06-测试\ucf_mod\data\maps\10_Nano30_Storm飓风危城\edit"

# 备份旧面
Copy-Item "$edit\navmesh.bin" "$edit\bake\navmesh.bak-follow-20261204.bin" -Force

# 先按 §7 重烘低层，得到低层烘焙文件
$low = "<低层烘焙文件路径>"
Copy-Item $low "$edit\navmesh.bin" -Force
```

插件路径：`nm_load_tick()` 读 `<图>\edit\navmesh.bin`，建 Mesh、建 NavMeshGraph、`Scan`、`InitializeNode`，然后 `bot_rebind_after_apply()` 让人机重找路。

进图后看日志确认：

```text
nm: loading ...\10_Nano30_Storm飓风危城\edit\navmesh.bin
nm: mesh ok nv=1385 nt=1320
nm: Scan ok tiles=1 ... nodes=1320
nm: 可走面寻路节点已初始化
```

人机行为验收：找一段有墙的直线目标，人机应该沿面网绕行，不再顶墙直走。高层守卫区如果原图没有楼梯连通，仍需要点图或跳链补，Unity 不造跳跃。

## 10. 本次实测数据

| 项 | 值 |
| --- | --- |
| 场景 | level9 / Nano30_Storm，383 GameObject，113 MeshCollider |
| 第二版烘焙输出 | 7,394 顶点 / 3,454 三角（放宽参数） |
| 第二版过滤后 | 2,119 顶点 / 2,002 三角 / 8,531 m² / 84 连通块 |
| 主块 | 897 三角 / 5,853 m² |
| 跟随采样覆盖 | 91.7% |
| 装入文件 | `edit\navmesh.bin`，49,563 字节，UCFN v2 |
| 第一版备份 | `edit\bake\navmesh.bak-first-20261204.bin`（32,571 字节） |
| 旧跟随面备份 | 已清理；需要时用 `sweep2navmesh.py` 从归档 `ground_samples.txt` 重生成 |

### 10.1 最终采用第二版

2026-12-04 定版：游戏里用第二版（放宽参数：半径 0.3 / 高度 1.8 / 坡度 55 / 台阶 0.5），过滤层高后 2,002 个三角形 / 8,531 m²，对跟随采样覆盖 91.7%。

第一版（Unity 默认参数：半径 0.5 / 高度 2.0 / 坡度 45 / 台阶 0.4，过滤后 1,320 三角 / 7,647 m²）保留在 `edit\bake\navmesh.bak-first-20261204.bin`，需要回退时直接复制成 `navmesh.bin`。

第二版仍然烘不出的局部（216 断桥、窄桥）靠点图 + 跳点补，不靠继续调参数。

## 11. 坑与排错

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `BatchMode: Unity has not been activated` | 命令行加了 `-batchmode` | 去掉，只留 `-quit` |
| `Code 10 verifying Licensing Client signature` | Unity Hub 和编辑器同时运行，客户端版本冲突 | 关掉 Hub 再跑编辑器 |
| `Failed to activate/update license` | 许可证需要在线刷新 | 启动一次 Unity Hub，确认账号 token 有效，再关 Hub |
| 导入大量 prefab 时 SIGSEGV | VFX / ComputeShader 预制体触发 `VFXManager::ZeroInitializeBuffer` | 裁剪 Assets，只留 level9 依赖 |
| `navMeshSettingsObject` 改不了 agent 参数 | 静态类型是 `UnityEngine.Object`，反射字段名不匹配 | 先用默认参数；要改就用 SerializedObject 或 Navigation 窗口 |
| `DidReloadScripts` 编译找不到 | Unity 2020 的命名空间差异 | 不用这个属性，`[InitializeOnLoad]` 延迟执行即可 |
| 改了编辑器脚本 Unity 不重编译 | 编辑器在后台，没有刷新 | 重启编辑器，或在编辑器里等它聚焦后刷新 |
| 重新打开工程 NavMesh 没了 | 烘焙数据只在内存，场景没保存 | `EditorSceneManager.SaveScene` 写入场景 |
| 屋顶、塔顶变成可走面 | Unity 按所有 Navigation Static 几何烘焙 | 按 y 过滤，只留人机真正能到的层 |
| 人机起点吸附到正上方屋顶 | `GetNearest` 按 3D 距离选最近节点 | 同上，先过滤高层再装 |
| 面网跨墙连片 | 用的还是跟随采样面，不是 Unity 面 | 确认 `navmesh.bin` 是低层烘焙版 |
| 一楼能走、二楼不动 | 原图没有楼梯，Unity 不造跳跃 | 用点图 + `Bot_JumpLink` 补上层路线 |

## 12. 复刻清单

```text
1. AssetRipper.GUI 加载游戏目录，POST /Export/UnityProject 导出到
   00-游戏逆向分析-相关信息\地图3D资源导出\AssetRipper工程\ExportedProject
2. 整理目录：内层 ExportedProject\Assets / Packages / ProjectSettings 上移一层
3. 跑依赖闭包脚本，只留目标场景（level9）引用到的资源；
   闭包外文件移到 ExportedProject\UnusedAssets
4. 把 StormBaker.cs、StormShowNavMesh.cs 放进 Assets\Editor
5. 跑 Unity（不要 -batchmode）：
   Unity.exe -quit -projectPath <工程> -executeMethod StormBaker.Bake -logFile <日志>
6. 确认日志出现 [StormBaker] wrote ...unity_level9.navmesh
7. 按 y <= 16.5 过滤高层，输出低层烘焙文件（本次已删除；需要时重烘）
8. 备份旧面，把低层烘焙文件复制成 <图>\edit\navmesh.bin
9. 进游戏看日志 nm: Scan ok / 可走面寻路节点已初始化，观察人机是否绕墙
10. 需要可视化时，用 Unity 打开工程，Window > AI > Navigation，
    勾 Show NavMesh；或点菜单 Storm > Show NavMesh
```

面网太碎、需要统一三角形大小时，接着看 [02-流程说明-面网后处理-2.5m重网格.md](02-流程说明-面网后处理-2.5m重网格.md)。

## 13. 脚本

最终可运行版本在 [代码/](代码) 目录，工程里直接用这一份。下面两段是初版归档，参数和辅助方法以代码目录为准。

### 13.1 StormBaker.cs

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class StormBaker
{
    private const string ScenePath = "Assets/Scenes/level9.unity";
    private const string OutDir =
        "D:/trae_project/ucf1.7-modifier/06-测试/ucf_mod/data/maps/10_Nano30_Storm飓风危城/edit/bake";
    private const string OutPath = OutDir + "/unity_level9.navmesh";

    public static void Bake()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Debug.Log("[StormBaker] scene opened: " + ScenePath);

        var colliders = UnityEngine.Object.FindObjectsOfType<MeshCollider>();
        int marked = 0;
        foreach (var mc in colliders)
        {
            if (!mc) continue;
            var go = mc.gameObject;
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.NavigationStatic);
            marked++;
        }
        Debug.Log("[StormBaker] MeshCollider marked NavigationStatic: " + marked);

        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();

        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        Debug.Log("[StormBaker] triangulation verts=" + tri.vertices.Length +
                  " indices=" + tri.indices.Length + " tris=" + (tri.indices.Length / 3));
        if (tri.indices.Length == 0)
        {
            Debug.LogError("[StormBaker] empty navmesh, abort");
            return;
        }

        var map = new Dictionary<long, int>();
        var verts = new List<Vector3>();
        var idx = new List<int>();
        for (int i = 0; i < tri.indices.Length; i++)
        {
            Vector3 v = tri.vertices[tri.indices[i]];
            long key = ((long)Math.Round(v.x * 1000.0) << 42) ^
                       (((long)Math.Round(v.y * 1000.0) & 0x1FFFFF) << 21) ^
                       ((long)Math.Round(v.z * 1000.0) & 0x1FFFFF);
            int ni;
            if (!map.TryGetValue(key, out ni))
            {
                ni = verts.Count;
                map[key] = ni;
                verts.Add(v);
            }
            idx.Add(ni);
        }
        Debug.Log("[StormBaker] merged verts=" + verts.Count + " tris=" + (idx.Count / 3));

        Directory.CreateDirectory(OutDir);
        string json = "{\"map\":\"nano30_storm\",\"source\":\"unity-navmesh\"," +
                      "\"verts\":" + verts.Count + ",\"tris\":" + (idx.Count / 3) + "}";
        byte[] jb = Encoding.UTF8.GetBytes(json);
        using (var fs = new FileStream(OutPath, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write(Encoding.ASCII.GetBytes("UCFN"));
            bw.Write((uint)2);
            bw.Write((uint)jb.Length);
            bw.Write((uint)verts.Count);
            bw.Write((uint)(idx.Count / 3));
            bw.Write(jb);
            foreach (var v in verts)
            {
                bw.Write(v.x);
                bw.Write(v.y);
                bw.Write(v.z);
            }
            foreach (var i in idx) bw.Write((uint)i);
        }
        Debug.Log("[StormBaker] wrote " + OutPath);
    }
}
```

### 13.2 StormShowNavMesh.cs

```csharp
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class StormShowNavMesh
{
    static StormShowNavMesh()
    {
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Storm/Show NavMesh")]
    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/ExportedProject/Assets")) return;

        SceneView sv = SceneView.lastActiveSceneView;
        if (sv == null)
        {
            var wins = Resources.FindObjectsOfTypeAll<SceneView>();
            if (wins != null && wins.Length > 0) sv = wins[0];
        }
        if (sv == null) sv = EditorWindow.GetWindow<SceneView>();
        if (sv != null)
        {
            var p = typeof(SceneView).GetProperty("showNavMesh",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null) p.SetValue(sv, true, null);
            sv.Focus();
            sv.Repaint();
        }

        var t = Type.GetType("UnityEditor.NavigationWindow, UnityEditor");
        if (t != null)
        {
            var w = EditorWindow.GetWindow(t, false, "Navigation");
            if (w != null) w.Show();
        }
        else
        {
            EditorApplication.ExecuteMenuItem("Window/AI/Navigation");
        }

        SceneView.RepaintAll();
        Debug.Log("[StormShowNavMesh] done");
    }
}
```

## 14. 相关文档

| 文档 | 讲什么 |
| --- | --- |
| [02-流程说明-面网后处理-2.5m重网格.md](02-流程说明-面网后处理-2.5m重网格.md) | 烘焙后面网太碎时，用 2.5 m 重网格重采样；含 Storm 实测和缺口 |
| [02-答疑-点图与可走面.md](../../02-答疑-点图与可走面.md) | 点图和面图的区别、storm 跨图连接记录 |
| [02-答疑-人机寻路全流程.md](../../02-答疑-人机寻路全流程.md) | 人机从 Scan 到蹲下的完整流程 |
| [跟随式采样-面图烘焙/README.md](../跟随式采样-面图烘焙/README.md) | 跟随采样烘面链路，本文的前一代方案 |
| [跟随式采样-面图烘焙/规范.md](../跟随式采样-面图烘焙/规范.md) | 面图制作规范、坑与实测数据 |
| [01-流程说明-3D地形形成与展示.md](../../01-流程说明-3D地形形成与展示.md) | 同一套 AssetRipper 工程在 3D 展示上的用法 |
