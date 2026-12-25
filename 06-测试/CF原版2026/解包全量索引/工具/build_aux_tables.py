#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成辅助表：零字节文件校验备注.csv、资源关联汇总.csv、08-顶层目录全表.md。"""
import csv, importlib.util, os, re, sys
from collections import defaultdict
from pathlib import Path

sys.stdout.reconfigure(encoding='utf-8', errors='replace')
BASE = Path(__file__).resolve().parent.parent
DATA = BASE / '数据'
BOOK = BASE.parent
GAME = Path(r'D:\Program Files\CF(2)')
ORDER = ['rez', 'rez2', 'rez3', 'rez4', 'rez5', 'rez6', 'rez7']
EMPTY_MD5 = 'd41d8cd98f00b204e9800998ecf8427e'

def load(name):
    with open(DATA / name, encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))

def write_csv(name, header, rows):
    with open(DATA / name, 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.writer(f, lineterminator='\n'); w.writerow(header); w.writerows(rows)
    print(name, len(rows), 'rows')

def scan_cf2():
    parser = BOOK / '死亡隧道-KNIFE_DOWNTD-RF035/code/extract/rez_compat.py'
    spec = importlib.util.spec_from_file_location('rez_compat', parser)
    rez = importlib.util.module_from_spec(spec); spec.loader.exec_module(rez)
    out = {}
    for layer in ORDER:
        d = GAME / layer
        if not d.is_dir(): continue
        for p in sorted([x for x in d.iterdir() if x.is_file() and x.suffix.lower() == '.rez'], key=lambda x: x.name.lower()):
            try:
                h, dirs, files = rez.parse_archive(p)
            except Exception:
                continue
            for e in files:
                out[(layer, p.name.lower(), e['path'].lower())] = e
    return out

def main():
    files = load('全量文件清单.csv')
    # 1. zero-byte notes
    entries = scan_cf2()
    rows = []
    for r in files:
        if r['字节'] != '0' or not r['来源类型'].startswith('基础REZ') or '文件名特殊字符替换' in r['状态备注']:
            continue
        key = (r['来源层'], os.path.basename(r['来源归档或目录']).lower(), r['包内原始路径'].lower())
        e = entries.get(key)
        if not e: continue
        md5 = e.get('stored_md5', '')
        if md5 and md5 != EMPTY_MD5:
            rows.append([r['顶层目录'], r['相对路径'], r['字节'], EMPTY_MD5, md5,
                         '实际文件为 0 字节（MD5 为空文件 MD5）；归档目录表 stored_md5 非空且不等于空文件 MD5，判断为占位/历史残留 MD5，不代表内容损坏'])
    write_csv('零字节文件校验备注.csv', ['顶层目录', '解包相对路径', '字节', '实际MD5', '归档stored_md5', '说明'], rows)

    # 2. relation summary
    relations = [
        ['R01','地图登记→世界文件','RF100/Table/MAP.CFT 的 _MapFileName 等字段','世界包中的 *.DAT（323 个世界包，385 个世界）','CFT 字段直接映射；地图资源手册已核对 382 个世界可按文件名匹配','385 个世界；例如 Dust2→rf102/Dust2.DAT，MEXICO_AIBOT_TD→RF205/MEXICO_AIBOT_TD.DAT','表在 RF100/Table/，详细逐图结果见 地图资源手册/数据/地图总索引.csv'],
        ['R02','地图登记→加载图/图标/小地图','RF100/Table/MAP.CFT 的 _LoadingTexFileNameGR/BL、_MapLobbyIcon、_MapRoomIcon、_MinimapFileNameGR/BL','RF019/TEX/UI/LOADING、RF192/UI/MapIcon、RF019/TEX/UI/MINIMAP 等','CFT 字段直接指向逻辑路径；归档中常见 .BIN/.DTX 而表里写 .png','示例：Dust2→LOADINGDUST2_GR/BL.DTX、LobbyMap12；死亡隧道→LOADINGSEWER_GR/BL.DTX、LobbyMap61','编号不透明，需查表或看图；详见 地图资源手册/04-地图图标与加载界面.md'],
        ['R03','世界 DAT 渲染段→材质贴图/精灵','世界包 *.DAT 的渲染 section 材质名','33 个公共材质包 + 世界包内 SPR/DTX','直接引用；规范化反斜杠并忽略大小写后按路径查找','38,156 条世界×材质记录，38,130 已定位、26 未定位；涉及 24,206 个不同文件（24,155 DTX + 51 SPR）','逐条见 地图资源手册/数据/材质引用明细.csv'],
        ['R04','世界 DAT 对象→天空/水面/特效','DemoSkyWorldModel、SkyPointer、PolyGrid、ScaleSprite、SpecialFX 等对象属性','TEXFX/SKY/*.DTX（主要 rf020）、SPR（RF004/RF005/rf020 等）、特效贴图','对象属性直接引用或事件名','365 个世界引用 966 个不同天空文件；170 个 PolyGrid、885 个 ScaleSprite、1,267 个 SpecialFX','FxName/SoundName 等符号名需引擎特效库或音频库解释，不能直接当文件路径'],
        ['R05','世界 DAT 对象→直连音频','CSubGravityZone.SoundPath、Portal.Custom_SoundName_Activating、TwisterVolume.SoundPath 等','松散 Snd2/**/*.wav','对象属性直接写出 WAV 路径','67 条世界直连音频路径（地图直连音频路径.csv）','其余事件型声音需查 FMOD bank / 音频库'],
        ['R06','世界 DAT→规则/导航伴随文件','世界包同前缀 *.NAV、*.NAV_WALL、*.NAVn、*.APF、*.REF；RB001/rez/Butes/*_DZ.LTC、*_ENVSOUND.DAT、shadowmap/*.LTC；松散 Butes','世界包内伴随文件与 RB001/松散 Butes','同包同前缀命名或目录规则；部分为直接字段引用','原版 385 DAT 之外有 237 个伴随条目；D:\\解包 已补齐 237 个（2026-12-22 补入 101 个导航墙）；RB001 有 958 LTC + 394 DAT；松散 Butes 94 个文件','伴随文件不是玩家碰撞体；D:\\解包 缺失项见 数据\\解包缺失文件清单.csv'],
        ['R07','AIBot 地图→行为脚本','AIBot 世界（MEXICO_AIBOT_TD、Dust2、Aquarium_TD_AIBot_TDM、Stable_AIBOT_TD 等）','RF152/Script/AIBot/*.nut.ENC（32 个）','文件名与地图族对应；社区资料说明 .nut 控制机器人路线/概率/跳跃/手雷','含 Mexico_AIBot.nut.ENC、Dust2.nut.ENC、PathPointsFiles.nut.ENC、ScriptPreFix.nut.ENC、SquadUtilityTuning*.nut.ENC 等','脚本为加密 .ENC，需解码；UCF 1.7 不使用 CF 的 .nut/.nav 体系'],
        ['R08','模型 LTB→模型贴图','RF016/Models/**/*.LTB（22,068 个 LTB）','RF017/ModelTextures/**（DTX/PNG/TGA/DDS）与 RF017/ModelTextures/Shader/**/*.CFG','目录镜像对应 + CFG 字段 AlphaMapName*/NormalMapName*/SpecularMapName*/EnvCubeMapName* 等','RF017 有 5,219 个 CFG；解析到 25,068 条贴图引用，24,986 条按 basename 在 RF017 命中（82 条未命中，如 MaskMap 命名差异）','RF016 另有 18 个模型 CFG；RF017/ModelTextures/Shader 下含 WeaponShader 2,911、AdvancedShader 2,234 等'],
        ['R09','数据表→模型/贴图/角色/武器','RF100/Table/*.CFT（509 个表）','RF016 模型、RF017 贴图、RF019/RF192 界面资源等','CFT 字段声明路径或资源名；部分需解码后读取','示例表：CharacterItem.CFT、WeaponAttachItemDoll.CFT、MAP.CFT、LoadingScreenCommon.CFT 等','本次未逐表解码全部 509 表；详见 RF100数据表清单.csv 与已有手册'],
        ['R10','UI 布局脚本→UI 图片','UI/Scripts/**/*.txt 的 --TEX_PATH 字段','RF192/UI/**（解包为 PNG，原归档为 BIN）与 RF019/TEX/UI/**','文本脚本直接写逻辑图片路径','27,985 条 TEX_PATH 引用、7,722 个不同路径；按简单路径匹配 20,804 条命中（20,799 在 RF192、5 在 RF019），7,181 条未命中（AIMODE 等缺失或扩展名差异）','逻辑 .png 在归档里常存为 .BIN；未命中项需结合 RF019/RF192 原始归档与脚本版本复核'],
        ['R11','UI 布局脚本/二进制与图元','UI/Scripts/（3,241 TXT + 1,561 BIN 等）','RF192/UI/**、RF019/TEX/UI/**、RF368/Theme/Classic/**','布局脚本按控件名/路径引用图片；BIN 多集中在 WeaponPreview 子目录','UI/Scripts/WeaponPreview 下含 1,555 个 BIN（另 Shop2 1 个、Scripts 根目录 5 个）；RF192 79,816 文件中 79,457 个原为 BIN，已转 PNG','RF192/RF368/LOBBYNOTICE 的 PNG 是解包中间产物，不是原始归档格式'],
        ['R12','地图图标/小地图/加载界面','RF192/UI/MapIcon（1,910：LobbyMap 536、RoomMap 489、AutoMatch 159、MiniMap 668）；RF019/TEX/UI/LOADING（1,064）、TEX/UI/MINIMAP（1,359）','地图/模式/阵营展示与游戏内雷达','MAP.CFT 字段、LoadingScreenCommon.CFT、目录与命名规则','RF368/Theme/Classic 另有经典主题小地图/UI（1,794 文件，1,543 PNG 由 BIN 转换）','同一张图可有 LobbyMap 横幅、AutoMatch 竖图、RoomMap/MiniMap、加载背景、加载小地图叠层多套图'],
        ['R13','音频库层级','松散 Snd2（11,858 文件：WAV 11,650、FSB 104、FEV 85 等）；FMODStudio（40 bank）；RF401/FMODStudio（14 bank）；RF018/SND（7,736 WAV + SFK）','地图/模式/角色/武器音效与音乐','FEV 与 FSB 同名配对（80 组），FMODStudio 与 RF401 同名 bank 并存，BGM 为 ogg/mp3','Snd2 中 80 组 FEV+FSB 同名，5 个 FEV 无同名 FSB、24 个 FSB 无同名 FEV；FMODStudio 与 RF401 均有 Voice/Etc/AI/Weapon/Master_Bank','两套 FMOD bank 的运行时覆盖顺序未验证，不要假定哪套生效'],
        ['R14','规则与配置表','RF100/Table/*.CFT（509）；RF417/Table_UGC/*.CFT（45）；RB001/rez/Butes（958 LTC + 394 DAT）；松散 Butes（94）；RF152/Script/**/*.nut.ENC（589）；RF418/Script_UGC/*.nut.ENC（3）','地图/模式/匹配/加载/规则/脚本','文件名、表字段、目录结构与后缀（_DZ、_AN、_CW、_ENVSOUND、shadowmap）','RB001 含 454 个 *_DZ.LTC、367 个 *_AN.*、71 个 *_CW.LTC、17 个 *_ENVSOUND.DAT、18 个 shadowmap/*.LTC；松散 Butes 每个 1,024 字节','多数 CFT/LTC 压缩或混淆；脚本 .ENC 加密，不能直接当文本改'],
        ['R15','UCC 工坊资源','RF266/UCC/**（4,742 文件：DTX 2,802、LTB 829、LTC 814、PNG 278、UGC 10、UCC 4 等）','RF417 UGC 表、RF418 UGC 脚本、UI/UI_UCC、UI/Scripts/UCC、UCC 世界包（如 RF285/RF288）','UCC 目录命名与 UGC 资源/脚本/表对应','RF266/UCC/ModelAssets/UCC_Textures 2,727 DTX；UCC_Model 682 LTB+682 LTC；UCC_TemplateMap 6 UGC；UCC_FreeModeMap 4 UGC；UCC_Preloadmap 4 UCC；IngameUI 含 HUD/UIEditTool/Toolbar','2026-12-22 已从 CF(2) RF266.REZ 补入 58 个 UCC .config/.asset；D:\\解包 现存 RF266 文件 4,800 个'],
        ['R16','特效/材质资源族','RF004（SPR 91 + ClientFX FCF/FXF）、RF005/FX（27,259）、rf030/FX2（1,309）、RF430/FX3（249）、rf031/FX_MAP、rf032/FX_MAP2、RF020/TEXFX（天空/水面 SPR）、RF073（PP/FXO）、rf002（RS LTB/FXO）、Shader、InGameUI、RF262','世界对象属性（ScaleSprite/SpecialFX/PolyGrid）与模型/UI 渲染','对象属性直接引用 SPR/DTX 或符号名；特效包按目录/命名组织','RF005 含 DTX 19,624、LTB 5,728、SPR 1,905；RF430 FX3 含 DTX 217、SPR 28；RF073 含 131 PP + 67 FXO；rf002 含 79 LTB + 2 FXO','FxName 等符号名需引擎特效库解释；本次未逐特效验证'],
        ['R17','经典主题','RF368/Theme/Classic/**（1,794：PNG 1,543 由 BIN 转换、DTX 179、TGA 72）','Classic 地图/经典界面','目录名 Theme/Classic 与 _Classic 地图命名','含 UI/MapIcon 经典小地图、Layer 叠层等','与 RF192/RF019 基础资源并存；编号和文件名可能相同但版本不同'],
        ['R18','归档层合并与解包来源','CF(2) rez（448 个可解析归档 + 13 个 RF017 分片 + 松散目录/根文件）与 rez2~rez7（19 个可解析归档 + RF500 非标准文件）','D:\\解包 的 461 个顶层目录 + 10 个根文件','逐文件路径/大小/MD5 对照；同名大包按层序末层覆盖','5 个合并大包 RF016/RF017/RF018/RF019/RF192；81,063 个 BIN 转 PNG；2026-12-22 已补入 159 个非空缺失文件（58 UCC + 101 导航墙），剩余 83 个无扩展名字段条目缺失（全部 0 字节）；13 个特殊字符改名；松散目录 16,875 文件与根文件 10 个 MD5 全部一致','详见 06-交叉验证与自检.md 与 数据\\CF2归档分层清单.csv'],
        ['R19','地图本体与共享池','世界包 *.DAT（385 个世界）','公共材质包 33 个（rf004/rf007/rf008/.../rf363）','DAT 材质名直接命中基础 rez 层公共包','公共包共 64,096 文件、2,801,505,531 字节；世界包 323 个共 622 文件（DAT 385 + 伴随文件 237）','公共包按材质名被多图共享，不是一图一包'],
    ]
    write_csv('资源关联汇总.csv', ['编号','关系类型','源资源或位置','目标资源或位置','连接依据','规模或示例','备注'], relations)

    # 3. appendix markdown
    tops = load('目录总表.csv')
    order = ['世界包','公共材质包','大型共享资源包','规则与配置','配置与路径','特效与材质','UI与主题','音频库','其他特殊包','占位包','根目录文件']
    out = ['# 顶层目录全表', '', '> 本表由 `数据\\目录总表.csv` 自动生成，覆盖 `D:\\解包` 的 461 个顶层目录与 10 个根目录文件，共 462 行。世界包在“说明”列列出所含世界标识；公共材质包列出被引用统计；松散目录与根文件在“来源层”列标为 `rez(松散)`。', '']
    for cat in order:
        sub = [r for r in tops if r['类别'] == cat]
        if not sub: continue
        out += [f'## {cat}（{len(sub)} 项）', '', '| 顶层目录 | 文件数 | 字节 | 主要扩展 | 来源层 | 说明 |', '| --- | ---: | ---: | --- | --- | --- |']
        for r in sub:
            note = r['角色说明'].replace('|', '/').replace('\n', ' ')
            out.append(f"| `{r['顶层目录']}` | {r['文件数']} | {int(r['字节']):,} | {r['主要扩展'] or '—'} | {r['来源层'] or '—'} | {note} |")
        out.append('')
    (BASE / '08-顶层目录全表.md').write_text('\n'.join(out) + '\n', encoding='utf-8')
    print('08-顶层目录全表.md written, lines', len(out))

if __name__ == '__main__':
    main()