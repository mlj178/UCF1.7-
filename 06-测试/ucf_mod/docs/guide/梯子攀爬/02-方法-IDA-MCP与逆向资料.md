# IDA MCP 与逆向资料：以梯子为例

> 类型：方法。
> 目标：下次遇到“游戏里某个机制是什么、在哪、谁在调用”的问题，能在不读 .lst 的前提下，用 IDA MCP + 现有资料定位。
> 案例：2026-12-10 查 ClimbArea，从一条字符串字面量追到 Player.OnTriggerEnter 和 Bot.Update。

## 1. 资料分工

| 资料 | 回答什么问题 | 怎么用 | 不要怎么用 |
| --- | --- | --- | --- |
| IDA MCP | 函数汇编、伪代码、交叉引用、字符串、地址 | 按函数名/地址查，反编译看控制流 | 不要拿它当全文搜索；不要试图一次列出所有函数 |
| dump.cs | 类、字段、方法签名、偏移、RVA/VA | grep 类名/字段名/方法名，再 read 命中附近 | 9.1 MB，不要整文件 read |
| script.json | 字符串字面量、方法签名 | grep 字符串，拿 Address 再去 IDA 下断 | 25.6 MB，不要整文件 read |
| il2cpp.h | C 侧结构体、字段布局 | 写插件 C 代码时按符号 grep | 14 MB，不要整文件 read |
| UnityPy | 原版场景里的 GameObject、tag、Transform、Collider | 写小脚本按 tag/名字过滤 | 不要遍历所有资源；大场景逐个读会很慢 |
| AssetRipper | 网格、贴图、场景导出 | 需要素材/几何时用 | 不是查逻辑的首选 |
| .lst 切分输出 | 反汇编文本 | 只在 IDA MCP 不可用且用户明确要求时，grep 单个 chunk 后 read ≤200 行 | 42 个文件 384 MB，默认不读 |
| 逆向速查 | 已有偏移、RVA、版本差异 | 先查这里，避免重复逆向 | 不要把旧版本的地址直接套到新版本 |

## 2. IDA MCP 连接

当前库：

    module      GameAssembly.dll
    path        D:\BaiduNetdiskDownload\UnityCrossFire1.7.1\UnityCrossFire1.7.1\GameAssembly.dll
    base        0x10000000
    size        0xFB3000
    md5         fab04426db6a014c0129ef2001530908
    sha256      45162101da4f963e8e99ecd63873092e3f5808f00ffcfd6f2649eea68d94ee1f

先 check_connection，返回 Successfully connected 再往下查。换 DLL / 换版本后，md5 和地址都会变，旧结论要重核。

常用的 MCP 工具：

| 目的 | 工具 |
| --- | --- |
| 确认连接、库信息 | check_connection、get_metadata |
| 按名字找函数 | get_function_by_name |
| 按地址找函数 | get_function_by_address |
| 反编译 | decompile_function |
| 反汇编 | disassemble_function |
| 交叉引用 | get_xrefs_to |
| 字符串 | list_strings_filter |
| 数字转换 | convert_number |

## 3. 一次完整的梯子定位

### 3.1 从字符串到地址

在 script.json 里搜 ClimbArea：

    grep "ClimbArea" 00-游戏逆向分析-相关信息/Il2CppDumper/script.json

命中：

    "Address": 14828016,
    "Value": "ClimbArea"

14828016 = 0xE241F0。script.json 的 Address 是 GameAssembly 里的字面量指针地址，IDA 里要加基址：

    0x10000000 + 0xE241F0 = 0x10E241F0

### 3.2 交叉引用

对 0x10E241F0 做 get_xrefs_to：

    address      0x10B51B2C
    type         data
    function     Player$$OnTriggerEnter

只有 Player.OnTriggerEnter 引用这条字符串。说明 ClimbArea 这个 tag 只在玩家进入触发器时被比较。

### 3.3 反编译

decompile_function(0x10B51B20)（tag 比较在 0x10B51B2C）的关键片段：

    if (!other) return;
    gameObject = other.gameObject;
    if (!gameObject) return;
    if (!GameObject.CompareTag(gameObject, "ClimbArea")) return;
    velData = this.velData;
    if (!velData) throw;
    PlayerVelocity.ClearGravity(velData);
    this.climbStair = gameObject.transform;

这四行把梯子的触发逻辑讲完了：tag 判定、清竖直速度、记录参考 Transform。没有额外的“正在爬”标志。

再看 OnTriggerExit（0x10B51BB0）：比较碰撞体 Transform 和 climbStair，相等才清空。多个触发器重叠时不会误清。

### 3.4 继续追状态

get_function_by_name("Player$$get_isClimbing") 得到 0x10B55D80。反编译：

    climbStair = this.climbStair;
    return UnityEngine.Object.op_Inequality(climbStair, 0);

get_xrefs_to(0x10B55D80) 命中：

    0x10B33426  Bot$$Update
    0x10B5069B  Player$$FixedUpdate
    0x10B50BB0  Player$$MoveByLocalDirection
    0x10B54910  Player$$UpdateFallTime

Bot.Update 的分支：

    if (!Player.get_isClimbing(v8)) {
        ... 正常行为 ...
    }
    if (!v8.isGhostEntity) {
        v8.isGhostEntity = 1;
        Entity.UpdateColliderLayer(v8, 0);
    }

人机在攀爬时被切成 ghost。这个证据比“看人机爬过一次”更硬：代码明确分了这一支。

### 3.5 读场景

IDA 只能回答“逻辑是什么”，回答不了“这张图里梯子在哪、多大、朝向多少”。这部分用 UnityPy 读原版场景。核心步骤：

1. 加载 level7 / level9 / level10。
2. 遍历 GameObject，取 m_Tag。
3. 过滤 m_Tag == 20024，读 Transform、BoxCollider、子物体。
4. 递归子物体，过滤 m_Tag == 20022，得到路点坐标。
5. 对每个 GameObject 的 m_Component，读组件类型；MonoBehaviour 尝试读 m_Script 的类名。

结果见 [01-研究](01-研究-游戏梯子与攀爬区.md) 第 2 节。

### 3.6 得到结论

把 IDA 和场景两边对起来：

- 场景里有 tag 20024 的触发器盒。
- 代码里只有 Player.OnTriggerEnter 比较这个 tag。
- 触发器把 climbStair 设上，isClimbing 就为真。
- 人机是 Player，Bot.Update 明确处理 isClimbing。
- 触发器不产生点图节点，所以人机能不能走到梯子仍要看 A*。

这就是“梯子 = 触发器 + 路点 + 点图连接”的完整证据链。

## 4. 常用命令

| 想做什么 | 调用 |
| --- | --- |
| 确认库 | check_connection；get_metadata |
| 找函数 | get_function_by_name({"name": "Player$$OnTriggerEnter"}) |
| 反编译 | decompile_function({"address": "0x10B51B2C"}) |
| 反汇编 | disassemble_function({"start_address": "0x10B51B2C"}) |
| 看谁引用 | get_xrefs_to({"address": "0x10E241F0"}) |
| 找字符串 | list_strings_filter({"filter": "Climb", "offset": 0, "count": 50}) |
| 看类/字段 | 先 grep dump.cs，再 read 命中附近 |

## 5. UnityPy 读场景

### 5.1 最小脚本

    import UnityPy

    P = r"D:\...\UnityCrossFire_Data\level7"
    env = UnityPy.load(P)

    for obj in env.objects:
        if obj.type.name != "GameObject":
            continue
        d = obj.read()
        if d.m_Tag != 20024:
            continue
        tr = d.m_Transform.read()
        print(d.m_Name, tr.m_LocalPosition)
        for cp in d.m_Component:
            print("  ", cp.component.type.name)

### 5.2 读 BoxCollider

    cd = cp.component.read()
    print(cd.m_Size, cd.m_Center, cd.m_IsTrigger)

### 5.3 读子物体

    for cp in tr.m_Children:
        ct = cp.read()
        cgo = ct.m_GameObject.read()
        print(cgo.m_Name, cgo.m_Tag, ct.m_LocalPosition)

### 5.4 世界坐标

Transform 只有 localPosition / localRotation / localScale。世界坐标要沿 m_Father 往上乘矩阵：

    world = parentWorld * T(localPosition) * R(localRotation) * S(localScale)

场景脚本里有一份完整实现，见 [01-研究](01-研究-游戏梯子与攀爬区.md) 第 2 节的坐标。第一版组件不需要读原生场景，用户用 F2 放点即可。

### 5.5 为什么读不出 MonoBehaviour 类名

level7 的 ClimbArea 子物体上挂了 MonoBehaviour，但直接读会报：

    Expected to read 68 bytes, but only read 32 bytes

原因有两层：

1. 脚本资源在外部文件（globalgamemanagers.assets / sharedassets），场景文件里没有 MonoScript。
2. 这个 Unity 版本的 m_Script PPtr 路径 ID 与当前 UnityPy 的类型树对不上，硬读会把 m_Name 的长度字段读错。

不影响自定义组件：我们不依赖 StairLink / Top / Bottm 的类，只需要知道它们是端部连接物。要补这类名，得用 AssetRipper 导出场景或另写 PPtr 解析，优先级不高。

## 6. 其他资料怎么配合

### 6.1 dump.cs

查类、字段、方法签名、偏移。例：

    grep "public class Player : Entity" dump.cs
    grep "climbStair" dump.cs
    grep "class Bot" dump.cs

找到行号后 read 附近 100~200 行，不要整文件读。

### 6.2 script.json

查字符串字面量和方法签名。例：

    grep "ClimbArea" script.json
    grep "Player\$\$get_isClimbing" script.json

拿到 Address 后加基址，再去 IDA 做 xref。

### 6.3 il2cpp.h

写 C 插件时查结构体字段顺序。例：

    grep "Player_o" il2cpp.h
    grep "PlayerVelocity_o" il2cpp.h

只按符号 grep，不整读。

### 6.4 AssetRipper

需要网格、贴图、完整场景导出时用。查逻辑不需要。当前 AssetRipper 地址是 127.0.0.1:60840，是否开着要看现场。

### 6.5 .lst

42 个文件 384 MB，默认不读。只有 IDA MCP 不可用且用户明确要求时，才允许：

1. 先确定函数在哪个 chunk。
2. grep 该 chunk 定位。
3. read 命中附近 ≤200 行。

### 6.6 逆向速查

[../../record/逆向速查_版本偏移与地址.md](../../record/逆向速查_版本偏移与地址.md) 里有已有偏移和 RVA。改代码前先查，避免重复逆向。

## 7. 坑

| 坑 | 说明 | 对策 |
| --- | --- | --- |
| 把 script.json 的 Address 直接当 IDA 地址 | 它是字面量指针，不是代码地址 | 加基址 0x10000000 |
| 在 GameAssembly 里搜不到字符串 | IL2CPP 字符串在 global-metadata，不在 DLL 的 .rdata | 用 script.json 查 |
| 直接读 dump.cs 全文件 | 9.1 MB，浪费上下文 | 先 grep，再 read 局部 |
| 直接读 script.json 全文件 | 25.6 MB | 只 grep 字符串/签名 |
| 以为 ClimbArea 是脚本类 | dump.cs 没有这个类 | 它是 tag；逻辑在 Player.OnTriggerEnter |
| 运行时给 GameObject 打 tag | 这个库没有可用的 GameObject.set_tag（dump.cs 只有 get_tag） | 自定义组件直接写 climbStair，不依赖 tag |
| 调 PointGraph.Scan 加点 | Scan 会把运行时节点清掉，实测 NRE | 用 nav_add_live / nav_conn_set，别调 Scan |
| 在旧图上加节点 | 换图会重载，节点丢失 | 按“进图后重放”设计，markers 里存记录 |
| 拿旧版本地址套新版本 | DLL 换过，RVA 会变 | 先对 md5，再重查 |

## 8. 复现清单

1. check_connection，确认 md5 / base。
2. grep ClimbArea script.json，拿 Address。
3. 加基址，get_xrefs_to。
4. decompile Player.OnTriggerEnter / OnTriggerExit。
5. get_function_by_name Player.get_isClimbing，get_xrefs_to，看 Bot.Update。
6. UnityPy 读 level7 / level10，过滤 tag 20024 / 20022。
7. 把坐标、尺寸、朝向记进 [01-研究](01-研究-游戏梯子与攀爬区.md)。
8. 需要改代码时，先查逆向速查，再补 RVA。

## 9. 证据

| 项 | 值 |
| --- | --- |
| GameAssembly md5 | fab04426db6a014c0129ef2001530908 |
| GameAssembly base | 0x10000000 |
| ClimbArea 字面量 | 14828016 / 0xE241F0 |
| IDA 字面量地址 | 0x10E241F0 |
| Player.OnTriggerEnter | 入口 0x10B51B20；tag 比较 0x10B51B2C |
| Player.OnTriggerExit | 0x10B51BB0 |
| Player.get_isClimbing | 0x10B55D80 |
| Player.set_climbStair | 0x10B56700 |
| PlayerVelocity.ClearGravity | 0x10B153F0 |
| Bot.Update | 入口 0x10B33370；isClimbing 调用 0x10B33426 |
| 原生场景 | level7 / level9 / level10 |
| UnityPy | 1.25.4 |
