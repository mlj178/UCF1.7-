#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""自检：校验 解包全量索引\数据 下各 CSV 的行数、汇总值和互相一致性。"""
import csv, os, sys
from collections import Counter
from pathlib import Path

BASE = Path(__file__).resolve().parent.parent
DATA = BASE / '数据'
def load(name):
    with open(DATA / name, encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))

def main():
    errs = []
    def check(cond, msg):
        if not cond:
            errs.append(msg)
    tops = load('目录总表.csv')
    files = load('全量文件清单.csv')
    dirs = load('目录结构清单.csv')
    exts = load('扩展名统计.csv')
    missing = load('解包缺失文件清单.csv')
    renamed = load('解包改名文件清单.csv')
    arch = load('CF2归档分层清单.csv')
    tables = load('RF100数据表清单.csv')
    rels = load('资源关联汇总.csv')
    zero = load('零字节文件校验备注.csv')
    check(len(tops) == 462, f'目录总表应为 462 行，实际 {len(tops)}')
    check(len(files) == 274066, f'全量文件清单应为 274066 行，实际 {len(files)}')
    check(len(dirs) == 9120, f'目录结构清单应为 9120 行，实际 {len(dirs)}')
    check(len(exts) == 80, f'扩展名统计应为 80 行，实际 {len(exts)}')
    check(len(missing) == 242, f'缺失文件应为 242 行，实际 {len(missing)}')
    check(len(renamed) == 13, f'改名文件应为 13 行，实际 {len(renamed)}')
    check(len(arch) == 481, f'归档分层清单应为 481 行，实际 {len(arch)}')
    check(len(tables) == 510, f'RF100 表清单应为 510 行，实际 {len(tables)}')
    check(len(zero) == 28, f'零字节校验备注应为 28 行，实际 {len(zero)}')
    total_files = sum(int(r['文件数']) for r in tops)
    total_bytes = sum(int(r['字节']) for r in tops)
    check(total_files == 274066, f'目录总表文件合计 {total_files}')
    check(total_bytes == 31122506841, f'目录总表字节合计 {total_bytes}')
    check(sum(int(r['字节']) for r in files) == total_bytes, '全量文件清单字节合计不等于目录总表')
    check(sum(1 for r in files) == total_files, '全量文件清单行数不等于目录总表文件合计')
    check(sum(int(r['文件数']) for r in exts) == total_files, '扩展名统计文件数合计不一致')
    check(sum(int(r['总字节']) for r in exts) == total_bytes, '扩展名统计字节合计不一致')
    root = [r for r in dirs if r['相对目录'] == '(根目录)'][0]
    check(int(root['子树文件数']) == 274066, f"目录结构根子树文件数 {root['子树文件数']}")
    check(int(root['子树字节']) == total_bytes, f"目录结构根子树字节 {root['子树字节']}")
    check(Counter(r['缺失类别'] for r in missing) == Counter({'无扩展名导航墙文件': 101, '无扩展名普通文件': 83, 'UCC配置或资产（归档扩展名字段为空）': 58}), '缺失类别计数不符')
    check(Counter(r['状态'] for r in arch) == Counter({'ok': 467, 'error': 14}), 'CF2 归档状态计数不符')
    check(Counter(r['类别'] for r in tops)['世界包'] == 323, '世界包数量不符')
    check(Counter(r['类别'] for r in tops)['公共材质包'] == 33, '公共材质包数量不符')
    check(Counter(r['类别'] for r in tops)['占位包'] == 69, '占位包数量不符')
    # top-level consistency between 目录总表 and 全量文件清单
    by_top = Counter(r['顶层目录'] for r in files)
    for r in tops:
        t = r['顶层目录']
        n = int(r['文件数'])
        # 根目录在 全量文件清单 中顶层目录为 (根目录)，在 目录总表 中为 (root)
        key = '(根目录)' if t == '(root)' else t
        if by_top.get(key, 0) != n:
            errs.append(f'顶层 {t} 文件数不一致: 目录总表 {n} vs 全量清单 {by_top.get(key,0)}')
    print('检查项：目录总表 462 / 全量文件清单 274066 / 目录结构 9120 / 扩展名 80 / 缺失 242 / 改名 13 / 归档 481 / RF100表 510 / 零字节备注 28 / 关联汇总', len(rels))
    print('总文件数', total_files, '总字节', total_bytes)
    if errs:
        print('FAILED', len(errs))
        for e in errs:
            print(' -', e)
        return 1
    print('ALL CHECKS PASSED')
    return 0

if __name__ == '__main__':
    raise SystemExit(main())
