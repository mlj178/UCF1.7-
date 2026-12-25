#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""按全量索引的缺失清单，从 CF(2) 补抽 159 个非空缺失文件。

默认写到 D:\解包_补全；加 --merge 时只复制到 D:\解包 中尚不存在的目标路径，不覆盖已有文件。
"""
import argparse, csv, hashlib, importlib.util, os, sys
from pathlib import Path

sys.stdout.reconfigure(encoding='utf-8', errors='replace')
BOOK = Path(r'D:\trae_project\ucf1.7-modifier\06-测试\CF原版2026')
INDEX = BOOK / '解包全量索引'
DATA = INDEX / '数据'
GAME = Path(r'D:\Program Files\CF(2)')
STAGING = Path(r'D:\解包_补全')
DELIVERY = Path(r'D:\解包')
CATS = ('无扩展名导航墙文件', 'UCC配置或资产（归档扩展名字段为空）')

def load_csv(name):
    raw = (DATA / name).read_bytes()
    for enc in ('utf-8-sig', 'gb18030', 'utf-8'):
        try:
            return list(csv.DictReader(raw.decode(enc).splitlines()))
        except Exception:
            continue
    raise RuntimeError(f'无法解码 {name}')

def load_rez():
    parser = BOOK / '死亡隧道-KNIFE_DOWNTD-RF035/code/extract/rez_compat.py'
    spec = importlib.util.spec_from_file_location('rez_compat', parser)
    mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
    return mod

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--merge', action='store_true')
    args = ap.parse_args()
    rez = load_rez()
    rows = [r for r in load_csv('解包缺失文件清单.csv') if r['缺失类别'] in CATS]
    print('待补抽', len(rows), '字节', sum(int(r['字节']) for r in rows))
    STAGING.mkdir(parents=True, exist_ok=True)
    cache = {}
    manifest = []
    errs = []
    for i, r in enumerate(rows, 1):
        top = r['顶层目录']; orig = r['归档原始路径']; size = int(r['字节'])
        layer = r['涉及层'].split(',')[-1].strip()
        archive = r['末层来源归档']
        arc_path = GAME / layer / archive
        key = str(arc_path)
        if key not in cache:
            h, dirs, files = rez.parse_archive(arc_path)
            cache[key] = {e['path']: e for e in files}
        e = cache[key].get(orig)
        if e is None:
            # 大小写不敏感回退
            for p, ent in cache[key].items():
                if p.lower() == orig.lower():
                    e = ent; break
        if e is None:
            errs.append((top, orig, '归档中找不到条目')); continue
        if e['size'] != size:
            errs.append((top, orig, f"大小不符 归档 {e['size']} vs 清单 {size}")); continue
        data_path = arc_path
        if archive.lower() == 'rf017.rez' and layer == 'rez' and 1 <= e.get('time_id', 0) <= 255:
            shard = GAME / layer / f'rf017_{e["time_id"]}.rez'
            if shard.exists():
                data_path = shard
        with open(data_path, 'rb') as f:
            f.seek(e['data_offset'])
            data = f.read(size)
        if len(data) != size:
            errs.append((top, orig, '读取长度不足')); continue
        md5 = hashlib.md5(data).hexdigest()
        stored = (e.get('stored_md5') or '').lower()
        valid_stored = len(stored) == 32 and all(c in '0123456789abcdef' for c in stored)
        md5_ok = '是' if (valid_stored and md5 == stored) else ('归档MD5非标准' if not valid_stored else '否')
        if md5_ok == '否':
            errs.append((top, orig, f'MD5 不符 实际 {md5} vs 归档 {stored}'))
        dest = STAGING / top / Path(orig.replace('/', os.sep))
        dest.parent.mkdir(parents=True, exist_ok=True)
        if dest.exists():
            if dest.read_bytes() != data:
                errs.append((top, orig, '补全目录已有同名不同内容文件'))
                continue
        else:
            dest.write_bytes(data)
        manifest.append({
            '序号': i, '顶层目录': top, '归档原始路径': orig, '缺失类别': r['缺失类别'],
            '来源层': layer, '来源归档': archive, '字节': size, '实际MD5': md5,
            '归档stored_md5': stored, 'MD5校验': md5_ok,
            '补全相对路径': f'{top}/{orig}', '补全绝对路径': str(dest),
            '合并目标路径': str(DELIVERY / top / Path(orig.replace('/', os.sep))),
            '合并状态': '待合并' if args.merge else '未合并（仅补全目录）'
        })
    with open(STAGING / '_manifest.csv', 'w', encoding='utf-8-sig', newline='') as f:
        w = csv.DictWriter(f, fieldnames=list(manifest[0].keys()) if manifest else ['序号'])
        w.writeheader(); w.writerows(manifest)
    total_bytes = sum(int(m['字节']) for m in manifest)
    lines = ['补抽结果', f'目标数量: {len(rows)}', f'成功写出: {len(manifest)}', f'总字节: {total_bytes}',
             f'错误数: {len(errs)}', f'MD5校验通过: {sum(1 for m in manifest if m["MD5校验"] == "是")}',
             f'MD5校验异常: {sum(1 for m in manifest if m["MD5校验"] not in ("是",))}',
             f'补全目录: {STAGING}', '']
    if errs:
        lines.append('错误:')
        for x in errs[:50]: lines.append('  ' + ' | '.join(map(str, x)))
    (STAGING / '_验证结果.txt').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    print('\n'.join(lines[:7]))
    if args.merge:
        merged = 0; skipped = []; merge_err = []
        for m in manifest:
            src = Path(m['补全绝对路径']); dst = Path(m['合并目标路径'])
            if dst.exists():
                if dst.read_bytes() == src.read_bytes():
                    m['合并状态'] = '目标已存在且内容一致'
                else:
                    m['合并状态'] = '跳过：目标已存在且内容不同'
                    skipped.append(str(dst))
                continue
            dst.parent.mkdir(parents=True, exist_ok=True)
            dst.write_bytes(src.read_bytes())
            if hashlib.md5(dst.read_bytes()).hexdigest() != m['实际MD5']:
                merge_err.append(str(dst)); m['合并状态'] = '合并后MD5不符'
            else:
                merged += 1; m['合并状态'] = '已合并'
        with open(STAGING / '_manifest.csv', 'w', encoding='utf-8-sig', newline='') as f:
            w = csv.DictWriter(f, fieldnames=list(manifest[0].keys())); w.writeheader(); w.writerows(manifest)
        merge_lines = ['合并结果', f'已合并: {merged}', f'跳过（已存在且不同）: {len(skipped)}', f'合并后MD5不符: {len(merge_err)}']
        (STAGING / '_合并结果.txt').write_text('\n'.join(merge_lines) + '\n', encoding='utf-8')
        print('\n'.join(merge_lines))
    return 1 if errs else 0

if __name__ == '__main__':
    raise SystemExit(main())
