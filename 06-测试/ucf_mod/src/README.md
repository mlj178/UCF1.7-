# src 目录说明

这个插件做的事就三类：查游戏里的东西，记住路点，画到屏幕上。文件按这三类分组。

## 1. 目录长什么样

```text
src/
├─ ucf_api.h     查游戏的"电话簿"：游戏函数在内存里的地址，全在这张表里
├─ ucf.h         公共声明：类型、宏、谁都能用的变量和函数，都在这里报个到
│
├─ ucf_il2cpp.c  拿电话簿打电话：按名字找类、找方法、建对象
├─ ucf_guard.c   安全带：读游戏内存前先检查能不能读；崩了记现场；写日志
├─ ucf_unity.c   动手的活：拿 Transform、改材质、写屏幕上文字
│
├─ ed_state.c    变量中转站：两个以上文件都要用的变量放这
├─ ed_core.c     总开关：启动、切图、每帧该干什么，都从这里进
│
├─ ed_markers.c  标记：蹲守点、守卫点、守卫区、跳链、标签，以及 markers.txt 读写
├─ ed_spawn.c    出生点三个阵营、红蓝升级箱
├─ ed_nav.c      路点图：加点、删点、连边、grow、把编辑存回文件
├─ ed_nmrect.c   可走面补块：navedit.txt、矩形贴地、焊进面网、合并进 bin
├─ ed_undo.c     撤销和恢复
│
├─ ed_vis.c      3D 线框：路点球、连线、跳链箭头、可走面
├─ ed_hud.c      屏幕上的东西：toast 提示、分类面板、朝向层
├─ ed_menu.c     F2 菜单
├─ ed_ghost.c    放置前的虚线预览框
│
├─ ed_sample.c   录制、采集、手动走图采点
├─ ed_probe.c    诊断日志：人机不动时打出来的那些行
├─ ed_freecam.c  车测用的自由视角
│
├─ cfg.c/h       读 ucf_mod.json
├─ plugin.c      游戏加载这个 DLL 的入口
├─ navfix.c      控制台小窗口 + 定时器 + A* 图访问
└─ autotest.c    自动车测
```

## 2. 我要改 X，看哪个文件

| 我想改…… | 打开这个 |
| --- | --- |
| F2 菜单的选项、按键 | `ed_menu.c`（菜单文字在文件开头） |
| 屏幕上的提示、分类面板、朝向层 | `ed_hud.c` |
| 路点球、连线、标记球的样子 | `ed_vis.c` |
| 加点、删点、连边、贴地 | `ed_nav.c` |
| 可走面补块、挖洞、合并进 bin | `ed_nmrect.c` |
| 蹲守点、守卫区、跳链 | `ed_markers.c` |
| 出生点、升级箱 | `ed_spawn.c` |
| 撤销、恢复 | `ed_undo.c` |
| 放置前的虚线框 | `ed_ghost.c` |
| 录制、走图采点 | `ed_sample.c` |
| 诊断日志（`diag: …` 那些行） | `ed_probe.c` |
| 启动流程、路径、控制台命令 | `ed_core.c` |
| 崩溃日志、内存保护 | `ucf_guard.c` |
| 调用游戏里的新函数 | `ucf_api.h` + `ucf_il2cpp.c` |

## 3. 三条规矩

**1. `.h` 只放声明，`.c` 放实现。**
头文件被每个 `.c` 包含一遍。往 `.h` 里写定义，等于每个文件复制一份，链接时会报重复符号。

**2. 变量默认放自己文件里，加 `static`。**
只有两个以上文件都要用，才挪到 `ed_state.c`，同时在 `ucf.h` 加一行 `extern`。这样编译器还能帮你抓"定义了没人用"的变量。

**3. 查游戏的新函数，只往 `ucf_api.h` 的结构体里加。**
加一个成员，再去 `ucf_il2cpp.c` 的 `ucf_il2cpp_load` 里加一行 `GetProcAddress`。老的 `p_`/`i_`/`a_`/`x_` 前缀只是兼容用的宏，新代码别用。

## 4. 加一个开关，照着做

1. 打开 `ucf_mod.json`，加一行 `"my_switch": 1`
2. 在 `ed_core.c` 的 `editor_start` 末尾，照着旁边的 `g_visOn = cfg_bool(...)` 抄一行
3. 这个开关只给你的新功能用，就把变量写在你的 `.c` 里加 `static`；要给别的文件看，才放 `ed_state.c`

## 5. 文件之间的调用方向

越底下的文件越"笨"，只管干活，不知道谁在用：

```text
ucf_api.h  ucf_guard.c  ucf_unity.c        ← 工具，谁都能调
        ↓
ed_state.c（共享变量）
        ↓
ed_markers.c  ed_nav.c  ed_undo.c  ed_spawn.c     ← 数据和文件
        ↓
ed_vis.c  ed_hud.c  ed_menu.c  ed_ghost.c         ← 显示和交互
        ↓
ed_sample.c  ed_probe.c  ed_freecam.c             ← 各种工具
        ↓
ed_core.c（总调度，只有它认识所有人）
```

上面的文件可以调下面的，反过来不行。真要反着调，在 `ucf.h` 里加一个函数声明，别 `#include` 别人的 `.c`。

## 6. 加东西之前先看一眼

新功能先找"最像它"的那个文件塞进去，别新建文件。现在最大的一页 `ed_nav.c` 不到 2000 行，还没有大到需要再拆的程度。
