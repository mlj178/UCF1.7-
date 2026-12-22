#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""生成 D:\解包 全量资源索引的数据表（只读访问 D:\解包 与 CF(2)，不修改原始资源）。

输出目录：06-测试\CF原版2026\解包全量索引\数据
依赖：本目录仓库内已有的 死亡隧道-KNIFE_DOWNTD-RF035\code\extract\rez_compat.py
"""
import csv, gzip, importlib.util, json, os, re, sys, time
from collections import Counter, defaultdict
from pathlib import Path

sys.stdout.reconfigure(encoding='utf-8', errors='replace')
ROOT = Path(r'D:\解包')
GAME = Path(r'D:\Program Files\CF(2)')
BOOK = Path(r'D:\trae_project\ucf1.7-modifier\06-测试\CF原版2026')
OUT = BOOK / '解包全量索引'
DATA = OUT / '数据'
DATA.mkdir(parents=True, exist_ok=True)
ORDER = ['rez', 'rez2', 'rez3', 'rez4', 'rez5', 'rez6', 'rez7']

def scan_delivery():
    rows = []
    dirs = []
    errors = []
    def walk(path, rel):
        try:
            entries = list(os.scandir(path))
        except Exception as e:
            errors.append((str(path), str(e)))
            return
        dirs.append(rel)
        for e in entries:
            r = rel + '/' + e.name if rel else e.name
            try:
                if e.is_dir(follow_symlinks=False):
                    walk(e.path, r)
                elif e.is_file(follow_symlinks=False):
                    st = e.stat(follow_symlinks=False)
                    top = r.split('/')[0] if '/' in r else '(root)'
                    ext = os.path.splitext(e.name)[1].lower()
                    rows.append({'rel': r, 'top': top, 'ext': ext, 'size': st.st_size})
            except Exception as ex:
                errors.append((e.path, str(ex)))
    walk(ROOT, '')
    return rows, dirs, errors

def load_rez_parser():
    parser = BOOK / '死亡隧道-KNIFE_DOWNTD-RF035/code/extract/rez_compat.py'
    spec = importlib.util.spec_from_file_location('rez_compat', parser)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod

def scan_cf2():
    rez = load_rez_parser()
    archives = []
    for layer in ORDER:
        d = GAME / layer
        if not d.is_dir():
            continue
        for p in sorted([x for x in d.iterdir() if x.is_file() and x.suffix.lower() == '.rez'], key=lambda x: x.name.lower()):
            rec = {'layer': layer, 'archive': p.name, 'path': p.as_posix(), 'bytes': p.stat().st_size}
            if rec['bytes'] == 0:
                rec.update(status='empty', files=[]); archives.append(rec); continue
            try:
                header, dirs, files = rez.parse_archive(p)
                rec.update(status='ok', files=files, dirs=dirs, entries=len(files), expanded=sum(f['size'] for f in files))
            except Exception as e:
                rec.update(status='error', error=repr(e), files=[])
            archives.append(rec)
    return archives

def load_csv(path):
    with open(path, encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))

def write_csv(name, header, rows):
    p = DATA / name
    with open(p, 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.writer(f, lineterminator='\n')
        w.writerow(header)
        w.writerows(rows)
    print(f'{name}: {len(rows)} rows, {p.stat().st_size} bytes', flush=True)

def basekey(s):
    return os.path.splitext(s.lower())[0]

def norm_stem(p):
    return re.sub(r'[^a-z0-9]', '', os.path.splitext(p)[0].lower())

def main():
    t0 = time.time()
    rows, dirs, errors = scan_delivery()
    print('inventory', len(rows), 'files', len(dirs), 'dirs', 'errors', len(errors), flush=True)
    archives = scan_cf2()
    print('cf2 archives', len(archives), flush=True)
    inv = defaultdict(dict)
    for r in rows:
        top = r['top']
        inner = r['rel'][len(top)+1:] if '/' in r['rel'] else r['rel']
        inv[top][inner] = r['size']

    # ---- existing map tables for classification ----
    map_rows = load_csv(BOOK / '地图资源手册/数据/地图总索引.csv')
    mat_rows = load_csv(BOOK / '地图资源手册/数据/材质引用明细.csv')
    world_rez = defaultdict(list)
    for m in map_rows:
        world_rez[basekey(m['所在REZ'])].append(m['世界标识'])
    pub_files = defaultdict(set); pub_worlds = defaultdict(set)
    for m in mat_rows:
        if m['定位状态'] != '已定位':
            continue
        k = basekey(m['目标REZ'])
        pub_files[k].add(m['目标包内路径'].lower())
        pub_worlds[k].add(m['世界标识'])

    # ---- category and descriptions ----
    named_dirs = {
        'BGM': ('音频库', '背景音乐（11 个 .ogg/.mp3，16.8 MB）'),
        'Butes': ('规则与配置', '松散地图/模式配置（94 个 1,024 字节文件：73 LTC + 21 DAT）'),
        'Camera': ('配置与路径', '开场相机数据（6 个 DAT）'),
        'FMODStudio': ('音频库', 'FMOD Studio 音频库（40 个 .bank，约 1.21 GiB；Weapons 下 26 个为 1,024 字节占位）'),
        'FONTS': ('UI与主题', '字体（8 个 TTF）'),
        'InGameUI': ('特效与材质', 'UI Shader（UIShader FX/FXO）'),
        'NationMsz': ('UI与主题', '国家/地区消息（5 个 .msz）'),
        'Shader': ('特效与材质', '客户端 Shader（25 FXO + 2 FX）'),
        'Snd2': ('音频库', '松散音频库（11,858 个文件：11,650 WAV、104 FSB、85 FEV、12 MP3、6 OGG 等）'),
        'TCUI': ('UI与主题', '7 个 PNG 界面图'),
        'UI': ('UI与主题', '界面布局脚本（UI/Scripts/：3,241 TXT、1,561 BIN 等）'),
        'Worlds': ('规则与配置', 'AI_Arcadia 相关 LTA/DAT 小文件（5 个，合计 1,180 字节）'),
        'rez': ('UI与主题', '占位 UI 脚本（rez/UI/Scripts/GameIn.txt、GameIn_Ex.txt，各 1,024 字节零填充）'),
    }
    big_dirs = {
        'rf016': ('大型共享资源包', '模型库（Models/PLAYERVIEW、CHARACTER、WEAPONS、SOCKETITEM 等；LTB 22,068 个）；来自 rez~rez4 合并'),
        'rf017': ('大型共享资源包', '模型贴图库（ModelTextures：NormalMap/SpecularMap/AlphaMap/EnvCubeMap 等与 Shader CFG；来自 rez~rez7 合并；基础层 RF017 的 4,344 个条目数据在 rf017_1..13.rez 分片）'),
        'rf018': ('大型共享资源包', '旧式共享音频库（SND/WEAPON、SND/Wave、SND/SND2 等；7,736 WAV + 1 SFK；来自 rez~rez4 合并）'),
        'rf019': ('大型共享资源包', '通用/UI/加载贴图库（TEX/UI/LOADING、AIMode、GAMEGUIDE、WEAPONICON、AMMOICON、MINIMAP 等；来自 rez~rez4 合并）'),
        'rf192': ('大型共享资源包', 'UI 图元/地图图标/加载界面资源（UI/**；来自 rez、rez2、rez3、rez4、rez6 合并；79,457 个 .BIN 已被转为 PNG）'),
    }
    special_dirs = {
        'LOBBYNOTICE': ('UI与主题', '大厅公告/活动弹窗图（LobbyNotice/**，63 个 BIN 已转 PNG）+ 2 个 CFT'),
        'RB001': ('规则与配置', '地图/模式规则与配置库（rez/Butes/：958 LTC + 394 DAT，含 _DZ/_AN/_CW/_ENVSOUND/shadowmap 等）'),
        'RF073': ('特效与材质', '后处理预设与材质（Material/PostProcess：131 PP、67 FXO、19 PNG）'),
        'RF096': ('其他特殊包', '单文件 TEMP.AAA（523,152 字节），用途未确认'),
        'RF100': ('规则与配置', '客户端数据表库（Table/：509 CFT + 1 H；含 MAP.CFT、LoadingScreen*、MINIMAPEXTRA、AutoMatch* 等）'),
        'RF152': ('规则与配置', '客户端 Squirrel 脚本（Script/**/*.nut.ENC，589 个；含 Script/AIBot 32 个、Script/Mode 142 个等）'),
        'RF171': ('配置与路径', '过场/开场相机数据（Camera/*_CAM.DAT，42 个）'),
        'RF184': ('配置与路径', '开场/镜头移动路径数据（MovePath/*.DAT，5 个）'),
        'RF262': ('特效与材质', 'UI Shader（InGameUI/Shader/UIShader.FX/FXO）'),
        'RF284': ('UI与主题', '准星/瞄准镜/后视镜等 UI 图（IMPOUI/：548 PNG + 87 DTX）'),
        'RF368': ('UI与主题', '经典主题（Theme/Classic/**；1,543 个 BIN 已转 PNG，另有 179 DTX + 72 TGA）'),
        'RF401': ('音频库', 'FMOD Studio 音频库副本（FMODStudio/：14 个 .BANK，约 1.21 GB；与松散 FMODStudio 并存）'),
        'RF417': ('规则与配置', 'UGC 资产表（Table_UGC/：45 个 CFT）'),
        'RF418': ('规则与配置', 'UGC 脚本（Script_UGC/：3 个 .nut.ENC）'),
        'RF430': ('特效与材质', '休闲模式特效资源（FX3/：DTX 217、SPR 28、LTB 4）'),
        'rf002': ('特效与材质', '渲染风格定义（RS/：79 个 LTB + 2 个 FXO）'),
        'rf030': ('特效与材质', '特效资源库 FX2（FX2/：DTX 1087、SPR 97、LTB 97 等；8 个特殊扩展名文件被改名）'),
        'rf037': ('UI与主题', '战队图标（CLANMARK/：938 个 DTX）'),
    }
    conv_dirs = {'rf192', 'lobbynotice', 'rf368'}
    named_set = set(named_dirs)
    named_lower = {x.lower() for x in named_set}
    base_tops = {t for t in inv if t != '(root)' and t.lower() not in named_lower}
    # map archive base -> actual top dir
    top_by_lower = {t.lower(): t for t in base_tops}
    bybase = defaultdict(dict)
    for a in archives:
        if a['status'] == 'ok':
            bybase[basekey(a['archive'])][a['layer']] = a
    base_dirs = {t for t in base_tops if t.lower() in bybase}

    # ---- origin mapping for every file ----
    file_records = []
    missing_rows = []
    renamed_rows = []
    union_total = 0
    for top in sorted(base_dirs, key=lambda x: x.lower()):
        base = top.lower()
        layers = bybase[base]
        union = {}
        for layer in ORDER:
            if layer not in layers:
                continue
            for e in layers[layer]['files']:
                k = e['path'].lower()
                conv = (base in conv_dirs and k.endswith('.bin'))
                if conv:
                    k = k[:-4] + '.png'
                union.setdefault(k, []).append((layer, e, conv))
        union_total += len(union)
        norm_idx = defaultdict(list)
        for k, ents in union.items():
            nk = norm_stem(k)
            if nk:
                norm_idx[nk].append((k, ents))
        dir_keys = {k.lower(): k for k in inv.get(top, {})}
        renamed_union_keys = set()
        for _inner, _sz in inv.get(top, {}).items():
            if _inner.lower() in union:
                continue
            for _k, _ents in norm_idx.get(norm_stem(_inner.lower()), []):
                if all(e[2] for e in _ents) or any(e[1]['size'] == _sz for e in _ents):
                    renamed_union_keys.add(_k)
        # missing in delivery（跳过直接存在或仅被特殊字符改名后存在的条目）
        for k, ents in union.items():
            if k in dir_keys or k in renamed_union_keys:
                continue
            layer, e, conv = ents[-1]
            ext_field = e.get('extension', '') or ''
            low = e['path'].lower()
            if ext_field == '':
                if low.endswith(('.config', '.asset')):
                    cat = 'UCC配置或资产（归档扩展名字段为空）'
                elif 'wall' in os.path.basename(low):
                    cat = '无扩展名导航墙文件'
                else:
                    cat = '无扩展名普通文件'
            else:
                cat = '其他'
            missing_rows.append([top, e['path'], ','.join(x[0] for x in ents), layers[ents[-1][0]]['archive'], e['size'], cat, '归档条目扩展名字段为空，解包目录未写出'])
        # per file origin
        for inner, sz in inv.get(top, {}).items():
            key = inner.lower()
            ents = union.get(key)
            renamed = False
            if not ents:
                cands = norm_idx.get(norm_stem(key), [])
                flat = []
                for _k, _ents in cands:
                    flat.extend(_ents)
                if not flat:
                    file_records.append({'top': top, 'rel': f'{top}/{inner}', 'ext': os.path.splitext(inner)[1].lower(), 'size': sz,
                                         'src_type': '基础REZ', 'layer': '', 'archive': '', 'orig': '', 'note': '未匹配到归档条目'})
                    continue
                ents = flat
                renamed = True
            converted = all(e[2] for e in ents)
            if converted:
                layer, e, _ = ents[-1]
                note = 'BIN转PNG解码图' + ('，文件名特殊字符替换' if renamed else '')
            else:
                hits = [x for x in ents if x[1]['size'] == sz]
                if hits:
                    layer, e, _ = hits[-1]
                else:
                    layer, e, _ = ents[-1]
                note = '多层同名，末层覆盖' if len(ents) > 1 else '原样'
                if renamed:
                    note += '，文件名特殊字符替换'
                if not hits:
                    note += '，大小与归档条目不一致'
            file_records.append({'top': top, 'rel': f'{top}/{inner}', 'ext': os.path.splitext(inner)[1].lower(), 'size': sz,
                                 'src_type': '基础REZ' + ('（后续层合并）' if len(layers) > 1 else ''),
                                 'layer': layer, 'archive': layers[layer]['archive'], 'orig': e['path'], 'note': note})
            if renamed:
                renamed_rows.append([top, f'{top}/{inner}', e['path'], layer, layers[layer]['archive'], sz, note])
    # loose dirs and root
    loose_tops = sorted(t for t in inv if t != '(root)' and t.lower() in named_lower)
    for top in loose_tops:
        for inner, sz in inv[top].items():
            file_records.append({'top': top, 'rel': f'{top}/{inner}', 'ext': os.path.splitext(inner)[1].lower(), 'size': sz,
                                 'src_type': '松散目录', 'layer': 'rez(松散)', 'archive': f'rez\\{top}', 'orig': inner, 'note': '原样'})
    for inner, sz in inv['(root)'].items():
        file_records.append({'top': '(根目录)', 'rel': inner, 'ext': os.path.splitext(inner)[1].lower(), 'size': sz,
                             'src_type': '根文件', 'layer': 'rez(松散)', 'archive': 'rez', 'orig': inner, 'note': '原样'})
    # sanity: record count == rows
    assert len(file_records) == len(rows), (len(file_records), len(rows))
    file_records.sort(key=lambda r: (r['top'].lower(), r['rel'].lower()))
    write_csv('全量文件清单.csv', ['顶层目录', '相对路径', '扩展名', '字节', '来源类型', '来源层', '来源归档或目录', '包内原始路径', '状态备注'],
              [[r['top'], r['rel'], r['ext'], r['size'], r['src_type'], r['layer'], r['archive'], r['orig'], r['note']] for r in file_records])
    write_csv('解包缺失文件清单.csv', ['顶层目录', '归档原始路径', '涉及层', '末层来源归档', '字节', '缺失类别', '说明'], missing_rows)
    write_csv('解包改名文件清单.csv', ['顶层目录', '解包相对路径', '归档原始路径', '来源层', '来源归档', '字节', '说明'], renamed_rows)

    # ---- top-level directory table ----
    bytop = defaultdict(list)
    for r in rows:
        bytop[r['top']].append(r)
    # world stats by actual top
    world_by_top = {}
    for k, names in world_rez.items():
        t = top_by_lower.get(k)
        if t:
            world_by_top[t] = names
    top_rows = []
    all_tops = sorted(bytop.keys(), key=lambda x: (x == '(root)', x.lower()))
    for top in all_tops:
        lst = bytop[top]
        files = len(lst); nbytes = sum(r['size'] for r in lst)
        extc = Counter(r['ext'] for r in lst)
        exts = ';'.join(f"{e or '(无扩展名)'}:{c}" for e, c in extc.most_common(6))
        inner_dirs = Counter()
        for r in lst:
            if top == '(root)':
                continue
            inner = r['rel'][len(top)+1:] if '/' in r['rel'] else r['rel']
            inner_dirs[inner.split('/')[0] if '/' in inner else '(根目录)'] += 1
        main_dirs = ';'.join(f'{k}:{v}' for k, v in inner_dirs.most_common(4))
        if top == '(root)':
            cat = '根目录文件'; layers = 'rez(松散)'; srcs = 'rez\\*'
            note = '从 CF(2)\\rez 松散根目录解出的 10 个文件（CRes.dll、SRes.dll、audiere.dll、ClientFx.fxd、ClientFx_d.fxd、GOOLIM12.fnt、Object.lto、Object_x64.lto、bf000.lta、tutorial.ini），不属于 REZ 归档'
        elif top in named_dirs:
            cat, note = named_dirs[top]; layers = 'rez(松散)'; srcs = f'rez\\{top}'
        else:
            k = top.lower()
            if top in base_dirs:
                layer_names = [l for l in ORDER if l in bybase[k]]
                layers = ','.join(layer_names)
                srcs = '; '.join(f"{l}:{bybase[k][l]['archive']}" for l in layer_names)
                if k in world_rez:
                    cat = '世界包'
                    names = world_by_top.get(top, [])
                    note = f'世界包，含 {len(names)} 个世界：' + ' / '.join(names)
                elif k in pub_files:
                    cat = '公共材质包'
                    note = f'公共材质/贴图包：被 {len(pub_worlds[k])} 个世界渲染段引用 {len(pub_files[k])} 个不同文件'
                elif k in big_dirs:
                    cat, note = big_dirs[k]
                elif len(lst) == 1 and lst[0]['size'] == 1 and lst[0]['ext'] == '.dat':
                    cat = '占位包'; note = '占位包，仅含 1.DAT（1 字节），无实际资源'
                elif top in special_dirs:
                    cat, note = special_dirs[top]
                else:
                    cat = '其他特殊包'; note = '未归类资源包'
            else:
                cat = '其他'; layers = ''; srcs = ''; note = ''
        top_rows.append([top, cat, files, nbytes, exts, layers, srcs, main_dirs, note])
    write_csv('目录总表.csv', ['顶层目录', '类别', '文件数', '字节', '主要扩展', '来源层', '来源归档或路径', '内部主要目录', '角色说明'], top_rows)

    # ---- directory structure table ----
    direct_files = Counter(); direct_bytes = Counter(); direct_ext = defaultdict(Counter)
    for r in rows:
        d = r['rel'].rsplit('/', 1)[0] if '/' in r['rel'] else ''
        direct_files[d] += 1; direct_bytes[d] += r['size']; direct_ext[d][r['ext']] += 1
    sub_files = Counter(); sub_bytes = Counter()
    dirset = set(dirs)
    for d in dirs:
        parts = d.split('/') if d else []
        for i in range(len(parts), -1, -1):
            anc = '/'.join(parts[:i])
            sub_files[anc] += direct_files.get(d, 0)
            sub_bytes[anc] += direct_bytes.get(d, 0)
    subdir_count = Counter()
    for d in dirs:
        if d == '':
            continue
        parent = d.rsplit('/', 1)[0] if '/' in d else ''
        subdir_count[parent] += 1
    dir_rows = []
    for d in sorted(dirs, key=lambda x: (x != '', x.lower())):
        exts = ';'.join(f'{e or "(无扩展名)"}:{c}' for e, c in direct_ext.get(d, Counter()).most_common(4))
        dir_rows.append([d or '(根目录)', d.split('/')[0] if d else '(根目录)', 0 if not d else d.count('/') + 1,
                         direct_files.get(d, 0), direct_bytes.get(d, 0), subdir_count.get(d, 0), sub_files.get(d, 0), sub_bytes.get(d, 0), exts])
    write_csv('目录结构清单.csv', ['相对目录', '顶层目录', '深度', '直接文件数', '直接字节', '直接子目录数', '子树文件数', '子树字节', '直接主要扩展'], dir_rows)

    # ---- extension table ----
    ext_roles = {
        '.dtx': '游戏贴图容器（表面/天空/UI 等，可能带压缩）', '.png': '图片（RF192/LOBBYNOTICE/RF368 中多为 BIN 转换所得）',
        '.ltb': '模型/渲染风格等二进制模型文件', '.wav': '音频波形', '.cfg': '模型贴图/Shader 配置文本',
        '.txt': 'UI 布局脚本、配置文本等', '.spr': '精灵/特效/水面描述', '.ltc': '规则/配置（压缩或混淆）',
        '.bin': 'UI 打包/二进制数据（RF192 原始多为 BIN）', '.tga': '未压缩贴图', '.dat': '世界文件或配置/相机/路径等（看目录）',
        '.enc': '加密脚本（.nut.ENC）', '.cft': '客户端数据表（压缩/混淆）', '.pp': '后处理预设', '.fsb': 'FMOD 音频采样库',
        '.fxo': '编译后的 Shader', '.nav': '机器人导航网格', '.fev': 'FMOD 事件库', '.dds': 'DDS 贴图/环境立方图',
        '.bank': 'FMOD Studio 音频库', '.lta': 'LithTech 文本/辅助数据', '.mp3': '音乐', '.nav2': '第二代机器人导航网格',
        '.ogg': '音乐/音频', '.apf': 'AI/机器人路径辅助数据', '.ifx': 'UI/界面效果配置', '.ugc': 'UGC 地图/模板文件',
        '.ttf': '字体', '.ifl': '帧动画索引（特效序列）', '.nav3': '第三代机器人导航网格', '.bak': 'UI 脚本备份',
        '.js': 'UI 脚本（JS）', '.msz': '国家/地区消息文件', '.ref': 'AI 伴随参考文件（用途未确认）', '.css': 'UI 样式',
        '.fx': 'Shader 源码', '.html': 'UI 页面', '.ucc': 'UCC 预制/资源文件', '.dll': '动态库（CF(2)\\rez 松散根文件）',
        '.fxd': '特效定义文件', '.lto': '对象定义/布局文件', '.fire': '特效占位文件', '.hero': '特效占位文件',
        '.nav4': '第四代导航网格', '.fnt': '位图字体', '.aaa': '未知/临时文件', '.fx2': '特效占位文件', '.fdp': 'FMOD 工程文件',
        '.sfk': '音频索引文件', '.log': '日志', '.nut': 'Squirrel 脚本（未加密，仅 1 个）', '.nav_wall': '导航墙（归档扩展名字段为空）',
    }
    ext_stats = defaultdict(lambda: [0, 0, Counter(), []])
    for r in rows:
        e = r['ext']; ext_stats[e][0] += 1; ext_stats[e][1] += r['size']; ext_stats[e][2][r['top']] += 1
        if len(ext_stats[e][3]) < 3:
            ext_stats[e][3].append(r['rel'])
    ext_rows = []
    for e, (c, b, tops, samples) in sorted(ext_stats.items(), key=lambda kv: -kv[1][0]):
        ext_rows.append([e or '(无扩展名)', c, b, ';'.join(f'{t}:{n}' for t, n in tops.most_common(3)), ' | '.join(samples), ext_roles.get(e, '其他资源文件')])
    write_csv('扩展名统计.csv', ['扩展名', '文件数', '总字节', '文件数最多顶层目录Top3', '示例路径', '用途说明'], ext_rows)

    # ---- CF2 archive layer table ----
    arch_rows = []
    for a in archives:
        base = basekey(a['archive'])
        top = top_by_lower.get(base, '')
        if a['status'] != 'ok':
            if re.fullmatch(r'rf017_\d+\.rez', a['archive'].lower()):
                top = top_by_lower.get('rf017', 'RF017')
                note = 'RF017 基础层分片数据文件（RF017 条目 time_id 1~13 的数据所在分片，不是独立 REZ）'
            elif a['archive'].lower() == 'rf500.rez':
                note = '非 REZ 文件（1,024 字节），解析失败'
            else:
                note = f"解析失败：{a.get('error', '')}"
            arch_rows.append([a['layer'], a['archive'], a['status'], 0, 0, top, note])
            continue
        if a['layer'] == 'rez':
            if base in big_dirs:
                note = '基础层；解包时与后续层合并，同路径被后续层覆盖'
            else:
                note = '基础层；解包为同名目录'
            if base in conv_dirs:
                note += '；.BIN 已转 PNG'
        else:
            note = f'后续层；合并进 {top} 目录，同路径按层序末层覆盖'
            if base in conv_dirs:
                note += '；.BIN 已转 PNG'
        arch_rows.append([a['layer'], a['archive'], a['status'], a['entries'], a['expanded'], top, note])
    write_csv('CF2归档分层清单.csv', ['层', '归档名', '状态', '条目数', '展开字节', '对应解包顶层目录', '处理说明'], arch_rows)

    # ---- RF100 table list ----
    table_notes = {
        'MAP.CFT': '地图主登记表（中文名/世界文件名/图标/加载图/小地图等）',
        'LoadingScreenCommon.CFT': '加载界面通用配置（按地图/规则/模式/阵营选图与 BGM）',
        'LoadingScreenPVE.CFT': 'PVE 加载配置（按难度/Boss 配图）',
        'MINIMAPEXTRA.CFT': '小地图附加参数（地图索引/名称/文件名/角度等）',
        'AutoMatchMapList.CFT': '自动匹配地图池与标签',
        'AutoMatchDefaultInfo.CFT': '自动匹配默认信息',
        'MapSpotWeapon.CFT': '地图定点武器配置',
        'MapVoteInfo.CFT': '地图投票信息',
    }
    trows = []
    for r in sorted(bytop['RF100'], key=lambda x: x['rel']):
        name = r['rel'].split('/')[-1]
        fam = re.match(r'[A-Za-z]+', name)
        trows.append([name, r['size'], fam.group(0) if fam else '(其他)', table_notes.get(name, 'CFT 数据表（未逐表解析）')])
    write_csv('RF100数据表清单.csv', ['表名', '字节', '前缀家族', '说明'], trows)

    # ---- stats json for docs ----
    stats = {
        'files': len(rows), 'bytes': sum(r['size'] for r in rows), 'dirs': len(dirs),
        'top_dirs': len([t for t in inv if t != '(root)']), 'root_files': len(inv['(root)']),
        'union_base_archive_files': union_total,
        'actual_base_archive_files': sum(len(inv[t]) for t in base_dirs),
        'loose_files': sum(len(inv[t]) for t in loose_tops),
        'missing': len(missing_rows), 'renamed': len(renamed_rows),
        'note_counts': dict(Counter(r['note'] for r in file_records)),
        'categories': dict(Counter(r[1] for r in top_rows)),
    }
    with open(DATA / '统计摘要.json', 'w', encoding='utf-8') as f:
        json.dump(stats, f, ensure_ascii=False, indent=2)
    print(json.dumps(stats, ensure_ascii=False, indent=2))
    print('elapsed', round(time.time()-t0, 1), flush=True)

if __name__ == '__main__':
    main()